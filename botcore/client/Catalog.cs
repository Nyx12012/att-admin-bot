using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Alta.Networking;
using UnityEngine;

namespace BotCore.Client
{
    internal sealed class Thing
    {
        internal uint Hash;
        internal string Name;
        internal string Key;
        internal bool Item;
        internal bool Material;
    }

    internal static class Catalog
    {
        static List<Thing> _all;
        static int _items;

        internal static int Count
        {
            get { return _all == null ? 0 : _all.Count; }
        }

        internal static int Items
        {
            get { return _items; }
        }

        internal static string Squash(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (s ?? "").ToLowerInvariant())
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) sb.Append(c);
            return sb.ToString();
        }

        internal static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "?";
            s = s.Replace("(Clone)", "").Replace('_', ' ').Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s.Length > 0 ? s : "?";
        }

        internal static bool Hidden(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("spawner") && !n.Contains("attachment")) return true;
            return n.Contains("manager") || n == "player template" || n == "playerinarealogic";
        }

        internal static bool Load()
        {
            if (_all != null) return _all.Count > 0;
            Stopwatch sw = Stopwatch.StartNew();
            List<Thing> list = new List<Thing>();
            int items = 0;
            try
            {
                foreach (NetworkPrefab p in PrefabManager.AllPrefabs)
                {
                    try
                    {
                        if (p == null || !p.CanBeSpawnedThroughCommand || p.Hash == 0) continue;
                        Thing t = new Thing();
                        t.Hash = p.Hash;
                        t.Name = Clean(p.name);
                        if (Hidden(t.Name)) continue;
                        t.Key = Squash(t.Name);
                        t.Item = p.GetComponentInChildren<Pickup>(true) != null;
                        t.Material = t.Item && p.GetComponentInChildren<PhysicalMaterialPart>(true) != null;
                        if (t.Item) items++;
                        list.Add(t);
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception e)
            {
                Mod.Log.Warning("The game's prefab list could not be read: " + e.Message);
            }
            list.Sort(delegate(Thing a, Thing b)
            {
                int c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : a.Hash.CompareTo(b.Hash);
            });
            _all = list;
            _items = items;
            Mod.Ev("catalog", "prefabs=" + list.Count + " items=" + items + " ms=" + sw.ElapsedMilliseconds);
            return list.Count > 0;
        }

        internal static List<Thing> Find(string search, bool itemsOnly)
        {
            List<Thing> found = new List<Thing>();
            if (_all == null) return found;
            List<string> words = new List<string>();
            foreach (string w in (search ?? "").Split(' '))
            {
                string s = Squash(w);
                if (s.Length > 0) words.Add(s);
            }
            uint asHash = 0;
            bool digits = words.Count == 1 && uint.TryParse(words[0], out asHash);
            foreach (Thing t in _all)
            {
                if (itemsOnly && !t.Item) continue;
                bool ok = true;
                foreach (string w in words)
                    if (t.Key.IndexOf(w, StringComparison.Ordinal) < 0) { ok = false; break; }
                if (!ok && digits && t.Hash.ToString().StartsWith(words[0])) ok = true;
                if (ok) found.Add(t);
            }
            return found;
        }

        internal static Thing ByHash(uint hash)
        {
            if (_all == null) return null;
            foreach (Thing t in _all) if (t.Hash == hash) return t;
            return null;
        }
    }

    internal static class Icons
    {
        const int Keep = 36;
        const string Resource = "BotCore.Client.icons.pack";

        static bool _tried;
        static byte[] _data;
        static int _blobs;
        static readonly Dictionary<uint, KeyValuePair<int, int>> Index = new Dictionary<uint, KeyValuePair<int, int>>();
        static readonly Dictionary<string, uint> Names = new Dictionary<string, uint>();
        static readonly Dictionary<uint, Texture2D> Cache = new Dictionary<uint, Texture2D>();
        static readonly LinkedList<uint> Order = new LinkedList<uint>();
        static int _decoded;

        internal static int Count
        {
            get { Load(); return Index.Count; }
        }

        internal static int Live
        {
            get { return Cache.Count; }
        }

        internal static int Decoded
        {
            get { return _decoded; }
        }

        internal static void Load()
        {
            if (_tried) return;
            _tried = true;
            try
            {
                using (Stream s = typeof(Icons).Assembly.GetManifestResourceStream(Resource))
                {
                    if (s == null)
                    {
                        Mod.Ev("icons", "pack=none");
                        return;
                    }
                    byte[] all = new byte[s.Length];
                    int read = 0;
                    while (read < all.Length)
                    {
                        int n = s.Read(all, read, all.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    Parse(all);
                }
                Mod.Ev("icons", "pack=" + Index.Count + " names=" + Names.Count + " bytes=" + (_data == null ? 0 : _data.Length));
            }
            catch (Exception e)
            {
                Index.Clear();
                Names.Clear();
                _data = null;
                Mod.Log.Warning("The item pictures could not be read, rows show letters: " + e.Message);
            }
        }

        static void Parse(byte[] all)
        {
            using (BinaryReader r = new BinaryReader(new MemoryStream(all), Encoding.UTF8))
            {
                if (new string(r.ReadChars(4)) != "BCI1") throw new InvalidDataException("not a picture pack");
                int count = r.ReadInt32();
                if (count < 0 || count > 20000) throw new InvalidDataException("bad picture count");
                List<uint> hashes = new List<uint>();
                List<KeyValuePair<int, int>> spans = new List<KeyValuePair<int, int>>();
                for (int i = 0; i < count; i++)
                {
                    hashes.Add(r.ReadUInt32());
                    int off = r.ReadInt32(), len = r.ReadInt32();
                    spans.Add(new KeyValuePair<int, int>(off, len));
                }
                int names = r.ReadInt32();
                if (names < 0 || names > 40000) throw new InvalidDataException("bad name count");
                for (int i = 0; i < names; i++)
                {
                    string key = r.ReadString();
                    uint h = r.ReadUInt32();
                    if (!Names.ContainsKey(key)) Names[key] = h;
                }
                _blobs = (int)r.BaseStream.Position;
                for (int i = 0; i < count; i++)
                {
                    KeyValuePair<int, int> sp = spans[i];
                    if (sp.Key < 0 || sp.Value <= 0 || _blobs + sp.Key + sp.Value > all.Length) continue;
                    Index[hashes[i]] = sp;
                }
                _data = all;
            }
        }

        internal static uint Find(uint hash, string name)
        {
            Load();
            if (_data == null) return 0;
            if (Index.ContainsKey(hash)) return hash;
            uint h;
            if (Names.TryGetValue(Catalog.Squash(name), out h) && Index.ContainsKey(h)) return h;
            return 0;
        }

        internal static Texture2D Get(uint picture)
        {
            if (picture == 0 || _data == null) return null;
            Texture2D tex;
            if (Cache.TryGetValue(picture, out tex) && tex != null)
            {
                Order.Remove(picture);
                Order.AddFirst(picture);
                return tex;
            }
            KeyValuePair<int, int> sp;
            if (!Index.TryGetValue(picture, out sp)) return null;
            byte[] png = new byte[sp.Value];
            Buffer.BlockCopy(_data, _blobs + sp.Key, png, 0, sp.Value);
            tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tex.wrapMode = TextureWrapMode.Clamp;
            if (!ImageConversion.LoadImage(tex, png))
            {
                UnityEngine.Object.Destroy(tex);
                Index.Remove(picture);
                return null;
            }
            tex.name = "BotCore picture " + picture;
            _decoded++;
            Cache[picture] = tex;
            Order.AddFirst(picture);
            while (Order.Count > Keep)
            {
                uint old = Order.Last.Value;
                Order.RemoveLast();
                Texture2D gone;
                if (Cache.TryGetValue(old, out gone) && gone != null) UnityEngine.Object.Destroy(gone);
                Cache.Remove(old);
            }
            return tex;
        }

        internal static void Drop()
        {
            foreach (Texture2D t in Cache.Values) if (t != null) UnityEngine.Object.Destroy(t);
            Cache.Clear();
            Order.Clear();
        }
    }
}
