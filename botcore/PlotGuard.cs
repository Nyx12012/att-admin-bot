using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Alta.Character;
using Alta.Chunks;
using Alta.Console;
using Alta.Inventory;
using Alta.Networking;
using Alta.Networking.Scripts.Player;
using HarmonyLib;
using MelonLoader;
using Newtonsoft.Json;
using UnityEngine;
using AltaStream = Alta.Serialization.Stream;

namespace BotCore
{
    public sealed class PlotNote
    {
        [JsonProperty("player")]
        public string Player { get; set; }

        [JsonProperty("plot")]
        public string Plot { get; set; }

        [JsonProperty("what")]
        public string What { get; set; }

        [JsonProperty("how")]
        public string How { get; set; }

        [JsonProperty("at")]
        public string At { get; set; }
    }

    public static class PlotGuard
    {
        public const int ChunkSize = 64, Origin = -2048;
        const int MaxWalk = 32;
        const float Quiet = 3f;

        public sealed class Plot
        {
            public string Name, Mode = "eject", Owner = "-", Exit, Board = "-";
            public bool Items = true;
            public readonly HashSet<string> Chunks = new HashSet<string>();
            public readonly HashSet<string> Allowed = new HashSet<string>();
        }

        sealed class Set
        {
            public readonly Dictionary<string, Plot> Plots = new Dictionary<string, Plot>();
            public readonly Dictionary<string, Plot> ByChunk = new Dictionary<string, Plot>();
            public readonly HashSet<string> Staff = new HashSet<string>();
            public readonly HashSet<string> Bypass = new HashSet<string>();
            public bool Enforce = true, Items = true, Leave;
            public string Exit;
        }

        sealed class Seen
        {
            public string Plot;
            public Vector3 Pos;
            public float At;
            public PlayerController Pc;
        }

        const float WatchEvery = 0.1f, LeaveStep = 15f, EjectHold = 10f, LeaveHold = 3f;
        static readonly Dictionary<Connection, Seen> Watch = new Dictionary<Connection, Seen>();
        static readonly Dictionary<string, HashSet<string>> Grace = new Dictionary<string, HashSet<string>>();
        static float _nextWatch;
        static int _fenced, _left, _stamp;

        static Set _live = new Set(), _pending;
        static readonly Dictionary<string, float> QuietUntil = new Dictionary<string, float>();
        static readonly List<string> Recent = new List<string>();
        static MelonLogger.Instance _log;
        static ConsoleEvent<PlotNote> _event;
        static string _file;
        static int _hooks, _refused;
        static bool _failed;
        static FieldInfo _end, _buzz, _docker, _request, _containerDock, _allowance;

        public static void Start(string userData, HarmonyLib.Harmony h, MelonLogger.Instance log)
        {
            _log = log;
            try
            {
                string dir = Path.Combine(userData, "BotCore");
                Directory.CreateDirectory(dir);
                _file = Path.Combine(dir, "plots.txt");
                _event = new ConsoleEvent<PlotNote>("BotCorePlot");
                Load();
                _end = AccessTools.Field(typeof(Interactor), "syncEnd");
                _buzz = AccessTools.Field(typeof(Interactor), "syncConfirmationRequest");
                _docker = AccessTools.Field(typeof(PickupDocker), "pickup");
                _request = AccessTools.Field(typeof(PickupDocker), "requestDock");
                _containerDock = AccessTools.Field(typeof(PickupContainer), "dock");
                _allowance = AccessTools.Field(typeof(Interactable), "multipleAllowance");
                Hook(h, typeof(Interactor), "SyncStart", new Type[] { typeof(IPlayer), typeof(AltaStream), typeof(InteractArguments) }, "GrabPrefix", "grabs");
                Hook(h, typeof(Interactor), "SyncStartGrabPoint", new Type[] { typeof(IPlayer), typeof(AltaStream), typeof(GrabPointArguments) }, "GrabPointPrefix", "grab points");
                Hook(h, typeof(PickupDocker), "RequestDock", new Type[] { typeof(IPlayer), typeof(AltaStream), typeof(RequestDockArguments) }, "DockPrefix", "docks");
                Hook(h, typeof(PickupContainer), "NetworkSpawnPouch", new Type[] { typeof(IPlayer), typeof(AltaStream), typeof(RequestPouchArguments) }, "PouchPrefix", "pouch stacks");
                Hook(h, typeof(PickupContainer), "MoveQuantity", new Type[] { typeof(IPlayer), typeof(AltaStream), typeof(uint) }, "MovePrefix", "stack moves");
                log.Msg("Plot item guard: " + _hooks + " of 5 hooks, " + _live.Plots.Count + " plots from " + _file + ", items " + (_live.Items ? "guarded" : "not guarded") + ".");
            }
            catch (Exception e)
            {
                log.Error("The plot item guard could not start: " + e.Message);
            }
        }

