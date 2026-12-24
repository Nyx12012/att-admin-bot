using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Alta.Console;
using Alta.Networking;
using MelonLoader;

namespace BotCore
{
    public static class IconRelay
    {
        public const uint Kind = 4, PicsKind = 6, PicKind = 7;
        const int MaxPlayers = 500, MaxKey = 24, MaxPics = 40, MaxParts = 64, MaxBytes = 65536, MaxQueue = 600;

        sealed class Pic
        {
            public string Sha;
            public byte[] Bytes;
        }

        static readonly Dictionary<string, Pic> Pics = new Dictionary<string, Pic>();
        static readonly Dictionary<string, string[]> Parts = new Dictionary<string, string[]>();
        static readonly Dictionary<string, string> PartSha = new Dictionary<string, string>();
        static string _dir;
        static int _picStamp;
        static MelonLogger.Instance _log;

        static readonly Dictionary<string, string> Lines = new Dictionary<string, string>();
        static readonly HashSet<string> Dirty = new HashSet<string>();
        static readonly object Gate = new object();
        static bool _reset;
        static int _sent;

        public static int PicStamp
        {
            get { return _picStamp; }
        }

        public static void Start(string userData, MelonLogger.Instance log)
        {
            _log = log;
            try
            {
                _dir = Path.Combine(Path.Combine(userData, "BotCore"), "icons");
                Directory.CreateDirectory(_dir);
                foreach (string f in Directory.GetFiles(_dir, "*.png"))
                {
                    string[] n = Path.GetFileNameWithoutExtension(f).Split('.');
                    if (n.Length != 2 || Key(n[0]) == null || Key(n[0]).Length == 0 || !IsSha(n[1])) continue;
                    byte[] bytes = File.ReadAllBytes(f);
                    if (bytes.Length == 0 || bytes.Length > MaxBytes || Sha(bytes) != n[1]) continue;
                    lock (Gate) Pics[n[0]] = new Pic { Sha = n[1], Bytes = bytes };
                }
                if (Pics.Count > 0) log.Msg("Icon pictures from the bot: " + Pics.Count + " kept in " + _dir + ".");
            }
            catch (Exception e)
            {
                log.Warning("Icon pictures could not be read: " + e.Message);
            }
        }

        static bool IsSha(string s)
        {
            if (s == null || s.Length != 16) return false;
            foreach (char ch in s) if (!(ch >= '0' && ch <= '9') && !(ch >= 'a' && ch <= 'f')) return false;
            return true;
        }

        static string Sha(byte[] bytes)
        {
            using (SHA256 h = SHA256.Create())
            {
                byte[] d = h.ComputeHash(bytes);
                StringBuilder b = new StringBuilder();
                for (int i = 0; i < 8; i++) b.Append(d[i].ToString("x2", CultureInfo.InvariantCulture));
                return b.ToString();
            }
        }

        static string ToB64(byte[] bytes)
        {
            return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        static byte[] FromB64(string s)
        {
            string t = s.Replace('-', '+').Replace('_', '/');
            while (t.Length % 4 != 0) t += "=";
            return Convert.FromBase64String(t);
        }

        public static string PicPart(string key, string sha, string part, string of, string data)
        {
            string k = Key(key);
            int i, n;
            if (k == null || k.Length == 0) return "error a picture name is letters, digits and _ only";
            if (!IsSha(sha)) return "error bad picture hash";
            if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out i) || !int.TryParse(of, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 1 || n > MaxParts || i < 0 || i >= n) return "error bad part";
            if (string.IsNullOrEmpty(data) || data.Length > 4000) return "error bad data";
            string joined;
            lock (Gate)
            {
                Pic have;
                if (Pics.TryGetValue(k, out have) && have.Sha == sha) return "pic " + k + " same";
                if (!Pics.ContainsKey(k) && Pics.Count >= MaxPics) return "error too many pictures";
                string[] got;
                string was;
                if (!Parts.TryGetValue(k, out got) || got.Length != n || !PartSha.TryGetValue(k, out was) || was != sha)
                {
                    got = new string[n];
                    Parts[k] = got;
                    PartSha[k] = sha;
                }
                got[i] = data;
                foreach (string g in got) if (g == null) return "pic " + k + " part " + (i + 1) + " of " + n;
                joined = string.Concat(got);
                Parts.Remove(k);
                PartSha.Remove(k);
            }
            byte[] bytes;
            try { bytes = FromB64(joined); }
            catch (Exception) { return "error the picture did not decode"; }
            return Keep(k, sha, bytes);
        }

