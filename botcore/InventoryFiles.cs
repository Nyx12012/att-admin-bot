using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Alta.Character;
using Alta.Chunks;
using Alta.Inventory;
using Alta.Networking;
using Alta.Networking.Scripts.Player;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BotCore
{
    internal sealed class InvSnap
    {
        public JObject Rows;
        public string Print;
        public JArray BeltStrings;
        public JArray BagStrings;
    }

    internal static class InvRows
    {
        static Item _probe;

        internal static PlayerCharacter Body(IPlayer p)
        {
            try { return p == null ? null : p.PlayerController as PlayerCharacter; }
            catch (Exception) { return null; }
        }

        internal static JObject Read(PlayerCharacter body)
        {
            List<PickupDock> belt = body.BeltDocks.Components;
            List<PickupDock> bag = body.BackDocks.Components;
            JObject o = new JObject();
            o["belt"] = Section(belt);
            o["beltSlots"] = belt.Count;
            o["bag"] = Section(bag);
            o["bagSlots"] = bag.Count;
            return o;
        }

        internal static InvSnap Snap(PlayerCharacter body, JObject rows, string print)
        {
            InvSnap s = new InvSnap();
            s.Rows = rows;
            s.Print = print;
            s.BeltStrings = Strings(body.BeltDocks.Components);
            s.BagStrings = Strings(body.BackDocks.Components);
            return s;
        }

        internal static string Print(JObject doc)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(Strip(doc["belt"])).Append('|').Append(Num(doc["beltSlots"], -1)).Append('|')
              .Append(Strip(doc["bag"])).Append('|').Append(Num(doc["bagSlots"], -1));
            return sb.ToString();
        }

        static string Strip(JToken t)
        {
            JArray a = t as JArray;
            if (a == null) return "[]";
            JArray copy = (JArray)a.DeepClone();
            foreach (JToken r in copy)
            {
                JObject o = r as JObject;
                if (o != null) o.Remove("id");
            }
            return copy.ToString(Formatting.None);
        }

        internal static Dictionary<int, string> BySlot(JArray rows)
        {
            Dictionary<int, StringBuilder> by = new Dictionary<int, StringBuilder>();
            if (rows != null)
            {
                foreach (JToken t in rows)
                {
                    JObject row = t as JObject;
                    if (row == null) continue;
                    int slot = (int)Num(row["slot"], -1);
                    if (slot < 0) continue;
                    JObject copy = (JObject)row.DeepClone();
                    copy.Remove("id");
                    StringBuilder sb;
                    if (!by.TryGetValue(slot, out sb)) by[slot] = sb = new StringBuilder();
                    sb.Append(copy.ToString(Formatting.None)).Append('\n');
                }
            }
            Dictionary<int, string> result = new Dictionary<int, string>();
            foreach (KeyValuePair<int, StringBuilder> kv in by) result[kv.Key] = kv.Value.ToString();
            return result;
        }

        internal static long Num(JToken t, long fallback)
        {
            if (t == null) return fallback;
            if (t.Type == JTokenType.Integer) return t.Value<long>();
            if (t.Type != JTokenType.String) return fallback;
            long n;
            return long.TryParse(t.Value<string>(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : fallback;
        }

        internal static string Text(JToken t)
        {
            if (t == null || t.Type == JTokenType.Null) return null;
            string s = t.ToString();
            return string.IsNullOrEmpty(s) ? null : s;
        }

        internal static JArray Section(List<PickupDock> docks)
        {
            JArray rows = new JArray();
            if (docks == null) return rows;
            for (int i = 0; i < docks.Count; i++) Add(docks[i], i, rows);
            return rows;
        }

        static void Add(PickupDock dock, int slot, JArray into)
        {
            if (dock == null || !dock.HasDockedPickup) return;
            Item type = dock.dockedType;
            if (type == null) return;
            Pickup docked = dock.DockedPickup;
            JObject row = Row(type, dock.QuantityStored, docked);
            row["slot"] = slot;
            DockArray subs = docked == null ? null : docked.SubDocks;
            if (subs != null && subs.Count > 0)
            {
                row["subSlots"] = subs.Count;
                int[] usable = UsableSubSlots(subs);
                if (usable != null) row["subUsable"] = new JArray(usable);
            }
            into.Add(row);
            if (subs == null) return;
            int sub = 0;
            foreach (PickupDock inner in subs.TotalDocks)
            {
                int here = sub++;
                if (inner == null || !inner.HasDockedPickup) continue;
                Item innerType = inner.dockedType;
                if (innerType == null) continue;
                JObject r = Row(innerType, inner.QuantityStored, inner.DockedPickup);
                r["slot"] = slot;
                r["sub"] = here;
                r["inside"] = type.name;
                into.Add(r);
            }
        }

        static JObject Row(Item type, int quantity, Pickup pickup)
        {
            JObject row = new JObject();
            row["name"] = type.name;
            row["quantity"] = quantity;
            long code = Code(pickup);
            if (code > 0) row["code"] = code;
            long id = EntityId(pickup);
            if (id >= 0) row["id"] = id;
            return row;
        }

        static long Code(Pickup pickup)
        {
            try
            {
                NetworkEntity e = pickup == null ? null : pickup.Entity;
                NetworkPrefab prefab = e == null ? null : e.Prefab;
                return prefab == null ? -1 : (long)prefab.Hash;
            }
            catch (Exception) { return -1; }
        }

        static long EntityId(Pickup pickup)
        {
            try
            {
                NetworkEntity e = pickup == null ? null : pickup.Entity;
                return e == null ? -1 : (long)e.Identifier;
            }
            catch (Exception) { return -1; }
        }

        static Item ProbeItem()
        {
            if (_probe == null)
            {
                try { _probe = Item.GetByPrefabHash(39484u); }
                catch (Exception) { _probe = null; }
            }
            return _probe;
        }

        static int[] UsableSubSlots(DockArray subs)
        {
            if (subs == null || subs.Docks == null) return null;
            Item probe = ProbeItem();
            if (probe == null) return null;
            List<PickupDock> own = new List<PickupDock>(subs.Docks);
            List<int> usable = new List<int>();
            for (int i = 0; i < own.Count; i++)
            {
                if (own[i] == null) continue;
                if (own[i].HasDockedPickup)
                {
                    usable.Add(i);
                    continue;
                }
                try
                {
                    if (own[i].CheckAllowed(probe) == PickupDock.AllowedResult.Ok) usable.Add(i);
                }
                catch (Exception)
                {
                    usable.Add(i);
                }
            }
            return usable.ToArray();
        }

        static JArray Strings(List<PickupDock> docks)
        {
            JArray arr = new JArray();
            if (docks == null) return arr;
            for (int i = 0; i < docks.Count; i++)
            {
                PickupDock dock = docks[i];
                if (dock == null || !dock.HasDockedPickup || dock.DockedPickup == null) continue;
                JObject o = new JObject();
                o["slot"] = i;
                try
                {
                    NetworkEntity entity = dock.DockedPickup.Entity;
                    SavedDynamicObject saved = entity == null ? null : SavedDynamicObject.GetPositionlessSaveOf(entity);
                    string s = saved == null ? null : saved.StringVersion();
                    if (string.IsNullOrEmpty(s)) o["error"] = entity == null ? "no entity on this pickup" : "no save string";
                    else o["s"] = s;
                }
                catch (Exception e)
                {
                    o["error"] = e.GetType().Name + ": " + e.Message;
                }
                arr.Add(o);
            }
            return arr;
        }
    }

    internal static class InvFiles
    {
        const int KeepMost = 40;
        const int KeepLeast = 5;
        const double KeepDays = 30.0;
        const string StampFormat = "yyyy-MM-dd_HH-mm-ss-fff";
        const string QueueName = "queued.json";
        static readonly Regex BackupName = new Regex("^[0-9]{4}-[0-9]{2}-[0-9]{2}_[0-9]{2}-[0-9]{2}-[0-9]{2}-[0-9]{3}_[a-z0-9-]{1,40}\\.json\\z");
        static readonly Dictionary<string, string[]> NewestByDir = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        static long[] _totals;
        static DateTime _totalsAt = DateTime.MinValue;

        internal static string Root;
        internal static string OffFile;
        internal static string AuditFile;

        internal static string SafeName(string username)
        {
            if (string.IsNullOrEmpty(username)) return "";
            string lower = username.Trim().ToLowerInvariant();
            StringBuilder sb = new StringBuilder(lower.Length + 8);
            for (int i = 0; i < lower.Length && sb.Length < 120; i++)
            {
                char c = lower[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_') sb.Append(c);
                else sb.Append('%').Append(((int)c).ToString("x2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        internal static string SafeReason(string reason)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (reason ?? "").ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-') sb.Append(c);
                if (sb.Length >= 40) break;
            }
            return sb.Length == 0 ? "manual" : sb.ToString();
        }

        internal static bool IsBackupName(string file)
        {
            return !string.IsNullOrEmpty(file) && file.Length <= 80 && BackupName.IsMatch(file);
        }

        internal static string Dir(string username)
        {
            string safe = SafeName(username);
            if (safe.Length == 0 || Root == null) return null;
            return Path.Combine(Root, safe);
        }

        static bool TryAt(string file, out DateTime at)
        {
            at = DateTime.MinValue;
            if (file == null || file.Length < 23) return false;
            return DateTime.TryParseExact(file.Substring(0, 23), StampFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out at);
        }

        internal static string At(string file)
        {
            DateTime at;
            return TryAt(file, out at) ? Iso(at) : null;
        }

        internal static string Iso(DateTime utc)
        {
            return utc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        }

        internal static string ReasonOf(string file)
        {
            if (!IsBackupName(file)) return null;
            return file.Substring(24, file.Length - 29);
        }

        static List<FileInfo> ListDir(string dir)
        {
            List<FileInfo> list = new List<FileInfo>();
            if (dir == null || !Directory.Exists(dir)) return list;
            foreach (FileInfo f in new DirectoryInfo(dir).GetFiles("*.json"))
            {
                if (IsBackupName(f.Name)) list.Add(f);
            }
            list.Sort(delegate(FileInfo a, FileInfo b) { return string.CompareOrdinal(b.Name, a.Name); });
            return list;
        }

        internal static List<FileInfo> List(string username)
        {
            try { return ListDir(Dir(username)); }
            catch (Exception) { return new List<FileInfo>(); }
        }

        internal static JObject Read(string username, string file)
        {
            if (!IsBackupName(file)) return null;
            string dir = Dir(username);
            if (dir == null) return null;
            return ReadPath(Path.Combine(dir, file));
        }

        static JObject ReadPath(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                return ParseJson(File.ReadAllText(path));
            }
            catch (Exception) { return null; }
        }

        internal static JObject ParseJson(string text)
        {
            using (JsonTextReader reader = new JsonTextReader(new StringReader(text)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                return JObject.Load(reader);
            }
        }

        internal static void WriteFile(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        internal static void Newest(string username, out string file, out string print)
        {
            file = null;
            print = null;
            string dir = Dir(username);
            if (dir == null) return;
            string[] hit;
            if (NewestByDir.TryGetValue(dir, out hit))
            {
                file = hit[0];
                print = hit[1];
                return;
            }
            try
            {
                foreach (FileInfo f in ListDir(dir))
                {
                    file = f.Name;
                    JObject doc = ReadPath(f.FullName);
                    if (doc != null) print = InvRows.Print(doc);
                    break;
                }
            }
            catch (Exception) { }
            NewestByDir[dir] = new string[] { file, print };
        }

        internal static string Save(string username, int id, InvSnap snap, string reason)
        {
            try
            {
                string dir = Dir(username);
                if (dir == null) return null;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string why = SafeReason(reason);
                DateTime at = DateTime.UtcNow;
                string file = null;
                for (int n = 0; n < 1000; n++)
                {
                    string name = at.ToString(StampFormat, CultureInfo.InvariantCulture) + "_" + why + ".json";
                    if (!File.Exists(Path.Combine(dir, name)))
                    {
                        file = name;
                        break;
                    }
                    at = at.AddMilliseconds(1);
                }
                if (file == null) return null;
                JObject doc = new JObject();
                doc["username"] = username;
                doc["id"] = id;
                doc["at"] = Iso(at);
                doc["reason"] = why;
                doc["belt"] = snap.Rows["belt"];
                doc["beltSlots"] = snap.Rows["beltSlots"];
                doc["bag"] = snap.Rows["bag"];
                doc["bagSlots"] = snap.Rows["bagSlots"];
                doc["beltStrings"] = snap.BeltStrings ?? new JArray();
                doc["bagStrings"] = snap.BagStrings ?? new JArray();
                WriteFile(Path.Combine(dir, file), doc.ToString(Formatting.Indented));
                NewestByDir[dir] = new string[] { file, snap.Print };
                Prune(dir);
                return file;
            }
            catch (Exception e)
            {
                if (InvBackups.Log != null) InvBackups.Log.Warning("Could not write an inventory backup for " + username + ": " + e.Message);
                return null;
            }
        }

        static int Prune(string dir)
        {
            int gone = 0;
            try
            {
                List<FileInfo> files = ListDir(dir);
                DateTime cut = DateTime.UtcNow.AddDays(-KeepDays);
                string keep = null;
                if (files.Count > KeepLeast)
                {
                    JObject q = ReadPath(Path.Combine(dir, QueueName));
                    if (q != null) keep = InvRows.Text(q["file"]);
                }
                for (int i = KeepLeast; i < files.Count; i++)
                {
                    DateTime at;
                    bool old = TryAt(files[i].Name, out at) && at < cut;
                    if (i < KeepMost && !old) continue;
                    if (keep != null && string.Equals(files[i].Name, keep, StringComparison.Ordinal)) continue;
                    try
                    {
                        files[i].Delete();
                        gone++;
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            return gone;
        }

        internal static int PruneAll()
        {
            int gone = 0;
            try
            {
                if (Root == null || !Directory.Exists(Root)) return 0;
                foreach (DirectoryInfo d in new DirectoryInfo(Root).GetDirectories()) gone += Prune(d.FullName);
            }
            catch (Exception) { }
            return gone;
        }

        internal static void Dirty()
        {
            _totalsAt = DateTime.MinValue;
        }

        internal static long[] Totals()
        {
            DateTime now = DateTime.UtcNow;
            if (_totals != null && (now - _totalsAt).TotalSeconds < 30.0) return _totals;
            long backups = 0, players = 0, bytes = 0, queued = 0;
            try
            {
                if (Root != null && Directory.Exists(Root))
                {
                    foreach (DirectoryInfo d in new DirectoryInfo(Root).GetDirectories())
                    {
                        int n = 0;
                        foreach (FileInfo f in d.GetFiles("*.json"))
                        {
                            if (IsBackupName(f.Name))
                            {
                                n++;
                                bytes += f.Length;
                            }
                            else if (string.Equals(f.Name, QueueName, StringComparison.OrdinalIgnoreCase)) queued++;
                        }
                        backups += n;
                        if (n > 0) players++;
                    }
                }
            }
            catch (Exception) { }
            _totals = new long[] { backups, players, bytes, queued };
            _totalsAt = now;
            return _totals;
        }

        static string QueuePath(string username)
        {
            string dir = Dir(username);
            return dir == null ? null : Path.Combine(dir, QueueName);
        }

        internal static bool HasQueue(string username)
        {
            try
            {
                string path = QueuePath(username);
                return path != null && File.Exists(path);
            }
            catch (Exception) { return false; }
        }

        internal static bool Queue(string username, string file)
        {
            try
            {
                string path = QueuePath(username);
                if (path == null) return false;
                JObject o = new JObject();
                o["username"] = username;
                o["file"] = file;
                o["at"] = Iso(DateTime.UtcNow);
                WriteFile(path, o.ToString(Formatting.None));
                Dirty();
                return true;
            }
            catch (Exception e)
            {
                if (InvBackups.Log != null) InvBackups.Log.Warning("Could not queue a restore for " + username + ": " + e.Message);
                return false;
            }
        }

        internal static JObject ReadQueue(string username, out bool broken)
        {
            broken = false;
            string path = QueuePath(username);
            if (path == null || !File.Exists(path)) return null;
            JObject o = ReadPath(path);
            broken = o == null;
            return o;
        }

        internal static int Unqueue(string username)
        {
            try
            {
                string path = QueuePath(username);
                if (path == null || !File.Exists(path)) return 0;
                File.Delete(path);
                Dirty();
                return 1;
            }
            catch (Exception e)
            {
                if (InvBackups.Log != null) InvBackups.Log.Warning("Could not drop the queued restore for " + username + ": " + e.Message);
                return -1;
            }
        }

        internal static void Audit(string verb, string username, int id, string file, string detail)
        {
            try
            {
                if (AuditFile == null) return;
                FileInfo fi = new FileInfo(AuditFile);
                if (fi.Exists && fi.Length > 8L * 1024L * 1024L)
                {
                    File.Copy(AuditFile, AuditFile + ".1", true);
                    File.WriteAllText(AuditFile, "");
                }
                JObject row = new JObject();
                row["at"] = Iso(DateTime.UtcNow);
                row["verb"] = verb;
                row["player"] = username;
                row["playerId"] = id;
                if (file != null) row["file"] = file;
                if (detail != null) row["detail"] = detail.Length > 300 ? detail.Substring(0, 300) : detail;
                File.AppendAllText(AuditFile, row.ToString(Formatting.None) + "\n", new UTF8Encoding(false));
            }
            catch (Exception) { }
        }
    }
}