        static void Hook(HarmonyLib.Harmony h, Type type, string name, Type[] args, string prefix, string label)
        {
            try
            {
                MethodInfo target = AccessTools.Method(type, name, args);
                if (target == null)
                {
                    _log.Warning("Plot item guard: " + label + " not found, that part is off.");
                    return;
                }
                h.Patch(target, new HarmonyMethod(typeof(PlotGuard).GetMethod(prefix, BindingFlags.NonPublic | BindingFlags.Static)));
                _hooks++;
            }
            catch (Exception e)
            {
                _log.Warning("Plot item guard: " + label + " could not hook in, that part is off: " + e.Message);
            }
        }

        public static string ChunkAt(Vector3 pos)
        {
            int x = Mathf.FloorToInt((pos.x - Origin) / ChunkSize), z = Mathf.FloorToInt((pos.z - Origin) / ChunkSize);
            return x.ToString(CultureInfo.InvariantCulture) + "-" + z.ToString(CultureInfo.InvariantCulture);
        }

        public static string OverworldChunk(Vector3 pos)
        {
            LocationChunk c;
            try { c = LocationChunkHelper.GetBestContaining(pos, null); }
            catch (Exception) { return null; }
            if (!(c is Alta.Chunks.OverworldChunk)) return null;
            return ChunkAt(pos);
        }

        public static Plot PlotAt(Vector3 pos)
        {
            Set s = _live;
            if (s.ByChunk.Count == 0) return null;
            string chunk = OverworldChunk(pos);
            Plot p;
            return chunk != null && s.ByChunk.TryGetValue(chunk, out p) ? p : null;
        }

        public static bool InPlot(Vector3 pos, string plot)
        {
            Plot p = PlotAt(pos);
            return p != null && p.Name == plot;
        }

        public static bool Fences(string plot, string name)
        {
            Set s = _live;
            Plot p;
            if (!s.Enforce || plot == null || !s.Plots.TryGetValue(plot, out p) || p.Mode != "eject") return false;
            return !Allowed(s, p, name);
        }

        public static int Stamp
        {
            get { return _stamp; }
        }

        static string ExitOf(Set s, Plot p)
        {
            if (p != null && !string.IsNullOrEmpty(p.Exit)) return p.Exit;
            if (!string.IsNullOrEmpty(s.Exit)) return s.Exit;
            return "area:RespawnPoint";
        }

        static bool HasGrace(string lower, string plot)
        {
            HashSet<string> g;
            return Grace.TryGetValue(lower, out g) && g.Contains(plot);
        }

        static void ClearGrace(string lower, string plot)
        {
            HashSet<string> g;
            if (!Grace.TryGetValue(lower, out g)) return;
            g.Remove(plot);
            if (g.Count == 0) Grace.Remove(lower);
        }

        static string NameOf(Player p)
        {
            try { return p != null && p.UserInfo != null ? p.UserInfo.Username : null; }
            catch (Exception) { return null; }
        }