        static string Keep(string k, string sha, byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > MaxBytes) return "error the picture is empty or over 64 KB";
            if (bytes.Length < 8 || bytes[0] != 0x89 || bytes[1] != 0x50 || bytes[2] != 0x4E || bytes[3] != 0x47) return "error not a PNG";
            if (Sha(bytes) != sha) return "error the picture does not match its hash";
            lock (Gate)
            {
                Pic old;
                if (Pics.TryGetValue(k, out old)) TryDelete(old.Sha, k);
                Pics[k] = new Pic { Sha = sha, Bytes = bytes };
                _picStamp++;
            }
            try
            {
                if (_dir != null) File.WriteAllBytes(Path.Combine(_dir, k + "." + sha + ".png"), bytes);
            }
            catch (Exception e)
            {
                if (_log != null) _log.Warning("Could not keep the picture " + k + ": " + e.Message);
            }
            return "pic " + k + " " + sha + " " + bytes.Length + " bytes";
        }

        static void TryDelete(string sha, string k)
        {
            try
            {
                if (_dir == null) return;
                string f = Path.Combine(_dir, k + "." + sha + ".png");
                if (File.Exists(f)) File.Delete(f);
            }
            catch (Exception) { }
        }

        public static string PicsText()
        {
            List<string> l = new List<string>();
            lock (Gate) foreach (KeyValuePair<string, Pic> kv in Pics) l.Add(kv.Key + ":" + kv.Value.Sha);
            return "pics " + (l.Count > 0 ? string.Join(",", l.ToArray()) : "-");
        }

        public static string Forget(string key)
        {
            string k = Key(key);
            if (k == null || k.Length == 0) return "error bad picture name";
            lock (Gate)
            {
                Pic old;
                if (!Pics.TryGetValue(k, out old)) return "pic " + k + " none";
                Pics.Remove(k);
                TryDelete(old.Sha, k);
                _picStamp++;
            }
            return "pic " + k + " forgotten";
        }

        public static List<string> PicsPieces()
        {
            List<string> lines = new List<string>();
            lock (Gate) foreach (KeyValuePair<string, Pic> kv in Pics) lines.Add(kv.Key + "|" + kv.Value.Sha);
            return Pieces(true, lines);
        }

        public static void Want(Queue<string> queue, string sha)
        {
            string s = (sha ?? "").Trim().ToLowerInvariant();
            if (!IsSha(s) || queue.Count > MaxQueue) return;
            byte[] bytes = null;
            lock (Gate) foreach (Pic p in Pics.Values) if (p.Sha == s) { bytes = p.Bytes; break; }
            if (bytes == null) return;
            string b64 = ToB64(bytes);
            int room = TabletWire.MaxChars - 40;
            int n = (b64.Length + room - 1) / room;
            for (int i = 0; i < n; i++)
                queue.Enqueue(s + "|" + i.ToString(CultureInfo.InvariantCulture) + "|" + n.ToString(CultureInfo.InvariantCulture) + "|" + b64.Substring(i * room, Math.Min(room, b64.Length - i * room)));
        }

        public static string Key(string s)
        {
            string k = (s ?? "").Trim().ToLowerInvariant();
            if (k.Length == 0 || k == "-") return "";
            if (k.Length > MaxKey) return null;
            foreach (char ch in k) if (!(ch >= 'a' && ch <= 'z') && !(ch >= '0' && ch <= '9') && ch != '_') return null;
            return k;
        }

