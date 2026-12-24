using System;
using System.Collections.Generic;
using System.Globalization;
using Alta.Character;
using Alta.Inventory;
using Alta.Networking;
using ATT.Saving;
using Newtonsoft.Json.Linq;

namespace BotCore
{
    internal static class InvRestore
    {
        const int SpawnCeiling = 64;

        internal sealed class Slot
        {
            public PickupDock Dock;
            public string Section;
            public int Index;
            public string Action;
            public int HeldQuantity;
            public string WantName;
            public int WantQuantity;
            public long WantHash = -1;
            public string SaveString;
            public string Error;
        }

        internal static List<Slot> Plan(PlayerCharacter body, JObject backup, int targetId, out string error)
        {
            error = null;
            long owner = InvRows.Num(backup["id"], -1);
            if (owner >= 0 && targetId >= 0 && owner != targetId)
            {
                error = "that backup belongs to " + (InvRows.Text(backup["username"]) ?? "another player") + " (id "
                    + owner.ToString(CultureInfo.InvariantCulture) + "), restoring it would copy their items";
                return null;
            }
            List<Slot> plan = new List<Slot>();
            PlanSection(body.BeltDocks.Components, "belt", backup["belt"] as JArray, backup["beltStrings"] as JArray, plan);
            PlanSection(body.BackDocks.Components, "bag", backup["bag"] as JArray, backup["bagStrings"] as JArray, plan);
            int spawns = 0;
            foreach (Slot p in plan)
            {
                if (p.Action == "place" || p.Action == "replace") spawns++;
            }
            if (spawns > SpawnCeiling)
            {
                error = "that backup would spawn " + spawns.ToString(CultureInfo.InvariantCulture) + " items, over the ceiling of "
                    + SpawnCeiling.ToString(CultureInfo.InvariantCulture);
                return null;
            }
            return plan;
        }

        internal static int Apply(List<Slot> plan, JArray failed)
        {
            foreach (Slot p in plan) ApplySlot(p);
            int put = 0;
            foreach (Slot p in plan)
            {
                if (p.Error != null) failed.Add(p.Section + " " + p.Index.ToString(CultureInfo.InvariantCulture) + ": " + p.Error);
                else if (p.Action == "place" || p.Action == "replace") put++;
            }
            return put;
        }

        static void PlanSection(List<PickupDock> docks, string section, JArray rows, JArray strings, List<Slot> into)
        {
            if (docks == null) return;
            Dictionary<int, JObject> want = new Dictionary<int, JObject>();
            if (rows != null)
            {
                foreach (JToken t in rows)
                {
                    JObject row = t as JObject;
                    if (row == null || row["sub"] != null) continue;
                    int slot = (int)InvRows.Num(row["slot"], -1);
                    if (slot >= 0 && !want.ContainsKey(slot)) want[slot] = row;
                }
            }
            Dictionary<int, string> saved = new Dictionary<int, string>();
            if (strings != null)
            {
                foreach (JToken t in strings)
                {
                    JObject row = t as JObject;
                    if (row == null) continue;
                    int slot = (int)InvRows.Num(row["slot"], -1);
                    string s = InvRows.Text(row["s"]);
                    if (slot >= 0 && s != null && !saved.ContainsKey(slot)) saved[slot] = s;
                }
            }
            Dictionary<int, string> wantPrint = InvRows.BySlot(rows);
            Dictionary<int, string> havePrint = InvRows.BySlot(InvRows.Section(docks));

            for (int i = 0; i < docks.Count; i++)
            {
                PickupDock dock = docks[i];
                if (dock == null) continue;
                Slot p = new Slot();
                p.Dock = dock;
                p.Section = section;
                p.Index = i;
                bool occupied = dock.HasDockedPickup && dock.dockedType != null;
                if (occupied) p.HeldQuantity = dock.QuantityStored;
                JObject row;
                if (want.TryGetValue(i, out row))
                {
                    p.WantName = InvRows.Text(row["name"]);
                    p.WantQuantity = (int)InvRows.Num(row["quantity"], 1);
                    p.WantHash = InvRows.Num(row["code"], -1);
                    string s;
                    if (saved.TryGetValue(i, out s)) p.SaveString = s;
                }
                string have, wanted;
                havePrint.TryGetValue(i, out have);
                wantPrint.TryGetValue(i, out wanted);
                if (p.WantName == null) p.Action = occupied ? "clear" : "empty";
                else if (!occupied) p.Action = "place";
                else if (have != null && have == wanted) p.Action = "unchanged";
                else p.Action = "replace";
                into.Add(p);
            }
        }

        static void ApplySlot(Slot p)
        {
            try
            {
                if (p.Action == "unchanged" || p.Action == "empty") return;
                if (p.Action == "clear")
                {
                    p.Dock.DestroyAmount(p.HeldQuantity > 0 ? p.HeldQuantity : 1);
                    return;
                }
                NetworkEntity spawned = null;
                try
                {
                    if (p.SaveString != null) spawned = SerializedSavedDynamicObject.SpawnFromString(p.SaveString, SaveMode.Base);
                    else if (p.WantHash > 0) spawned = SpawnHelper.SpawnUnchunked((uint)p.WantHash, SpawnData.Default);
                    else throw new Exception("the backup has neither a save string nor an item code for this slot");
                    if (spawned == null) throw new Exception("nothing spawned");
                    Pickup pickup = spawned.CommonPickup;
                    if (pickup == null) throw new Exception("what spawned is not a carryable item");
                    Item item = null;
                    try { item = pickup.Item; }
                    catch (Exception) { }
                    if (item != null && p.Action == "place")
                    {
                        PickupDock.AllowedResult check = p.Dock.CheckAllowed(item);
                        if (check != PickupDock.AllowedResult.Ok)
                            throw new Exception("the slot will not take a " + item.name + " (" + check + ")");
                    }
                    if (p.Action == "replace") p.Dock.DestroyAmount(p.HeldQuantity > 0 ? p.HeldQuantity : 1);
                    PickupDock.AllowedResult result = pickup.DockInto(null, p.Dock, p.WantQuantity > 0 ? p.WantQuantity : 1, true);
                    if (result != PickupDock.AllowedResult.Ok) throw new Exception("the dock refused it (" + result + ")");
                }
                catch (Exception e)
                {
                    p.Error = e.Message + DestroyOrphan(spawned);
                }
            }
            catch (Exception e)
            {
                p.Error = e.GetType().Name + ": " + e.Message;
            }
        }

        static string DestroyOrphan(NetworkEntity entity)
        {
            if (entity == null) return "";
            try
            {
                if (entity.IsBeingDestroyed) return "";
                if (entity.Spawner != null) entity.Spawner.Destroy(entity);
                else entity.SceneDestroy();
                return " (the half spawned item was destroyed)";
            }
            catch (Exception e)
            {
                return " (a half spawned item may be loose in the world: " + e.Message + ")";
            }
        }
    }
}
