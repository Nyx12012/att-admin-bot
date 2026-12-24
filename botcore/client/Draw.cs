using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace BotCore.Client
{
    internal static class MenuPaint
    {
        internal const int QueuePanel = 2995, QueueShadow = 2998, QueueFrame = 3000, QueueFace = 3001, QueuePicture = 3002, QueueShine = 3002, QueueText = 3010;

        static Shader _shader;
        static bool _tried;
        static Material _text;
        static readonly Dictionary<string, Material> Flats = new Dictionary<string, Material>();

        internal static bool Ready
        {
            get
            {
                if (!_tried)
                {
                    _tried = true;
                    _shader = Shader.Find("Sprites/Default");
                    if (_shader == null) Mod.Log.Warning("The Sprites/Default shader is missing, so the bot menu cannot be drawn.");
                }
                return _shader != null;
            }
        }

        internal static Material Make(string name, Color c, int queue)
        {
            Material m = new Material(_shader);
            m.name = name;
            m.color = c;
            m.renderQueue = queue;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return m;
        }

        internal static Material Text
        {
            get
            {
                if (_text == null && Ready) _text = Make("BotCore Menu Text", Color.white, QueueText);
                return _text;
            }
        }

        internal static Material Flat(Color c, int queue)
        {
            if (!Ready) return null;
            string key = (int)(c.r * 255f) + "," + (int)(c.g * 255f) + "," + (int)(c.b * 255f) + "," + (int)(c.a * 255f) + "," + queue;
            Material m;
            if (!Flats.TryGetValue(key, out m) || m == null)
            {
                m = Make("BotCore Menu " + key, c, queue);
                Flats[key] = m;
            }
            return m;
        }

        internal static Transform Quad(Transform parent, string name, Material m, float w, float h, Vector3 at)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Collider col = q.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            q.name = name;
            q.layer = parent.gameObject.layer;
            Transform t = q.transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.identity;
            t.localScale = new Vector3(w, h, 1f);
            MeshRenderer r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }

        internal static void Tint(Transform quad, Color c, int queue)
        {
            if (quad == null) return;
            MeshRenderer r = quad.GetComponent<MeshRenderer>();
            Material m = Flat(c, queue);
            if (r != null && m != null && r.sharedMaterial != m) r.sharedMaterial = m;
        }

        internal static void Darken(GameObject go, Color c)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    Material m = new Material(mats[i]);
                    m.name = "BotCore Menu Slate";
                    m.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    if (m.HasProperty("_Color")) m.color = c;
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                    if (m.renderQueue > 2990) m.renderQueue = 2990;
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }
    }

    internal static class MenuText
    {
        const BindingFlags Fields = BindingFlags.NonPublic | BindingFlags.Instance;
        const string Sample = "The quick brown fox jumps over the lazy dog";

        static readonly FieldInfo IsMultiLine = Field("isMultiLine");
        static readonly FieldInfo IsMerging = Field("isMerging");
        static readonly FieldInfo BestFit = Field("bestFitToWidth");
        static readonly FieldInfo Html = Field("supportsHTMLTags");
        static readonly FieldInfo MaxDistance = Field("maxRenderDistanceSquared");
        static readonly FieldInfo Mat = Field("material");
        static readonly FieldInfo AndroidMat = Field("androidMaterial");

        internal static bool Measured, Failed;
        internal static float UnitH = 0.05f, CharW = 0.025f, Centre;
        internal static int Rebuilds;
        static bool _hooked;

        internal static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            try { Font.textureRebuilt += OnRebuilt; }
            catch (Exception e) { Mod.Warn("font hook", "The menu cannot follow font changes: " + e.Message); }
        }

        static void OnRebuilt(Font f)
        {
            Rebuilds++;
        }

        static GameObject _holder;
        static TextRenderer _probe;
        static int _frames;
        static GameObject _keepHolder;
        static TextRenderer _kept;
        static TextFont _keptFace;

        static FieldInfo Field(string name)
        {
            return typeof(TextRenderer).GetField(name, Fields);
        }

        internal static bool Ready
        {
            get { return IsMultiLine != null && IsMerging != null && BestFit != null && Html != null && MaxDistance != null; }
        }

        internal static TextRenderer Make(TextRenderer donor, Transform staging, Transform parent, string name, TextAlignment align, Quaternion rot)
        {
            GameObject go = UnityEngine.Object.Instantiate(donor.gameObject, staging);
            go.name = name;
            for (int i = go.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
            foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
                if (!(mb is TextRenderer)) UnityEngine.Object.DestroyImmediate(mb);
            foreach (Renderer r in go.GetComponents<Renderer>()) UnityEngine.Object.DestroyImmediate(r);
            foreach (MeshFilter mf in go.GetComponents<MeshFilter>()) UnityEngine.Object.DestroyImmediate(mf);
            foreach (Collider c in go.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            TextRenderer t = go.GetComponent<TextRenderer>();
            Material m = MenuPaint.Text;
            if (m != null && Mat != null && AndroidMat != null)
            {
                Mat.SetValue(t, m);
                AndroidMat.SetValue(t, m);
            }
            IsMultiLine.SetValue(t, false);
            IsMerging.SetValue(t, true);
            BestFit.SetValue(t, false);
            Html.SetValue(t, false);
            MaxDistance.SetValue(t, 0f);
            t.Alignment = align;
            t.Text = "";
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = rot;
            go.transform.localScale = Vector3.one;
            t.SetVisibility(true);
            return t;
        }

        internal static void Glyphs(TextRenderer donor)
        {
            try
            {
                TextFont face = donor == null ? null : donor.Font;
                Font font = face == null ? null : face.LinkedFont;
                if (font == null) return;
                System.Text.StringBuilder all = new System.Text.StringBuilder();
                for (int c = 32; c < 127; c++) all.Append((char)c);
                font.RequestCharactersInTexture(all.ToString());
            }
            catch (Exception e) { Mod.Warn("glyphs", "The menu font could not load its letters: " + e.Message); }
        }

        internal static TextRenderer Kept
        {
            get { return _kept != null && _kept.Font != null ? _kept : null; }
        }

        internal static void Keep(TextRenderer title)
        {
            if (title == null || title.Font == null || !Ready) return;
            if (_kept != null && _keptFace == title.Font) return;
            try
            {
                if (_keepHolder == null)
                {
                    _keepHolder = new GameObject("BotCore Text Donor");
                    _keepHolder.SetActive(false);
                    UnityEngine.Object.DontDestroyOnLoad(_keepHolder);
                }
                if (_kept != null) UnityEngine.Object.Destroy(_kept.gameObject);
                _kept = Make(title, _keepHolder.transform, _keepHolder.transform, "Kept Title", TextAlignment.Left, Quaternion.identity);
                _keptFace = title.Font;
                Mod.Ev("donor-kept", "from=" + title.name);
            }
            catch (Exception e)
            {
                _kept = null;
                Mod.Warn("donor-keep", "The tablet text could not be kept for later: " + e.Message);
            }
        }

        internal static void Forget()
        {
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            _holder = null;
            _probe = null;
            Measured = false;
        }

        internal static void Measure(TextRenderer donor)
        {
            Glyphs(donor);
            if (Measured || _probe != null || donor == null) return;
            _holder = new GameObject("BotCore Menu Metrics");
            _holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(_holder);
            _probe = Make(donor, _holder.transform, _holder.transform, "Probe", TextAlignment.Left, Quaternion.identity);
            _probe.Text = Sample;
            _frames = 0;
        }

        internal static bool Poll()
        {
            if (Measured || _probe == null) return false;
            if (_probe.IsQueued || _probe.CurrentHeight <= 0f)
            {
                if (++_frames < 600) return false;
                Mod.Log.Warning("The menu's sample text never drew, so text sizes are guessed.");
                Failed = true;
                Mod.Ev("text-measured", "guessed=1 queued=" + (_probe.IsQueued ? 1 : 0) + " height=" + _probe.CurrentHeight.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                Failed = false;
                UnitH = _probe.CurrentHeight;
                CharW = _probe.CurrentLineWidthScaled / Sample.Length;
                Centre = _probe.CurrentCenter.y;
                Mod.Ev("text-measured", "line=" + UnitH.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + " char=" + CharW.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + " frames=" + _frames);
            }
            Measured = true;
            UnityEngine.Object.Destroy(_holder);
            _holder = null;
            _probe = null;
            return true;
        }

        internal static float ScaleFor(float height)
        {
            return height / (UnitH < 1e-5f ? 1e-5f : UnitH);
        }

        internal static int CharsFor(float width, float height)
        {
            float w = CharW * ScaleFor(height);
            return w <= 0f ? 20 : Math.Max(3, (int)(width / w));
        }

        internal static void Put(MenuLabel l, float x, float y, float z, float height)
        {
            if (l == null || l.T == null) return;
            float k = ScaleFor(height);
            Transform t = l.T.transform;
            t.localScale = Vector3.one * k;
            t.localPosition = new Vector3(x, y - Centre * k, z);
            l.Height = height;
        }

        internal static string Safe(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "/").Replace("<", "(").Replace(">", ")").Replace("\n", " ").Replace("\r", " ");
        }

        internal static string Cut(string s, int max)
        {
            if (s == null) return "";
            if (max < 3 || s.Length <= max) return s;
            return s.Substring(0, max - 2) + "..";
        }
    }

    internal sealed class MenuLabel
    {
        internal readonly TextRenderer T;
        internal float Height;
        string _text;
        Color _colour;
        bool _set, _shown = true;

        internal MenuLabel(TextRenderer t)
        {
            T = t;
        }

        internal void Refresh()
        {
            if (T == null || !_set) return;
            try
            {
                T.Text = "";
                T.SetupTextAndColor(_text, _colour);
            }
            catch (Exception) { }
        }

        internal void Show(string text, Color c)
        {
            if (T == null) return;
            text = MenuText.Safe(text);
            if (!_set || text != _text) T.SetupTextAndColor(text, c);
            else if (c != _colour) T.Color = c;
            _set = true;
            _text = text;
            _colour = c;
        }

        internal string Text
        {
            get { return _text ?? ""; }
        }

        internal void Visible(bool on)
        {
            if (T == null || _shown == on) return;
            _shown = on;
            T.gameObject.SetActive(on);
        }
    }

    internal sealed class MenuPad
    {
        internal string Id;
        internal float X, Y, W, H;
        internal bool Shown = true, Down, Dim;
        internal int Role;
        internal float Size;
        internal Transform Shadow, Frame, Face, Shine;
        internal MenuLabel Label;

        internal bool Contains(float x, float y, float margin)
        {
            return x >= X - W / 2f - margin && x <= X + W / 2f + margin && y >= Y - H / 2f - margin && y <= Y + H / 2f + margin;
        }
    }

    internal sealed class MenuTouch
    {
        internal float Front = 0.015f, Behind = 0.04f, Margin = 0.004f, Width = 1f, Height = 1f;
        internal double Debounce = 0.25;

        string _down;
        int _downTouch = -1;
        double _last = -10;

        internal string Down
        {
            get { return _down; }
        }

        internal int DownTouch
        {
            get { return _downTouch; }
        }

        internal bool Covers(float x, float y, float z)
        {
            return z >= -Front && z <= Behind && x >= -Width / 2 - Margin && x <= Width / 2 + Margin && y >= -Height / 2 - Margin && y <= Height / 2 + Margin;
        }

        internal string Update(float[] xs, float[] ys, float[] zs, int count, List<MenuPad> pads, double now)
        {
            MenuPad hit = null;
            int hitTouch = -1;
            bool downOnFace = false;
            for (int t = 0; t < count; t++)
            {
                if (zs[t] < -Front || zs[t] > Behind) continue;
                if (xs[t] < -Width / 2 - Margin || xs[t] > Width / 2 + Margin || ys[t] < -Height / 2 - Margin || ys[t] > Height / 2 + Margin) continue;
                if (t == _downTouch) downOnFace = true;
                foreach (MenuPad p in pads)
                    if (hit == null && p.Shown && p.Contains(xs[t], ys[t], Margin))
                    {
                        hit = p;
                        hitTouch = t;
                    }
            }
            if (_down != null)
            {
                if (!downOnFace)
                {
                    _down = null;
                    _downTouch = -1;
                }
                return null;
            }
            if (hit == null || now - _last < Debounce) return null;
            _down = hit.Id;
            _downTouch = hitTouch;
            _last = now;
            return hit.Id;
        }

        internal void Reset()
        {
            _down = null;
            _downTouch = -1;
        }
    }

    internal sealed class MenuKeys : IUseVirtualKeyboard
    {
        public int MaxCharactersLimit
        {
            get { return BigMenu.MaxChars; }
        }

        public void HandleKeyboardSubmit()
        {
            try { BigMenu.OnSubmit(); }
            catch (Exception e) { Mod.Log.Error("Menu keyboard submit failed: " + e); }
        }

        public void HandleKeyboardInput(string input)
        {
            try { BigMenu.OnTyped(input); }
            catch (Exception e) { Mod.Log.Error("Menu typing failed: " + e); }
        }

        public void Next() { }

        public void Previous() { }

        public void LostFocus()
        {
            try { BigMenu.OnKeyboardLost(); }
            catch (Exception e) { Mod.Log.Error("Menu keyboard focus failed: " + e); }
        }

        public bool IsShowingSecret()
        {
            return false;
        }
    }
}