        public static void Tick()
        {
            if (!NetworkSceneManager.IsServer || NetworkSceneManager.IsLocalTest || !Mover.Ready) return;
            float now = Time.realtimeSinceStartup;
            if (now < _nextWatch) return;
            _nextWatch = now + WatchEvery;
            Set s = _live;
            if (s.ByChunk.Count == 0 && Watch.Count == 0) return;
            HashSet<Connection> live = new HashSet<Connection>();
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
                string name = NameOf(p);
                if (c == null || pc == null || string.IsNullOrEmpty(name)) continue;
                live.Add(c);
                Vector3 feet = pc.PlayerFeetPosition;
                Plot at = s.ByChunk.Count > 0 ? PlotAt(feet) : null;
                Seen was;
                Watch.TryGetValue(c, out was);
                bool fresh = was == null || !ReferenceEquals(was.Pc, pc);
                string before = fresh ? null : was.Plot;
                string here = at != null ? at.Name : null;
                Watch[c] = new Seen { Plot = here, Pos = feet, At = now, Pc = pc };
                if (before == here) continue;
                string lower = name.ToLowerInvariant();
                if (before != null)
                {
                    ClearGrace(lower, before);
                    Plot left;
                    if (s.Enforce && s.Leave && s.Plots.TryGetValue(before, out left) && left.Mode != "off" && left.Allowed.Contains(lower)
                        && !(at != null && Allowed(s, at, name)) && !Mover.MovedSince(c, was.At - 0.5f) && (feet - was.Pos).magnitude < LeaveStep)
                    {
                        string r = Mover.Move(p, ExitOf(s, left), LeaveHold, "-", "plot " + left.Name, "left the plot");
                        if (r.StartsWith("moved")) _left++;
                        continue;
                    }
                }
                if (at == null || !s.Enforce || at.Mode != "eject" || Allowed(s, at, name) || HasGrace(lower, at.Name) || Mover.Holding(c, at.Name)) continue;
                string res = Mover.Move(p, ExitOf(s, at), EjectHold, at.Name, "plot " + at.Name, "entered the plot");
                if (res.StartsWith("moved")) _fenced++;
                else if (_log != null) _log.Warning("Plot fence: could not move " + name + " out of " + at.Name + ": " + res);
            }
            if (Watch.Count > live.Count)
            {
                List<Connection> gone = new List<Connection>();
                foreach (Connection c in Watch.Keys) if (!live.Contains(c)) gone.Add(c);
                foreach (Connection c in gone) Watch.Remove(c);
            }
        }

        static void GiveGrace(Set s)
        {
            if (s.ByChunk.Count == 0) return;
            foreach (object entry in Player.AllPlayers)
            {
                Player p = entry as Player;
                Connection c;
                Vector3 feet;
                try
                {
                    c = p != null ? p.ConnectionToRemotePlayer : null;
                    if (c == null || p.PlayerController == null) continue;
                    feet = p.PlayerController.PlayerFeetPosition;
                }
                catch (Exception) { continue; }
                string chunk = OverworldChunk(feet);
                Plot at;
                string name = NameOf(p);
                if (name == null || chunk == null || !s.ByChunk.TryGetValue(chunk, out at) || Allowed(s, at, name) || Mover.Holding(c, at.Name)) continue;
                string lower = name.ToLowerInvariant();
                HashSet<string> g;
                if (!Grace.TryGetValue(lower, out g)) Grace[lower] = g = new HashSet<string>();
                g.Add(at.Name);
            }
        }

        public static List<string> LinesFor(string player)
        {
            Set s = _live;
            string who = (player ?? "").Trim().ToLowerInvariant();
            List<string> lines = new List<string>();
            foreach (Plot p in s.Plots.Values)
            {
                string access = p.Owner.ToLowerInvariant() == who ? "mine" : p.Allowed.Contains(who) ? "trusted" : s.Staff.Contains(who) ? "staff" : "-";
                string line = p.Name + "|" + p.Owner + "|" + access + "|" + p.Mode + "|" + Joined(p.Chunks, ",") + "|" + p.Board;
                if (line.Length <= 800) lines.Add(line);
            }
            return lines;
        }

        static bool ItemsAllowed(Set s, Plot p, IPlayer player, string name)
        {
            string who = (name ?? "").Trim().ToLowerInvariant();
            if (who.Length > 0 && p.Allowed.Contains(who)) return true;
            if (s.Bypass.Count == 0) return false;
            Connection c;
            try { c = player != null ? player.ConnectionToRemotePlayer : null; }
            catch (Exception) { return false; }
            foreach (string r in TabletHost.Roles(c)) if (s.Bypass.Contains(r)) return true;
            return false;
        }

        static bool Allowed(Set s, Plot p, string name)
        {
            string who = (name ?? "").Trim().ToLowerInvariant();
            return who.Length > 0 && (p.Allowed.Contains(who) || s.Staff.Contains(who));
        }

