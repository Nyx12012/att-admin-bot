using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MelonLoader.Utils;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BotCore.Client
{
    internal static class StringFile
    {
        const int Part = 640;
        const int MaxEntries = 50;
        const int MaxChars = 6000;
        const int MaxParts = 10;
        const float Gap = 0.4f;
        const string Title = "Strings file";

        sealed class Entry
        {
            internal string Name, Data;
        }

        static readonly List<string> Saved = new List<string>(), Same = new List<string>(), Failed = new List<string>();
        static List<string> _bad = new List<string>();
        static List<Entry> _up;
        static int _entry, _part;
        static StringBuilder _down;
        static int _downAt, _downOf;
        static string _route = "", _downName = "";
        static bool _waiting;
        static float _next;
        static Action<JObject> _done;

        internal static string FilePath
        {
            get { return Path.Combine(Path.Combine(MelonEnvironment.UserDataDirectory, "BotCore.Client"), "strings.txt"); }
        }

        internal static bool Busy
        {
            get { return _up != null || _down != null; }
        }

        static bool Valid(string s)
        {
            if (s == null || s.Length < 5 || s.Length > MaxChars) return false;
            foreach (char c in s) if ((c < '0' || c > '9') && c != ',' && c != '|') return false;
            return true;
        }

        static string Squash(string s)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in s ?? "") if (!char.IsWhiteSpace(c)) b.Append(c);
            return b.ToString();
        }

        static string NameOf(string line)
        {
            int eq = line.IndexOf('=');
            return eq <= 0 ? "" : line.Substring(0, eq).Trim();
        }

        static string Key(string name)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in (name ?? "").Trim().ToLowerInvariant())
            {
                char d = char.IsWhiteSpace(c) ? '-' : c;
                if ((d >= 'a' && d <= 'z') || (d >= '0' && d <= '9') || d == '_' || d == '-') b.Append(d);
                if (b.Length >= 32) break;
            }
            return b.ToString();
        }

        static string Tok(string s)
        {
            return Mod.Clean(s ?? "", 40).Replace(' ', '_');
        }

        static JObject Reply(bool ok, string text)
        {
            JObject o = new JObject();
            o["ok"] = ok;
            o["title"] = Title;
            o["text"] = text;
            return o;
        }

        static List<Entry> Read(List<string> bad)
        {
            List<Entry> list = new List<Entry>();
            string path = FilePath;
            if (!File.Exists(path)) return list;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string name = NameOf(line);
                string data = name.Length == 0 ? "" : Squash(line.Substring(line.IndexOf('=') + 1));
                if (Key(name).Length == 0 || name.Length > 32 || !Valid(data))
                {
                    if (bad.Count < 5) bad.Add(Mod.Clean(name.Length > 0 ? name : line, 20));
                    continue;
                }
                if (list.Count >= MaxEntries) break;
                list.Add(new Entry { Name = name, Data = data });
            }
            return list;
        }

        internal static void Upload(string route, Action<JObject> done)
        {
            if (Busy)
            {
                done(Reply(false, "The strings file is still being worked on. Wait a moment."));
                return;
            }
            List<string> bad = new List<string>();
            List<Entry> list;
            try { list = Read(bad); }
            catch (Exception e)
            {
                done(Reply(false, "strings.txt could not be read: " + e.Message));
                return;
            }
            Mod.Ev("strings-up", "start=" + list.Count + " bad=" + bad.Count);
            if (list.Count == 0)
            {
                done(Reply(false, (bad.Count > 0 ? "No line in strings.txt could be read. " : "There are no strings in strings.txt yet. ") + "Each line is a name, = and a save string, like: my-bag = 23860,1,2|0. The file is " + FilePath));
                return;
            }
            _up = list;
            _bad = bad;
            _entry = 0;
            _part = 0;
            _route = route ?? "";
            _done = done;
            _waiting = false;
            _next = 0f;
            Saved.Clear();
            Same.Clear();
            Failed.Clear();
            BotTablet.Flash("Sending " + list.Count + " strings to the bot");
        }

        internal static void Download(string route, Action<JObject> done)
        {
            if (Busy)
            {
                done(Reply(false, "The strings file is still being worked on. Wait a moment."));
                return;
            }
            _down = new StringBuilder();
            _downAt = 0;
            _downOf = 1;
            _downName = "";
            _route = route ?? "";
            _done = done;
            _waiting = false;
            _next = 0f;
            Mod.Ev("strings-down", "start");
        }

        internal static void Tick()
        {
            if (_waiting || !Busy || Time.unscaledTime < _next) return;
            if (_up != null) SendPart();
            else AskPiece();
        }

        static string With(string extra)
        {
            return _route + (_route.IndexOf('?') < 0 ? "?" : "&") + extra;
        }

        static void SendPart()
        {
            Entry e = _up[_entry];
            int of = (e.Data.Length + Part - 1) / Part;
            int at = _part * Part;
            string piece = e.Data.Substring(at, Math.Min(Part, e.Data.Length - at));
            _waiting = true;
            Net.AskWith(With("n=" + Uri.EscapeDataString(e.Name) + "&i=" + _part + "&of=" + of), piece, delegate(JObject a)
            {
                _waiting = false;
                _next = Time.unscaledTime + Gap;
                if (_up == null) return;
                if (!BotPages.Ok(a))
                {
                    Failed.Add(e.Name + " (" + Mod.Clean(BotPages.Str(a, "text"), 60) + ")");
                    Mod.Ev("strings-up", "name=" + Tok(e.Name) + " ok=0");
                    NextEntry();
                    return;
                }
                if (_part + 1 < of)
                {
                    _part++;
                    return;
                }
                string outcome = BotPages.Str(a, "text");
                string key = BotPages.Str(a, "title");
                if (outcome == "already saved") Same.Add(key);
                else Saved.Add(key);
                Mod.Ev("strings-up", "name=" + Tok(key) + " ok=1 parts=" + of + " outcome=" + Tok(outcome));
                NextEntry();
            });
        }

        static string Join(List<string> list)
        {
            return string.Join(", ", list.ToArray());
        }

        static void NextEntry()
        {
            _entry++;
            _part = 0;
            if (_entry < _up.Count)
            {
                if (_entry % 5 == 0) BotTablet.Flash("Sent " + _entry + " of " + _up.Count + " strings");
                return;
            }
            StringBuilder b = new StringBuilder();
            if (Saved.Count > 0) b.Append("Saved " + Saved.Count + ": " + Join(Saved) + ". ");
            if (Same.Count > 0) b.Append("Already saved " + Same.Count + ": " + Join(Same) + ". ");
            if (Failed.Count > 0) b.Append("Could not save " + Failed.Count + ": " + Join(Failed) + ". ");
            if (_bad.Count > 0) b.Append("Lines strings.txt could not read: " + Join(_bad) + ".");
            Mod.Ev("strings-up", "done saved=" + Saved.Count + " same=" + Same.Count + " failed=" + Failed.Count + " bad=" + _bad.Count);
            Action<JObject> done = _done;
            _up = null;
            _done = null;
            if (done != null) done(Reply(Failed.Count == 0, b.ToString().Trim()));
        }

        static void AskPiece()
        {
            _waiting = true;
            Net.Ask(With("i=" + _downAt), 0, 1, delegate(JObject a)
            {
                _waiting = false;
                _next = Time.unscaledTime + Gap;
                if (_down == null) return;
                if (!BotPages.Ok(a))
                {
                    FinishDown(Reply(false, BotPages.Str(a, "text")));
                    return;
                }
                _downName = BotPages.Str(a, "title");
                _downOf = Math.Min(MaxParts, Math.Max(1, BotPages.Int(a, "of", 1)));
                _down.Append(BotPages.Str(a, "d"));
                _downAt++;
                if (_downAt < _downOf) return;
                string data = _down.ToString();
                if (!Valid(data) || Key(_downName).Length == 0)
                {
                    FinishDown(Reply(false, "The string came back broken. Try again."));
                    return;
                }
                try
                {
                    bool replaced = Write(_downName, data);
                    Mod.Ev("strings-down", "name=" + Tok(_downName) + " chars=" + data.Length + " replaced=" + (replaced ? 1 : 0));
                    FinishDown(Reply(true, (replaced ? "Replaced " : "Copied ") + _downName + " in strings.txt, " + data.Length + " characters."));
                }
                catch (Exception e) { FinishDown(Reply(false, "strings.txt could not be written: " + e.Message)); }
            });
        }

        static void FinishDown(JObject a)
        {
            Action<JObject> done = _done;
            _down = null;
            _done = null;
            if (!BotPages.Ok(a)) Mod.Ev("strings-down", "ok=0");
            if (done != null) done(a);
        }

        static bool Write(string name, string data)
        {
            string path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            List<string> lines = File.Exists(path) ? new List<string>(File.ReadAllLines(path)) : new List<string> { "# BotCore strings: one per line, a name, = and a save string.", "# Saved strings on the bot tablet copy in here. Add from my strings file sends them to the bot." };
            string key = Key(name);
            string entry = name + " = " + data;
            bool replaced = false;
            for (int i = 0; i < lines.Count; i++)
            {
                string l = lines[i].Trim();
                if (l.StartsWith("#") || Key(NameOf(l)) != key) continue;
                lines[i] = entry;
                replaced = true;
                break;
            }
            if (!replaced) lines.Add(entry);
            string tmp = path + ".tmp";
            File.WriteAllLines(tmp, lines.ToArray());
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            return replaced;
        }
    }
}
