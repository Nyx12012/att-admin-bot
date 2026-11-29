using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MelonLoader.Utils;

namespace BotCore.Client
{
    internal static class Prefs
    {
        internal static bool Handles = true, Compass = true, OwnAxes, Snap, Pinned, Buzz = true, FistPress;
        internal static float Step = 0.5f, Angle = 45f;
        internal static string Room = "";
        internal static string Theme = "night", Accent = "gold", Bright = "normal", TabletInk = "ice", Floor = "navy", Walls = "navy", VoidPaint = "navy";
        internal static int BoardSize = 1, MapSize = 1;
        internal static readonly List<string> Hidden = new List<string>();
        internal static readonly Dictionary<string, string> Layout = new Dictionary<string, string>();
        static bool _loaded;

        static string FilePath
        {
            get { return Path.Combine(Path.Combine(MelonEnvironment.UserDataDirectory, "BotCore.Client"), "settings.txt"); }
        }

        internal static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                string path = FilePath;
                if (!File.Exists(path))
                {
                    Look.Apply();
                    return;
                }
                foreach (string raw in File.ReadAllLines(path))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0 || raw.TrimStart().StartsWith("#")) continue;
                    Set(raw.Substring(0, eq).Trim().ToLowerInvariant(), raw.Substring(eq + 1).Trim().ToLowerInvariant());
                }
                Mod.Ev("settings-load", Line());
            }
            catch (Exception e) { Mod.Warn("prefs", "The settings file could not be read, defaults are used: " + e.Message); }
            Look.Apply();
        }

        static void Set(string key, string v)
        {
            float f;
            switch (key)
            {
                case "handles": Handles = v != "off"; break;
                case "buttons": Compass = v != "look"; break;
                case "handle axes": OwnAxes = v == "own"; break;
                case "snap": Snap = v == "on"; break;
                case "menu": Pinned = v == "pinned"; break;
                case "buzz": Buzz = v != "off"; break;
                case "fist presses": FistPress = v == "yes"; break;
                case "room": Room = v; break;
                case "theme": Theme = v; break;
                case "accent": Accent = v; break;
                case "brightness": Bright = v; break;
                case "tablet text": TabletInk = v; break;
                case "floor": Floor = v; break;
                case "walls": Walls = v; break;
                case "void": VoidPaint = v; break;
                case "board size":
                    if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f))
                        for (int i = 0; i < Look.BoardSizes.Length; i++) if (Math.Abs(Look.BoardSizes[i] - f) < 0.01f) BoardSize = i;
                    break;
                case "map screen":
                    {
                        int i = Array.IndexOf(Look.MapSizeNames, v);
                        if (i >= 0) MapSize = i;
                    }
                    break;
                case "hidden boards":
                    Hidden.Clear();
                    foreach (string part in v.Split(','))
                    {
                        string a = part.Trim();
                        if (a.Length > 0 && a.Length <= 16 && !Hidden.Contains(a)) Hidden.Add(a);
                    }
                    break;
                default:
                    if (key.StartsWith("board ") && key.Length > 6 && key.Length <= 22) Layout[key.Substring(6).Trim()] = v;
                    break;
                case "step":
                    if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= 0.005f && f <= 10f) Step = f;
                    break;
                case "angle":
                    if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= 0.5f && f <= 180f) Angle = f;
                    break;
            }
        }

        internal static void Save()
        {
            try
            {
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                StringBuilder b = new StringBuilder();
                b.Append("# BotCore.Client settings. The Settings page on the bot tablet writes this file.\n");
                b.Append("handles = ").Append(Handles ? "on" : "off").Append('\n');
                b.Append("buttons = ").Append(Compass ? "compass" : "look").Append('\n');
                b.Append("handle axes = ").Append(OwnAxes ? "own" : "world").Append('\n');
                b.Append("snap = ").Append(Snap ? "on" : "off").Append('\n');
                b.Append("menu = ").Append(Pinned ? "pinned" : "tablet").Append('\n');
                b.Append("buzz = ").Append(Buzz ? "on" : "off").Append('\n');
                b.Append("fist presses = ").Append(FistPress ? "yes" : "no").Append('\n');
                b.Append("step = ").Append(Step.ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
                b.Append("angle = ").Append(Angle.ToString("0.#", CultureInfo.InvariantCulture)).Append('\n');
                if (Room.Length > 0) b.Append("room = ").Append(Room).Append('\n');
                b.Append("theme = ").Append(Theme).Append('\n');
                b.Append("accent = ").Append(Accent).Append('\n');
                b.Append("brightness = ").Append(Bright).Append('\n');
                b.Append("tablet text = ").Append(TabletInk).Append('\n');
                b.Append("floor = ").Append(Floor).Append('\n');
                b.Append("walls = ").Append(Walls).Append('\n');
                b.Append("void = ").Append(VoidPaint).Append('\n');
                b.Append("board size = ").Append(Look.BoardSizes[Math.Max(0, Math.Min(BoardSize, Look.BoardSizes.Length - 1))].ToString("0.0", CultureInfo.InvariantCulture)).Append('\n');
                b.Append("map screen = ").Append(Look.MapSizeNames[Math.Max(0, Math.Min(MapSize, Look.MapSizeNames.Length - 1))]).Append('\n');
                if (Hidden.Count > 0) b.Append("hidden boards = ").Append(string.Join(", ", Hidden.ToArray())).Append('\n');
                foreach (KeyValuePair<string, string> kv in Layout) b.Append("board ").Append(kv.Key).Append(" = ").Append(kv.Value).Append('\n');
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, b.ToString());
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e) { Mod.Warn("prefs-save", "The settings could not be saved: " + e.Message); }
        }

        internal static void Defaults()
        {
            Handles = true;
            Compass = true;
            OwnAxes = false;
            Snap = false;
            Pinned = false;
            Buzz = true;
            FistPress = false;
            Step = 0.5f;
            Angle = 45f;
        }

        internal static void LookDefaults()
        {
            Theme = "night";
            Accent = "gold";
            Bright = "normal";
            TabletInk = "ice";
        }

        internal static void RoomDefaults()
        {
            Floor = "navy";
            Walls = "navy";
            VoidPaint = "navy";
            BoardSize = 1;
            MapSize = 1;
        }

        internal static string Line()
        {
            return "handles=" + (Handles ? 1 : 0) + " buttons=" + (Compass ? "compass" : "look") + " axes=" + (OwnAxes ? "own" : "world") + " snap=" + (Snap ? 1 : 0)
                + " menu=" + (Pinned ? "pinned" : "tablet") + " buzz=" + (Buzz ? 1 : 0) + " fist=" + (FistPress ? 1 : 0)
                + " step=" + Step.ToString("0.###", CultureInfo.InvariantCulture) + " angle=" + Angle.ToString("0.#", CultureInfo.InvariantCulture);
        }
    }

    internal static class Hands
    {
        internal const float Closed = 0.5f;
        internal const float Curled = 0.5f;

        internal static Controller Of(PlayerController pc, int hand)
        {
            if (pc == null) return null;
            try { return hand == 0 ? pc.LeftController : pc.RightController; }
            catch (Exception) { return null; }
        }

        internal static float Grip(Controller c)
        {
            if (c == null) return 0f;
            try
            {
                PlayerInput pi = c.PlayerInput;
                ControllerInput ci = pi == null ? null : pi.RawInput;
                if (ci == null) return 0f;
                float g = ci.GrabAxis;
                if (ci.HasSkeleton)
                {
                    var s = ci.Skeleton;
                    if (s != null && s.Length > 1 && s[1] >= 0.75f) g = Math.Max(g, s[1]);
                }
                return g;
            }
            catch (Exception) { return 0f; }
        }

        internal static float Index(Controller c)
        {
            if (c == null) return 0f;
            try
            {
                PlayerInput pi = c.PlayerInput;
                ControllerInput ci = pi == null ? null : pi.RawInput;
                if (ci == null) return 0f;
                float x = ci.SecondaryAxis;
                if (ci.HasSkeleton)
                {
                    var s = ci.Skeleton;
                    if (s != null && s.Length > 1) x = Math.Max(x, s[1]);
                }
                return x;
            }
            catch (Exception) { return 0f; }
        }

        internal static bool Holding(Controller c)
        {
            if (c == null) return false;
            try { return c.Interactor != null && c.Interactor.IsInteracting; }
            catch (Exception) { return false; }
        }

        internal static bool CanPress(PlayerController pc, int hand)
        {
            Controller c = Of(pc, hand);
            if (c == null) return true;
            if (Holding(c)) return false;
            return Prefs.FistPress || Index(c) < Curled;
        }

        internal static Vector3Box Palm(Controller c)
        {
            Vector3Box b = new Vector3Box();
            if (c == null) return b;
            try
            {
                UnityEngine.Transform t = c.GripPoint != null ? c.GripPoint : c.transform;
                b.Value = t.position;
                b.Ok = true;
            }
            catch (Exception) { }
            return b;
        }

        internal static void Buzz(PlayerController pc, int hand)
        {
            if (!Prefs.Buzz) return;
            try
            {
                Controller c = Of(pc, hand);
                if (c != null) c.TriggerHaptic(0.35f, 0.05f, 80f);
            }
            catch (Exception) { }
        }
    }

    internal struct Vector3Box
    {
        internal UnityEngine.Vector3 Value;
        internal bool Ok;
    }
}