        static bool Watching
        {
            get { return NetworkSceneManager.IsServer && !NetworkSceneManager.IsLocalTest && _live.Enforce && _live.Items && _live.ByChunk.Count > 0; }
        }

        static string Sender(IPlayer player)
        {
            try
            {
                Connection c = player != null ? player.ConnectionToRemotePlayer : null;
                return c != null && c.UserInfo != null ? c.UserInfo.Username : null;
            }
            catch (Exception) { return null; }
        }

        static bool Refuse(IPlayer player, Component taken, string how)
        {
            if (taken == null || OnBody(taken)) return false;
            Vector3 at = taken.transform.position;
            Plot p = PlotAt(at);
            if (p == null || p.Mode == "off" || !p.Items) return false;
            Set s = _live;
            string who = Sender(player);
            if (who == null || ItemsAllowed(s, p, player, who)) return false;
            _refused++;
            string what = Name(taken);
            string key = who.ToLowerInvariant() + "|" + p.Name;
            float now = Time.realtimeSinceStartup, until;
            if (QuietUntil.TryGetValue(key, out until) && now < until) return true;
            QuietUntil[key] = now + Quiet;
            string line = DateTime.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " put back " + what + " for " + who + " (" + how + ") in plot " + p.Name + " at " + Mover.V(at);
            lock (Recent)
            {
                Recent.Add(line);
                if (Recent.Count > 12) Recent.RemoveAt(0);
            }
            _log.Msg("Plot item guard: " + line);
            PlotNote n = new PlotNote { Player = who, Plot = p.Name, What = what, How = how, At = Mover.V(at) };
            try { if (_event != null && _event.HasListeners) _event.Invoke(delegate { return n; }); }
            catch (Exception) { }
            return true;
        }

        static Component Taken(Component target)
        {
            if (target == null) return null;
            Pickup p = target as Pickup;
            if (p != null) return p;
            PickupDock d = target as PickupDock;
            if (d != null) return d.DockedPickup;
            PickupContainer c = target as PickupContainer;
            if (c != null) return c;
            return null;
        }

        static bool OnBody(Component start)
        {
            HashSet<Component> seen = new HashSet<Component>();
            Stack<Component> todo = new Stack<Component>();
            todo.Push(start);
            while (todo.Count > 0 && seen.Count < MaxWalk)
            {
                Component c = todo.Pop();
                if (c == null || !seen.Add(c)) continue;
                PickupDock dock = c as PickupDock;
                if (dock != null)
                {
                    if (dock.GetComponentInParent<PlayerController>() != null || Worn(dock)) return true;
                    if (dock.transform.parent != null) todo.Push(dock.transform.parent.GetComponentInParent<Pickup>());
                    continue;
                }
                Pickup p = c as Pickup;
                if (p != null)
                {
                    if (!Shared(p))
                        foreach (Interactor i in p.Interactors)
                            if (i != null && i.Controller != null && i.Controller.PlayerController != null) return true;
                    todo.Push(p.Dock);
                    if (p.transform.parent != null) todo.Push(p.transform.parent.GetComponentInParent<Pickup>());
                    foreach (Joint j in p.GetComponentsInChildren<Joint>(true))
                        if (j != null && j.connectedBody != null) todo.Push(j.connectedBody.GetComponentInParent<Pickup>());
                    continue;
                }
                PickupContainer pc = c as PickupContainer;
                if (pc != null)
                {
                    todo.Push(pc.Pickup);
                    todo.Push(DockOf(pc));
                    todo.Push(pc.GetComponentInParent<Pickup>());
                    continue;
                }
                todo.Push(c.GetComponentInParent<Pickup>());
            }
            return false;
        }

        static bool Shared(Pickup p)
        {
            if (_allowance == null) return false;
            try
            {
                MultipleInteractionAllowance a = (MultipleInteractionAllowance)_allowance.GetValue(p);
                return a.ContainsAny(MultipleInteractionAllowance.MultiplePlayers);
            }
            catch (Exception) { return false; }
        }

        static bool Worn(PickupDock dock)
        {
            foreach (object entry in Player.AllPlayers)
            {
                Player ip = entry as Player;
                PlayerCharacter ch = ip != null ? ip.PlayerController as PlayerCharacter : null;
                if (ch == null) continue;
                if (Holds(ch.BeltDocks, dock) || Holds(ch.BackDocks, dock)) return true;
            }
            return false;
        }

