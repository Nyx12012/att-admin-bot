using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Alta.Console;
using Alta.Networking;
using Alta.Networking.Scripts.Player;
using MelonLoader;
using UnityEngine;

namespace BotCore
{
    public static class ShowRelay
    {
        public const uint Kind = 8;
        public const float Hear = 80f;
        const float FireMin = 5f, FireMax = 120f, BellMin = 3f, BellMax = 600f, PingMax = 120f;
        const int TextMax = 200;
        public static readonly Vector3 Hall = new Vector3(-905f, 160.8f, 104f);

        static int _moves, _bells, _counts, _fires, _pings, _sent, _seed = 1;
        static readonly List<string> Recent = new List<string>();
        static MelonLogger.Instance _log;
        static readonly List<Pinging> Pingings = new List<Pinging>();

        sealed class Pinging
        {
            internal Connection To;
            internal Player Target;
            internal float Until, Next;
        }

        public static void Tick()
        {
            if (Pingings.Count == 0) return;
            float now = Time.realtimeSinceStartup;
            for (int i = Pingings.Count - 1; i >= 0; i--)
            {
                Pinging p = Pingings[i];
                if (now < p.Next) continue;
                p.Next = now + 1f;
                if (now >= p.Until || p.Target == null || p.Target.PlayerController == null || !TabletHost.ShowClients().Contains(p.To))
                {
                    Pingings.RemoveAt(i);
                    continue;
                }
                SendAt(p);
            }
        }

        static void SendAt(Pinging p)
        {
            Vector3 at = p.Target.PlayerController.transform.position;
            if (TabletWire.Send(p.To, Kind, "pingat|" + p.Target.Identifier.ToString(CultureInfo.InvariantCulture) + "|" + Mover.V(at))) _sent++;
        }

        public static void Start(MelonLogger.Instance log)
        {
            _log = log;
            log.Msg("Moves, bells, fireworks and pings show for players with BotCore.Client 1.13 or newer (message " + TabletWire.Type + " kind " + Kind + ").");
        }

        static Dictionary<Connection, Vector3> Feet()
        {
            Dictionary<Connection, Vector3> d = new Dictionary<Connection, Vector3>();
            foreach (object entry in Player.AllPlayers)
            {
                Player p = entry as Player;
                if (p == null) continue;
                try
                {
                    Connection c = p.ConnectionToRemotePlayer;
                    PlayerController pc = p.PlayerController;
                    if (c != null && pc != null) d[c] = pc.PlayerFeetPosition;
                }
                catch (Exception) { }
            }
            return d;
        }

        static bool Near(Vector3 a, Vector3 b, float r)
        {
            return (a - b).sqrMagnitude <= r * r;
        }

        static void Note(string line)
        {
            lock (Recent)
            {
                Recent.Add(DateTime.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + line);
                if (Recent.Count > 12) Recent.RemoveAt(0);
            }
        }

        public static void Move(Player p, Vector3 from, Vector3 to, string name)
        {
            try
            {
                List<Connection> shows = TabletHost.ShowClients();
                _moves++;
                if (shows.Count == 0 || p == null) return;
                Connection mine = p.ConnectionToRemotePlayer;
                string line = "move|" + p.Identifier.ToString(CultureInfo.InvariantCulture) + "|" + Mover.V(from) + "|" + Mover.V(to);
                Dictionary<Connection, Vector3> feet = Feet();
                int n = 0;
                foreach (Connection c in shows)
                {
                    Vector3 f;
                    bool near = ReferenceEquals(c, mine) || (feet.TryGetValue(c, out f) && (Near(f, from, Hear) || Near(f, to, Hear)));
                    if (near && TabletWire.Send(c, Kind, line)) n++;
                }
                _sent += n;
                Note("move " + name + " shown to " + n);
            }
            catch (Exception e)
            {
                if (_log != null) _log.Warning("A move could not be shown: " + e.Message);
            }
        }

        static string Clean(string s)
        {
            string t = (s ?? "").Replace('|', '/').Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            return t.Length > TextMax ? t.Substring(0, TextMax) : t;
        }

        static int ToAll(string line)
        {
            int n = 0;
            foreach (Connection c in TabletHost.ShowClients()) if (TabletWire.Send(c, Kind, line)) n++;
            _sent += n;
            return n;
        }

        public static string Bell(float seconds, string text, bool count)
        {
            string t = Clean(text);
            if (t.Length == 0) return "error the banner needs text";
            float s = Mathf.Clamp(seconds, BellMin, BellMax);
            int n = ToAll((count ? "count|" : "bell|") + s.ToString("0", CultureInfo.InvariantCulture) + "|" + t);
            if (count) _counts++;
            else _bells++;
            Note((count ? "count " : "bell ") + s.ToString("0", CultureInfo.InvariantCulture) + " s shown to " + n + ": " + t);
            StringBuilder b = new StringBuilder((count ? "count" : "bell") + " shown to " + n + " players");
            foreach (string name in Plain()) b.Append("\nplain ").Append(name);
            return b.ToString();
        }

        public static List<string> Plain()
        {
            List<Connection> shows = TabletHost.ShowClients();
            List<string> names = new List<string>();
            foreach (object entry in Player.AllPlayers)
            {
                Player p = entry as Player;
                if (p == null) continue;
                try
                {
                    Connection c = p.ConnectionToRemotePlayer;
                    if (c == null || shows.Contains(c) || p.UserInfo == null) continue;
                    names.Add(p.UserInfo.Username);
                }
                catch (Exception) { }
            }
            return names;
        }

