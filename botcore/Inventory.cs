using System;
using System.Collections.Generic;
using System.IO;
using Alta.Character;
using Alta.Console;
using Alta.Networking.Scripts.Player;
using MelonLoader;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BotCore
{
    internal static partial class InvBackups
    {
        const float ScanEvery = 1f;
        const float Settle = 10f;
        const float LookEvery = 15f;
        const float TimerEvery = 900f;

        sealed class Seen
        {
            public IPlayer Player;
            public int Id;
            public string Name;
            public float SpawnSince = -1f;
            public bool Joined;
            public bool Queued;
            public bool Edits;
            public float NextTimer;
            public float NextLook;
            public InvSnap Last;
        }

        static MelonLogger.Instance _log;
        static bool _started, _panel;
        static string _why = "starting";
        static float _nextScan;
        static readonly Dictionary<int, Seen> Online = new Dictionary<int, Seen>();
        static readonly HashSet<int> Known = new HashSet<int>();

        internal static MelonLogger.Instance Log
        {
            get { return _log; }
        }

        internal static void Start(string userData, MelonLogger.Instance log)
        {
            _log = log;
            try
            {
                string root = Path.Combine(userData, "BotCore");
                InvFiles.Root = Path.Combine(root, "inventory");
                InvFiles.OffFile = Path.Combine(root, "inventory-off.txt");
                InvFiles.AuditFile = Path.Combine(root, "inventory-audit.jsonl");
                _panel = PanelLoaded();
                _started = true;
                Recheck();
                if (_why != null) return;
                int gone = InvFiles.PruneAll();
                if (gone > 0) log.Msg("Inventory backups: dropped " + gone + " old backup(s)");
            }
            catch (Exception e)
            {
                log.Error("Inventory backups failed to start: " + e);
            }
        }

        static bool PanelLoaded()
        {
            try
            {
                foreach (MelonBase m in MelonBase.RegisteredMelons)
                {
                    if (m != null && m.Info != null && string.Equals(m.Info.Name, "TavernPanel", StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        static string CheckOff()
        {
            if (_panel) return "TavernPanel";
            try
            {
                if (File.Exists(InvFiles.OffFile)) return "off file";
            }
            catch (Exception)
            {
                return "off file";
            }
            return null;
        }

        static void Recheck()
        {
            if (!_started) return;
            string why = CheckOff();
            if (why == _why) return;
            _why = why;
            if (why == null)
            {
                _log.Msg("Inventory backups on: " + InvFiles.Root + ", at join, at leave and every 15 minutes");
                return;
            }
            Online.Clear();
            if (why == "TavernPanel") _log.Msg("Inventory backups off: TavernPanel is loaded and keeps inventories itself");
            else _log.Msg("Inventory backups off: " + InvFiles.OffFile + " exists");
        }

        internal static void Tick()
        {
            if (!_started || !NetworkSceneManager.IsServer) return;
            float now = Time.realtimeSinceStartup;
            if (now >= _nextScan)
            {
                _nextScan = now + ScanEvery;
                Scan(now);
            }
            if (_why == null) Work(now);
        }

        internal static void Quit()
        {
            if (!_started || _why != null) return;
            foreach (Seen s in Online.Values) Leave(s);
            Online.Clear();
        }

        static bool Who(IPlayer p, out int id, out string name)
        {
            id = -1;
            name = null;
            try
            {
                if (p == null || p.UserInfo == null) return false;
                id = p.UserInfo.Identifier;
                name = p.UserInfo.Username;
                return !string.IsNullOrEmpty(name);
            }
            catch (Exception) { return false; }
        }

        static void Scan(float now)
        {
            HashSet<int> live = new HashSet<int>();
            foreach (IPlayer p in new List<IPlayer>(Player.AllPlayers))
            {
                int id;
                string name;
                if (!Who(p, out id, out name)) continue;
                live.Add(id);
                if (Known.Add(id)) Recheck();
                if (_why != null) continue;
                Seen s;
                if (!Online.TryGetValue(id, out s))
                {
                    s = new Seen();
                    s.Id = id;
                    s.Queued = InvFiles.HasQueue(name);
                    s.Edits = InvEdit.HasQueued(name);
                    Online[id] = s;
                }
                s.Player = p;
                s.Name = name;
                if (InvRows.Body(p) == null) s.SpawnSince = -1f;
                else if (s.SpawnSince < 0f) s.SpawnSince = now;
            }
            Known.RemoveWhere(delegate(int k) { return !live.Contains(k); });
            if (_why != null) return;
            foreach (int id in new List<int>(Online.Keys))
            {
                if (live.Contains(id)) continue;
                Seen gone = Online[id];
                Online.Remove(id);
                Leave(gone);
            }
        }

        static void Work(float now)
        {
            foreach (Seen s in Online.Values)
            {
                if (s.SpawnSince < 0f || now - s.SpawnSince < Settle) continue;
                PlayerCharacter body = InvRows.Body(s.Player);
                if (body == null)
                {
                    s.SpawnSince = -1f;
                    continue;
                }
                if (!s.Joined)
                {
                    s.Joined = true;
                    s.NextTimer = now + TimerEvery;
                    s.NextLook = now + LookEvery;
                    bool same;
                    Capture(s.Name, s.Id, body, "join", false, out same);
                    return;
                }
                if (s.Queued)
                {
                    s.Queued = false;
                    ApplyQueued(s, body);
                    return;
                }
                if (s.Edits)
                {
                    s.Edits = false;
                    ApplyEdits(s, body);
                    return;
                }
                if (now >= s.NextTimer)
                {
                    s.NextTimer = now + TimerEvery;
                    s.NextLook = now + LookEvery;
                    bool same;
                    Capture(s.Name, s.Id, body, "timer", false, out same);
                    return;
                }
                if (now >= s.NextLook)
                {
                    s.NextLook = now + LookEvery;
                    JObject rows = InvRows.Read(body);
                    string print = InvRows.Print(rows);
                    if (s.Last == null || s.Last.Print != print) s.Last = InvRows.Snap(body, rows, print);
                    return;
                }
            }
        }

        static void Leave(Seen s)
        {
            if (s == null || s.Last == null) return;
            string file, print;
            InvFiles.Newest(s.Name, out file, out print);
            if (file != null && print == s.Last.Print) return;
            InvFiles.Save(s.Name, s.Id, s.Last, "leave");
        }

        static string Capture(string name, int id, PlayerCharacter body, string reason, bool force, out bool same)
        {
            same = false;
            JObject rows = InvRows.Read(body);
            string print = InvRows.Print(rows);
            Seen s;
            Online.TryGetValue(id, out s);
            string newest, newestPrint;
            InvFiles.Newest(name, out newest, out newestPrint);
            if (!force && newest != null && print == newestPrint)
            {
                same = true;
                if (s != null && (s.Last == null || s.Last.Print != print)) s.Last = InvRows.Snap(body, rows, print);
                return newest;
            }
            InvSnap snap = InvRows.Snap(body, rows, print);
            if (s != null) s.Last = snap;
            return InvFiles.Save(name, id, snap, reason);
        }

        static void ApplyQueued(Seen s, PlayerCharacter body)
        {
            bool broken;
            JObject q = InvFiles.ReadQueue(s.Name, out broken);
            if (q == null)
            {
                if (!broken) return;
                InvFiles.Unqueue(s.Name);
                _log.Warning("Queued restore for " + s.Name + " dropped: the queue file could not be read");
                return;
            }
            string file = InvRows.Text(q["file"]);
            JObject backup = InvFiles.Read(s.Name, file);
            if (backup == null)
            {
                InvFiles.Unqueue(s.Name);
                _log.Warning("Queued restore for " + s.Name + " dropped: the backup " + (file ?? "?") + " is gone");
                InvFiles.Audit("restore", s.Name, s.Id, file, "queued, dropped: the backup is gone");
                return;
            }
            string error;
            List<InvRestore.Slot> plan = InvRestore.Plan(body, backup, s.Id, out error);
            if (plan == null)
            {
                InvFiles.Unqueue(s.Name);
                _log.Warning("Queued restore for " + s.Name + " from " + file + " refused: " + error);
                InvFiles.Audit("restore", s.Name, s.Id, file, "queued, refused: " + error);
                return;
            }
            bool same;
            string before = Capture(s.Name, s.Id, body, "before-restore", true, out same);
            if (before == null)
            {
                _log.Warning("Queued restore for " + s.Name + " waits for their next join: the backup before it could not be written");
                return;
            }
            if (InvFiles.Unqueue(s.Name) < 0)
            {
                _log.Warning("Queued restore for " + s.Name + " not applied: its queue file could not be removed, so it could run twice");
                return;
            }
            JArray failed = new JArray();
            int put = InvRestore.Apply(plan, failed);
            string line = "queued, put " + put + ", failed " + failed.Count + ", before " + before;
            InvFiles.Audit("restore", s.Name, s.Id, file, line);
            _log.Msg("Restored " + s.Name + "'s belt and bag from " + file + " (queued): put " + put + ", failed " + failed.Count + ", before " + before);
            foreach (JToken f in failed) _log.Warning("  " + f);
        }

        static bool Ready(int id)
        {
            Seen s;
            return Online.TryGetValue(id, out s) && s.SpawnSince >= 0f && Time.realtimeSinceStartup - s.SpawnSince >= Settle;
        }

        static string Json(JToken o)
        {
            return o.ToString(Formatting.None);
        }

        static string Error(string why)
        {
            JObject o = new JObject();
            o["error"] = why;
            return Json(o);
        }

        static string OffAnswer()
        {
            Recheck();
            if (_why == null) return null;
            JObject o = new JObject();
            o["on"] = false;
            o["why"] = _why;
            return Json(o);
        }

        static bool Resolve(string arg, out IPlayer online, out string name, out int id)
        {
            string a = (arg ?? "").Trim();
            online = null;
            name = a;
            id = -1;
            if (a.Length == 0) return false;
            IPlayer p = Resolver.Connected(a);
            int pid;
            string pname;
            if (p != null && Who(p, out pid, out pname))
            {
                online = p;
                name = pname;
                id = pid;
                return true;
            }
            int fid;
            string fname;
            if (Resolver.LookupUsersFile(a, out fid, out fname))
            {
                name = fname;
                id = fid;
            }
            return true;
        }

        static JObject Shape(JObject doc, string name, int id, bool offline, string file)
        {
            JObject o = new JObject();
            o["username"] = doc["username"] ?? (JToken)name;
            o["id"] = doc["id"] ?? (JToken)id;
            o["offline"] = offline;
            o["cached"] = true;
            o["file"] = file;
            o["belt"] = doc["belt"] ?? new JArray();
            o["beltSlots"] = doc["beltSlots"] ?? (JToken)0;
            o["bag"] = doc["bag"] ?? new JArray();
            o["bagSlots"] = doc["bagSlots"] ?? (JToken)0;
            return o;
        }

        internal static string Status()
        {
            string off = OffAnswer();
            if (off != null) return off;
            long[] t = InvFiles.Totals();
            JObject o = new JObject();
            o["on"] = true;
            o["backups"] = t[0];
            o["players"] = t[1];
            o["bytes"] = t[2];
            o["queued"] = t[3];
            return Json(o);
        }

        internal static string Read(string player)
        {
            string off = OffAnswer();
            if (off != null) return off;
            IPlayer p;
            string name;
            int id;
            if (!Resolve(player, out p, out name, out id)) return Error("no player");
            if (p != null)
            {
                JObject o = new JObject();
                o["username"] = name;
                o["id"] = id;
                o["offline"] = false;
                o["cached"] = false;
                PlayerCharacter body = InvRows.Body(p);
                o["spawned"] = body != null;
                o["waiting"] = InvEdit.Queued(name).Count;
                if (body == null) return Json(o);
                JObject rows = InvRows.Read(body);
                o["belt"] = rows["belt"];
                o["beltSlots"] = rows["beltSlots"];
                o["bag"] = rows["bag"];
                o["bagSlots"] = rows["bagSlots"];
                return Json(o);
            }
            foreach (FileInfo f in InvFiles.List(name))
            {
                JObject doc = InvFiles.Read(name, f.Name);
                if (doc != null)
                {
                    JObject shaped = Shape(doc, name, id, true, f.Name);
                    shaped["waiting"] = InvEdit.Queued(name).Count;
                    return Json(shaped);
                }
            }
            JObject none = new JObject();
            none["username"] = name;
            none["offline"] = true;
            none["cached"] = false;
            return Json(none);
        }

        internal static string Backup(string player, string reason)
        {
            string off = OffAnswer();
            if (off != null) return off;
            IPlayer p;
            string name;
            int id;
            if (!Resolve(player, out p, out name, out id)) return Error("no player");
            if (p == null) return Error("offline");
            PlayerCharacter body = InvRows.Body(p);
            if (body == null) return Error("not spawned");
            bool same;
            string file = Capture(name, id, body, InvFiles.SafeReason(reason), false, out same);
            if (file == null) return Error("the backup could not be written");
            InvFiles.Dirty();
            JObject o = new JObject();
            if (same) o["same"] = true;
            else InvFiles.Audit("backup", name, id, file, null);
            o["file"] = file;
            return Json(o);
        }

        internal static string List(string player)
        {
            string off = OffAnswer();
            if (off != null) return off;
            IPlayer p;
            string name;
            int id;
            if (!Resolve(player, out p, out name, out id)) return Error("no player");
            JArray list = new JArray();
            foreach (FileInfo f in InvFiles.List(name))
            {
                JObject o = new JObject();
                o["file"] = f.Name;
                o["at"] = InvFiles.At(f.Name);
                o["reason"] = InvFiles.ReasonOf(f.Name);
                long bytes = 0;
                try { bytes = f.Length; }
                catch (Exception) { }
                o["bytes"] = bytes;
                list.Add(o);
            }
            return Json(list);
        }

        internal static string Show(string player, string file)
        {
            string off = OffAnswer();
            if (off != null) return off;
            IPlayer p;
            string name;
            int id;
            if (!Resolve(player, out p, out name, out id)) return Error("no player");
            string f = (file ?? "").Trim();
            if (!InvFiles.IsBackupName(f)) return Error("not a backup file name");
            JObject doc = InvFiles.Read(name, f);
            if (doc == null) return Error("no such backup");
            return Json(Shape(doc, name, id, p == null, f));
        }

        internal static string Restore(string player, string file)
        {
            string off = OffAnswer();
            if (off != null) return off;
            IPlayer p;
            string name;
            int id;
            if (!Resolve(player, out p, out name, out id)) return Error("no player");
            string f = (file ?? "").Trim();
            if (!InvFiles.IsBackupName(f)) return Error("not a backup file name");
            JObject backup = InvFiles.Read(name, f);
            if (backup == null) return Error("no such backup");
            Seen s;
            Online.TryGetValue(id, out s);
            PlayerCharacter body = p == null ? null : InvRows.Body(p);
            if (body == null || !Ready(id))
            {
                if (!InvFiles.Queue(name, f)) return Error("the queued restore could not be written");
                if (s != null) s.Queued = true;
                InvFiles.Audit("restore", name, id, f, "queued");
                _log.Msg("Restore of " + name + "'s belt and bag from " + f + " queued for their next join");
                JObject q = new JObject();
                q["queued"] = true;
                return Json(q);
            }
            string error;
            List<InvRestore.Slot> plan = InvRestore.Plan(body, backup, id, out error);
            if (plan == null) return Error(error);
            bool same;
            string before = Capture(name, id, body, "before-restore", true, out same);
            if (before == null) return Error("the backup before the restore could not be written, nothing was changed");
            if (InvFiles.HasQueue(name)) InvFiles.Unqueue(name);
            if (s != null) s.Queued = false;
            JArray failed = new JArray();
            int put = InvRestore.Apply(plan, failed);
            InvFiles.Dirty();
            InvFiles.Audit("restore", name, id, f, "put " + put + ", failed " + failed.Count + ", before " + before);
            _log.Msg("Restored " + name + "'s belt and bag from " + f + ": put " + put + ", failed " + failed.Count + ", before " + before);
            JObject o = new JObject();
            o["done"] = true;
            o["before"] = before;
            o["put"] = put;
            o["failed"] = failed;
            return Json(o);
        }

        internal static string Unqueue(string player)
        {
            string off = OffAnswer();
            if (off != null) return off;
            IPlayer p;
            string name;
            int id;
            if (!Resolve(player, out p, out name, out id)) return Error("no player");
            int n = InvFiles.Unqueue(name);
            if (n < 0) return Error("the queued restore could not be removed");
            int edits = InvEdit.Drop(name);
            if (edits < 0) return Error("the queued edits could not be removed");
            if (edits > 0) InvFiles.Audit("unqueue", name, id, null, "edits " + edits);
            Seen s;
            if (Online.TryGetValue(id, out s))
            {
                s.Queued = false;
                s.Edits = false;
            }
            if (n > 0) InvFiles.Audit("unqueue", name, id, null, null);
            JObject o = new JObject();
            o["removed"] = n;
            o["edits"] = edits;
            return Json(o);
        }
    }

    public static partial class BotCoreCommands
    {
        [Module("inv", "Inventory backups and restores for the bot's panel, answers in JSON")]
        public static partial class InventoryCommands
        {
            [Command("status", "Whether inventory backups are on, and how many there are")]
            public static string Status()
            {
                return InvBackups.Status();
            }

            [Command("read", "A player's belt and bag, offline from their newest backup")]
            public static string Read(string player)
            {
                return InvBackups.Read(player);
            }

            [Command("backup", "Back up an online player's belt and bag now, with a reason")]
            public static string Backup(string player, string reason = "manual")
            {
                return InvBackups.Backup(player, reason);
            }

            [Command("backups", "A player's backups, newest first")]
            public static string Backups(string player)
            {
                return InvBackups.List(player);
            }

            [Command("show", "One backup of a player")]
            public static string Show(string player, string file)
            {
                return InvBackups.Show(player, file);
            }

            [Command("restore", "Put a player's belt and bag back from a backup; offline it waits for their next join")]
            public static string Restore(string player, string file)
            {
                return InvBackups.Restore(player, file);
            }

            [Command("unqueue", "Drop a player's waiting restore")]
            public static string Unqueue(string player)
            {
                return InvBackups.Unqueue(player);
            }
        }
    }
}