        static bool Holds(PickupDockGroup group, PickupDock dock)
        {
            if (group == null) return false;
            foreach (PickupDock d in group) if (ReferenceEquals(d, dock)) return true;
            return false;
        }

        static PickupDock DockOf(PickupContainer c)
        {
            return _containerDock != null ? _containerDock.GetValue(c) as PickupDock : null;
        }

        static string Name(Component c)
        {
            NetworkEntity e = c != null ? c.GetComponentInParent<NetworkEntity>() : null;
            string n = (e != null ? e.name : c != null ? c.name : null) ?? "something";
            int clone = n.IndexOf("(Clone)", StringComparison.Ordinal);
            if (clone > 0) n = n.Substring(0, clone);
            n = n.Trim();
            return e != null ? n + " #" + e.Identifier.ToString(CultureInfo.InvariantCulture) : n;
        }

        static AltaStream Copy(AltaStream stream)
        {
            try { return stream.Clone() as AltaStream; }
            catch (Exception) { return null; }
        }

        static void Done(AltaStream copy)
        {
            IDisposable d = copy as IDisposable;
            if (d != null) d.Dispose();
        }

        static void Fail(Exception e)
        {
            if (_failed) return;
            _failed = true;
            _log.Error("A plot item guard check failed, letting it through: " + e);
        }

        static bool Sent(Controller hand, IPlayer player)
        {
            PlayerController pc = hand != null ? hand.PlayerController : null;
            return pc != null && ReferenceEquals(pc.NetworkPlayer, player);
        }

        static Component Target(Interactor interactor, uint id, out NetworkEntity entity)
        {
            entity = null;
            NetworkEntity me = interactor != null ? interactor.Entity : null;
            if (me == null || me.Scene == null) return null;
            entity = me.Scene.GetEntity(id);
            return entity != null ? entity.CommonInteractable : null;
        }

        static void Drop(Interactor interactor, IPlayer player, NetworkEntity target)
        {
            if (interactor == null || interactor.Entity == null || target == null) return;
            MethodSyncStruct<InteractArguments> end = _end != null ? _end.GetValue(interactor) as MethodSyncStruct<InteractArguments> : null;
            if (end != null)
            {
                end.SendToPlayer(player, new InteractArguments(interactor.Entity, target, Vector3.zero, Vector3.zero, true));
                PickupDock dock = target.CommonInteractable as PickupDock;
                Pickup docked = dock != null ? dock.DockedPickup : null;
                if (docked != null && docked.Entity != null) end.SendToPlayer(player, new InteractArguments(interactor.Entity, docked.Entity, Vector3.zero, Vector3.zero, true));
            }
            MethodSync buzz = _buzz != null ? _buzz.GetValue(interactor) as MethodSync : null;
            if (buzz != null) buzz.SendToPlayer(player);
        }

        static bool GrabPrefix(Interactor __instance, IPlayer player, AltaStream stream, InteractArguments args)
        {
            if (stream == null || stream.IsWriting || !Watching) return true;
            try
            {
                InteractArguments peek = args;
                AltaStream copy = Copy(stream);
                if (copy == null) return true;
                try { peek.Serialize(player, copy); }
                catch (Exception) { return true; }
                finally { Done(copy); }
                if (!Sent(__instance.Controller, player)) return true;
                NetworkEntity entity;
                Component target = Target(__instance, peek.Target, out entity);
                if (!Refuse(player, Taken(target), "grab")) return true;
                Drop(__instance, player, entity);
                return false;
            }
            catch (Exception e)
            {
                Fail(e);
                return true;
            }
        }

        static bool GrabPointPrefix(Interactor __instance, IPlayer player, AltaStream stream, GrabPointArguments args)
        {
            if (stream == null || stream.IsWriting || !Watching) return true;
            try
            {
                GrabPointArguments peek = args;
                AltaStream copy = Copy(stream);
                if (copy == null) return true;
                try { peek.Serialize(copy); }
                catch (Exception) { return true; }
                finally { Done(copy); }
                if (!Sent(__instance.Controller, player)) return true;
                NetworkEntity entity;
                Component target = Target(__instance, peek.Target, out entity);
                if (!Refuse(player, Taken(target), "grab")) return true;
                Drop(__instance, player, entity);
                return false;
            }
            catch (Exception e)
            {
                Fail(e);
                return true;
            }
        }