        public static string Fireworks(string where, float seconds, int bursts)
        {
            Vector3 at;
            string w = (where ?? "").Trim();
            if (w.Length == 0 || w == "-" || w.Equals("hall", StringComparison.OrdinalIgnoreCase)) at = Hall;
            else if (w.StartsWith("player:", StringComparison.OrdinalIgnoreCase))
            {
                Player op = Resolver.Connected(w.Substring(7).Trim()) as Player;
                PlayerController opc = op != null ? op.PlayerController : null;
                if (opc == null) return "error that player is not spawned";
                at = opc.PlayerFeetPosition;
            }
            else if (!RoomGuard.Parse(w, out at)) return "error give hall, x,y,z or player:<name>";
            float s = Mathf.Clamp(seconds <= 0f ? 30f : seconds, FireMin, FireMax);
            int b = bursts <= 0 ? Mathf.RoundToInt(s * 1.2f) : Mathf.Clamp(bursts, 1, 300);
            _seed = _seed * 1103515245 + 12345;
            int seed = (_seed >> 8) & 0x7fffff;
            int n = ToAll("fire|" + Mover.V(at) + "|" + s.ToString("0", CultureInfo.InvariantCulture) + "|" + b.ToString(CultureInfo.InvariantCulture) + "|" + seed.ToString(CultureInfo.InvariantCulture));
            _fires++;
            Note("fireworks at " + Mover.V(at) + " for " + s.ToString("0", CultureInfo.InvariantCulture) + " s, " + b + " bursts, shown to " + n);
            return "fireworks at " + Mover.V(at) + " for " + s.ToString("0", CultureInfo.InvariantCulture) + " s, " + b + " bursts, shown to " + n + " players";
        }

        public static string Ping(string viewer, string target, float seconds)
        {
            Player v = Resolver.Connected((viewer ?? "").Trim()) as Player;
            Connection vc = v != null ? v.ConnectionToRemotePlayer : null;
            if (vc == null) return "error " + viewer + " is not online";
            if (!TabletHost.ShowClients().Contains(vc)) return "error " + viewer + " needs BotCore.Client 1.13 or newer to see a ping";
            Player t = Resolver.Connected((target ?? "").Trim()) as Player;
            if (t == null || t.PlayerController == null) return "error " + target + " is not spawned";
            string tn;
            try { tn = t.UserInfo != null ? t.UserInfo.Username : target; }
            catch (Exception) { tn = target; }
            float s = Mathf.Clamp(seconds, 0f, PingMax);
            string line = "ping|" + t.Identifier.ToString(CultureInfo.InvariantCulture) + "|" + Clean(tn) + "|" + s.ToString("0", CultureInfo.InvariantCulture);
            if (!TabletWire.Send(vc, Kind, line)) return "error the ping could not be sent";
            _sent++;
            _pings++;
            Pingings.RemoveAll(x => x.To == vc);
            if (s > 0f)
            {
                Pinging p = new Pinging { To = vc, Target = t, Until = Time.realtimeSinceStartup + s, Next = Time.realtimeSinceStartup + 1f };
                Pingings.Add(p);
                SendAt(p);
            }
            Note("ping " + tn + " for " + viewer + " " + s.ToString("0", CultureInfo.InvariantCulture) + " s");
            return s > 0f ? "ping " + tn + " for " + viewer + " " + s.ToString("0", CultureInfo.InvariantCulture) + " s" : "ping off for " + viewer;
        }

        public static string Status()
        {
            StringBuilder b = new StringBuilder();
            b.Append("show clients ").Append(TabletHost.ShowClients().Count).Append(", moves ").Append(_moves).Append(", bells ").Append(_bells).Append(", counts ").Append(_counts)
                .Append(", fireworks ").Append(_fires).Append(", pings ").Append(_pings).Append(", sent ").Append(_sent);
            lock (Recent) foreach (string l in Recent) b.Append("\n").Append(l);
            return b.ToString();
        }
    }

    public static partial class BotCoreCommands
    {
        [Module("show", "Moves, bells, fireworks and pings drawn by BotCore.Client 1.13 or newer")]
        public static class ShowCommands
        {
            [Command("bell", "Ring the bell and show a banner to every player: seconds, text")]
            public static string Bell(float seconds, string text)
            {
                return ShowRelay.Bell(seconds, text, false);
            }

            [Command("count", "Ring the bell and show a banner that counts down: seconds, text")]
            public static string Count(float seconds, string text)
            {
                return ShowRelay.Bell(seconds, text, true);
            }

            [Command("fireworks", "Fireworks: hall, x,y,z or player:<name>, seconds, bursts (0 = by time)")]
            public static string Fireworks(string where = "hall", float seconds = 30f, int bursts = 0)
            {
                return ShowRelay.Fireworks(where, seconds, bursts);
            }

            [Command("ping", "A beam over a player that only the viewer sees: viewer, target, seconds (0 = off)")]
            public static string Ping(string viewer, string target, float seconds = 20f)
            {
                return ShowRelay.Ping(viewer, target, seconds);
            }

            [Command("status", "What was shown lately")]
            public static string Status()
            {
                return ShowRelay.Status();
            }
        }
    }
}