        public static string Set(string name, string job, string staff)
        {
            string who = (name ?? "").Trim();
            if (who.Length == 0 || who.Length > 40 || who.IndexOf('|') >= 0 || who.IndexOf('\n') >= 0) return "error bad player name";
            string j = Key(job), s = Key(staff);
            if (j == null || s == null) return "error an icon is letters, digits and _ only";
            string lower = who.ToLowerInvariant(), line = who + "|" + j + "|" + s;
            lock (Gate)
            {
                string old;
                if (Lines.TryGetValue(lower, out old) && old == line) return "same " + line;
                if (j.Length == 0 && s.Length == 0)
                {
                    if (!Lines.Remove(lower)) return "none " + who;
                }
                else
                {
                    if (!Lines.ContainsKey(lower) && Lines.Count >= MaxPlayers) return "error too many players with icons";
                    Lines[lower] = line;
                }
                Dirty.Add(lower);
            }
            return "icons " + line;
        }

        public static string Clear()
        {
            lock (Gate)
            {
                Lines.Clear();
                Dirty.Clear();
                _reset = true;
            }
            return "icons cleared";
        }

        public static string Show()
        {
            StringBuilder b = new StringBuilder();
            lock (Gate)
            {
                b.Append("icons ").Append(Lines.Count).Append(" players, pieces sent ").Append(_sent);
                foreach (string l in Lines.Values) b.Append("\n").Append(l);
            }
            return b.ToString();
        }

        static List<string> Pieces(bool full, IEnumerable<string> lines)
        {
            List<string> pieces = new List<string>();
            StringBuilder b = new StringBuilder(full ? "full" : "add");
            foreach (string l in lines)
            {
                if (b.Length + 1 + l.Length > TabletWire.MaxChars)
                {
                    pieces.Add(b.ToString());
                    b = new StringBuilder("add");
                }
                b.Append("\n").Append(l);
            }
            pieces.Add(b.ToString());
            return pieces;
        }

        public static void SendAll(Connection c)
        {
            List<string> pieces;
            lock (Gate) pieces = Pieces(true, new List<string>(Lines.Values));
            foreach (string p in pieces) if (TabletWire.Send(c, Kind, p)) _sent++;
        }

        public static void Tick(List<Connection> clients)
        {
            List<string> pieces = null;
            lock (Gate)
            {
                if (_reset)
                {
                    _reset = false;
                    pieces = Pieces(true, new List<string>(Lines.Values));
                }
                else if (Dirty.Count > 0)
                {
                    List<string> changed = new List<string>();
                    foreach (string k in Dirty)
                    {
                        string line;
                        if (Lines.TryGetValue(k, out line)) changed.Add(line);
                        else changed.Add(k + "||");
                    }
                    pieces = Pieces(false, changed);
                }
                Dirty.Clear();
            }
            if (pieces == null) return;
            foreach (Connection c in clients)
                foreach (string p in pieces)
                    if (TabletWire.Send(c, Kind, p)) _sent++;
        }
    }

    public static partial class BotCoreCommands
    {
        [Module("icons", "Job and staff icons over players' heads, drawn by BotCore.Client 1.11 or newer")]
        public static class IconCommands
        {
            [Command("set", "A player's icons: job icon and staff icon, - for none")]
            public static string Set(string name, string job = "-", string staff = "-")
            {
                return IconRelay.Set(name, job, staff);
            }

            [Command("clear", "No icons for anyone")]
            public static string Clear()
            {
                return IconRelay.Clear();
            }

            [Command("show", "Who has which icons")]
            public static string Show()
            {
                return IconRelay.Show();
            }

            [Command("pic", "A piece of an icon picture from the bot: name, hash, piece, pieces, data")]
            public static string Pic(string name, string sha, string part, string of, string data)
            {
                return IconRelay.PicPart(name, sha, part, of, data);
            }

            [Command("pics", "The icon pictures this server keeps, name:hash")]
            public static string Pics()
            {
                return IconRelay.PicsText();
            }

            [Command("forget", "Drop an icon picture")]
            public static string Forget(string name)
            {
                return IconRelay.Forget(name);
            }
        }
    }
}
