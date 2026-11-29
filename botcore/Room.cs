using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Alta.Console;
using Alta.Networking;
using MelonLoader;
using Newtonsoft.Json;
using UnityEngine;

namespace BotCore
{
    public sealed class RoomNote
    {
        [JsonProperty("player")]
        public string Player { get; set; }

        [JsonProperty("did")]
        public string Did { get; set; }

        [JsonProperty("why")]
        public string Why { get; set; }

        [JsonProperty("at")]
        public string At { get; set; }

        [JsonProperty("to")]
        public string To { get; set; }
    }

    public static class RoomGuard
    {
        public const float Half = 5f, Thick = 0.4f, WallH = 3.2f, WallT = 0.3f;
        public const float RadiusMin = 10f, RadiusMax = 100f, RadiusDefault = 30f;
        const float Every = 0.2f, Grace = 3f, Repeat = 60f, RoleEvery = 2f;

        sealed class Watch
        {
            public Connection Conn;
            public Vector3 Outside;
            public bool HasOutside;
            public float MovedAt = -999f, StruckAt = -999f, RolesAt = -999f;
            public bool Allowed, Kicked, Inside, WentOut;
        }

        static readonly Dictionary<string, Watch> Watches = new Dictionary<string, Watch>();
        static readonly List<string> Recent = new List<string>();
        static MelonLogger.Instance _log;
        static ConsoleEvent<RoomNote> _event;
        static string _file;
        static bool _set, _guard = true, _warnedRoles;
        static Vector3 _spot;
        static float _radius = RadiusDefault, _next;
        static GameObject _floor;

        public static bool Set
        {
            get { return _set; }
        }

        public static void Start(string userData, MelonLogger.Instance log)
        {
            _log = log;
            try
            {
                string dir = Path.Combine(userData, "BotCore");
                Directory.CreateDirectory(dir);
                _file = Path.Combine(dir, "room.txt");
                _event = new ConsoleEvent<RoomNote>("BotCoreRoom");
                Load();
                if (_set) log.Msg("Control room at " + V(_spot) + ", guard " + (_guard ? "on" : "off") + " within " + R(_radius) + " m. Who may enter: the room line in tablet.txt.");
            }
            catch (Exception e)
            {
                log.Error("The control room could not start: " + e.Message);
            }
        }

        static void Load()
        {
            if (!File.Exists(_file)) return;
            foreach (string raw in File.ReadAllLines(_file))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
                Vector3 p;
                float f;
                if (key == "spot" && Parse(v, out p))
                {
                    _spot = p;
                    _set = true;
                }
                else if (key == "radius" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) _radius = Mathf.Clamp(f, RadiusMin, RadiusMax);
                else if (key == "guard") _guard = v.ToLowerInvariant() != "off";
            }
        }

        static string Save()
        {
            try
            {
                StringBuilder b = new StringBuilder();
                b.Append("# The staff control room above the map. The bot writes this file when it connects or when /tablet room moves the room.\r\n");
                b.Append("# spot = the middle of the floor (x,y,z). radius = metres around it where only the room line of tablet.txt may be. guard = on or off.\r\n");
                if (_set) b.Append("spot = ").Append(V(_spot)).Append("\r\n");
                b.Append("radius = ").Append(R(_radius)).Append("\r\n");
                b.Append("guard = ").Append(_guard ? "on" : "off").Append("\r\n");
                string tmp = _file + ".tmp";
                File.WriteAllText(tmp, b.ToString());
                if (File.Exists(_file)) File.Replace(tmp, _file, null);
                else File.Move(tmp, _file);
                return "";
            }
            catch (Exception e)
            {
                return ", but the file could not be saved: " + e.Message;
            }
        }

