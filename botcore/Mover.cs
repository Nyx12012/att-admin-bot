using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Alta.Chunks;
using Alta.Console;
using Alta.Networking;
using Alta.Networking.Scripts.Player;
using HarmonyLib;
using MelonLoader;
using Newtonsoft.Json;
using UnityEngine;
using AltaStream = Alta.Serialization.Stream;

namespace BotCore
{
    public sealed class MoveNote
    {
        [JsonProperty("player")]
        public string Player { get; set; }

        [JsonProperty("did")]
        public string Did { get; set; }

        [JsonProperty("why")]
        public string Why { get; set; }

        [JsonProperty("to")]
        public string To { get; set; }

        [JsonProperty("tag")]
        public string Tag { get; set; }

        [JsonProperty("seconds")]
        public float Seconds { get; set; }
    }

    public static class Mover
    {
        public const float HoldDefault = 8f, HoldMin = 1f, HoldMax = 60f;
        const float Arrive = 3f, Settle = 0.5f, FastResend = 0.5f, SlowResend = 3f, FastFor = 5f, FenceQuiet = 2f, Every = 0.1f, FenceMin = 3f;

        sealed class Hold
        {
            public Connection Conn;
            public PlayerController Pc;
            public string Name, Tag, Fence;
            public Vector3 To;
            public float Since, Until, NextResend, NearSince = -1f, LastRead = -1f;
            public bool Back, Ignored, ReadInFence;
            public int Resends, Dropped, Forced, Reads;
        }

        static readonly Dictionary<Connection, Hold> Holds = new Dictionary<Connection, Hold>();
        static readonly Dictionary<Connection, float> LastMove = new Dictionary<Connection, float>();
        static readonly object Gate = new object();
        static readonly List<string> Recent = new List<string>();
        static MelonLogger.Instance _log;
        static ConsoleEvent<MoveNote> _event;
        static FieldInfo _target, _serializer, _anchor, _serializerPos;
        static Type _argument;
        static MethodInfo _argRead;
        static PropertyInfo _argPos;
        static bool _streamHooked, _messageHooked, _failed;
        static float _next;
        static int _count;

        public static bool Ready
        {
            get { return _streamHooked && _messageHooked; }
        }

        public static void Start(HarmonyLib.Harmony h, MelonLogger.Instance log)
        {
            _log = log;
            try
            {
                _event = new ConsoleEvent<MoveNote>("BotCoreMove");
                _target = AccessTools.Field(typeof(LocomotionController), "targetTransform");
                _serializer = AccessTools.Field(typeof(LocomotionController), "positionSerializer");
                _anchor = AccessTools.Field(typeof(LocomotionController), "anchorPosition");
                _serializerPos = _serializer != null ? AccessTools.Field(_serializer.FieldType, "position") : null;
                _argument = AccessTools.Inner(typeof(LocomotionController), "TeleportArgument");
                _argRead = _argument != null ? AccessTools.Method(_argument, "Serialize", new Type[] { typeof(AltaStream) }) : null;
                _argPos = _argument != null ? _argument.GetProperty("Position") : null;
                MethodBase stream = StreamTarget();
                if (stream != null)
                {
                    h.Patch(stream, null, new HarmonyMethod(typeof(Mover).GetMethod("StreamPostfix", BindingFlags.NonPublic | BindingFlags.Static)));
                    _streamHooked = true;
                }
                MethodBase message = _argument == null ? null : AccessTools.Method(typeof(LocomotionController), "SyncMovement", new Type[] { typeof(IPlayer), typeof(AltaStream), _argument });
                if (message != null && _argRead != null && _argPos != null)
                {
                    h.Patch(message, new HarmonyMethod(typeof(Mover).GetMethod("MessagePrefix", BindingFlags.NonPublic | BindingFlags.Static)));
                    _messageHooked = true;
                }
                bool direct = _target != null && _serializerPos != null && _anchor != null;
                if (Ready) log.Msg("Server moves are on: a moved player is held at the spot until their game agrees" + (direct ? "" : " (forced through ServerForcePosition)") + ".");
                else log.Warning("Server moves are off: " + (!_streamHooked ? "the position stream" : "the move message") + " was not found. The bot falls back to the game's teleport.");
            }
            catch (Exception e)
            {
                log.Error("Server moves could not start: " + e.Message);
            }
        }

        static MethodBase StreamTarget()
        {
            InterfaceMapping map = typeof(LocomotionController).GetInterfaceMap(typeof(INetworkSerialized));
            for (int i = 0; i < map.InterfaceMethods.Length; i++)
            {
                MethodInfo m = map.InterfaceMethods[i];
                ParameterInfo[] ps = m.GetParameters();
                if (m.Name == "Serialize" && ps.Length == 2 && ps[0].ParameterType == typeof(AltaStream)) return map.TargetMethods[i];
            }
            return null;
        }