        static bool DockPrefix(PickupDocker __instance, IPlayer player, AltaStream stream, RequestDockArguments request)
        {
            if (stream == null || stream.IsWriting || player == null || !Watching) return true;
            try
            {
                Pickup pickup = _docker != null ? _docker.GetValue(__instance) as Pickup : null;
                if (pickup == null) return true;
                if (!Refuse(player, pickup, "dock")) return true;
                MethodSyncStruct<RequestDockArguments> sync = _request != null ? _request.GetValue(__instance) as MethodSyncStruct<RequestDockArguments> : null;
                if (sync != null)
                {
                    PickupDock dock = __instance.CurrentDock;
                    bool docked = dock != null;
                    sync.SendToPlayer(player, new RequestDockArguments(null, dock, docked, docked && ReferenceEquals(dock.DockedPickup, pickup), false));
                }
                return false;
            }
            catch (Exception e)
            {
                Fail(e);
                return true;
            }
        }

        static bool PouchPrefix(PickupContainer __instance, IPlayer player, AltaStream stream, RequestPouchArguments args)
        {
            if (stream == null || stream.IsWriting || player == null || !Watching) return true;
            try
            {
                if (!Refuse(player, __instance, "stack")) return true;
                PickupDock dock = DockOf(__instance);
                if (dock != null && dock.SyncQuantity != null) dock.SyncQuantity.SendToPlayer(player);
                return false;
            }
            catch (Exception e)
            {
                Fail(e);
                return true;
            }
        }

        static bool MovePrefix(PickupContainer __instance, IPlayer player, AltaStream stream, uint otherDockIdentifier)
        {
            if (stream == null || stream.IsWriting || player == null || !Watching) return true;
            try
            {
                if (!Refuse(player, __instance, "stack")) return true;
                uint id = otherDockIdentifier;
                AltaStream copy = Copy(stream);
                if (copy != null)
                {
                    try { copy.SerializeEntityIdentifier(ref id); }
                    catch (Exception) { }
                    finally { Done(copy); }
                }
                NetworkEntity e = __instance.Entity != null && __instance.Entity.Scene != null ? __instance.Entity.Scene.GetEntity(id) : null;
                PickupDock into = e != null ? e.GetComponent<PickupDock>() : null;
                if (into != null && into.SyncQuantity != null) into.SyncQuantity.SendToPlayer(player);
                PickupDock from = DockOf(__instance);
                if (from != null && from.SyncQuantity != null) from.SyncQuantity.SendToPlayer(player);
                return false;
            }
            catch (Exception e)
            {
                Fail(e);
                return true;
            }
        }

        public static string Begin()
        {
            _pending = new Set();
            return "plot list started";
        }

