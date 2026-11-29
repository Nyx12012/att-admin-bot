using System;
using UnityEngine;

namespace BotCore.Client
{
    internal static class Look
    {
        internal static readonly string[] Themes = new string[] { "night", "slate", "forest", "ember", "ocean", "plum" };
        internal static readonly string[] ThemeNames = new string[] { "Night", "Slate", "Forest", "Ember", "Ocean", "Plum" };
        static readonly Color[] Tones = new Color[] { new Color(0f, 0f, 0f, 0f), new Color(1f, 1f, 1f), new Color(0.78f, 1.12f, 0.84f), new Color(1.28f, 0.95f, 0.72f), new Color(0.7f, 1.04f, 1.18f), new Color(1.12f, 0.82f, 1.16f) };

        internal static readonly string[] Accents = new string[] { "gold", "blue", "green", "pink", "white", "orange" };
        internal static readonly string[] AccentNames = new string[] { "Gold", "Blue", "Green", "Pink", "White", "Orange" };
        static readonly Color[] AccentColours = new Color[] { new Color(1f, 0.78f, 0.25f), new Color(0.42f, 0.68f, 1f), new Color(0.45f, 0.95f, 0.5f), new Color(1f, 0.5f, 0.78f), new Color(0.95f, 0.95f, 0.97f), new Color(1f, 0.58f, 0.22f) };

        internal static readonly string[] Brightness = new string[] { "darker", "normal", "brighter" };
        internal static readonly string[] BrightnessNames = new string[] { "Darker", "Normal", "Brighter" };
        static readonly float[] BrightnessScale = new float[] { 0.7f, 1f, 1.45f };

        internal static readonly string[] Inks = new string[] { "ice", "white", "warm", "green", "pink" };
        internal static readonly string[] InkNames = new string[] { "Ice", "White", "Warm", "Green", "Pink" };
        static readonly Color[] BodyInks = new Color[] { new Color(0.87f, 0.94f, 1f), new Color(1f, 1f, 1f), new Color(1f, 0.93f, 0.8f), new Color(0.78f, 1f, 0.82f), new Color(1f, 0.84f, 0.93f) };
        static readonly Color[] HeadInks = new Color[] { new Color(1f, 0.86f, 0.6f), new Color(1f, 1f, 1f), new Color(1f, 0.78f, 0.45f), new Color(0.6f, 1f, 0.65f), new Color(1f, 0.62f, 0.82f) };

        internal static readonly string[] Paints = new string[] { "navy", "charcoal", "stone", "moss", "wine", "sand" };
        internal static readonly string[] PaintNames = new string[] { "Navy", "Charcoal", "Stone", "Moss", "Wine", "Sand" };
        static readonly Color[] PaintBase = new Color[] { new Color(0.13f, 0.14f, 0.165f), new Color(0.1f, 0.1f, 0.105f), new Color(0.27f, 0.27f, 0.25f), new Color(0.12f, 0.17f, 0.11f), new Color(0.2f, 0.09f, 0.11f), new Color(0.36f, 0.31f, 0.22f) };
        static readonly Color NavyWall = new Color(0.19f, 0.21f, 0.26f);
        static readonly Color NavyVoid = new Color(0.05f, 0.062f, 0.095f);

        internal static readonly float[] BoardSizes = new float[] { 1.2f, 1.4f, 1.7f };
        internal static readonly float[] MapSizes = new float[] { 3f, 3.6f, 4.4f };
        internal static readonly string[] MapSizeNames = new string[] { "small", "medium", "large" };

        static Color[] _faces, _frames, _shines;
        static Color _slate, _panel, _strip, _faceDim, _frameDim, _faceDown;
        static bool _kept;

        internal static Color Floor = PaintBase[0], Walls = NavyWall, Void = NavyVoid;
        internal static Color TabletBody = BodyInks[0], TabletHead = HeadInks[0];
        internal static int Generation;

        internal static int IndexOf(string[] list, string v, int fallback)
        {
            int i = Array.IndexOf(list, (v ?? "").Trim().ToLowerInvariant());
            return i >= 0 ? i : fallback;
        }

        internal static string Next(string[] list, string v)
        {
            int i = IndexOf(list, v, 0);
            return list[(i + 1) % list.Length];
        }

        internal static string NameOf(string[] list, string[] names, string v)
        {
            return names[IndexOf(list, v, 0)];
        }

        static void Keep()
        {
            if (_kept) return;
            _kept = true;
            _faces = (Color[])BigMenu.Faces.Clone();
            _frames = (Color[])BigMenu.Frames.Clone();
            _shines = (Color[])BigMenu.Shines.Clone();
            _slate = BigMenu.Slate;
            _panel = BigMenu.PanelBg;
            _strip = BigMenu.StripC;
            _faceDim = BigMenu.FaceDim;
            _frameDim = BigMenu.FrameDim;
            _faceDown = BigMenu.FaceDown;
        }

        static Color Tone(Color c, int theme, float bright)
        {
            if (theme <= 0) return Clamp(new Color(c.r * bright, c.g * bright, c.b * bright, c.a));
            float l = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            Color t = Tones[theme];
            float tl = 0.2126f * t.r + 0.7152f * t.g + 0.0722f * t.b;
            float k = l * bright / Mathf.Max(0.01f, tl);
            return Clamp(new Color(t.r * k, t.g * k, t.b * k, c.a));
        }

