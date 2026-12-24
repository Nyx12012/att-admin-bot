using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Alta.Console;
using Alta.Networking;
using MelonLoader;
using Newtonsoft.Json;
using UnityEngine;

namespace BotCore
{
    public sealed class WhitelistNote
    {
        [JsonProperty("player")]
        public string Player { get; set; }

        [JsonProperty("did")]
        public string Did { get; set; }

        [JsonProperty("at")]
        public string At { get; set; }
    }

    public sealed class RolesNote
    {
        [JsonProperty("player")]
        public string Player { get; set; }

        [JsonProperty("roles")]
        public string Roles { get; set; }

        [JsonProperty("at")]
        public string At { get; set; }
    }

    public static class JoinGuard
    {
        const float Every = 0.2f, Retry = 5f;
        const string DefaultSay = "This server is whitelisted. Ask an admin to add you.";

        static readonly List<string> Names = new List<string>();
        static readonly List<string> Pass = new List<string>();
        static readonly Dictionary<Connection, bool> Seen = new Dictionary<Connection, bool>();
        static readonly Dictionary<Connection, float> Kicked = new Dictionary<Connection, float>();
        static readonly Dictionary<Connection, string> RoleLine = new Dictionary<Connection, string>();
        static readonly List<string> Recent = new List<string>();
        static MelonLogger.Instance _log;
        static ConsoleEvent<WhitelistNote> _event;
        static ConsoleEvent<RolesNote> _roles;
        static string _file;
        static string _say = DefaultSay;
        static bool _on;
        static float _next;
        static int _refused;

        public static bool On
        {
            get { return _on; }
        }

        public static void Start(string userData, MelonLogger.Instance log)
        {
            _log = log;
            Pass.Clear();
            Pass.Add("owner");
            Pass.Add("admin");
            try
            {
                string dir = Path.Combine(userData, "BotCore");
                Directory.CreateDirectory(dir);
                _file = Path.Combine(dir, "whitelist.txt");
                Load();
            }
            catch (Exception e)
            {
                log.Warning("The whitelist could not read its file: " + e.Message);
            }
            try { _event = new ConsoleEvent<WhitelistNote>("BotCoreWhitelist"); }
            catch (Exception e) { log.Warning("The whitelist event could not start: " + e.Message); }
            try { _roles = new ConsoleEvent<RolesNote>("BotCoreRoles"); }
            catch (Exception e) { log.Warning("The roles event could not start: " + e.Message); }
            if (_on) log.Msg("The whitelist is on: " + Names.Count + " names, roles " + string.Join(",", Pass.ToArray()) + " always pass");
        }

        static void Load()
        {
            if (_file == null || !File.Exists(_file)) return;
            Names.Clear();
            bool passSet = false;
            foreach (string raw in File.ReadAllLines(_file))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (line == "on") { _on = true; continue; }
                if (line == "off") { _on = false; continue; }
                if (line.StartsWith("pass "))
                {
                    if (!passSet) { Pass.Clear(); passSet = true; }
                    foreach (string r in Split(line.Substring(5), ',')) if (!Pass.Contains(r)) Pass.Add(r);
                    continue;
                }
                if (line.StartsWith("say "))
                {
                    string t = line.Substring(4).Trim();
                    _say = t.Length > 0 ? t : DefaultSay;
                    continue;
                }
                if (line.StartsWith("name ")) Add(line.Substring(5));
            }
        }

        static void Save()
        {
            if (_file == null) return;
            try
            {
                StringBuilder b = new StringBuilder();
                b.Append("# BotCore whitelist. The bot writes this file with /whitelist; keep it as it is.\r\n");
                b.Append(_on ? "on" : "off").Append("\r\n");
                b.Append("pass ").Append(string.Join(",", Pass.ToArray())).Append("\r\n");
                b.Append("say ").Append(_say).Append("\r\n");
                foreach (string n in Names) b.Append("name ").Append(n).Append("\r\n");
                string tmp = _file + ".tmp";
                File.WriteAllText(tmp, b.ToString());
                if (File.Exists(_file)) File.Delete(_file);
                File.Move(tmp, _file);
            }
            catch (Exception e)
            {
                if (_log != null) _log.Warning("The whitelist could not save: " + e.Message);
            }
        }

        static List<string> Split(string text, char sep)
        {
            List<string> list = new List<string>();
            foreach (string p in (text ?? "").Split(sep))
            {
                string t = p.Trim().ToLowerInvariant();
                if (t.Length > 0 && t != "-") list.Add(t);
            }
            return list;
        }

        static void Add(string name)
        {
            string n = (name ?? "").Trim();
            if (n.Length == 0 || n.Length > 64) return;
            for (int i = 0; i < Names.Count; i++) if (string.Equals(Names[i], n, StringComparison.OrdinalIgnoreCase)) return;
            Names.Add(n);
        }