        public static string Add(string name, string mode, string chunks, string names, string items = "on", string exit = "-", string board = "-", string owner = "-")
        {
            if (_pending == null) return "error start with botcore plot begin";
            string key = (name ?? "").Trim().ToLowerInvariant();
            if (key.Length == 0 || key.Length > 60) return "error a plot needs a name";
            string m = (mode ?? "").Trim().ToLowerInvariant();
            if (m != "eject" && m != "warn" && m != "off") return "error mode is eject, warn or off";
            Plot p = new Plot { Name = key, Mode = m, Items = (items ?? "on").Trim().ToLowerInvariant() != "off" };
            string ex = (exit ?? "").Trim();
            if (ex.Length > 0 && ex != "-")
            {
                if (ex.Length > 80 || ex.IndexOf('|') >= 0) return "error bad exit " + ex;
                p.Exit = ex;
            }
            string bd = (board ?? "").Trim();
            if (bd.Length > 0 && bd != "-" && bd.Length <= 80 && bd.IndexOf('|') < 0) p.Board = bd;
            string ow = (owner ?? "").Trim();
            if (ow.Length > 0 && ow.Length <= 40 && ow.IndexOf('|') < 0) p.Owner = ow;
            foreach (string c in Split(chunks, ','))
            {
                int dash = c.IndexOf('-'), a, b;
                if (dash <= 0 || !int.TryParse(c.Substring(0, dash), NumberStyles.Integer, CultureInfo.InvariantCulture, out a) || !int.TryParse(c.Substring(dash + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out b)) return "error " + c + " is not a chunk";
                p.Chunks.Add(c);
            }
            foreach (string n in Split(names, '|')) p.Allowed.Add(n.ToLowerInvariant());
            _pending.Plots[key] = p;
            foreach (string c in p.Chunks) _pending.ByChunk[c] = p;
            return "plot " + key + " " + m + " chunks " + p.Chunks.Count + " names " + p.Allowed.Count;
        }

        public static string Staff(string names)
        {
            if (_pending == null) return "error start with botcore plot begin";
            foreach (string n in Split(names, '|')) _pending.Staff.Add(n.ToLowerInvariant());
            return "staff " + _pending.Staff.Count;
        }

        public static string Rules(string enforce, string items, string leave = "off", string exit = "-", string bypass = "owner")
        {
            if (_pending == null) return "error start with botcore plot begin";
            _pending.Enforce = (enforce ?? "on").Trim().ToLowerInvariant() != "off";
            _pending.Items = (items ?? "on").Trim().ToLowerInvariant() != "off";
            _pending.Leave = (leave ?? "off").Trim().ToLowerInvariant() == "on";
            string ex = (exit ?? "").Trim();
            _pending.Exit = ex.Length > 0 && ex != "-" && ex.Length <= 80 && ex.IndexOf('|') < 0 ? ex : null;
            _pending.Bypass.Clear();
            foreach (string r in Split(bypass, '|')) _pending.Bypass.Add(r.ToLowerInvariant());
            return "rules enforce " + (_pending.Enforce ? "on" : "off") + " items " + (_pending.Items ? "on" : "off") + " leave " + (_pending.Leave ? "on" : "off") + " exit " + (_pending.Exit ?? "-") + " bypass " + Joined(_pending.Bypass, "|");
        }

        public static string Commit()
        {
            if (_pending == null) return "error start with botcore plot begin";
            Set next = _pending;
            _pending = null;
            GiveGrace(next);
            _live = next;
            _stamp++;
            string saved = Save();
            return "plots " + _live.Plots.Count + " chunks " + _live.ByChunk.Count + " staff " + _live.Staff.Count + " enforce " + (_live.Enforce ? "on" : "off") + " items " + (_live.Items ? "on" : "off") + " leave " + (_live.Leave ? "on" : "off") + saved;
        }

        static IEnumerable<string> Split(string text, char sep)
        {
            if (string.IsNullOrEmpty(text) || text.Trim() == "-") yield break;
            foreach (string part in text.Split(sep))
            {
                string t = part.Trim();
                if (t.Length > 0 && t.Length <= 64) yield return t;
            }
        }

        static string Save()
        {
            try
            {
                StringBuilder b = new StringBuilder();
                b.Append("# Plots the ATT Admin Bot keeps on this server. The bot writes this file; it is read when the server starts.\r\n");
                b.Append("rules\t").Append(_live.Enforce ? "on" : "off").Append("\t").Append(_live.Items ? "on" : "off").Append("\t").Append(_live.Leave ? "on" : "off").Append("\t").Append(_live.Exit ?? "-").Append("\t").Append(Joined(_live.Bypass, "|")).Append("\r\n");
                b.Append("staff\t").Append(Joined(_live.Staff, "|")).Append("\r\n");
                foreach (Plot p in _live.Plots.Values)
                    b.Append("plot\t").Append(p.Name).Append("\t").Append(p.Mode).Append("\t").Append(Joined(p.Chunks, ",")).Append("\t").Append(Joined(p.Allowed, "|"))
                        .Append("\t").Append(p.Items ? "on" : "off").Append("\t").Append(p.Exit ?? "-").Append("\t").Append(p.Board).Append("\t").Append(p.Owner).Append("\r\n");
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

        static string Joined(IEnumerable<string> items, string sep)
        {
            List<string> l = new List<string>(items);
            return l.Count == 0 ? "-" : string.Join(sep, l.ToArray());
        }

        static void Load()
        {
            if (!File.Exists(_file)) return;
            Begin();
            foreach (string raw in File.ReadAllLines(_file))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split('\t');
                if (f[0] == "rules" && f.Length >= 6) Rules(f[1], f[2], f[3], f[4], f[5]);
                else if (f[0] == "rules" && f.Length >= 3) Rules(f[1], f[2]);
                else if (f[0] == "staff" && f.Length >= 2) Staff(f[1]);
                else if (f[0] == "plot" && f.Length >= 9) Add(f[1], f[2], f[3], f[4], f[5], f[6], f[7], f[8]);
                else if (f[0] == "plot" && f.Length >= 5) Add(f[1], f[2], f[3], f[4]);
            }
            _live = _pending;
            _pending = null;
            _stamp++;
        }

        public static string Show(string at)
        {
            Set s = _live;
            StringBuilder b = new StringBuilder();
            b.Append("plots ").Append(s.Plots.Count).Append(" chunks ").Append(s.ByChunk.Count).Append(" staff ").Append(s.Staff.Count)
                .Append(" enforce ").Append(s.Enforce ? "on" : "off").Append(" items ").Append(s.Items ? "on" : "off").Append(" leave ").Append(s.Leave ? "on" : "off")
                .Append(" exit ").Append(s.Exit ?? "-").Append(" bypass ").Append(Joined(s.Bypass, "|")).Append(" hooks ").Append(_hooks).Append(" put back ").Append(_refused)
                .Append(" fenced ").Append(_fenced).Append(" left ").Append(_left).Append(" grace ").Append(Grace.Count);
            Vector3 v;
            if (!string.IsNullOrEmpty(at) && at != "-" && RoomGuard.Parse(at, out v))
            {
                Plot p = PlotAt(v);
                b.Append("\nat ").Append(Mover.V(v)).Append(" chunk ").Append(OverworldChunk(v) ?? "none").Append(" plot ").Append(p != null ? p.Name : "-");
            }
            lock (Recent) foreach (string r in Recent) b.Append("\n").Append(r);
            return b.ToString();
        }

        public static string Where(Player player)
        {
            if (player == null) return "error no such player online";
            PlayerController pc = player.PlayerController;
            if (pc == null) return "error that player is not spawned";
            Vector3 feet = pc.PlayerFeetPosition;
            string game = "-";
            try
            {
                LocationChunk c = LocationChunkHelper.GetBestContaining(feet, null);
                if (c != null) game = c.name + (c is Alta.Chunks.OverworldChunk ? " overworld" : " not overworld");
            }
            catch (Exception) { }
            Plot p = PlotAt(feet);
            return "at " + Mover.V(feet) + " chunk " + (OverworldChunk(feet) ?? "none") + " game " + game + " plot " + (p != null ? p.Name : "-");
        }
    }

    public static partial class BotCoreCommands
    {
        [Module("plot", "Plots the bot keeps: the server puts back what others take from them")]
        public static class PlotCommands
        {
            [Command("begin", "Start a new plot list; the old one stays until commit")]
            public static string Begin()
            {
                return PlotGuard.Begin();
            }

            [Command("add", "Add a plot to the new list: name, eject warn or off, chunks like 21-34,22-34, names allowed like a|b, items on or off, exit, board x,y,z@yaw, owner")]
            public static string Add(string name, string mode, string chunks, string names = "-", string items = "on", string exit = "-", string board = "-", string owner = "-")
            {
                return PlotGuard.Add(name, mode, chunks, names, items, exit, board, owner);
            }

            [Command("staff", "Names allowed in every plot, like a|b")]
            public static string Staff(string names)
            {
                return PlotGuard.Staff(names);
            }

            [Command("rules", "Plot protection on or off, putting items back on or off, sending players who walk out to the exit, the default exit, game roles that may take items")]
            public static string Rules(string enforce, string items, string leave = "off", string exit = "-", string bypass = "owner")
            {
                return PlotGuard.Rules(enforce, items, leave, exit, bypass);
            }

            [Command("commit", "Use the new list from now on")]
            public static string Commit()
            {
                return PlotGuard.Commit();
            }

            [Command("show", "The plot list in use and the last items put back, or which plot holds x,y,z")]
            public static string Show(string at = "-")
            {
                return PlotGuard.Show(at);
            }

            [Command("where", "The chunk and plot under a player's feet")]
            public static string Where(Player player)
            {
                return PlotGuard.Where(player);
            }
        }
    }
}