        static Color Clamp(Color c)
        {
            return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), c.a);
        }

        static Color Scale(Color c, float k)
        {
            return Clamp(new Color(c.r * k, c.g * k, c.b * k, c.a));
        }

        internal static void Apply()
        {
            Keep();
            int theme = IndexOf(Themes, Prefs.Theme, 0);
            float bright = BrightnessScale[IndexOf(Brightness, Prefs.Bright, 1)];
            int[] neutral = new int[] { BigMenu.Plain, BigMenu.Field, BigMenu.TileCard, BigMenu.TabRole };
            for (int i = 0; i < _faces.Length; i++)
            {
                bool n = Array.IndexOf(neutral, i) >= 0;
                BigMenu.Faces[i] = n ? Tone(_faces[i], theme, bright) : Scale(_faces[i], bright);
                BigMenu.Frames[i] = n ? Tone(_frames[i], theme, bright) : Scale(_frames[i], Mathf.Min(bright, 1.2f));
                BigMenu.Shines[i] = n ? Tone(_shines[i], theme, bright) : Scale(_shines[i], bright);
            }
            BigMenu.Slate = Tone(_slate, theme, bright);
            BigMenu.PanelBg = Tone(_panel, theme, bright);
            BigMenu.StripC = Tone(_strip, theme, bright);
            BigMenu.FaceDim = Tone(_faceDim, theme, bright);
            BigMenu.FrameDim = Tone(_frameDim, theme, bright);
            BigMenu.FaceDown = Tone(_faceDown, theme, bright);
            Color a = AccentColours[IndexOf(Accents, Prefs.Accent, 0)];
            BigMenu.FramePick = a;
            BigMenu.Gold = Clamp(new Color(a.r * 1.0f + 0.05f, a.g * 1.0f + 0.07f, a.b * 1.0f + 0.1f));
            BigMenu.FaceOn = Scale(a, 0.4f);
            BigMenu.ShineOn = Scale(a, 0.63f);
            int ink = IndexOf(Inks, Prefs.TabletInk, 0);
            TabletBody = BodyInks[ink];
            TabletHead = HeadInks[ink];
            Floor = Paint(Prefs.Floor, 0);
            Walls = Paint(Prefs.Walls, 1);
            Void = Paint(Prefs.VoidPaint, 2);
            Generation++;
        }

        static Color Paint(string v, int part)
        {
            int i = IndexOf(Paints, v, 0);
            if (i == 0) return part == 0 ? PaintBase[0] : part == 1 ? NavyWall : NavyVoid;
            Color b = PaintBase[i];
            return part == 0 ? b : part == 1 ? Clamp(new Color(b.r * 1.45f + 0.02f, b.g * 1.45f + 0.02f, b.b * 1.45f + 0.02f)) : Scale(b, 0.38f);
        }

        internal static float BoardScale
        {
            get { return BoardSizes[Mathf.Clamp(Prefs.BoardSize, 0, BoardSizes.Length - 1)]; }
        }

        internal static float MapScale
        {
            get { return MapSizes[Mathf.Clamp(Prefs.MapSize, 0, MapSizes.Length - 1)]; }
        }

        internal static void Changed(string what)
        {
            Apply();
            Prefs.Save();
            BigMenu.Repaint();
            Room.Repaint();
            Sky.Repaint();
            BotTablet.Dirty();
            Mod.Ev("look", "what=" + what + " " + Line());
        }

        internal static string Line()
        {
            return "theme=" + Themes[IndexOf(Themes, Prefs.Theme, 0)] + " accent=" + Accents[IndexOf(Accents, Prefs.Accent, 0)] + " bright=" + Brightness[IndexOf(Brightness, Prefs.Bright, 1)]
                + " ink=" + Inks[IndexOf(Inks, Prefs.TabletInk, 0)] + " floor=" + Paints[IndexOf(Paints, Prefs.Floor, 0)] + " walls=" + Paints[IndexOf(Paints, Prefs.Walls, 0)]
                + " void=" + Paints[IndexOf(Paints, Prefs.VoidPaint, 0)] + " boards=" + BoardScale.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                + " map=" + MapSizeNames[Mathf.Clamp(Prefs.MapSize, 0, MapSizes.Length - 1)] + " hidden=" + (Prefs.Hidden.Count > 0 ? string.Join("|", Prefs.Hidden.ToArray()) : "-");
        }

        internal static string Rgb(Color c)
        {
            return ((int)(c.r * 255f)).ToString() + "," + ((int)(c.g * 255f)).ToString() + "," + ((int)(c.b * 255f)).ToString();
        }

        internal static string Drive(string arg)
        {
            string[] p = (arg ?? "").Trim().Split(' ');
            string verb = p.Length > 0 ? p[0] : "";
            if (verb == "state")
                return Line() + " slate=" + Rgb(BigMenu.Slate) + " panel=" + Rgb(BigMenu.PanelBg) + " face=" + Rgb(BigMenu.Faces[BigMenu.Plain]) + " pick=" + Rgb(BigMenu.FramePick)
                    + " floorc=" + Rgb(Floor) + " wallc=" + Rgb(Walls) + " voidc=" + Rgb(Void) + " inkc=" + Rgb(TabletBody) + " gen=" + Generation;
            return "unknown look " + verb;
        }
    }
}