        public static string Move(Player p, string where, float seconds, string fence, string tag, string why)
        {
            if (!Ready) return "error server moves are off on this server";
            if (p == null) return "error no such player online";
            PlayerController pc;
            Connection c;
            try
            {
                pc = p.PlayerController;
                c = p.ConnectionToRemotePlayer;
            }
            catch (Exception) { return "error that player is not spawned"; }
            if (pc == null || c == null || pc.LocomotionController == null) return "error that player is not spawned";
            Vector3 to;
            string bad = Resolve(p, pc, where, out to);
            if (bad != null) return "error " + bad;
            if (!Safe(to)) return "error " + V(to) + " is not a place in the world";
            seconds = Mathf.Clamp(seconds <= 0f ? HoldDefault : seconds, HoldMin, HoldMax);
            string name = NameOf(p);
            float now = Time.realtimeSinceStartup;
            Hold h = new Hold { Conn = c, Pc = pc, Name = name, Tag = Clean(tag), Fence = string.IsNullOrEmpty(fence) || fence == "-" ? null : fence.Trim().ToLowerInvariant(), To = to, Since = now, Until = now + seconds, NextResend = now + FastResend };
            lock (Gate)
            {
                Hold old;
                if (Holds.TryGetValue(c, out old)) Note(old, "replaced", "a new move came", false);
                Holds[c] = h;
            }
            lock (Gate)
            {
                LastMove[c] = now;
                if (LastMove.Count > 1000) LastMove.Clear();
            }
            Vector3 from = pc.PlayerFeetPosition;
            Force(pc, pc.LocomotionController, to);
            Send(pc, to);
            _count++;
            Note(h, "moved", why, true);
            if ((from - to).sqrMagnitude > 4f) ShowRelay.Move(p, from, to, name);
            return "moved " + name + " to " + V(to) + " hold " + seconds.ToString("0.#", CultureInfo.InvariantCulture);
        }

        public static bool MovedSince(Connection c, float t)
        {
            float at;
            lock (Gate) return c != null && LastMove.TryGetValue(c, out at) && at >= t;
        }

        public static bool Holding(Connection c, string fence)
        {
            Hold h;
            lock (Gate) return c != null && Holds.TryGetValue(c, out h) && h.Fence != null && h.Fence == fence;
        }

        static bool Guarding(Hold h, float now)
        {
            return h.Fence != null && now - h.Since < FenceMin;
        }

        static string Resolve(Player p, PlayerController pc, string where, out Vector3 to)
        {
            to = Vector3.zero;
            string w = (where ?? "").Trim();
            if (w.StartsWith("area:", StringComparison.OrdinalIgnoreCase))
            {
                string area = w.Substring(5).Trim();
                if (area.Equals("Home", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        to = p.GetSpawnPosition(true);
                        return null;
                    }
                    catch (Exception e) { return "could not read their home: " + e.Message; }
                }
                SpawnAreaIdentifier id;
                try { id = (SpawnAreaIdentifier)Enum.Parse(typeof(SpawnAreaIdentifier), area, true); }
                catch (Exception) { return "unknown area " + area; }
                try
                {
                    SpawnArea sa;
                    if (SpawnArea.InstanceMap == null || !SpawnArea.InstanceMap.TryGetValue(id, out sa) || sa == null) return "this world has no " + area;
                    to = sa.GetRandomSpawnPosition();
                    return null;
                }
                catch (Exception e) { return "could not read " + area + ": " + e.Message; }
            }
            if (w.StartsWith("player:", StringComparison.OrdinalIgnoreCase))
            {
                IPlayer other = Resolver.Connected(w.Substring(7).Trim());
                Player op = other as Player;
                PlayerController opc = op != null ? op.PlayerController : null;
                if (opc == null || opc.Head == null) return "that player is not spawned";
                if (ReferenceEquals(opc, pc)) return "a player cannot be moved to themselves";
                Vector3 fwd = opc.Head.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
                fwd.Normalize();
                to = opc.PlayerFeetPosition + fwd * 2f;
                return null;
            }
            if (!RoomGuard.Parse(w, out to)) return "give x,y,z, area:<name> or player:<name>";
            return null;
        }

        static bool Safe(Vector3 to)
        {
            float s = to.x + to.y + to.z;
            if (float.IsNaN(s) || float.IsInfinity(s) || to == Vector3.zero) return false;
            try { return LocationChunkHelper.GetBestContaining(to, null) != null; }
            catch (Exception) { return false; }
        }

