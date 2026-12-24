using System;
using System.Collections.Generic;
using UnityEngine;

namespace BotCore.Client
{
    internal static class Theme
    {
        internal const string Wood = "planks_m", Stone = "stone_wall_01_m", Cobble = "Cobblestone_01_m", Iron = "MetalPanels_castIron_m";

        static readonly Dictionary<string, Material> Found = new Dictionary<string, Material>();
        static readonly Dictionary<string, Material> Made = new Dictionary<string, Material>();
        static float _lookedAt = -100f;

        static Material Source(string name)
        {
            Material m;
            if (Found.TryGetValue(name, out m) && m != null) return m;
            float now = Time.unscaledTime;
            if (Found.ContainsKey(name) && now - _lookedAt < 30f) return null;
            _lookedAt = now;
            foreach (Material one in Resources.FindObjectsOfTypeAll<Material>())
                if (one != null && !Found.ContainsKey(one.name) && (one.name == Wood || one.name == Stone || one.name == Cobble || one.name == Iron)) Found[one.name] = one;
            if (!Found.ContainsKey(name)) Found[name] = null;
            m = Found[name];
            Mod.Ev("theme-find", "want=" + name + " found=" + (m != null ? 1 : 0));
            return m;
        }

        internal static Material Tiled(string name, float u, float v, Color tint, int queue)
        {
            Material src = Source(name);
            if (src == null) return null;
            string key = name + "|" + u.ToString("0.0") + "|" + v.ToString("0.0") + "|" + Look.Rgb(tint) + "|" + queue;
            Material m;
            if (Made.TryGetValue(key, out m) && m != null) return m;
            try
            {
                m = new Material(src);
                m.name = "BotCore " + name;
                m.hideFlags = HideFlags.DontUnloadUnusedAsset;
                m.mainTextureScale = new Vector2(Mathf.Max(0.1f, u), Mathf.Max(0.1f, v));
                if (m.HasProperty("_Color")) m.color = tint;
                if (queue > 0) m.renderQueue = queue;
                Made[key] = m;
                return m;
            }
            catch (Exception e)
            {
                Mod.Warn("theme-" + name, "The game material " + name + " could not be used: " + e.Message);
                return null;
            }
        }

        internal static Transform Plank(Transform parent, string name, string material, float w, float h, Vector3 at, float tile, Color tint, int queue, Color fallback)
        {
            Material m = Tiled(material, w / tile, h / tile, tint, queue) ?? MenuPaint.Flat(fallback, queue);
            if (m == null) return null;
            return MenuPaint.Quad(parent, name, m, w, h, at);
        }

        internal static Material Board(Color c, float w, float h, int queue)
        {
            float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            Color g = new Color(l * 3.4f, l * 3.4f, l * 3.4f, 1f);
            Color k = new Color(c.r * 3.4f, c.g * 3.4f, c.b * 3.4f, 1f);
            Color t = Color.Lerp(g, k, 0.35f);
            t = new Color(Mathf.Clamp01(t.r), Mathf.Clamp01(t.g), Mathf.Clamp01(t.b), 1f);
            return Tiled(Wood, Mathf.Max(0.5f, w / 0.4f), Mathf.Max(0.5f, h / 0.4f), t, queue) ?? MenuPaint.Flat(c, queue);
        }

        internal static void Frame(Transform parent, float w, float h, float bar, float z, int queue)
        {
            Color iron = new Color(0.16f, 0.15f, 0.14f, 1f);
            Plank(parent, "Iron Top", Iron, w + bar * 2f, bar, new Vector3(0f, h / 2f + bar / 2f, z), 0.5f, Color.white, queue, iron);
            Plank(parent, "Iron Bottom", Iron, w + bar * 2f, bar, new Vector3(0f, -h / 2f - bar / 2f, z), 0.5f, Color.white, queue, iron);
            Plank(parent, "Iron Left", Iron, bar, h, new Vector3(-w / 2f - bar / 2f, 0f, z), 0.5f, Color.white, queue, iron);
            Plank(parent, "Iron Right", Iron, bar, h, new Vector3(w / 2f + bar / 2f, 0f, z), 0.5f, Color.white, queue, iron);
        }

        internal static string Line()
        {
            List<string> l = new List<string>();
            foreach (KeyValuePair<string, Material> kv in Found) l.Add(kv.Key + "=" + (kv.Value != null ? (kv.Value.shader != null ? kv.Value.shader.name.Replace(' ', '_') : "?") : "missing"));
            return "theme " + (l.Count > 0 ? string.Join(" ", l.ToArray()) : "unseen") + " made=" + Made.Count;
        }
    }
}