        public static bool Parse(string s, out Vector3 v)
        {
            v = Vector3.zero;
            string[] p = (s ?? "").Split(',');
            float x, y, z;
            if (p.Length != 3 || !float.TryParse(p[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                || !float.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                || !float.TryParse(p[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out z)) return false;
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z) || Mathf.Abs(x) > 4000f || Mathf.Abs(z) > 4000f || y < -500f || y > 1200f) return false;
            v = new Vector3(x, y, z);
            return true;
        }

        public static bool Inside(Vector3 at, Vector3 spot, float radius)
        {
            float dx = at.x - spot.x, dz = at.z - spot.z;
            return dx * dx + dz * dz <= radius * radius && Mathf.Abs(at.y - spot.y) <= radius;
        }

        public static void Tick()
        {
            if (!_set) return;
            float now = Time.realtimeSinceStartup;
            if (now < _next) return;
            _next = now + Every;
            if (_floor == null) Build();
            if (!_guard) return;
            if (!TabletHost.RolesReady)
            {
                if (!_warnedRoles)
                {
                    _warnedRoles = true;
                    _log.Warning("The control room guard is off: without TavernLib's roles API the server cannot tell staff apart.");
                }
                return;
            }
            HashSet<string> seen = new HashSet<string>();
            foreach (object entry in Player.AllPlayers)
            {
                Player p = entry as Player;
                if (p == null) continue;
                Connection c;
                PlayerController pc;
                try
                {
                    c = p.ConnectionToRemotePlayer;
                    pc = p.PlayerController;
                }
                catch (Exception) { continue; }
                if (c == null || pc == null) continue;
                string name = Name(p);
                string key = name.ToLowerInvariant();
                seen.Add(key);
                Watch w;
                if (!Watches.TryGetValue(key, out w))
                {
                    w = new Watch();
                    Watches[key] = w;
                }
                if (!ReferenceEquals(w.Conn, c))
                {
                    w.Conn = c;
                    w.Kicked = false;
                    w.HasOutside = false;
                    w.RolesAt = -999f;
                }
                Vector3 at = pc.transform.position;
                bool inside = Inside(at, _spot, _radius);
                w.Inside = inside;
                if (!inside)
                {
                    w.Outside = at;
                    w.HasOutside = true;
                    if (w.MovedAt > 0f) w.WentOut = true;
                    continue;
                }
                if (now - w.RolesAt >= RoleEvery)
                {
                    w.RolesAt = now;
                    w.Allowed = TabletHost.MayEnter(c);
                }
                if (w.Allowed || w.Kicked) continue;
                if (now - w.StruckAt < Repeat && w.WentOut)
                {
                    Kick(c, w, name, at, "came back in within a minute");
                    continue;
                }
                if (now - w.MovedAt < Grace) continue;
                if (now - w.StruckAt < Repeat)
                {
                    Kick(c, w, name, at, "stayed inside after the server moved them out");
                    continue;
                }
                MoveOut(pc, w, name, at, now);
            }
            List<string> gone = null;
            foreach (string k in Watches.Keys) if (!seen.Contains(k)) (gone ?? (gone = new List<string>())).Add(k);
            if (gone != null)
                foreach (string k in gone)
                {
                    Watch w = Watches[k];
                    if (now - w.StruckAt > Repeat) Watches.Remove(k);
                }
        }

        static void MoveOut(PlayerController pc, Watch w, string name, Vector3 at, float now)
        {
            Vector3 to = w.HasOutside && !Inside(w.Outside, _spot, _radius) ? w.Outside : Below();
            w.MovedAt = now;
            w.StruckAt = now;
            w.WentOut = false;
            try
            {
                LocomotionController lc = pc.LocomotionController;
                if (lc == null) throw new InvalidOperationException("no locomotion");
                lc.MoveTo(to, LocomotionFunction.Reposition);
            }
            catch (Exception e)
            {
                _log.Warning("The control room guard could not move " + name + ": " + e.Message);
            }
            Note(name, "moved", "inside the control room without the room role", at, to);
        }

        static void Kick(Connection c, Watch w, string name, Vector3 at, string why)
        {
            w.Kicked = true;
            w.StruckAt = Time.realtimeSinceStartup;
            Note(name, "kicked", why, at, at);
            try { c.Disconnect("The control room is for staff."); }
            catch (Exception e) { _log.Warning("The control room guard could not kick " + name + ": " + e.Message); }
        }

        static Vector3 Below()
        {
            Vector3 top = new Vector3(_spot.x + _radius + 4f, 1100f, _spot.z);
            try
            {
                MasterTerrain t = MasterTerrain.Instance;
                RaycastHit hit;
                if (t != null && t.Collider != null && t.Collider.Raycast(new Ray(top, Vector3.down), out hit, 2000f)) return hit.point + Vector3.up * 1.5f;
            }
            catch (Exception) { }
            return new Vector3(top.x, 200f, top.z);
        }

        static void Note(string name, string did, string why, Vector3 at, Vector3 to)
        {
            string line = DateTime.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + did + " " + name + " at " + V(at) + (did == "moved" ? " to " + V(to) : "") + ": " + why;
            Recent.Add(line);
            if (Recent.Count > 8) Recent.RemoveAt(0);
            _log.Warning("Control room: " + line);
            RoomNote n = new RoomNote { Player = name, Did = did, Why = why, At = V(at), To = V(to) };
            try { if (_event != null && _event.HasListeners) _event.Invoke(delegate { return n; }); }
            catch (Exception) { }
        }

        static void Build()
        {
            if (_floor != null) UnityEngine.Object.Destroy(_floor);
            _floor = null;
            if (!_set) return;
            int ground = LayerMask.NameToLayer("Ground"), wall = LayerMask.NameToLayer("Wall");
            if (ground < 0) ground = 10;
            if (wall < 0) wall = 13;
            _floor = new GameObject("BotCore Room Floor");
            UnityEngine.Object.DontDestroyOnLoad(_floor);
            _floor.transform.position = _spot;
            Box("Floor", new Vector3(0f, -Thick / 2f, 0f), new Vector3(Half * 2f, Thick, Half * 2f), ground);
            for (int s = 0; s < 4; s++)
            {
                Vector3 dir = s == 0 ? Vector3.forward : s == 1 ? Vector3.back : s == 2 ? Vector3.right : Vector3.left;
                Vector3 size = s < 2 ? new Vector3(Half * 2f + WallT * 2f, WallH, WallT) : new Vector3(WallT, WallH, Half * 2f + WallT * 2f);
                Box("Wall " + s, dir * (Half + WallT / 2f) + Vector3.up * (WallH / 2f), size, wall);
            }
            Physics.SyncTransforms();
        }

        static void Box(string name, Vector3 at, Vector3 size, int layer)
        {
            GameObject g = new GameObject(name);
            g.layer = layer;
            g.transform.SetParent(_floor.transform, false);
            g.transform.localPosition = at;
            BoxCollider b = g.AddComponent<BoxCollider>();
            b.size = size;
        }

        public static string SetSpot(string spot, float radius)
        {
            Vector3 p;
            if (!Parse(spot, out p)) return "error give the spot as x,y,z";
            if (radius < RadiusMin || radius > RadiusMax) return "error radius " + R(RadiusMin) + " to " + R(RadiusMax);
            bool same = _set && (p - _spot).sqrMagnitude < 0.0001f && Mathf.Abs(radius - _radius) < 0.01f;
            _spot = p;
            _radius = radius;
            _set = true;
            if (!same || _floor == null) Build();
            return "room " + V(_spot) + " radius " + R(_radius) + " guard " + (_guard ? "on" : "off") + (same ? "" : Save());
        }

        public static string Guard(bool on)
        {
            _guard = on;
            return "guard " + (on ? "on" : "off") + Save();
        }

        public static string Clear()
        {
            _set = false;
            if (_floor != null) UnityEngine.Object.Destroy(_floor);
            _floor = null;
            Watches.Clear();
            return "room cleared" + Save();
        }

        public static string Show()
        {
            StringBuilder b = new StringBuilder();
            if (!_set) b.Append("room none");
            else b.Append("room ").Append(V(_spot)).Append(" radius ").Append(R(_radius)).Append(" guard ").Append(_guard ? (TabletHost.RolesReady ? "on" : "off-no-roles") : "off")
                .Append(" floor ").Append(_floor != null ? "built" : "none");
            List<string> inside = new List<string>();
            foreach (object entry in Player.AllPlayers)
            {
                Player p = entry as Player;
                if (p == null || !_set) continue;
                try
                {
                    PlayerController pc = p.PlayerController;
                    if (pc != null && Inside(pc.transform.position, _spot, _radius)) inside.Add(Name(p));
                }
                catch (Exception) { }
            }
            b.Append("\ninside ").Append(inside.Count > 0 ? string.Join(",", inside.ToArray()) : "-");
            foreach (string r in Recent) b.Append("\n").Append(r);
            return b.ToString();
        }

        static string Name(Player p)
        {
            try { return p.UserInfo != null ? p.UserInfo.Username : "?"; }
            catch (Exception) { return "?"; }
        }

        static string V(Vector3 v)
        {
            return v.x.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.##", CultureInfo.InvariantCulture);
        }

        static string R(float f)
        {
            return f.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }

    public static partial class BotCoreCommands
    {
        [Module("room", "The staff control room above the map: its floor and its guard")]
        public static class RoomCommands
        {
            [Command("show", "Where the room is, the guard, who is inside and the last moves and kicks")]
            public static string Show()
            {
                return RoomGuard.Show();
            }

            [Command("set", "Put the room's floor at x,y,z with a guard radius in metres")]
            public static string Set(string spot, float radius = RoomGuard.RadiusDefault)
            {
                return RoomGuard.SetSpot(spot, radius);
            }

            [Command("guard", "Turn the guard on or off")]
            public static string Guard(string onOrOff)
            {
                string v = (onOrOff ?? "").Trim().ToLowerInvariant();
                if (v != "on" && v != "off") return "error on or off";
                return RoomGuard.Guard(v == "on");
            }

            [Command("clear", "No room: the floor goes and the guard stops")]
            public static string Clear()
            {
                return RoomGuard.Clear();
            }
        }
    }
}