        public static bool Listed(string name)
        {
            string n = (name ?? "").Trim();
            for (int i = 0; i < Names.Count; i++) if (string.Equals(Names[i], n, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool Passes(string name, List<string> roles)
        {
            if (Listed(name)) return true;
            for (int i = 0; i < roles.Count; i++) if (Pass.Contains(roles[i])) return true;
            return false;
        }

        static string NameOf(Connection c)
        {
            try { return c != null && c.UserInfo != null ? c.UserInfo.Username : null; }
            catch (Exception) { return null; }
        }

        public static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _next) return;
            _next = now + Every;
            ISocket s = Alta.Networking.Socket.Current;
            if (s == null || !s.IsServer) return;
            List<Connection> live = new List<Connection>(s.Connections);
            Forget(Seen, live);
            Forget(Kicked, live);
            Forget(RoleLine, live);
            foreach (Connection c in live)
            {
                if (c == null) continue;
                string name = NameOf(c);
                if (string.IsNullOrEmpty(name)) continue;
                List<string> roles = TabletHost.Roles(c);
                Watch(c, name, roles);
                bool online = Seen.ContainsKey(c);
                Seen[c] = true;
                if (!_on || Passes(name, roles))
                {
                    Kicked.Remove(c);
                    continue;
                }
                float at;
                bool again = Kicked.TryGetValue(c, out at);
                if (again && now - at < Retry) continue;
                Kicked[c] = now;
                Refuse(c, name, online, again);
            }
        }

        static void Forget<T>(Dictionary<Connection, T> seen, List<Connection> live)
        {
            List<Connection> gone = new List<Connection>();
            foreach (Connection c in seen.Keys) if (!live.Contains(c)) gone.Add(c);
            foreach (Connection c in gone) seen.Remove(c);
        }

        static void Watch(Connection c, string name, List<string> roles)
        {
            List<string> sorted = new List<string>(roles);
            sorted.Sort(StringComparer.Ordinal);
            string line = string.Join(",", sorted.ToArray());
            string was;
            bool known = RoleLine.TryGetValue(c, out was);
            RoleLine[c] = line;
            if (!known || was == line) return;
            if (_log != null) _log.Msg("Roles of " + name + " are now " + (line.Length > 0 ? line : "-"));
            RolesNote n = new RolesNote { Player = name, Roles = line, At = DateTime.UtcNow.ToString("o") };
            try { if (_roles != null && _roles.HasListeners) _roles.Invoke(delegate { return n; }); }
            catch (Exception) { }
        }

        static void Refuse(Connection c, string name, bool online, bool again)
        {
            try { c.Disconnect(_say); }
            catch (Exception e)
            {
                if (_log != null) _log.Warning("The whitelist could not send out " + name + ": " + e.Message);
                return;
            }
            if (again)
            {
                if (_log != null) _log.Msg("Whitelist: " + name + " was still connected, sent out again");
                return;
            }
            _refused++;
            string at = DateTime.UtcNow.ToString("o");
            Recent.Add(at.Substring(11, 8) + " " + name);
            while (Recent.Count > 10) Recent.RemoveAt(0);
            if (_log != null) _log.Msg("Whitelist: " + (online ? "removed " : "refused ") + name + ", not on the list");
            WhitelistNote n = new WhitelistNote { Player = name, Did = online ? "removed" : "refused", At = at };
            try { if (_event != null && _event.HasListeners) _event.Invoke(delegate { return n; }); }
            catch (Exception) { }
        }

        public static string Status()
        {
            return "whitelist " + (_on ? "on" : "off") + " names " + Names.Count + " pass " + (Pass.Count > 0 ? string.Join(",", Pass.ToArray()) : "-")
                + " refused " + _refused + " recent " + (Recent.Count > 0 ? string.Join(";", Recent.ToArray()) : "-");
        }

        public static string Set(string state)
        {
            string s = (state ?? "").Trim().ToLowerInvariant();
            if (s != "on" && s != "off") return "error say on or off";
            _on = s == "on";
            Save();
            return Status();
        }

        public static string SetNames(string list)
        {
            Names.Clear();
            foreach (string p in (list ?? "").Split('|'))
            {
                string t = p.Trim();
                if (t.Length > 0 && t != "-") Add(t);
            }
            Save();
            return Status();
        }

        public static string SetPass(string list)
        {
            Pass.Clear();
            foreach (string r in Split(list, '|')) if (!Pass.Contains(r)) Pass.Add(r);
            Save();
            return Status();
        }

        public static string SetSay(string text)
        {
            string t = (text ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
            if (t.Length > 200) t = t.Substring(0, 200);
            _say = t.Length > 0 ? t : DefaultSay;
            Save();
            return Status();
        }

        public static string Check(string name)
        {
            return (Listed(name) ? "listed " : "not-listed ") + (name ?? "");
        }
    }

    public static partial class BotCoreCommands
    {
        [Module("whitelist", "Refuse players who are not on the bot's whitelist when they join")]
        public static class WhitelistCommands
        {
            [Command("status", "On or off, how many names, the roles that always pass and who was refused lately")]
            public static string Status()
            {
                return JoinGuard.Status();
            }

            [Command("set", "Turn the whitelist on or off")]
            public static string Set(string state)
            {
                return JoinGuard.Set(state);
            }

            [Command("names", "Replace the list: names joined by |, or - for none")]
            public static string Names(string list)
            {
                return JoinGuard.SetNames(list);
            }

            [Command("pass", "Game roles that always pass, joined by |")]
            public static string Pass(string list)
            {
                return JoinGuard.SetPass(list);
            }

            [Command("say", "What a refused player is told")]
            public static string Say(string text)
            {
                return JoinGuard.SetSay(text);
            }

            [Command("check", "Is a name on the list")]
            public static string Check(string name)
            {
                return JoinGuard.Check(name);
            }
        }
    }
}