        public static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _next) return;
            _next = now + Every;
            List<Hold> all;
            lock (Gate)
            {
                if (Holds.Count == 0) return;
                all = new List<Hold>(Holds.Values);
            }
            foreach (Hold h in all)
            {
                PlayerController pc = null;
                bool gone;
                try
                {
                    gone = h.Conn == null || h.Pc == null;
                    if (!gone)
                    {
                        Player owner = h.Pc.NetworkPlayer;
                        pc = owner != null ? owner.PlayerController : null;
                        gone = pc == null || !ReferenceEquals(pc, h.Pc) || !ReferenceEquals(owner.ConnectionToRemotePlayer, h.Conn);
                    }
                }
                catch (Exception) { gone = true; }
                if (gone)
                {
                    Release(h, "released", "they left or respawned");
                    continue;
                }
                if (h.NearSince >= 0f && now - h.NearSince >= Settle) h.Back = true;
                if (h.Back && !Guarding(h, now))
                {
                    Release(h, "back", "their game agreed after " + (now - h.Since).ToString("0.0", CultureInfo.InvariantCulture) + " s");
                    continue;
                }
                if (now >= h.Until)
                {
                    if (!h.Ignored)
                    {
                        h.Ignored = true;
                        Note(h, "ignored", "their game did not take the move in " + (h.Until - h.Since).ToString("0", CultureInfo.InvariantCulture) + " s (" + h.Resends + " resent, " + h.Dropped + " move messages refused)", true);
                    }
                    if (h.Fence == null)
                    {
                        Release(h, "released", "the hold time ran out");
                        continue;
                    }
                    string fenceWhy = FenceOpen(h, now);
                    if (fenceWhy != null)
                    {
                        Release(h, "released", fenceWhy);
                        continue;
                    }
                }
                if (now >= h.NextResend)
                {
                    h.NextResend = now + (now - h.Since < FastFor ? FastResend : SlowResend);
                    h.Resends++;
                    Send(pc, h.To);
                }
            }
        }

        static string FenceOpen(Hold h, float now)
        {
            if (!PlotGuard.Fences(h.Fence, h.Name)) return "the plot no longer keeps them out";
            if (h.LastRead < 0f || now - h.LastRead > FenceQuiet) return null;
            if (!h.ReadInFence) return "their game shows them outside the plot";
            return null;
        }

        static void Release(Hold h, string did, string why)
        {
            lock (Gate)
            {
                Hold cur;
                if (h.Conn != null && Holds.TryGetValue(h.Conn, out cur) && ReferenceEquals(cur, h)) Holds.Remove(h.Conn);
            }
            Note(h, did, why, did != "back");
        }

        static void StreamPostfix(LocomotionController __instance, AltaStream stream)
        {
            try
            {
                if (stream == null || !stream.IsReading || Holds.Count == 0 || !NetworkSceneManager.IsServer) return;
                if (__instance.LastSyncTime != Time.timeSinceLevelLoad) return;
                PlayerController pc = __instance.PlayerController;
                if (pc == null || pc.IsLocalPlayer) return;
                Player owner = pc.NetworkPlayer;
                Connection c = owner != null ? owner.ConnectionToRemotePlayer : null;
                if (c == null) return;
                Hold h;
                lock (Gate)
                {
                    if (!Holds.TryGetValue(c, out h)) return;
                }
                float now = Time.realtimeSinceStartup;
                Vector3 feet = pc.PlayerFeetPosition;
                if (h.Back)
                {
                    if (!Guarding(h, now) || !PlotGuard.InPlot(feet, h.Fence)) return;
                    h.Back = false;
                    h.NearSince = -1f;
                }
                h.Reads++;
                h.LastRead = now;
                if (h.Fence != null) h.ReadInFence = PlotGuard.InPlot(feet, h.Fence);
                if (Near(feet, h.To, Arrive))
                {
                    if (h.NearSince < 0f) h.NearSince = now;
                    return;
                }
                h.NearSince = -1f;
                Force(pc, __instance, h.To);
                h.Forced++;
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        static bool MessagePrefix(LocomotionController __instance, IPlayer player, AltaStream stream)
        {
            try
            {
                if (stream == null || !stream.IsReading || Holds.Count == 0 || !NetworkSceneManager.IsServer || player == null) return true;
                Connection c = player.ConnectionToRemotePlayer;
                PlayerController pc = __instance.PlayerController;
                if (c == null || pc == null || !ReferenceEquals(pc.NetworkPlayer, player)) return true;
                Hold h;
                lock (Gate)
                {
                    if (!Holds.TryGetValue(c, out h)) return true;
                }
                Vector3 to;
                if (h.Back)
                {
                    if (!Guarding(h, Time.realtimeSinceStartup) || !Peek(stream, out to) || !PlotGuard.InPlot(to, h.Fence)) return true;
                    h.Dropped++;
                    return false;
                }
                if (Peek(stream, out to) && Near(to, h.To, Arrive))
                {
                    h.Back = true;
                    return true;
                }
                h.Dropped++;
                return false;
            }
            catch (Exception e)
            {
                Fail(e);
                return true;
            }
        }

        static bool Peek(AltaStream stream, out Vector3 to)
        {
            to = Vector3.zero;
            AltaStream copy = null;
            try
            {
                copy = stream.Clone() as AltaStream;
                if (copy == null) return false;
                object arg = Activator.CreateInstance(_argument, true);
                _argRead.Invoke(arg, new object[] { copy });
                to = (Vector3)_argPos.GetValue(arg, null);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                IDisposable d = copy as IDisposable;
                if (d != null) d.Dispose();
            }
        }

        static void Force(PlayerController pc, LocomotionController lc, Vector3 feet)
        {
            if (lc == null) return;
            Vector3 root = feet - (pc.PlayerFeetPosition - pc.transform.position);
            if (_target != null && _serializerPos != null && _anchor != null)
            {
                Transform t = _target.GetValue(lc) as Transform;
                object ser = _serializer.GetValue(lc);
                if (t != null && ser != null)
                {
                    t.position = root;
                    _serializerPos.SetValue(ser, root);
                    _anchor.SetValue(lc, root);
                    if (lc.Entity != null && lc.Entity.Serializer != null) lc.Entity.Serializer.MarkDataAsChanged();
                    return;
                }
            }
            lc.ServerForcePosition(root);
        }

        static void Send(PlayerController pc, Vector3 to)
        {
            LocomotionController lc = pc != null ? pc.LocomotionController : null;
            if (lc == null) return;
            try { lc.MoveTo(to, LocomotionFunction.Reposition); }
            catch (Exception e) { Fail(e); }
        }

        static bool Near(Vector3 a, Vector3 b, float r)
        {
            return (a - b).sqrMagnitude <= r * r;
        }

        static void Fail(Exception e)
        {
            if (_failed) return;
            _failed = true;
            if (_log != null) _log.Error("A server move step failed: " + e);
        }

        static void Note(Hold h, string did, string why, bool loud)
        {
            string line = DateTime.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + did + " " + h.Name + " to " + V(h.To) + (string.IsNullOrEmpty(h.Tag) ? "" : " (" + h.Tag + ")") + ": " + (why ?? "")
                + (did == "moved" ? "" : ", reads " + h.Reads + ", forced " + h.Forced + ", refused " + h.Dropped + ", resent " + h.Resends);
            lock (Recent)
            {
                Recent.Add(line);
                if (Recent.Count > 12) Recent.RemoveAt(0);
            }
            if (loud) _log.Msg("Server move: " + line);
            MoveNote n = new MoveNote { Player = h.Name, Did = did, Why = why ?? "", To = V(h.To), Tag = h.Tag ?? "", Seconds = Time.realtimeSinceStartup - h.Since };
            try { if (_event != null && _event.HasListeners) _event.Invoke(delegate { return n; }); }
            catch (Exception) { }
        }

        public static string Show()
        {
            List<string> lines = new List<string>();
            lines.Add("moves " + (Ready ? "on" : "off") + ", made " + _count + ", holding " + Holds.Count);
            lock (Gate)
            {
                float now = Time.realtimeSinceStartup;
                foreach (Hold h in Holds.Values)
                    lines.Add("holding " + h.Name + " at " + V(h.To) + " for " + (now - h.Since).ToString("0.0", CultureInfo.InvariantCulture) + " s" + (h.Fence != null ? " fence " + h.Fence : "") + ", reads " + h.Reads + ", forced " + h.Forced + ", refused " + h.Dropped);
            }
            lock (Recent) lines.AddRange(Recent);
            return string.Join("\n", lines.ToArray());
        }

        static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s) || s == "-") return "";
            s = s.Trim();
            return s.Length > 60 ? s.Substring(0, 60) : s;
        }

        static string NameOf(Player p)
        {
            try { return p.UserInfo != null ? p.UserInfo.Username : "?"; }
            catch (Exception) { return "?"; }
        }

        public static string V(Vector3 v)
        {
            return v.x.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }

    public static partial class BotCoreCommands
    {
        [Command("move", "Move a player on the server and hold them there until their game agrees: x,y,z, area:<name> or player:<name>, hold seconds, a plot that keeps them out, a tag for the bot")]
        public static string Move(Player player, string where, float seconds = Mover.HoldDefault, string fence = "-", string tag = "-")
        {
            return Mover.Move(player, where, seconds, fence, tag, "the bot asked");
        }

        [Command("moves", "Server moves: who is held now and the last moves")]
        public static string Moves()
        {
            return Mover.Show();
        }
    }
}
