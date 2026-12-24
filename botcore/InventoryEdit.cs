using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Alta.Character;
using Alta.Chunks;
using Alta.Console;
using Alta.Inventory;
using Alta.Networking;
using Alta.Networking.Scripts.Player;
using ATT.Saving;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BotCore
{
    internal static class InvEdit
    {
        const int MaxCount = 999;
        const int MaxQueued = 20;
        const string EditsName = "queued-edits.json";

        internal static string EditsPath(string username)
        {
            string dir = InvFiles.Dir(username);
            return dir == null ? null : Path.Combine(dir, EditsName);
        }

        internal static JArray Queued(string username)
        {
            try
            {
                string path = EditsPath(username);
                if (path == null || !File.Exists(path)) return new JArray();
                JObject o = InvFiles.ParseJson(File.ReadAllText(path));
                JArray list = o == null ? null : o["edits"] as JArray;
                return list ?? new JArray();
            }
            catch (Exception) { return new JArray(); }
        }

        internal static bool HasQueued(string username)
        {
            try
            {
                string path = EditsPath(username);
                return path != null && File.Exists(path);
            }
            catch (Exception) { return false; }
        }

        internal static string Enqueue(string username, JObject edit)
        {
            JArray list = Queued(username);
            if (list.Count >= MaxQueued) return "that player already has " + MaxQueued + " edits waiting";
            edit["at"] = InvFiles.Iso(DateTime.UtcNow);
            list.Add(edit);
            try
            {
                string path = EditsPath(username);
                if (path == null) return "no folder for that player";
                JObject o = new JObject();
                o["username"] = username;
                o["edits"] = list;
                InvFiles.WriteFile(path, o.ToString(Formatting.None));
                InvFiles.Dirty();
                return null;
            }
            catch (Exception e)
            {
                return "the queued edit could not be written: " + e.Message;
            }
        }

        internal static int Drop(string username)
        {
            try
            {
                string path = EditsPath(username);
                if (path == null || !File.Exists(path)) return 0;
                int n = Queued(username).Count;
                File.Delete(path);
                InvFiles.Dirty();
                return Math.Max(1, n);
            }
            catch (Exception) { return -1; }
        }

        internal static PickupDock Find(PlayerCharacter body, string where, int slot, int sub, out string error)
        {
            error = null;
            string w = (where ?? "").Trim().ToLowerInvariant();
            List<PickupDock> docks = w == "belt" ? body.BeltDocks.Components : w == "bag" ? body.BackDocks.Components : null;
            if (docks == null)
            {
                error = "say belt or bag";
                return null;
            }
            if (slot < 0 || slot >= docks.Count)
            {
                error = w + " has " + docks.Count + " slots, 0 to " + (docks.Count - 1) + ", not " + slot;
                return null;
            }
            PickupDock dock = docks[slot];
            if (dock == null)
            {
                error = w + " slot " + slot + " is missing";
                return null;
            }
            if (sub < 0) return dock;
            if (!dock.HasDockedPickup || dock.DockedPickup == null)
            {
                error = w + " slot " + slot + " is empty, so there is nothing to look inside";
                return null;
            }
            DockArray subs = dock.DockedPickup.SubDocks;
            if (subs == null)
            {
                error = "what is in " + w + " slot " + slot + " holds nothing inside";
                return null;
            }
            int i = 0;
            foreach (PickupDock inner in subs.TotalDocks)
            {
                if (i++ == sub) return inner;
            }
            error = "what is in " + w + " slot " + slot + " has " + i + " places inside, not " + (sub + 1);
            return null;
        }

        internal static string CodeOf(PickupDock dock)
        {
            if (dock == null || !dock.HasDockedPickup || dock.dockedType == null) return "empty";
            try
            {
                Pickup p = dock.DockedPickup;
                NetworkEntity e = p == null ? null : p.Entity;
                NetworkPrefab prefab = e == null ? null : e.Prefab;
                if (prefab != null) return prefab.Hash.ToString(CultureInfo.InvariantCulture);
            }
            catch (Exception) { }
            return "unknown";
        }

        static string Describe(PickupDock dock)
        {
            if (dock == null || !dock.HasDockedPickup || dock.dockedType == null) return "empty";
            int q = dock.QuantityStored;
            return dock.dockedType.name + (q > 1 ? " x" + q : "");
        }

        static string SaveOf(PickupDock dock)
        {
            try
            {
                NetworkEntity entity = dock.DockedPickup == null ? null : dock.DockedPickup.Entity;
                SavedDynamicObject saved = entity == null ? null : SavedDynamicObject.GetPositionlessSaveOf(entity);
                string s = saved == null ? null : saved.StringVersion();
                return string.IsNullOrEmpty(s) ? null : s;
            }
            catch (Exception) { return null; }
        }

        static bool Inside(PickupDock outer, PickupDock inner)
        {
            if (outer == null || inner == null || !outer.HasDockedPickup || outer.DockedPickup == null) return false;
            DockArray subs = outer.DockedPickup.SubDocks;
            if (subs == null) return false;
            foreach (PickupDock d in subs.TotalDocks) if (d == inner) return true;
            return false;
        }

        static bool Refuses(PickupDock dock, Item item, out string why)
        {
            why = null;
            if (item == null) return false;
            try
            {
                PickupDock.AllowedResult r = dock.CheckAllowed(item);
                if (r == PickupDock.AllowedResult.NotIncludedItem || r == PickupDock.AllowedResult.NotIncludedTag || r == PickupDock.AllowedResult.ExcludedTag)
                {
                    why = "that slot does not take " + item.name + " (" + r + ")";
                    return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        static Item ItemOf(Pickup p)
        {
            try { return p == null ? null : p.Item; }
            catch (Exception) { return null; }
        }

        static NetworkEntity Spawn(string saveString, uint hash)
        {
            if (saveString != null) return SerializedSavedDynamicObject.SpawnFromString(saveString, SaveMode.Base);
            return SpawnHelper.SpawnUnchunked(hash, SpawnData.Default);
        }

        static string Orphan(NetworkEntity entity)
        {
            if (entity == null) return "";
            try
            {
                if (entity.IsBeingDestroyed) return "";
                if (entity.Spawner != null) entity.Spawner.Destroy(entity);
                else entity.SceneDestroy();
                return "";
            }
            catch (Exception e)
            {
                return " (a half spawned item may be loose in the world: " + e.Message + ")";
            }
        }

        static bool Expected(string expect, string now)
        {
            string e = (expect ?? "any").Trim().ToLowerInvariant();
            return e == "any" || e == now;
        }

        internal static string Apply(PlayerCharacter body, JObject edit, out bool changed, out string said)
        {
            changed = false;
            said = null;
            string op = InvRows.Text(edit["op"]) ?? "";
            if (op == "set") return Set(body, edit, out changed, out said);
            if (op == "move") return Move(body, edit, out changed, out said);
            return "say set or move";
        }

        static string Set(PlayerCharacter body, JObject e, out bool changed, out string said)
        {
            changed = false;
            said = null;
            string where = InvRows.Text(e["where"]);
            int slot = (int)InvRows.Num(e["slot"], -1);
            int sub = (int)InvRows.Num(e["sub"], -1);
            string item = (InvRows.Text(e["item"]) ?? "").Trim().ToLowerInvariant();
            int count = (int)InvRows.Num(e["count"], 1);
            string error;
            PickupDock dock = Find(body, where, slot, sub, out error);
            if (dock == null) return error;
            string now = CodeOf(dock);
            if (!Expected(InvRows.Text(e["expect"]), now)) return "that slot changed: it holds " + Describe(dock) + " now. Refresh and try again";
            string before = Describe(dock);
            if (item == "clear")
            {
                if (now == "empty") return "that slot is already empty";
                dock.DestroyAmountToEmpty();
                changed = true;
                said = before + " to empty";
                return null;
            }
            uint hash;
            if (!uint.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out hash) || hash == 0u) return "the item must be a prefab code or clear";
            Item type = null;
            try { type = Item.GetByPrefabHash(hash); }
            catch (Exception) { type = null; }
            if (type == null) return "no item has the code " + hash;
            if (count < 1) count = 1;
            if (count > MaxCount) count = MaxCount;
            string keep = now == hash.ToString(CultureInfo.InvariantCulture) ? SaveOf(dock) : null;
            NetworkEntity spawned = null;
            try
            {
                spawned = Spawn(keep, hash);
                if (spawned == null) return "nothing spawned";
                Pickup pickup = spawned.CommonPickup;
                if (pickup == null) return "what spawned is not a carryable item" + Orphan(spawned);
                string why;
                if (Refuses(dock, ItemOf(pickup) ?? type, out why)) return why + Orphan(spawned);
                if (now != "empty") dock.DestroyAmountToEmpty();
                changed = true;
                PickupDock.AllowedResult r = pickup.DockInto(null, dock, count, true);
                said = before + " to " + Describe(dock);
                if (!dock.HasDockedPickup) return "it would not go in (" + r + "), so it lies on the ground where that slot is";
                return null;
            }
            catch (Exception ex)
            {
                return ex.GetType().Name + ": " + ex.Message + (changed ? "" : Orphan(spawned));
            }
        }

        static string Move(PlayerCharacter body, JObject e, out bool changed, out string said)
        {
            changed = false;
            said = null;
            string error;
            PickupDock a = Find(body, InvRows.Text(e["where"]), (int)InvRows.Num(e["slot"], -1), (int)InvRows.Num(e["sub"], -1), out error);
            if (a == null) return "from: " + error;
            PickupDock b = Find(body, InvRows.Text(e["toWhere"]), (int)InvRows.Num(e["toSlot"], -1), (int)InvRows.Num(e["toSub"], -1), out error);
            if (b == null) return "to: " + error;
            if (a == b) return "that is the same slot";
            string codeA = CodeOf(a);
            string codeB = CodeOf(b);
            if (!Expected(InvRows.Text(e["expect"]), codeA)) return "the first slot changed: it holds " + Describe(a) + " now. Refresh and try again";
            if (!Expected(InvRows.Text(e["toExpect"]), codeB)) return "the second slot changed: it holds " + Describe(b) + " now. Refresh and try again";
            if (codeA == "empty") return "there is nothing in the first slot to move";
            if (Inside(a, b) || Inside(b, a)) return "a bag cannot go inside itself";
            string sa = SaveOf(a);
            if (sa == null) return "the game gave no save string for " + Describe(a);
            string sb = codeB == "empty" ? null : SaveOf(b);
            if (codeB != "empty" && sb == null) return "the game gave no save string for " + Describe(b);
            int qa = Math.Max(1, a.QuantityStored);
            int qb = Math.Max(1, b.QuantityStored);
            string was = Describe(a) + " and " + Describe(b);
            NetworkEntity ea = null, eb = null;
            try
            {
                ea = Spawn(sa, 0u);
                if (ea == null || ea.CommonPickup == null) return "the first item would not copy" + Orphan(ea);
                if (sb != null)
                {
                    eb = Spawn(sb, 0u);
                    if (eb == null || eb.CommonPickup == null) return "the second item would not copy" + Orphan(ea) + Orphan(eb);
                }
                string why;
                if (Refuses(b, ItemOf(ea.CommonPickup), out why)) return why + Orphan(ea) + Orphan(eb);
                if (eb != null && Refuses(a, ItemOf(eb.CommonPickup), out why)) return why + Orphan(ea) + Orphan(eb);
                a.DestroyAmountToEmpty();
                if (sb != null) b.DestroyAmountToEmpty();
                changed = true;
                PickupDock.AllowedResult ra = ea.CommonPickup.DockInto(null, b, qa, true);
                string bad = null;
                if (!b.HasDockedPickup) bad = "the first item would not go in (" + ra + "), so it lies on the ground where that slot is";
                if (eb != null)
                {
                    PickupDock.AllowedResult rb = eb.CommonPickup.DockInto(null, a, qb, true);
                    if (!a.HasDockedPickup) bad = (bad == null ? "" : bad + "; ") + "the second item would not go in (" + rb + "), so it lies on the ground where that slot is";
                }
                said = was + " to " + Describe(a) + " and " + Describe(b);
                return bad;
            }
            catch (Exception ex)
            {
                return ex.GetType().Name + ": " + ex.Message + (changed ? "" : Orphan(ea) + Orphan(eb));
            }
        }

        internal static JObject Edit(string op, string where, string slot, string sub, string a, string b, string c, string d)
        {
            JObject o = new JObject();
            o["op"] = op;
            o["where"] = (where ?? "").Trim().ToLowerInvariant();
            o["slot"] = Int(slot);
            o["sub"] = Int(sub);
            if (op == "set")
            {
                o["item"] = (a ?? "").Trim().ToLowerInvariant();
                o["count"] = Int(b);
                o["expect"] = (c ?? "any").Trim().ToLowerInvariant();
            }
            else
            {
                o["toWhere"] = (a ?? "").Trim().ToLowerInvariant();
                o["toSlot"] = Int(b);
                o["toSub"] = Int(c);
                string[] ex = (d ?? "any,any").Split(',');
                o["expect"] = ex[0].Trim().ToLowerInvariant();
                o["toExpect"] = (ex.Length > 1 ? ex[1] : "any").Trim().ToLowerInvariant();
            }
            return o;
        }

        static int Int(string s)
        {
            int n;
            return int.TryParse((s ?? "").Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n) ? n : -1;
        }
    }

    internal static partial class InvBackups
    {
        internal static string EditCommand(string player, JObject edit)
        {
            string off = OffAnswer();
            if (off != null) return off;
            IPlayer p;
            string name;
            int id;
            if (!Resolve(player, out p, out name, out id)) return Error("no player");
            string op = InvRows.Text(edit["op"]);
            string w = InvRows.Text(edit["where"]);
            if ((w != "belt" && w != "bag") || (op == "move" && InvRows.Text(edit["toWhere"]) != "belt" && InvRows.Text(edit["toWhere"]) != "bag")) return Error("say belt or bag");
            PlayerCharacter body = p == null ? null : InvRows.Body(p);
            if (body == null || !Ready(id))
            {
                string why = InvEdit.Enqueue(name, edit);
                if (why != null) return Error(why);
                Seen s;
                if (Online.TryGetValue(id, out s)) s.Edits = true;
                InvFiles.Audit("edit", name, id, null, "queued " + edit.ToString(Formatting.None));
                _log.Msg("Inventory edit for " + name + " queued for their next join: " + edit.ToString(Formatting.None));
                JObject q = new JObject();
                q["queued"] = true;
                q["waiting"] = InvEdit.Queued(name).Count;
                return Json(q);
            }
            bool same;
            string before = Capture(name, id, body, "before-edit", true, out same);
            if (before == null) return Error("the backup before the edit could not be written, nothing was changed");
            bool changed;
            string said;
            string bad = InvEdit.Apply(body, edit, out changed, out said);
            InvFiles.Dirty();
            InvFiles.Audit("edit", name, id, before, (changed ? "changed " : "unchanged ") + (said ?? "") + (bad == null ? "" : ", " + bad) + " " + edit.ToString(Formatting.None));
            _log.Msg("Inventory edit for " + name + ": " + (said ?? "nothing changed") + (bad == null ? "" : " (" + bad + ")") + ", before " + before);
            JObject o = new JObject();
            if (!changed && bad != null) o["error"] = bad;
            else o["done"] = true;
            o["changed"] = changed;
            o["before"] = before;
            if (said != null) o["said"] = said;
            if (changed && bad != null) o["warning"] = bad;
            return Json(o);
        }

        internal static string Edits(string player)
        {
            string off = OffAnswer();
            if (off != null) return off;
            IPlayer p;
            string name;
            int id;
            if (!Resolve(player, out p, out name, out id)) return Error("no player");
            JObject o = new JObject();
            o["username"] = name;
            o["edits"] = InvEdit.Queued(name);
            return Json(o);
        }

        static void ApplyEdits(Seen s, PlayerCharacter body)
        {
            JArray list = InvEdit.Queued(s.Name);
            if (list.Count == 0)
            {
                InvEdit.Drop(s.Name);
                return;
            }
            bool same;
            string before = Capture(s.Name, s.Id, body, "before-edit", true, out same);
            if (before == null)
            {
                _log.Warning("Queued inventory edits for " + s.Name + " wait for their next join: the backup before them could not be written");
                return;
            }
            if (InvEdit.Drop(s.Name) < 0)
            {
                _log.Warning("Queued inventory edits for " + s.Name + " not applied: their file could not be removed, so they could run twice");
                return;
            }
            int done = 0;
            foreach (JToken t in list)
            {
                JObject e = t as JObject;
                if (e == null) continue;
                bool changed;
                string said;
                string bad = InvEdit.Apply(body, e, out changed, out said);
                if (changed) done++;
                InvFiles.Audit("edit", s.Name, s.Id, before, "queued, " + (changed ? "changed " : "unchanged ") + (said ?? "") + (bad == null ? "" : ", " + bad) + " " + e.ToString(Formatting.None));
                if (bad != null) _log.Warning("  queued edit for " + s.Name + ": " + bad);
            }
            InvFiles.Dirty();
            _log.Msg("Applied " + done + " of " + list.Count + " queued inventory edits for " + s.Name + ", before " + before);
        }
    }

    public static partial class BotCoreCommands
    {
        public static partial class InventoryCommands
        {
            [Command("set", "Change one slot: player, belt or bag, slot, place inside it (-1 for none), item code or clear, count, what it holds now (empty, a code or any)")]
            public static string Set(string player, string where, string slot, string sub, string item, string count = "1", string expect = "any")
            {
                return InvBackups.EditCommand(player, InvEdit.Edit("set", where, slot, sub, item, count, expect, null));
            }

            [Command("move", "Move or swap two slots: player, where, slot, inside, to where, slot, inside, what both hold now as a,b")]
            public static string Move(string player, string where, string slot, string sub, string toWhere, string toSlot, string toSub, string expect = "any,any")
            {
                return InvBackups.EditCommand(player, InvEdit.Edit("move", where, slot, sub, toWhere, toSlot, toSub, expect));
            }

            [Command("edits", "A player's slot edits waiting for their next join")]
            public static string Edits(string player)
            {
                return InvBackups.Edits(player);
            }
        }
    }
}
