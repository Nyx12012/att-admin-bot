using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BotCore.Client
{
    internal static class BigMenu
    {
        internal const float W = 0.92f, H = 0.62f;
        const float Ahead = 0.50f, BelowEyes = 0.12f, Tilt = 12f;
        const float KbAhead = 0.32f, KbBelowEyes = 0.56f, KbTilt = 45f;
        const float WalkAway = 3f;
        const float Scale = 0.8f, Lift = 0.03f, Behind = 0.15f, KbFront = 0.06f, Dead = 0.03f, DeadDeg = 5f;
        const int ItemMax = 9999, PrefabMax = 5;
        const float KbGap = 0.03f, KbDrop = 0.05f, KbCatch = 0.3f;
        const float TextZ = -0.009f, PictureZ = -0.008f, ShineZ = -0.0075f, FaceZ = -0.007f, FrameZ = -0.006f, ShadowZ = -0.005f, PanelZ = -0.003f;
        const float Sink = 0.003f, Edge = 0.002f, Drop = 0.0045f, ShineH = 0.0035f;
        const float PadText = 0.018f, SmallText = 0.0135f, TitleText = 0.03f, StatusText = 0.016f, DirText = 0.016f;
        const int Cols = 4, GridRows = 3, Tiles = Cols * GridRows, ListRows = 6;
        const float GridLeft = -0.438f, GridTop = 0.13f, TileW = 0.1375f, TileH = 0.107f, TilePitchX = 0.1475f, TilePitchY = 0.117f, PictureBox = 0.066f, StripH = 0.026f;
        const float LeftX = -0.1475f, LeftW = 0.581f, PanelX = 0.309f, PanelW = 0.258f, PanelTop = 0.236f, PanelBottom = -0.272f, HeadY = 0.272f, RowY = 0.162f, PagerY = -0.243f;
        internal const int Plain = 0, Primary = 1, Danger = 2, Field = 3, TileCard = 4, TabRole = 5;

        internal static Color Slate = new Color(0.03f, 0.03f, 0.035f, 1f);
        internal static Color PanelBg = new Color(0.078f, 0.084f, 0.1f, 1f);
        internal static readonly Color ShadowC = new Color(0f, 0f, 0f, 0.75f);
        internal static Color StripC = new Color(0.06f, 0.064f, 0.078f, 1f);
        internal static readonly Color[] Faces = new Color[] { new Color(0.18f, 0.2f, 0.25f, 1f), new Color(0.12f, 0.34f, 0.17f, 1f), new Color(0.34f, 0.11f, 0.11f, 1f), new Color(0.04f, 0.045f, 0.055f, 1f), new Color(0.13f, 0.14f, 0.17f, 1f), new Color(0.12f, 0.13f, 0.16f, 1f) };
        internal static readonly Color[] Frames = new Color[] { new Color(0.34f, 0.37f, 0.45f, 1f), new Color(0.33f, 0.68f, 0.38f, 1f), new Color(0.66f, 0.27f, 0.25f, 1f), new Color(0.32f, 0.35f, 0.43f, 1f), new Color(0.25f, 0.27f, 0.33f, 1f), new Color(0.26f, 0.28f, 0.34f, 1f) };
        internal static readonly Color[] Shines = new Color[] { new Color(0.3f, 0.33f, 0.4f, 1f), new Color(0.22f, 0.5f, 0.28f, 1f), new Color(0.5f, 0.19f, 0.18f, 1f), new Color(0.04f, 0.045f, 0.055f, 1f), new Color(0.2f, 0.22f, 0.27f, 1f), new Color(0.18f, 0.2f, 0.24f, 1f) };
        internal static Color FaceDim = new Color(0.1f, 0.105f, 0.12f, 1f);
        internal static Color FrameDim = new Color(0.19f, 0.2f, 0.23f, 1f);
        internal static readonly Color FrameDown = new Color(0.92f, 0.92f, 0.95f, 1f);
        internal static Color FramePick = new Color(1f, 0.78f, 0.25f, 1f);
        internal static Color FaceDown = new Color(0.03f, 0.03f, 0.035f, 1f);
        internal static Color FaceOn = new Color(0.4f, 0.29f, 0.07f, 1f);
        internal static Color ShineOn = new Color(0.62f, 0.48f, 0.16f, 1f);
        internal static readonly Color Ink = Color.white;
        internal static readonly Color Grey = new Color(0.6f, 0.6f, 0.62f, 1f);
        internal static Color Gold = new Color(1f, 0.85f, 0.35f, 1f);
        internal static readonly Color Bad = new Color(1f, 0.5f, 0.45f, 1f);
        internal static readonly Color Good = new Color(0.6f, 1f, 0.6f, 1f);

        static readonly int[] Amounts = new int[] { 1, 10, 50, 100, 500 };
        static readonly string[] CountPads = new string[] { "count:-", "count:val", "count:+" };
        static readonly int[] PrefabAmounts = new int[] { 1, 2, 3, 4, 5 };
        static readonly float[] Steps = new float[] { 0.01f, 0.02f, 0.05f, 0.1f, 0.25f, 0.5f, 1f, 2f, 5f };
        static readonly float[] Degrees = new float[] { 1f, 5f, 10f, 15f, 30f, 45f, 90f, 180f };
        static readonly string[] NumberPads = new string[] { "step:-", "step:val", "step:+", "deg:-", "deg:val", "deg:+" };
        const float StepMin = 0.005f, StepMax = 10f, DegMin = 0.5f, DegMax = 180f;
        static readonly string[] MaterialValues = new string[] { "", "oak", "birch", "walnut", "ash", "redwood", "darksteelalloy", "aluminium", "brass", "carsialloy", "copper", "evinonsteelalloy", "gold", "iron", "mythril", "orchialloy", "redironalloy", "silver", "tin", "trainingmetalcold", "trainingmetalhot", "whitegoldalloy", "daisleather", "daisredleather", "unknownleather", "wyrmfaceleather", "canvas", "rope", "straw", "redwoodgoteracorematerial" };
        static readonly string[] MaterialNames = new string[] { "none", "Oak Wood", "Birch Wood", "Walnut Wood", "Ash Wood", "Redwood", "Darksteel Alloy", "Aluminium", "Brass", "Palladium", "Copper", "Valyan", "Gold", "Iron", "Mythril", "Viridium", "Red Iron", "Silver", "Tin", "Trainingmetal Cold", "Trainingmetal Hot", "Electrum", "Leather", "Reddish Leather", "Grey Leather", "Green Leather", "Canvas", "Rope", "Straw", "Grass" };
        static readonly string[] MoveDirs = new string[] { "turnl", "fwd", "turnr", "left", "back", "right", "down", "level", "up", "tiltf", "tiltb" };
        static readonly string[] MoveLabels = new string[] { "Turn L", "Fwd", "Turn R", "Left", "Back", "Right", "Down", "Level", "Up", "Tilt away", "Tilt back" };
        static readonly float[] MoveX = new float[] { 0.22f, 0.27f, 0.398f, 0.208f, 0.27f, 0.332f, 0.408f, 0.309f, 0.408f, 0.2423f, 0.3758f };
        static readonly float[] MoveY = new float[] { -0.004f, 0.148f, -0.004f, 0.1f, 0.052f, 0.1f, 0.052f, -0.004f, 0.148f, -0.052f, -0.052f };
        static readonly float[] MoveW = new float[] { 0.08f, 0.056f, 0.08f, 0.056f, 0.056f, 0.056f, 0.058f, 0.08f, 0.058f, 0.1245f, 0.1245f };
        static readonly string[] LookOnly = new string[] { "turnl", "fwd", "turnr", "left", "back", "right", "tiltf", "tiltb" };
        static readonly string[] CompassDirs = new string[] { "yawl", "n", "yawr", "w", "s", "e", "pitchf", "pitchb", "rolll", "rollr" };
        static readonly string[] CompassLabels = new string[] { "Yaw L", "North", "Yaw R", "West", "South", "East", "Tip fwd", "Tip back", "Roll L", "Roll R" };
        static readonly float[] CompassX = new float[] { 0.22f, 0.27f, 0.398f, 0.208f, 0.27f, 0.332f, 0.2123f, 0.2768f, 0.3413f, 0.4058f };
        static readonly float[] CompassY = new float[] { -0.004f, 0.148f, -0.004f, 0.1f, 0.052f, 0.1f, -0.052f, -0.052f, -0.052f, -0.052f };
        static readonly float[] CompassW = new float[] { 0.08f, 0.056f, 0.08f, 0.056f, 0.056f, 0.056f, 0.058f, 0.058f, 0.058f, 0.058f };
        static readonly string[][] SetPages = new string[][]
        {
            new string[] { "set:handles", "set:buttons", "set:axes", "set:snap", "set:menu", "set:buzz", "set:fist", "set:reset" },
            new string[] { "set:theme", "set:accent", "set:bright", "set:ink", "set:lookreset" },
            new string[] { "set:floor", "set:walls", "set:void", "set:boards", "set:map", "set:hidden", "set:layout", "set:roomreset" },
        };
        static readonly string[] SetTabs = new string[] { "set:tab:moving", "set:tab:look", "set:tab:room" };
        static readonly string[] SetTabNames = new string[] { "Moving", "Look", "Room" };
        static int _setPage;
        static float _layoutUntil;

        sealed class Tile
        {
            internal MenuPad Pad;
            internal Transform Picture, Strip;
            internal MeshRenderer PictureLook;
            internal MenuLabel Letter, Name;
            internal Thing Shows;
        }

        sealed class Spot
        {
            internal uint Id, Hash;
            internal string Name = "", Detail = "";
        }

        internal static bool IsOpen;

        static string _typeRoute = "", _typeName = "", _typed = "";
        static int _typeMax = 150;
        static readonly MenuLabel[] TypeLines = new MenuLabel[4];

        internal static int MaxChars
        {
            get { return _tab == 3 ? _typeMax : _numFor.Length > 0 ? 6 : 32; }
        }

        internal static void TypeFor(string route, string label, string detail)
        {
            _typeRoute = route ?? "";
            TypedTo = null;
            int colon = (label ?? "").IndexOf(':');
            _typeName = colon > 0 ? label.Substring(0, colon) : (label ?? "text");
            _typed = "";
            _typeMax = 150;
            int at = (detail ?? "").LastIndexOf("(up to ");
            int n;
            if (at >= 0 && int.TryParse(detail.Substring(at + 7).TrimEnd(')', ' ', '.'), out n) && n > 0) _typeMax = Math.Min(150, n);
            Mod.Ev("tablet-type", "option=" + Token(_typeName) + " max=" + _typeMax);
            _want = "type";
        }

        static GameObject _root, _staging, _templateHolder;
        static TouchScreenKeyboard _kb, _template;
        static MenuKeys _keys;
        static bool _kbShown;
        static Vector3 _kbOffsetPos, _kbWantPos, _kbAt;
        static Quaternion _kbOffsetRot, _kbWantRot, _kbRotAt;
        static bool _kbWantSet, _kbPlaced, _kbChase;
        static float _kbHalf = 0.25f;
        internal static Action<JObject> TypedTo;
        static readonly Dictionary<string, MenuPad> Pads = new Dictionary<string, MenuPad>();
        static readonly List<MenuPad> PadList = new List<MenuPad>();
        static readonly List<Tile> TileList = new List<Tile>();
        static readonly MenuTouch Touch = new MenuTouch();
        static readonly float[] Xs = new float[2], Ys = new float[2], Zs = new float[2];
        static MenuLabel _title, _status, _pageText, _detailName, _detailInfo, _detailLetter, _moveName;
        static Transform _detailPicture, _panelLeft, _panelRight, _panelWide;
        static MeshRenderer _detailLook;
        static readonly List<Collider> Unsolid = new List<Collider>();
        static readonly List<MenuLabel> AllLabels = new List<MenuLabel>();
        static int _seenRebuilds;
        static float _refreshAt, _refreshAt2;
        static bool _warnedDonor;

        static string _want;
        static int _tab;
        static string _search = "";
        static List<Thing> _results = new List<Thing>();
        static int _page;
        static Thing _selected;
        static int _amountValue = 1;
        static bool _pinned, _chasing, _autoPick;
        static Renderer[] _tabletLooks;
        static SocialTablet _tabletFor;
        static uint _findHash;
        static float _removeUntil;

        internal static bool Typing
        {
            get { return IsOpen && _kbShown; }
        }
        static int _material;
        static bool _forged;
        static float _undoUntil;
        static string _statusText = "";
        static Color _statusColour = Color.white;
        static bool _dirty;
        static int _mark;
        static string _flash;
        static float _flashUntil;

        static bool _recent;
        static readonly List<Spot> Spots = new List<Spot>();
        static int _spotAt, _spotTotal;
        static bool _spotLoading;
        static Spot _pick;
        static float _stepValue = 0.5f, _degValue = 45f;
        static string _numFor = "", _num = "";
        static Spot _justMade;
        static int _backTab;
        static float _fistSaid;

        internal static void Request(string what)
        {
            if (what == "room")
            {
                Room.SkyMode = Sky.Inside;
                Room.Request();
                return;
            }
            if (what == "sky")
            {
                Sky.Request();
                return;
            }
            _want = string.IsNullOrEmpty(what) ? "prefab" : what;
        }

        internal static void Tick()
        {
            float now = Time.unscaledTime;
            if (MenuText.Poll() && IsOpen)
            {
                Arrange();
                _dirty = true;
            }
            if (_want != null)
            {
                string w = _want;
                _want = null;
                if (IsOpen)
                {
                    Switch(TabOf(w));
                    if (_pinned && BotTablet.Local != null)
                    {
                        _pinned = false;
                        _chasing = true;
                        Mod.Ev("menu-pin", "on=0 why=tablet");
                    }
                }
                else Open(TabOf(w));
            }
            if (!IsOpen) return;
            PlayerController pc = PlayerController.Current;
            if (_root == null || pc == null || pc.Head == null)
            {
                Shut("gone");
                return;
            }
            if (!_pinned && !Follow(Time.unscaledDeltaTime, false))
            {
                Shut("tablet away");
                return;
            }
            if ((pc.Head.position - _root.transform.position).sqrMagnitude > WalkAway * WalkAway)
            {
                Shut("walked away");
                return;
            }
            if (_kbShown && (_kb == null || !ReferenceEquals(_kb.CurrentUser, _keys))) _kbShown = false;
            if (_kbShown) Ride();
            Fingers(pc, now);
            Handles.Tick(pc, _tab == 2 && _pick != null ? _pick.Id : 0u, _pick != null ? _pick.Hash : 0u, _pick != null ? _pick.Name : "");
            Settle();
            if (_flash != null && now >= _flashUntil)
            {
                _flash = null;
                _dirty = true;
            }
            if (_undoUntil > 0f && now >= _undoUntil)
            {
                _undoUntil = 0f;
                _dirty = true;
            }
            if (_removeUntil > 0f && now >= _removeUntil)
            {
                _removeUntil = 0f;
                _dirty = true;
            }
            if (_dirty) Draw();
            if (MenuText.Rebuilds != _seenRebuilds || (_refreshAt > 0f && now >= _refreshAt) || (_refreshAt2 > 0f && now >= _refreshAt2))
            {
                bool font = MenuText.Rebuilds != _seenRebuilds;
                _seenRebuilds = MenuText.Rebuilds;
                if (_refreshAt > 0f && now >= _refreshAt) _refreshAt = 0f;
                else if (_refreshAt2 > 0f && now >= _refreshAt2) _refreshAt2 = 0f;
                foreach (MenuLabel l in AllLabels) l.Refresh();
                if (font) Mod.Ev("menu-refresh", "why=font labels=" + AllLabels.Count);
            }
        }

        static int TabOf(string what)
        {
            switch ((what ?? "").ToLowerInvariant())
            {
                case "item": return 1;
                case "move": return 2;
                case "type": return 3;
                case "settings": return 4;
                default: return 0;
            }
        }

        static string TabName(int tab)
        {
            return tab == 1 ? "item" : tab == 2 ? "move" : tab == 3 ? "type" : tab == 4 ? "settings" : "prefab";
        }

        static void Open(int tab)
        {
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.Head == null)
            {
                Mod.Say("The menu opens once you are in a world.");
                return;
            }
            if (!MenuPaint.Ready || !MenuText.Ready)
            {
                Mod.Say("The bot menu cannot be drawn in this game version.");
                return;
            }
            if (!Catalog.Load())
            {
                Mod.Say("The game's prefab list is not ready yet.");
                return;
            }
            Prefs.Load();
            _stepValue = Prefs.Step;
            _degValue = Prefs.Angle;
            bool built = false;
            try { built = Build(); }
            catch (Exception e) { Mod.Log.Error("Building the bot menu failed: " + e); }
            if (!built)
            {
                Mod.Say(BotTablet.TextDonor() == null ? "Open the bot tablet first, then press the menu button there." : "The bot menu could not be built here, see the log.");
                return;
            }
            IsOpen = true;
            Touch.Reset();
            MenuText.Hook();
            _seenRebuilds = MenuText.Rebuilds;
            _refreshAt = Time.unscaledTime + 0.4f;
            _refreshAt2 = Time.unscaledTime + 2f;
            _pinned = false;
            _tabletLooks = null;
            if (Prefs.Pinned || !Follow(0f, true) || (pc.Head.position - _root.transform.position).sqrMagnitude > WalkAway * WalkAway)
            {
                _pinned = true;
                Home();
            }
            _root.SetActive(true);
            _tab = -1;
            Switch(tab);
            Mod.Ev("menu-open", "tab=" + TabName(tab) + " prefabs=" + Catalog.Count + " pictures=" + Icons.Count + " " + Prefs.Line());
        }

        static void Frame(PlayerController pc, out Vector3 eyes, out Quaternion facing)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(pc.Head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(pc.transform.forward, Vector3.up);
            fwd.Normalize();
            facing = Quaternion.LookRotation(fwd, Vector3.up);
            eyes = pc.Head.position;
        }

        static void Home()
        {
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.Head == null || _root == null) return;
            Vector3 eyes;
            Quaternion facing;
            Frame(pc, out eyes, out facing);
            _root.transform.position = eyes + facing * new Vector3(0f, -BelowEyes, Ahead);
            _root.transform.rotation = facing * Quaternion.Euler(Tilt, 0f, 0f);
            Quaternion back = Quaternion.Inverse(_root.transform.rotation);
            Vector3 kbPos = eyes + facing * new Vector3(0f, -KbBelowEyes, KbAhead);
            Quaternion kbRot = facing * Quaternion.Euler(KbTilt, 0f, 0f);
            _kbOffsetPos = back * (kbPos - _root.transform.position);
            _kbOffsetRot = back * kbRot;
            _kbWantSet = false;
            if (_kbShown) Ride();
        }

        static bool Target(out Vector3 pos, out Quaternion rot, out Vector3 kbPos, out Quaternion kbRot)
        {
            pos = kbPos = Vector3.zero;
            rot = kbRot = Quaternion.identity;
            PlayerController pc = PlayerController.Current;
            SocialTablet t = BotTablet.Local;
            if (pc == null || pc.Head == null || t == null) return false;
            if (_tabletFor != t || _tabletLooks == null)
            {
                _tabletFor = t;
                _tabletLooks = t.GetComponentsInChildren<Renderer>(false);
            }
            Bounds b = new Bounds();
            bool any = false;
            foreach (Renderer r in _tabletLooks)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!any) b = r.bounds;
                else b.Encapsulate(r.bounds);
                any = true;
            }
            if (!any) return false;
            Vector3 away = Vector3.ProjectOnPlane(b.center - pc.Head.position, Vector3.up);
            if (away.sqrMagnitude < 0.0004f) away = Vector3.ProjectOnPlane(pc.Head.forward, Vector3.up);
            if (away.sqrMagnitude < 0.0004f) away = Vector3.forward;
            away.Normalize();
            Quaternion yaw = Quaternion.LookRotation(away, Vector3.up);
            rot = yaw * Quaternion.Euler(Tilt, 0f, 0f);
            pos = new Vector3(b.center.x, b.max.y + Lift + H * Scale / 2f, b.center.z) + away * Behind;
            Vector3 look = Vector3.ProjectOnPlane(pc.Head.forward, Vector3.up);
            if (look.sqrMagnitude < 0.0004f) look = away;
            look.Normalize();
            float side = Vector3.Dot(b.center - pc.Head.position, Vector3.Cross(Vector3.up, look)) > 0.02f ? -1f : 1f;
            Vector3 right = Vector3.Cross(Vector3.up, away);
            float half = Mathf.Abs(b.extents.x * right.x) + Mathf.Abs(b.extents.z * right.z);
            kbPos = b.center + right * side * (half + KbGap + _kbHalf) + Vector3.down * KbDrop;
            Vector3 kbAway = Vector3.ProjectOnPlane(kbPos - pc.Head.position, Vector3.up);
            if (kbAway.sqrMagnitude < 0.0004f) kbAway = away;
            kbRot = Quaternion.LookRotation(kbAway.normalized, Vector3.up) * Quaternion.Euler(KbTilt, 0f, 0f);
            return true;
        }

        static bool Follow(float dt, bool snap)
        {
            Vector3 pos, kbPos;
            Quaternion rot, kbRot;
            if (_root == null || !Target(out pos, out rot, out kbPos, out kbRot)) return false;
            Transform r = _root.transform;
            float dist = Vector3.Distance(r.position, pos), ang = Quaternion.Angle(r.rotation, rot);
            if (snap || dist > 1f)
            {
                r.position = pos;
                r.rotation = rot;
                _chasing = false;
            }
            else
            {
                if (!_chasing && (dist > Dead || ang > DeadDeg)) _chasing = true;
                if (_chasing)
                {
                    float k = 1f - Mathf.Exp(-12f * dt);
                    r.position = Vector3.Lerp(r.position, pos, k);
                    r.rotation = Quaternion.Slerp(r.rotation, rot, k);
                    if (dist < 0.003f && ang < 0.5f) _chasing = false;
                }
            }
            Quaternion back = Quaternion.Inverse(rot);
            _kbOffsetPos = back * (kbPos - pos);
            _kbOffsetRot = back * kbRot;
            _kbWantPos = kbPos;
            _kbWantRot = kbRot;
            _kbWantSet = true;
            if (_kbShown) Ride();
            return true;
        }

        static float FollowError()
        {
            Vector3 pos, kbPos;
            Quaternion rot, kbRot;
            if (_root == null || !Target(out pos, out rot, out kbPos, out kbRot)) return -1f;
            return Vector3.Distance(_root.transform.position, pos);
        }

        static void KbWant(out Vector3 p, out Quaternion q)
        {
            if (!_pinned && _kbWantSet)
            {
                p = _kbWantPos;
                q = _kbWantRot;
                return;
            }
            p = _root.transform.position + _root.transform.rotation * _kbOffsetPos;
            q = _root.transform.rotation * _kbOffsetRot;
        }

        static void Ride()
        {
            if (_kb == null || _root == null) return;
            Vector3 p;
            Quaternion q;
            KbWant(out p, out q);
            if (!_kbPlaced)
            {
                _kbAt = p;
                _kbRotAt = q;
                _kbPlaced = true;
                _kbChase = false;
            }
            else
            {
                float d = Vector3.Distance(_kbAt, p);
                if (!_kbChase && (d > KbCatch || Quaternion.Angle(_kbRotAt, q) > 30f)) _kbChase = true;
                if (_kbChase)
                {
                    float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
                    _kbAt = Vector3.Lerp(_kbAt, p, k);
                    _kbRotAt = Quaternion.Slerp(_kbRotAt, q, k);
                    if (d < 0.005f) _kbChase = false;
                }
            }
            _kb.transform.position = _kbAt;
            _kb.transform.rotation = _kbRotAt;
        }

        internal static void Close()
        {
            Shut("close");
        }

        static void Shut(string why)
        {
            bool was = IsOpen;
            IsOpen = false;
            Handles.Hide();
            HideKeyboard();
            if (_root != null) _root.SetActive(false);
            Touch.Reset();
            if (was) Mod.Ev("menu-close", "why=" + why.Replace(' ', '-'));
        }

        static void HideKeyboard()
        {
            if (_kb != null && _keys != null && ReferenceEquals(_kb.CurrentUser, _keys))
            {
                try { _kb.Hide(_keys); }
                catch (Exception) { }
            }
            foreach (Collider c in Unsolid) if (c != null) c.enabled = true;
            Unsolid.Clear();
            _kbShown = false;
            _kbPlaced = false;
        }

        internal static void CaptureTemplate()
        {
            if (_template != null) return;
            TouchScreenKeyboard prefab = FindPrefab();
            if (prefab == null) return;
            if (_templateHolder == null)
            {
                _templateHolder = new GameObject("BotCore Keyboard Template");
                _templateHolder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_templateHolder);
            }
            _template = UnityEngine.Object.Instantiate(prefab.gameObject, _templateHolder.transform).GetComponent<TouchScreenKeyboard>();
        }

        static TouchScreenKeyboard FindPrefab()
        {
            foreach (TouchScreenKeyboard k in Resources.FindObjectsOfTypeAll<TouchScreenKeyboard>())
            {
                if (k == null || (_template != null && ReferenceEquals(k, _template)) || k.gameObject.scene.IsValid()) continue;
                Transform buttons = k.transform.Find("Buttons Parent");
                if (buttons != null && buttons.childCount > 0) continue;
                return k;
            }
            return null;
        }

        static TouchScreenKeyboard Keyboard()
        {
            TouchScreenKeyboard live = TouchScreenKeyboard.Instance;
            if (live != null) return live;
            CaptureTemplate();
            TouchScreenKeyboard src = _template != null ? _template : FindPrefab();
            if (src == null) return null;
            GameObject made = UnityEngine.Object.Instantiate(src.gameObject);
            made.name = "BotCore Keyboard";
            return TouchScreenKeyboard.Instance;
        }

        static TextRenderer Donor()
        {
            CaptureTemplate();
            return BotTablet.TextDonor();
        }

        static Transform SlateDonor()
        {
            TouchScreenKeyboard k = TouchScreenKeyboard.Instance != null ? TouchScreenKeyboard.Instance : _template;
            return k == null ? null : k.transform.Find("userReg_slate_panel");
        }

        static bool Build()
        {
            if (_root != null) return true;
            TextRenderer donor = Donor();
            if (donor == null)
            {
                if (!_warnedDonor) Mod.Log.Warning("The bot menu copies its text from your tablet, and no tablet has started yet.");
                _warnedDonor = true;
                Mod.Ev("menu-refused", "why=no-tablet-text");
                return false;
            }
            MenuText.Forget();
            MenuText.Measure(donor);
            Quaternion textRot = Quaternion.Euler(0f, 180f, 0f);
            TouchScreenKeyboard owner = TouchScreenKeyboard.Instance != null ? TouchScreenKeyboard.Instance : _template;
            float donorTurn = owner != null && donor.transform.IsChildOf(owner.transform) ? (Quaternion.Inverse(owner.transform.rotation) * donor.transform.rotation).eulerAngles.y : -1f;
            string font = "-";
            try { font = donor.Font != null ? donor.Font.name : "none"; }
            catch (Exception) { }
            Mod.Ev("menu-build", "donor=" + Token(donor.name) + " font=" + Token(font) + " keyboard=" + (owner != null ? 1 : 0) + " donorturn=" + donorTurn.ToString("0", CultureInfo.InvariantCulture)
                + " measured=" + (MenuText.Measured ? 1 : 0) + " line=" + MenuText.UnitH.ToString("0.0000", CultureInfo.InvariantCulture));

            Pads.Clear();
            PadList.Clear();
            TileList.Clear();
            AllLabels.Clear();
            _root = new GameObject("BotCore Menu");
            _root.SetActive(false);
            _staging = new GameObject("staging");
            _staging.SetActive(false);
            _staging.transform.SetParent(_root.transform, false);
            Transform r = _root.transform;
            Touch.Width = W;
            Touch.Height = H;

            SlateUnder(r);
            float bodyH = PanelTop - PanelBottom, bodyY = (PanelTop + PanelBottom) / 2f;
            Panel(r, "Panel Head", 0f, HeadY, W - 0.02f, 0.056f);
            _panelLeft = Panel(r, "Panel Left", LeftX, bodyY, LeftW + 0.024f, bodyH);
            _panelRight = Panel(r, "Panel Right", PanelX, bodyY, PanelW + 0.024f, bodyH);
            _panelWide = Panel(r, "Panel Wide", 0f, bodyY, W - 0.02f, bodyH);
            _title = Label(donor, textRot, "Title", TextAlignment.Left);
            _status = Label(donor, textRot, "Status", TextAlignment.Left);
            _pageText = Label(donor, textRot, "Page", TextAlignment.Center);

            AddPad(donor, textRot, "mark", 0.14f, HeadY, 0.08f, 0.04f);
            AddPad(donor, textRot, "pin", 0.255f, HeadY, 0.13f, 0.04f);
            AddPad(donor, textRot, "close", 0.384f, HeadY, 0.108f, 0.04f).Role = Danger;
            AddPad(donor, textRot, "tab:prefab", -0.373f, 0.212f, 0.13f, 0.04f).Role = TabRole;
            AddPad(donor, textRot, "tab:item", -0.233f, 0.212f, 0.13f, 0.04f).Role = TabRole;
            AddPad(donor, textRot, "tab:move", -0.093f, 0.212f, 0.13f, 0.04f).Role = TabRole;
            AddPad(donor, textRot, "search", -0.2025f, RowY, 0.471f, 0.04f).Role = Field;
            AddPad(donor, textRot, "clear", 0.094f, RowY, 0.098f, 0.04f);
            AddPad(donor, textRot, "prev", -0.378f, PagerY, 0.12f, 0.038f);
            AddPad(donor, textRot, "next", 0.083f, PagerY, 0.12f, 0.038f);

            for (int i = 0; i < Tiles; i++)
            {
                float x = GridLeft + TileW / 2f + (i % Cols) * TilePitchX;
                float y = GridTop - TileH / 2f - (i / Cols) * TilePitchY;
                Tile t = new Tile();
                t.Pad = AddPad(donor, textRot, "tile:" + i, x, y, TileW, TileH);
                t.Pad.Role = TileCard;
                t.Pad.Label.Visible(false);
                Material sm = MenuPaint.Flat(StripC, MenuPaint.QueueShine);
                if (sm != null) t.Strip = MenuPaint.Quad(r, "Strip " + i, sm, TileW, StripH, new Vector3(x, y - TileH / 2f + StripH / 2f, ShineZ));
                Material pm = MenuPaint.Make("BotCore Menu Picture " + i, Color.white, MenuPaint.QueuePicture);
                t.Picture = MenuPaint.Quad(r, "Picture " + i, pm, PictureBox, PictureBox, new Vector3(x, y + 0.011f, PictureZ));
                t.PictureLook = t.Picture.GetComponent<MeshRenderer>();
                t.Letter = Label(donor, textRot, "Letter " + i, TextAlignment.Center);
                t.Name = Label(donor, textRot, "Name " + i, TextAlignment.Center);
                TileList.Add(t);
            }

            Material dm = MenuPaint.Make("BotCore Menu Detail Picture", Color.white, MenuPaint.QueuePicture);
            _detailPicture = MenuPaint.Quad(r, "Detail Picture", dm, 0.085f, 0.085f, new Vector3(PanelX, 0.168f, PictureZ));
            _detailLook = _detailPicture.GetComponent<MeshRenderer>();
            _detailLetter = Label(donor, textRot, "Detail Letter", TextAlignment.Center);
            _detailName = Label(donor, textRot, "Detail Name", TextAlignment.Center);
            _detailInfo = Label(donor, textRot, "Detail Info", TextAlignment.Center);
            _moveName = Label(donor, textRot, "Move Name", TextAlignment.Center);
            for (int i = 0; i < Amounts.Length; i++) AddPad(donor, textRot, "amt:" + i, PanelX + (i - 2) * 0.053f, 0.05f, 0.045f, 0.034f);
            NumberRow(donor, textRot, "count", 0.006f);
            AddPad(donor, textRot, "material", PanelX, -0.038f, PanelW, 0.034f);
            AddPad(donor, textRot, "forged", PanelX, -0.082f, PanelW, 0.034f);
            AddPad(donor, textRot, "spawn", PanelX, -0.136f, PanelW, 0.05f).Role = Primary;
            AddPad(donor, textRot, "find", PanelX, -0.19f, PanelW, 0.034f);
            AddPad(donor, textRot, "undo", PanelX, -0.243f, PanelW, 0.034f).Role = Danger;

            AddPad(donor, textRot, "src:near", -0.373f, RowY, 0.13f, 0.04f).Role = TabRole;
            AddPad(donor, textRot, "src:recent", -0.196f, RowY, 0.2f, 0.04f).Role = TabRole;
            AddPad(donor, textRot, "refresh", 0.083f, RowY, 0.12f, 0.04f);
            for (int i = 0; i < ListRows; i++) AddPad(donor, textRot, "row:" + i, LeftX, 0.106f - i * 0.058f, LeftW, 0.048f).Role = TileCard;
            for (int i = 0; i < MoveDirs.Length; i++)
            {
                MenuPad p = AddPad(donor, textRot, "mv:" + MoveDirs[i], MoveX[i], MoveY[i], MoveW[i], 0.04f);
                if (MoveW[i] < 0.07f) p.Size = DirText;
            }
            for (int i = 0; i < CompassDirs.Length; i++)
            {
                MenuPad p = AddPad(donor, textRot, "mv:" + CompassDirs[i], CompassX[i], CompassY[i], CompassW[i], 0.04f);
                if (CompassW[i] < 0.07f) p.Size = i >= 6 ? SmallText : DirText;
            }
            NumberRow(donor, textRot, "step", -0.112f);
            NumberRow(donor, textRot, "deg", -0.158f);
            AddPad(donor, textRot, "mvundo", PanelX - 0.0665f, -0.235f, 0.125f, 0.04f);
            AddPad(donor, textRot, "remove", PanelX + 0.0665f, -0.235f, 0.125f, 0.04f).Role = Danger;
            AddPad(donor, textRot, "send", 0.25f, -0.17f, 0.26f, 0.055f).Role = Primary;
            AddPad(donor, textRot, "wipe", -0.03f, -0.17f, 0.2f, 0.055f);
            for (int i = 0; i < TypeLines.Length; i++) TypeLines[i] = Label(donor, textRot, "Typed " + i, TextAlignment.Left);
            for (int pg = 0; pg < SetPages.Length; pg++)
                for (int i = 0; i < SetPages[pg].Length; i++)
                {
                    MenuPad p = AddPad(donor, textRot, SetPages[pg][i], i % 2 == 0 ? -0.222f : 0.222f, 0.15f - (i / 2) * 0.072f, 0.43f, 0.052f);
                    if (SetPages[pg][i].EndsWith("reset")) p.Role = Danger;
                }
            for (int i = 0; i < SetTabs.Length; i++) AddPad(donor, textRot, SetTabs[i], -0.373f + i * 0.14f, 0.212f, 0.13f, 0.04f).Role = TabRole;
            AddPad(donor, textRot, "settings", 0.384f, -0.288f, 0.108f, 0.03f).Size = SmallText;

            Arrange();
            _root.transform.localScale = Vector3.one * Scale;
            return true;
        }

        static void SlateUnder(Transform r)
        {
            Transform src = SlateDonor();
            if (src != null)
            {
                try
                {
                    GameObject s = UnityEngine.Object.Instantiate(src.gameObject, _staging.transform);
                    s.name = "Slate";
                    foreach (Collider c in s.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    foreach (MonoBehaviour mb in s.GetComponentsInChildren<MonoBehaviour>(true)) UnityEngine.Object.DestroyImmediate(mb);
                    MenuPaint.Darken(s, Slate);
                    Transform kbt = src.parent != null ? src.parent : src;
                    Quaternion rel = Quaternion.Inverse(kbt.rotation) * src.rotation;
                    Vector3 ks = kbt.lossyScale, ss = src.lossyScale;
                    s.transform.SetParent(r, false);
                    s.transform.localPosition = Vector3.zero;
                    s.transform.localRotation = rel;
                    s.transform.localScale = new Vector3(ss.x / Nz(ks.x), ss.y / Nz(ks.y), ss.z / Nz(ks.z));
                    Bounds b;
                    if (Measure(s, r.worldToLocalMatrix, out b))
                    {
                        float fx = (W + 0.02f) / Nz(b.size.x), fy = (H + 0.02f) / Nz(b.size.y);
                        Vector3 sc = s.transform.localScale;
                        s.transform.localScale = new Vector3(sc.x * Factor(rel * Vector3.right, fx, fy), sc.y * Factor(rel * Vector3.up, fx, fy), sc.z * Factor(rel * Vector3.forward, fx, fy));
                        if (Measure(s, r.worldToLocalMatrix, out b))
                        {
                            s.transform.localPosition = new Vector3(-b.center.x, -b.center.y, -b.min.z + 0.002f);
                            return;
                        }
                    }
                    UnityEngine.Object.Destroy(s);
                }
                catch (Exception e) { Mod.Warn("slate", "The menu backing could not be copied, a flat one is used: " + e.Message); }
            }
            Material m = MenuPaint.Flat(Slate, 2990);
            if (m != null) MenuPaint.Quad(r, "Slate", m, W + 0.02f, H + 0.02f, new Vector3(0f, 0f, 0.002f));
        }

        static float Factor(Vector3 d, float fx, float fy)
        {
            return Math.Abs(d.x) * fx + Math.Abs(d.y) * fy + Math.Abs(d.z);
        }

        static float Nz(float v)
        {
            return Math.Abs(v) < 1e-5f ? 1e-5f : v;
        }

        static bool Measure(GameObject go, Matrix4x4 toFrame, out Bounds bounds)
        {
            bounds = new Bounds();
            bool any = false;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = toFrame * mf.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(corner);
                    if (!any) bounds = new Bounds(p, Vector3.zero);
                    else bounds.Encapsulate(p);
                    any = true;
                }
            }
            return any;
        }

        static MenuLabel Label(TextRenderer donor, Quaternion rot, string name, TextAlignment align)
        {
            MenuLabel l = new MenuLabel(MenuText.Make(donor, _staging.transform, _root.transform, name, align, rot));
            AllLabels.Add(l);
            return l;
        }

        static void NumberRow(TextRenderer donor, Quaternion rot, string id, float y)
        {
            AddPad(donor, rot, id + ":-", PanelX - 0.104f, y, 0.05f, 0.038f).Size = 0.026f;
            MenuPad v = AddPad(donor, rot, id + ":val", PanelX, y, 0.142f, 0.038f);
            v.Role = Field;
            v.Size = DirText;
            AddPad(donor, rot, id + ":+", PanelX + 0.104f, y, 0.05f, 0.038f).Size = 0.026f;
        }

        static Transform Panel(Transform r, string name, float x, float y, float w, float h)
        {
            Material m = MenuPaint.Flat(PanelBg, MenuPaint.QueuePanel);
            return m == null ? null : MenuPaint.Quad(r, name, m, w, h, new Vector3(x, y, PanelZ));
        }

        static MenuPad AddPad(TextRenderer donor, Quaternion rot, string id, float x, float y, float w, float h)
        {
            Transform r = _root.transform;
            MenuPad p = new MenuPad { Id = id, X = x, Y = y, W = w, H = h };
            Material shadow = MenuPaint.Flat(ShadowC, MenuPaint.QueueShadow), frame = MenuPaint.Flat(Frames[Plain], MenuPaint.QueueFrame);
            Material face = MenuPaint.Flat(Faces[Plain], MenuPaint.QueueFace), shine = MenuPaint.Flat(Shines[Plain], MenuPaint.QueueShine);
            if (shadow != null && frame != null && face != null && shine != null)
            {
                p.Shadow = MenuPaint.Quad(r, "Shadow " + id, shadow, w + 2f * Edge, h + 2f * Edge, new Vector3(x, y - Drop, ShadowZ));
                p.Frame = MenuPaint.Quad(r, "Frame " + id, frame, w + 2f * Edge, h + 2f * Edge, new Vector3(x, y, FrameZ));
                p.Face = MenuPaint.Quad(r, "Face " + id, face, w, h, new Vector3(x, y, FaceZ));
                p.Shine = MenuPaint.Quad(r, "Shine " + id, shine, w, ShineH, new Vector3(x, y + h / 2f - ShineH / 2f, ShineZ));
            }
            p.Label = Label(donor, rot, "Pad " + id, TextAlignment.Center);
            Pads[id] = p;
            PadList.Add(p);
            return p;
        }

        static void Arrange()
        {
            if (_root == null) return;
            MenuText.Put(_title, -0.432f, HeadY, TextZ, TitleText);
            MenuText.Put(_status, -0.44f, -0.291f, TextZ, StatusText);
            MenuText.Put(_pageText, LeftX, PagerY, TextZ, StatusText);
            MenuText.Put(_detailLetter, PanelX, 0.168f, TextZ, 0.06f);
            MenuText.Put(_detailName, PanelX, 0.108f, TextZ, StatusText);
            MenuText.Put(_detailInfo, PanelX, 0.082f, TextZ, SmallText);
            MenuText.Put(_moveName, PanelX, 0.212f, TextZ, StatusText);
            for (int i = 0; i < TypeLines.Length; i++) MenuText.Put(TypeLines[i], -0.42f, 0.12f - i * 0.05f, TextZ, 0.026f);
            foreach (Tile t in TileList)
            {
                MenuText.Put(t.Letter, t.Pad.X, t.Pad.Y + 0.011f, TextZ, 0.04f);
                MenuText.Put(t.Name, t.Pad.X, t.Pad.Y - TileH / 2f + StripH / 2f, TextZ, SmallText);
            }
            foreach (MenuPad p in PadList)
            {
                p.Down = false;
                Sit(p, false);
            }
        }

        static void Sit(MenuPad p, bool down)
        {
            float sink = down ? Sink : 0f;
            MenuText.Put(p.Label, p.X, p.Y, TextZ + sink, p.Size > 0f ? p.Size : PadText);
            if (p.Face == null) return;
            p.Face.localPosition = new Vector3(p.X, p.Y, FaceZ + sink);
            p.Shine.localPosition = new Vector3(p.X, p.Y + p.H / 2f - ShineH / 2f, ShineZ + sink);
        }

        static void Show(MenuPad p, bool on)
        {
            if (p == null) return;
            p.Shown = on;
            Active(p.Shadow, on);
            Active(p.Frame, on);
            Active(p.Face, on);
            Active(p.Shine, on);
            if (!p.Id.StartsWith("tile:")) p.Label.Visible(on);
        }

        static void Active(Transform t, bool on)
        {
            if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }

        static void Fingers(PlayerController pc, float now)
        {
            IHasFingertips hf = pc as IHasFingertips;
            FingerTipSettings f = hf == null ? null : hf.FingerTips;
            if (f == null || _root == null) return;
            for (int hand = 0; hand < 2; hand++)
            {
                Transform tip = null;
                try { tip = f.GetFingerTip(hand == 0); }
                catch (Exception) { }
                Vector3 p = tip == null ? new Vector3(0f, 0f, 1000f) : _root.transform.InverseTransformPoint(tip.position);
                if (tip != null && !Hands.CanPress(pc, hand))
                {
                    if (Touch.Covers(p.x, p.y, p.z) && now >= _fistSaid)
                    {
                        _fistSaid = now + 1f;
                        Controller c = Hands.Of(pc, hand);
                        Mod.Ev("menu-fist", "hand=" + (hand == 0 ? "left" : "right") + " grip=" + Hands.Grip(c).ToString("0.00", CultureInfo.InvariantCulture) + " index=" + Hands.Index(c).ToString("0.00", CultureInfo.InvariantCulture) + " holding=" + (Hands.Holding(c) ? 1 : 0));
                    }
                    p = new Vector3(0f, 0f, 1000f);
                }
                Xs[hand] = p.x;
                Ys[hand] = p.y;
                Zs[hand] = p.z;
            }
            string id = Touch.Update(Xs, Ys, Zs, 2, PadList, now);
            if (id == null) return;
            Mod.Ev("menu-touch", "pad=" + id + " hand=" + (Touch.DownTouch == 0 ? "left" : "right"));
            Pulse(pc, Touch.DownTouch);
            Pressed(id);
        }

        static void Pulse(PlayerController pc, int hand)
        {
            Hands.Buzz(pc, hand);
        }

        internal static void Tell(string text, bool ok)
        {
            Say(text, ok ? (text == "Asking the bot." ? Grey : Good) : Bad);
        }

        static void Settle()
        {
            foreach (MenuPad p in PadList)
            {
                bool down = p.Shown && Touch.Down == p.Id;
                if (down == p.Down) continue;
                p.Down = down;
                Sit(p, down);
            }
            _dirty |= Touch.Down != null && _lastDown != Touch.Down;
            if (Touch.Down == null && _lastDown != null) _dirty = true;
            _lastDown = Touch.Down;
        }

        static string _lastDown;

        static void Switch(int tab)
        {
            if (tab == _tab && tab != 3) return;
            if (tab == 4 && _tab >= 0 && _tab <= 2) _backTab = _tab;
            _tab = tab;
            _numFor = "";
            HideKeyboard();
            _statusText = "";
            _undoUntil = 0f;
            if (tab == 3)
            {
                ShowKeyboard();
            }
            else if (tab == 2)
            {
                if (Spots.Count == 0 && !_spotLoading) FetchSpots(0);
            }
            else
            {
                Filter();
                if (_selected != null && tab == 1 && !_selected.Item) _selected = null;
            }
            Mod.Ev("menu-tab", "tab=" + TabName(tab));
            _dirty = true;
        }

        static void Filter()
        {
            _results = Catalog.Find(_search, _tab == 1);
            _page = 0;
        }

        static int Pages
        {
            get { return Math.Max(1, (_results.Count + Tiles - 1) / Tiles); }
        }

        static void Pressed(string id)
        {
            _flash = id;
            _flashUntil = Time.unscaledTime + 0.2f;
            _dirty = true;
            MenuPad pad;
            if (Pads.TryGetValue(id, out pad) && !pad.Shown) return;
            if (id == "close") { Shut("close"); return; }
            if (id == "pin")
            {
                _pinned = !_pinned;
                _chasing = !_pinned;
                if (!_pinned && BotTablet.Local == null)
                {
                    _pinned = true;
                    Home();
                }
                Mod.Ev("menu-pin", "on=" + (_pinned ? 1 : 0));
                Say(_pinned ? "Pinned here. Tap Pinned to put it back on your tablet." : "Back on your tablet.", Grey);
                return;
            }
            if (id == "mark")
            {
                _mark++;
                Mod.Log.Msg("MARK " + _mark);
                Say("Mark " + _mark + " written to the log.", Gold);
                return;
            }
            if (id.StartsWith("tab:")) { Switch(TabOf(id.Substring(4))); return; }
            if (id == "settings")
            {
                if (_tab == 4 && !MayOpen("spawn") && !MayOpen("move")) { Shut("done"); return; }
                Switch(_tab == 4 ? _backTab : 4);
                return;
            }
            if (_tab == 4) { SettingsPress(id); return; }
            if (_tab == 2) { MovePress(id); return; }
            if (_tab == 3) { TypePress(id); return; }
            if (id == "search") { ShowKeyboard(); return; }
            if (id == "clear")
            {
                _search = "";
                if (_kb != null && _kbShown) _kb.Input = "";
                Filter();
                Mod.Ev("menu-search", "q= n=" + _results.Count);
                return;
            }
            if (id == "prev" || id == "next")
            {
                int before = _page;
                _page = Mathf.Clamp(_page + (id == "next" ? 1 : -1), 0, Pages - 1);
                if (_page != before) Mod.Ev("menu-page", "page=" + (_page + 1) + "/" + Pages + " live=" + Icons.Live + " decoded=" + Icons.Decoded);
                return;
            }
            if (id.StartsWith("tile:"))
            {
                int i = int.Parse(id.Substring(5));
                Thing t = i < TileList.Count ? TileList[i].Shows : null;
                if (t == null) return;
                if (_selected != t) _justMade = null;
                _selected = t;
                if (!t.Material) _material = 0;
                if (!t.Item) _forged = false;
                Mod.Ev("menu-pick", "hash=" + t.Hash + " name=" + Token(t.Name) + " item=" + (t.Item ? 1 : 0) + " material=" + (t.Material ? 1 : 0) + " picture=" + (Icons.Find(t.Hash, t.Name) != 0 ? 1 : 0));
                return;
            }
            if (id.StartsWith("amt:"))
            {
                int[] list = _selected != null && !_selected.Item ? PrefabAmounts : Amounts;
                _amountValue = list[Mathf.Clamp(int.Parse(id.Substring(4)), 0, list.Length - 1)];
                if (_numFor == "count") { _numFor = ""; HideKeyboard(); }
                return;
            }
            if (id == "count:val") { StartNumber("count"); return; }
            if (id == "count:-" || id == "count:+")
            {
                if (_numFor.Length > 0) { _numFor = ""; HideKeyboard(); }
                int[] list = _selected != null && !_selected.Item ? PrefabAmounts : Amounts;
                int v = AmountNow(), next = v;
                if (id == "count:+") { foreach (int x in list) if (x > v) { next = x; break; } }
                else for (int i = list.Length - 1; i >= 0; i--) if (list[i] < v) { next = list[i]; break; }
                _amountValue = next;
                Mod.Ev("menu-number", "count=" + AmountNow());
                return;
            }
            if (id == "find")
            {
                if (_justMade != null) MoveMade();
                else FindNearest();
                return;
            }
            if (id == "material")
            {
                if (_selected == null || !_selected.Material) return;
                _material = (_material + 1) % MaterialValues.Length;
                return;
            }
            if (id == "forged")
            {
                if (_selected == null || !_selected.Item) return;
                _forged = !_forged;
                return;
            }
            if (id == "spawn") { Spawn(); return; }
            if (id == "undo") { Undo(); return; }
        }

        static int AmountMax()
        {
            return _selected != null && !_selected.Item ? PrefabMax : ItemMax;
        }

        static int AmountNow()
        {
            return Mathf.Clamp(_amountValue, 1, AmountMax());
        }

        static void FindNearest()
        {
            if (_selected == null) { Say("Pick something on the left first.", Bad); return; }
            if (Net.Busy) { Say("Waiting for the bot.", Grey); return; }
            _findHash = _selected.Hash;
            _autoPick = true;
            _pick = null;
            Spots.Clear();
            _spotAt = 0;
            _spotTotal = 0;
            Mod.Ev("menu-find", "hash=" + _findHash + " name=" + Token(_selected.Name));
            Switch(2);
            if (!_spotLoading) FetchSpots(0);
        }

        static void Spawn()
        {
            if (_selected == null) { Say("Pick something first.", Bad); return; }
            if (Net.Busy) { Say("Waiting for the bot.", Grey); return; }
            int n = AmountNow();
            string route = "spawn/menu?h=" + _selected.Hash + "&n=" + n
                + (_selected.Material && _material > 0 ? "&m=" + MaterialValues[_material] : "")
                + (_selected.Item && _forged ? "&f=1" : "")
                + "&l=" + Uri.EscapeDataString(MenuText.Cut(_selected.Name, 40));
            Mod.Ev("menu-spawn", "hash=" + _selected.Hash + " n=" + n + " material=" + (_material > 0 ? MaterialValues[_material] : "none") + " forged=" + (_forged ? 1 : 0));
            Say("Asking the bot.", Grey);
            string made = _selected.Name;
            Net.Ask(route, 0, 1, delegate(JObject a)
            {
                Answer("spawn", a);
                string pick = BotPages.Str(a, "pick");
                string[] parts = pick.Split(':');
                uint pid, ph;
                if (BotPages.Ok(a) && parts.Length == 2 && uint.TryParse(parts[0], out pid) && uint.TryParse(parts[1], out ph))
                {
                    _justMade = new Spot { Id = pid, Hash = ph, Name = made, Detail = "just spawned" };
                    Mod.Ev("menu-made", "id=" + pid + " hash=" + ph);
                    _dirty = true;
                }
            });
        }

        static void MoveMade()
        {
            Spot s = _justMade;
            _justMade = null;
            _findHash = 0;
            _recent = true;
            _pick = s;
            Mod.Ev("menu-move-pick", "id=" + s.Id + " hash=" + s.Hash + " name=" + Token(s.Name) + " via=made");
            Switch(2);
            if (!_spotLoading) FetchSpots(0);
            if (Prefs.Handles) Say("Grab an arrow to slide it, a ring to turn it.", Grey);
        }

        static bool MayOpen(string page)
        {
            Menu m = Net.Current;
            return m != null && m.Pages.Contains(page);
        }

        internal static void Repaint()
        {
            if (_root == null) return;
            bool open = IsOpen;
            int tab = _tab;
            Vector3 at = _root.transform.position;
            Quaternion rot = _root.transform.rotation;
            HideKeyboard();
            Handles.Hide();
            UnityEngine.Object.Destroy(_root);
            _root = null;
            IsOpen = false;
            bool built = false;
            try { built = Build(); }
            catch (Exception e) { Mod.Log.Error("Redrawing the bot menu failed: " + e); }
            if (!built || !open) return;
            _root.transform.position = at;
            _root.transform.rotation = rot;
            IsOpen = true;
            Touch.Reset();
            _seenRebuilds = MenuText.Rebuilds;
            _refreshAt = Time.unscaledTime + 0.4f;
            _refreshAt2 = Time.unscaledTime + 2f;
            _root.SetActive(true);
            _tab = -1;
            Switch(tab);
        }

        static void SettingsPress(string id)
        {
            int tab = Array.IndexOf(SetTabs, id);
            if (tab >= 0)
            {
                _setPage = tab;
                _layoutUntil = 0f;
                Mod.Ev("settings-tab", "tab=" + SetTabNames[tab].ToLowerInvariant());
                _dirty = true;
                return;
            }
            if (LookPress(id)) return;
            switch (id)
            {
                case "set:handles": Prefs.Handles = !Prefs.Handles; break;
                case "set:buttons": Prefs.Compass = !Prefs.Compass; break;
                case "set:axes": Prefs.OwnAxes = !Prefs.OwnAxes; break;
                case "set:snap": Prefs.Snap = !Prefs.Snap; break;
                case "set:menu": Prefs.Pinned = !Prefs.Pinned; break;
                case "set:buzz": Prefs.Buzz = !Prefs.Buzz; break;
                case "set:fist": Prefs.FistPress = !Prefs.FistPress; break;
                case "set:reset":
                    Prefs.Defaults();
                    _stepValue = Prefs.Step;
                    _degValue = Prefs.Angle;
                    break;
                default: return;
            }
            Prefs.Save();
            Mod.Ev("settings", "pad=" + id.Substring(4) + " " + Prefs.Line());
            Say(id == "set:reset" ? "Back to the defaults." : "Saved.", Good);
        }

        static bool LookPress(string id)
        {
            string what = id.Substring(4);
            switch (id)
            {
                case "set:theme": Prefs.Theme = Look.Next(Look.Themes, Prefs.Theme); break;
                case "set:accent": Prefs.Accent = Look.Next(Look.Accents, Prefs.Accent); break;
                case "set:bright": Prefs.Bright = Look.Next(Look.Brightness, Prefs.Bright); break;
                case "set:ink": Prefs.TabletInk = Look.Next(Look.Inks, Prefs.TabletInk); break;
                case "set:lookreset": Prefs.LookDefaults(); break;
                case "set:floor": Prefs.Floor = Look.Next(Look.Paints, Prefs.Floor); break;
                case "set:walls": Prefs.Walls = Look.Next(Look.Paints, Prefs.Walls); break;
                case "set:void": Prefs.VoidPaint = Look.Next(Look.Paints, Prefs.VoidPaint); break;
                case "set:boards": Prefs.BoardSize = (Prefs.BoardSize + 1) % Look.BoardSizes.Length; break;
                case "set:map": Prefs.MapSize = (Prefs.MapSize + 1) % Look.MapSizes.Length; break;
                case "set:roomreset": Prefs.RoomDefaults(); break;
                case "set:hidden":
                    if (Prefs.Hidden.Count == 0)
                    {
                        Say("No board is hidden. Tap Move on a board, then Hide, to hide one.", Grey);
                        return true;
                    }
                    Prefs.Hidden.Clear();
                    break;
                case "set:layout":
                    {
                        float now = Time.unscaledTime;
                        if (now >= _layoutUntil)
                        {
                            _layoutUntil = now + 3f;
                            Say("Tap again to put every board back on its wall.", Gold);
                            _dirty = true;
                            return true;
                        }
                        _layoutUntil = 0f;
                        Prefs.Layout.Clear();
                    }
                    break;
                default: return false;
            }
            Look.Changed(what);
            Say(id.EndsWith("reset") ? "Back to the defaults." : "Saved.", Good);
            return true;
        }

        static void Undo()
        {
            if (Net.Busy) { Say("Waiting for the bot.", Grey); return; }
            float now = Time.unscaledTime;
            if (_undoUntil <= 0f || now > _undoUntil)
            {
                _undoUntil = now + 3f;
                Mod.Ev("menu-undo", "step=armed");
                Say("Tap Undo again to remove your last spawn.", Gold);
                return;
            }
            _undoUntil = 0f;
            Mod.Ev("menu-undo", "step=sent");
            Say("Asking the bot.", Grey);
            Net.Ask("spawn/undo?go=1", 0, 1, delegate(JObject a)
            {
                Answer("undo", a);
                if (BotPages.Ok(a) && _recent) FetchSpots(0);
            });
        }

        static void Answer(string what, JObject a)
        {
            bool ok = BotPages.Ok(a);
            string title = BotPages.Str(a, "title"), text = BotPages.Str(a, "text");
            string line = text.Length > 0 ? text : title;
            Mod.Ev("menu-answer", "what=" + what + " ok=" + (ok ? 1 : 0) + " text=" + Token(line));
            Say(line.Length > 0 ? line : (ok ? "Done." : "Nothing was done."), ok ? Good : Bad);
        }

        static string Token(string s)
        {
            string t = Mod.Clean(s, 80).Replace(' ', '_');
            return t.Length > 0 ? t : "-";
        }

        static void Say(string text, Color c)
        {
            _statusText = text ?? "";
            _statusColour = c;
            _dirty = true;
        }

        static void ShowKeyboard()
        {
            TouchScreenKeyboard kb = null;
            try { kb = Keyboard(); }
            catch (Exception e) { Mod.Warn("keyboard", "The game's keyboard could not be made: " + e.Message); }
            if (kb == null)
            {
                Say("The game's keyboard is not available here.", Bad);
                Mod.Ev("menu-keyboard", "ok=0");
                return;
            }
            if (_keys == null) _keys = new MenuKeys();
            Vector3 pos;
            Quaternion rot;
            KbWant(out pos, out rot);
            TouchScreenKeyboard.Get(pos, rot, _keys);
            _kb = TouchScreenKeyboard.Instance;
            try { _kb.EventSetUpNewKeyboard(0); }
            catch (Exception e) { Mod.Warn("keys", "Keyboard keys: " + e.Message); }
            _kb.Input = _tab == 3 ? _typed : _numFor.Length > 0 ? _num : _search;
            foreach (Collider c in _kb.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || !c.enabled) continue;
                c.enabled = false;
                Unsolid.Add(c);
            }
            Bounds kbb;
            if (Measure(_kb.gameObject, _kb.transform.worldToLocalMatrix, out kbb) && kbb.extents.x > 0.01f) _kbHalf = Mathf.Clamp(kbb.extents.x * Mathf.Abs(_kb.transform.lossyScale.x), 0.1f, 0.6f);
            _kbShown = true;
            _kbPlaced = false;
            if (!_pinned) Follow(0f, false);
            Ride();
            Mod.Ev("menu-keyboard", "ok=1 half=" + _kbHalf.ToString("0.000", CultureInfo.InvariantCulture) + " pinned=" + (_pinned ? 1 : 0));
        }

        internal static void OnTyped(string text)
        {
            if (!IsOpen) return;
            string s = text ?? "";
            if (_tab == 3)
            {
                if (s.Length > _typeMax) s = s.Substring(0, _typeMax);
                if (s == _typed) return;
                _typed = s;
                Mod.Ev("menu-typed", "n=" + _typed.Length);
                _dirty = true;
                return;
            }
            if (_numFor.Length > 0)
            {
                StringBuilder b = new StringBuilder();
                foreach (char ch in s) if (char.IsDigit(ch) || ch == '.' || ch == ',') b.Append(ch == ',' ? '.' : ch);
                string n = b.Length > 6 ? b.ToString().Substring(0, 6) : b.ToString();
                if (n == _num) return;
                _num = n;
                _dirty = true;
                return;
            }
            if (_tab == 2) return;
            if (s.Length > 32) s = s.Substring(0, 32);
            if (s == _search) return;
            _search = s;
            Filter();
            Mod.Ev("menu-search", "q=" + Token(_search) + " n=" + _results.Count);
            _dirty = true;
        }

        internal static void OnSubmit()
        {
            if (_kb != null) OnTyped(_kb.Input);
            if (_tab == 3)
            {
                SendTyped();
                return;
            }
            if (_numFor.Length > 0)
            {
                CommitNumber();
                return;
            }
            HideKeyboard();
            _dirty = true;
        }

        internal static void OnKeyboardLost()
        {
            _kbShown = false;
            _numFor = "";
            _dirty = true;
        }

        static void StartNumber(string what)
        {
            if (_numFor == what)
            {
                CommitNumber();
                return;
            }
            _numFor = what;
            _num = "";
            ShowKeyboard();
            if (_kb != null && _kbShown) _kb.Input = "";
            Mod.Ev("menu-number", "start=" + what);
            Say(what == "count" ? "Type how many, then Enter." : what == "step" ? "Type the step in metres, then Enter." : "Type the angle in degrees, then Enter.", Grey);
        }

        static void CommitNumber()
        {
            string what = _numFor, typed = _num;
            _numFor = "";
            _num = "";
            HideKeyboard();
            _dirty = true;
            if (typed.Length == 0)
            {
                Say("", Grey);
                return;
            }
            float v;
            if (!float.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) { Say("That is not a number.", Bad); return; }
            if (what == "count")
            {
                int most = AmountMax();
                if (v < 1f || v > most || Math.Abs(v - Mathf.Round(v)) > 0.001f) { Say("Type a whole number from 1 to " + most + ".", Bad); return; }
                _amountValue = (int)Mathf.Round(v);
                Mod.Ev("menu-number", "count=" + _amountValue);
                Say("Amount is now " + _amountValue + ".", Good);
                return;
            }
            if (what == "step")
            {
                if (v < StepMin || v > StepMax) { Say("Steps go from 0.005 to 10 m.", Bad); return; }
                _stepValue = (float)Math.Round((double)v, 3);
            }
            else
            {
                if (v < DegMin || v > DegMax) { Say("Angles go from 0.5 to 180 degrees.", Bad); return; }
                _degValue = (float)Math.Round((double)v, 1);
            }
            Remember();
            Mod.Ev("menu-number", what + "=" + (what == "step" ? Num(_stepValue, "0.###") : Num(_degValue, "0.#")));
            Say(what == "step" ? "Each move is now " + Num(_stepValue, "0.###") + " m." : "Each turn and tilt is now " + Num(_degValue, "0.#") + " degrees.", Good);
        }

        static void Remember()
        {
            if (Math.Abs(Prefs.Step - _stepValue) < 1e-5f && Math.Abs(Prefs.Angle - _degValue) < 1e-5f) return;
            Prefs.Step = _stepValue;
            Prefs.Angle = _degValue;
            Prefs.Save();
        }

        static float Next(float[] list, float v, bool up)
        {
            if (up)
            {
                foreach (float x in list) if (x > v + 1e-4f) return x;
                return v;
            }
            for (int i = list.Length - 1; i >= 0; i--) if (list[i] < v - 1e-4f) return list[i];
            return v;
        }

        static string Num(float v, string format)
        {
            return v.ToString(format, CultureInfo.InvariantCulture);
        }

        static void TypePress(string id)
        {
            if (id == "send") { SendTyped(); return; }
            if (id == "wipe")
            {
                _typed = "";
                if (_kb != null && _kbShown) _kb.Input = "";
                return;
            }
            if (id == "search") ShowKeyboard();
        }

        static void SendTyped()
        {
            if (_typeRoute.Length == 0) { Say("Open a form on the tablet first.", Bad); return; }
            if (_typed.Trim().Length == 0) { Say("Type something first.", Bad); return; }
            if (Net.Busy) { Say("Waiting for the bot.", Grey); return; }
            string route = _typeRoute + Uri.EscapeDataString(_typed.Trim());
            if (route.Length > 390) { Say("That is too long for the tablet.", Bad); return; }
            int per = BotTablet.PerFor(BotTablet.Depth);
            Mod.Ev("menu-send", "option=" + Token(_typeName) + " n=" + _typed.Trim().Length);
            Action<JObject> to = TypedTo;
            TypedTo = null;
            Net.Ask(route, 0, per, delegate(JObject a)
            {
                if (to != null)
                {
                    to(a);
                    Mod.Ev("menu-answer", "what=type ok=" + (BotPages.Ok(a) ? 1 : 0) + " to=room");
                    return;
                }
                Page next = BotPages.FromAnswer(a, per);
                if (BotPages.Ok(a)) BotTablet.Replace(next);
                else BotTablet.Push(next);
                Mod.Ev("menu-answer", "what=type ok=" + (BotPages.Ok(a) ? 1 : 0));
            });
            _typeRoute = "";
            Shut("sent");
        }

        static void FetchSpots(int at)
        {
            if (Net.Busy) { Say("Waiting for the bot.", Grey); return; }
            _spotLoading = true;
            string route = _findHash != 0 ? "move/find?h=" + _findHash : _recent ? "move/recent" : "move/near?yaw=" + Yaw();
            Mod.Ev("menu-list", "src=" + (_findHash != 0 ? "find" : _recent ? "recent" : "near") + " at=" + at);
            Net.Ask(route, Math.Max(0, at), ListRows, delegate(JObject a)
            {
                _spotLoading = false;
                Spots.Clear();
                if (!BotPages.Ok(a))
                {
                    _spotTotal = 0;
                    _spotAt = 0;
                    if (_tab == 2) Answer("list", a);
                    return;
                }
                foreach (Row row in BotPages.RowsOf(a))
                {
                    Spot s = new Spot();
                    string[] parts = (row.Id ?? "").Split(':');
                    uint id, hash;
                    if (parts.Length < 2 || !uint.TryParse(parts[0], out id) || !uint.TryParse(parts[1], out hash)) continue;
                    s.Id = id;
                    s.Hash = hash;
                    s.Name = row.Label != null ? row.Label() : "";
                    s.Detail = row.Detail != null ? row.Detail() : "";
                    Spots.Add(s);
                }
                if (_autoPick && Spots.Count > 0)
                {
                    _pick = Spots[0];
                    Mod.Ev("menu-move-pick", "id=" + _pick.Id + " hash=" + _pick.Hash + " name=" + Token(_pick.Name) + " via=find");
                }
                _autoPick = false;
                _spotTotal = BotPages.Int(a, "total", Spots.Count);
                _spotAt = BotPages.Int(a, "at", 0);
                string st = BotPages.Str(a, "status");
                if (_tab == 2) Say(st.Length > 0 ? st : (Spots.Count == 0 ? "Nothing here." : ""), Grey);
                Mod.Ev("menu-list-got", "n=" + Spots.Count + " total=" + _spotTotal);
                _dirty = true;
            });
            _dirty = true;
        }

        static string Yaw()
        {
            PlayerController pc = PlayerController.Current;
            float y = pc != null && pc.Head != null ? pc.Head.eulerAngles.y : 0f;
            return y.ToString("0", CultureInfo.InvariantCulture);
        }

        static void MovePress(string id)
        {
            if (id == "src:near" || id == "src:recent")
            {
                _recent = id == "src:recent";
                _findHash = 0;
                FetchSpots(0);
                return;
            }
            if (id == "refresh") { FetchSpots(_spotAt); return; }
            if (id == "prev" || id == "next")
            {
                int at = _spotAt + (id == "next" ? ListRows : -ListRows);
                if (at < 0 || at >= Math.Max(1, _spotTotal)) return;
                FetchSpots(at);
                return;
            }
            if (id.StartsWith("row:"))
            {
                int i = int.Parse(id.Substring(4));
                if (i >= Spots.Count) return;
                _pick = Spots[i];
                Mod.Ev("menu-move-pick", "id=" + _pick.Id + " hash=" + _pick.Hash + " name=" + Token(_pick.Name));
                if (Prefs.Handles) Say("Grab an arrow to slide it, a ring to turn it.", Grey);
                return;
            }
            if (id == "step:val" || id == "deg:val") { StartNumber(id.Substring(0, id.IndexOf(':'))); return; }
            if (id == "step:-" || id == "step:+")
            {
                if (_numFor.Length > 0) { _numFor = ""; HideKeyboard(); }
                _stepValue = Next(Steps, _stepValue, id == "step:+");
                Remember();
                Mod.Ev("menu-number", "step=" + Num(_stepValue, "0.###"));
                return;
            }
            if (id == "deg:-" || id == "deg:+")
            {
                if (_numFor.Length > 0) { _numFor = ""; HideKeyboard(); }
                _degValue = Next(Degrees, _degValue, id == "deg:+");
                Remember();
                Mod.Ev("menu-number", "deg=" + Num(_degValue, "0.#"));
                return;
            }
            if (_pick == null) { Say("Pick something to move first.", Bad); return; }
            if (Handles.Dragging) { Say("Let go of the handle first.", Grey); return; }
            if (Net.Busy) { Say("Waiting for the bot.", Grey); return; }
            if (id == "remove")
            {
                float at = Time.unscaledTime;
                if (_removeUntil <= 0f || at >= _removeUntil)
                {
                    _removeUntil = at + 3f;
                    Mod.Ev("menu-remove", "step=armed id=" + _pick.Id);
                    Say("Tap Remove again to delete " + _pick.Name + ". This cannot be undone.", Gold);
                    return;
                }
                _removeUntil = 0f;
                Spot gone = _pick;
                Mod.Ev("menu-remove", "step=sent id=" + gone.Id + " hash=" + gone.Hash);
                Net.Ask("move/remove?id=" + gone.Id + "&h=" + gone.Hash, 0, 1, delegate(JObject a)
                {
                    Answer("remove", a);
                    if (!BotPages.Ok(a)) return;
                    if (_pick == gone) _pick = null;
                    Spots.Remove(gone);
                    _dirty = true;
                });
                Say("Asking the bot.", Grey);
                return;
            }
            if (id == "mvundo")
            {
                Mod.Ev("menu-move", "id=" + _pick.Id + " dir=undo");
                Net.Ask("move/undo?id=" + _pick.Id + "&h=" + _pick.Hash, 0, 1, delegate(JObject a) { Answer("move-undo", a); });
                Say("Asking the bot.", Grey);
                return;
            }
            if (!id.StartsWith("mv:")) return;
            string dir = id.Substring(3);
            string step = Num(_stepValue, "0.###"), deg = Num(_degValue, "0.#");
            Mod.Ev("menu-move", "id=" + _pick.Id + " dir=" + dir + " step=" + step + " deg=" + deg + " yaw=" + Yaw());
            Net.Ask("move/do?id=" + _pick.Id + "&h=" + _pick.Hash + "&dir=" + dir + "&step=" + step + "&deg=" + deg + "&yaw=" + Yaw(), 0, 1,
                delegate(JObject a) { Answer("move", a); });
            Say("Asking the bot.", Grey);
        }

        static void Pad(string id, string text, Color c)
        {
            MenuPad p;
            if (!Pads.TryGetValue(id, out p)) return;
            p.Dim = c == Grey && p.Role != Field;
            p.Label.Show(text, id == _flash ? Gold : c);
        }

        static void Lit(string id, bool on)
        {
            MenuPad p;
            if (!Pads.TryGetValue(id, out p) || p.Face == null) return;
            bool down = Touch.Down == id;
            Color face = Faces[p.Role], frame = Frames[p.Role], shine = Shines[p.Role];
            if (down)
            {
                face = FaceDown;
                frame = FrameDown;
                shine = FaceDown;
            }
            else if (on)
            {
                face = FaceOn;
                frame = FramePick;
                shine = ShineOn;
            }
            else if (p.Dim)
            {
                face = FaceDim;
                frame = FrameDim;
                shine = FaceDim;
            }
            MenuPaint.Tint(p.Face, face, MenuPaint.QueueFace);
            MenuPaint.Tint(p.Frame, frame, MenuPaint.QueueFrame);
            MenuPaint.Tint(p.Shine, shine, MenuPaint.QueueShine);
            Active(p.Shadow, p.Shown && !down);
        }

        static void Draw()
        {
            _dirty = false;
            if (_root == null) return;
            bool spawnTab = _tab == 0 || _tab == 1, typeTab = _tab == 3, setTab = _tab == 4;
            Active(_panelLeft, !typeTab && !setTab);
            Active(_panelRight, !typeTab && !setTab);
            Active(_panelWide, typeTab || setTab);
            for (int pg = 0; pg < SetPages.Length; pg++) foreach (string n in SetPages[pg]) Show(Pads[n], setTab && pg == _setPage);
            bool spawner = MayOpen("spawn"), mover = MayOpen("move");
            Show(Pads["tab:prefab"], !setTab && spawner);
            Show(Pads["tab:item"], !setTab && spawner);
            Show(Pads["tab:move"], !setTab && mover);
            foreach (string n in SetTabs) Show(Pads[n], setTab);
            Show(Pads["settings"], !typeTab);
            Pads["search"].Role = typeTab ? Plain : Field;
            Show(Pads["send"], typeTab);
            Show(Pads["wipe"], typeTab);
            Show(Pads["prev"], !typeTab && !setTab);
            Show(Pads["next"], !typeTab && !setTab);
            foreach (MenuLabel l in TypeLines) l.Visible(typeTab);
            _pageText.Visible(!typeTab && !setTab);
            Show(Pads["search"], spawnTab);
            Show(Pads["clear"], spawnTab);
            foreach (Tile t in TileList) Show(t.Pad, spawnTab);
            for (int i = 0; i < Amounts.Length; i++) Show(Pads["amt:" + i], spawnTab);
            Show(Pads["spawn"], spawnTab);
            Show(Pads["undo"], spawnTab);
            Show(Pads["find"], spawnTab);
            foreach (string n in CountPads) Show(Pads[n], spawnTab);
            Show(Pads["remove"], _tab == 2);
            bool moveTab = _tab == 2;
            Show(Pads["src:near"], moveTab);
            Show(Pads["src:recent"], moveTab);
            Show(Pads["refresh"], moveTab);
            for (int i = 0; i < ListRows; i++) Show(Pads["row:" + i], moveTab && i < Spots.Count);
            foreach (string d in MoveDirs) Show(Pads["mv:" + d], moveTab && (!Prefs.Compass || Array.IndexOf(LookOnly, d) < 0));
            foreach (string d in CompassDirs) Show(Pads["mv:" + d], moveTab && Prefs.Compass);
            foreach (string n in NumberPads) Show(Pads[n], moveTab);
            Show(Pads["mvundo"], moveTab);

            _title.Show(_tab == 0 ? "Spawn a prefab" : _tab == 1 ? "Spawn an item" : _tab == 2 ? "Move things" : setTab ? "Settings" : "Type " + MenuText.Cut(_typeName, 24), Ink);
            Pad("mark", "Mark", Ink);
            Pad("pin", _pinned ? "Pinned" : "Pin here", Ink);
            Pad("close", "Close", Ink);
            Pad("tab:prefab", "Prefabs", Ink);
            Pad("tab:item", "Items", Ink);
            Pad("tab:move", "Move", Ink);
            Lit("tab:prefab", _tab == 0);
            Lit("tab:item", _tab == 1);
            Lit("tab:move", _tab == 2);
            Lit("mark", false);
            Lit("pin", _pinned);
            Lit("close", false);
            Pad("settings", setTab ? "Done" : "Settings", Ink);
            Lit("settings", setTab);
            _status.Show(MenuText.Cut(_statusText, MenuText.CharsFor(typeTab ? W - 0.02f : W - 0.15f, StatusText)), _statusColour);
            if (spawnTab) DrawSpawn();
            else if (moveTab) DrawMove();
            else if (setTab) DrawSettings();
            else DrawType();
        }

        static void HideSpawnVisuals()
        {
            foreach (Tile t in TileList)
            {
                t.Shows = null;
                Active(t.Strip, false);
                t.Letter.Visible(false);
                t.Name.Visible(false);
                t.Picture.gameObject.SetActive(false);
            }
            _detailPicture.gameObject.SetActive(false);
            _detailLetter.Visible(false);
            _detailName.Visible(false);
            Show(Pads["material"], false);
            Show(Pads["forged"], false);
        }

        static void DrawSettings()
        {
            HideSpawnVisuals();
            _moveName.Visible(false);
            _detailInfo.Visible(false);
            foreach (Tile t in TileList) Show(t.Pad, false);
            for (int i = 0; i < SetTabs.Length; i++)
            {
                Pad(SetTabs[i], SetTabNames[i], Ink);
                Lit(SetTabs[i], i == _setPage);
            }
            if (_setPage == 1)
            {
                Set("set:theme", "Theme: " + Look.NameOf(Look.Themes, Look.ThemeNames, Prefs.Theme), false);
                Set("set:accent", "Accent: " + Look.NameOf(Look.Accents, Look.AccentNames, Prefs.Accent), true);
                Set("set:bright", "Panels: " + Look.NameOf(Look.Brightness, Look.BrightnessNames, Prefs.Bright).ToLowerInvariant(), false);
                Set("set:ink", "Tablet text: " + Look.NameOf(Look.Inks, Look.InkNames, Prefs.TabletInk).ToLowerInvariant(), false);
                Pad("set:lookreset", "Look back to the defaults", Ink);
                Lit("set:lookreset", false);
                if (_statusText.Length == 0) _status.Show("Tap to change. Your menus, boards and tablet text change at once.", Grey);
                return;
            }
            if (_setPage == 2)
            {
                Set("set:floor", "Room floor: " + Look.NameOf(Look.Paints, Look.PaintNames, Prefs.Floor).ToLowerInvariant(), false);
                Set("set:walls", "Room walls: " + Look.NameOf(Look.Paints, Look.PaintNames, Prefs.Walls).ToLowerInvariant(), false);
                Set("set:void", "Sky around it: " + Look.NameOf(Look.Paints, Look.PaintNames, Prefs.VoidPaint).ToLowerInvariant(), false);
                Set("set:boards", "Board size: " + Look.BoardScale.ToString("0.0", CultureInfo.InvariantCulture) + "x", false);
                Set("set:map", "Map screen: " + Look.MapSizeNames[Mathf.Clamp(Prefs.MapSize, 0, Look.MapSizes.Length - 1)], false);
                Set("set:hidden", Prefs.Hidden.Count > 0 ? "Show " + Prefs.Hidden.Count + " hidden board" + (Prefs.Hidden.Count == 1 ? "" : "s") : "No hidden boards", Prefs.Hidden.Count > 0);
                bool armed = Time.unscaledTime < _layoutUntil;
                Set("set:layout", armed ? "Tap again: reset the layout" : "Boards back on their walls" + (Prefs.Layout.Count > 0 ? " (" + Prefs.Layout.Count + " moved)" : ""), armed);
                Pad("set:roomreset", "Room look back to the defaults", Ink);
                Lit("set:roomreset", false);
                if (_statusText.Length == 0) _status.Show("Move a board: tap Move on it, close your hand on it and carry it.", Grey);
                return;
            }
            Set("set:handles", "Grab handles: " + (Prefs.Handles ? "on" : "off"), Prefs.Handles);
            Set("set:buttons", "Move buttons: " + (Prefs.Compass ? "compass" : "where I look"), Prefs.Compass);
            Set("set:axes", "Handle axes: " + (Prefs.OwnAxes ? "its own" : "the world"), Prefs.OwnAxes);
            Set("set:snap", "Handles snap to steps: " + (Prefs.Snap ? "on" : "off"), Prefs.Snap);
            Set("set:menu", "Menu opens: " + (Prefs.Pinned ? "in front of you" : "on your tablet"), Prefs.Pinned);
            Set("set:buzz", "Button buzz: " + (Prefs.Buzz ? "on" : "off"), Prefs.Buzz);
            Set("set:fist", "Press with a fist: " + (Prefs.FistPress ? "yes" : "no"), Prefs.FistPress);
            Pad("set:reset", "Back to the defaults", Ink);
            Lit("set:reset", false);
            if (_statusText.Length == 0) _status.Show("Tap a setting to change it. Saved on this PC.", Grey);
        }

        static void Set(string id, string text, bool on)
        {
            Pad(id, text, Ink);
            Lit(id, on);
        }

        static void DrawType()
        {
            HideSpawnVisuals();
            _moveName.Visible(false);
            _detailInfo.Visible(false);
            int width = MenuText.CharsFor(W - 0.06f, 0.026f);
            List<string> lines = Mod.Wrap(_typed, Math.Max(10, width));
            for (int i = 0; i < TypeLines.Length; i++)
            {
                string s = i < lines.Count ? lines[i] : "";
                if (i == 0 && lines.Count == 0) s = _kbShown ? "Type on the keyboard below" : "Tap Keyboard to type";
                TypeLines[i].Show(s, lines.Count == 0 ? Grey : Ink);
            }
            Pad("send", "Send to the tablet", _typed.Trim().Length > 0 ? Ink : Grey);
            Lit("send", false);
            Pad("wipe", "Clear", Ink);
            Lit("wipe", false);
            Show(Pads["search"], !_kbShown);
            Pad("search", "Keyboard", Ink);
            Lit("search", false);
            if (_statusText.Length == 0 || _statusText.StartsWith("Typed ")) _statusText = "Typed " + _typed.Length + " of " + _typeMax;
            _status.Show(_statusText, Grey);
        }

        static void DrawSpawn()
        {
            int chars = MenuText.CharsFor(0.42f, PadText);
            Pad("search", _search.Length > 0 ? "Search: " + MenuText.Cut(_search, chars - 8) : (_kbShown ? "Type on the keyboard" : "Tap to search"), _search.Length > 0 ? Ink : Grey);
            Lit("search", _kbShown);
            Pad("clear", "Clear", _search.Length > 0 ? Ink : Grey);
            Lit("clear", false);
            int first = _page * Tiles;
            int nameChars = MenuText.CharsFor(TileW - 0.008f, SmallText);
            for (int i = 0; i < TileList.Count; i++)
            {
                Tile t = TileList[i];
                Thing th = first + i < _results.Count ? _results[first + i] : null;
                t.Shows = th;
                Show(t.Pad, th != null);
                Active(t.Strip, th != null);
                t.Name.Visible(th != null);
                if (th == null)
                {
                    t.Letter.Visible(false);
                    t.Picture.gameObject.SetActive(false);
                    continue;
                }
                t.Name.Show(MenuText.Cut(th.Name, nameChars), _selected == th ? Gold : Ink);
                Picture(t.Picture, t.PictureLook, t.Letter, th, PictureBox, t.Pad.X, t.Pad.Y + 0.011f);
                Lit(t.Pad.Id, _selected == th);
            }
            Pad("prev", "Prev", _page > 0 ? Ink : Grey);
            Pad("next", "Next", _page < Pages - 1 ? Ink : Grey);
            Lit("prev", false);
            Lit("next", false);
            _pageText.Show(_results.Count == 0 ? "Nothing matches" : "Page " + (_page + 1) + " of " + Pages + "  (" + _results.Count + ")", Grey);

            _moveName.Visible(false);
            bool sel = _selected != null;
            _detailName.Visible(sel);
            _detailInfo.Visible(true);
            MenuText.Put(_detailInfo, PanelX, 0.082f, TextZ, SmallText);
            if (sel)
            {
                _detailName.Show(MenuText.Cut(_selected.Name, MenuText.CharsFor(PanelW, StatusText)), Ink);
                _detailInfo.Show((_selected.Item ? "Item" : "Prefab") + " " + _selected.Hash + "   Amount " + AmountNow(), Grey);
                Picture(_detailPicture, _detailLook, _detailLetter, _selected, 0.085f, PanelX, 0.168f);
            }
            else
            {
                _detailInfo.Show("Pick something on the left", Grey);
                _detailPicture.gameObject.SetActive(false);
                _detailLetter.Visible(false);
            }
            for (int i = 0; i < Amounts.Length; i++)
            {
                string id = "amt:" + i;
                int v = sel && !_selected.Item ? PrefabAmounts[i] : Amounts[i];
                Pad(id, v.ToString(CultureInfo.InvariantCulture), Ink);
                Lit(id, AmountNow() == v);
            }
            Pad("count:-", "-", AmountNow() > 1 ? Ink : Grey);
            Pad("count:+", "+", AmountNow() < AmountMax() ? Ink : Grey);
            Pad("count:val", _numFor == "count" ? "Amount " + _num + "_" : "Amount " + AmountNow(), _numFor == "count" ? Gold : Ink);
            foreach (string n in CountPads) Lit(n, n == _numFor + ":val");
            Pad("find", _justMade != null ? "Move it" : "Find nearest", sel || _justMade != null ? Ink : Grey);
            Lit("find", false);
            bool mat = sel && _selected.Material, forge = sel && _selected.Item;
            Show(Pads["material"], mat);
            Show(Pads["forged"], forge);
            Pad("material", "Material: " + MaterialNames[_material], Ink);
            Lit("material", _material > 0);
            Pad("forged", "Forged: " + (_forged ? "yes" : "no"), Ink);
            Lit("forged", _forged);
            Pad("spawn", sel ? "Spawn " + AmountNow() : "Spawn", sel ? Ink : Grey);
            Lit("spawn", false);
            bool armed = _undoUntil > 0f && Time.unscaledTime < _undoUntil;
            Pad("undo", armed ? "Tap again to undo" : "Undo last spawn", armed ? Gold : Ink);
            Lit("undo", armed);
        }

        static void Picture(Transform quad, MeshRenderer look, MenuLabel letter, Thing th, float box, float x, float y)
        {
            uint pic = Icons.Find(th.Hash, th.Name);
            Texture2D tex = pic != 0 ? Icons.Get(pic) : null;
            if (tex != null)
            {
                float aw = tex.width, ah = tex.height;
                float k = Math.Max(aw, ah);
                quad.localScale = new Vector3(box * aw / k, box * ah / k, 1f);
                quad.localPosition = new Vector3(x, y, PictureZ);
                look.sharedMaterial.mainTexture = tex;
                if (!quad.gameObject.activeSelf) quad.gameObject.SetActive(true);
                letter.Visible(false);
                return;
            }
            quad.gameObject.SetActive(false);
            letter.Visible(true);
            string first = th.Name.Length > 0 ? th.Name.Substring(0, 1).ToUpperInvariant() : "?";
            letter.Show(first, Grey);
        }

        static void DrawMove()
        {
            HideSpawnVisuals();
            Pad("src:near", "Near me", Ink);
            Pad("src:recent", "Recently spawned", Ink);
            Pad("refresh", "Refresh", Ink);
            Lit("src:near", !_recent && _findHash == 0);
            Lit("src:recent", _recent && _findHash == 0);
            Lit("refresh", false);
            int chars = MenuText.CharsFor(0.58f, PadText);
            for (int i = 0; i < ListRows; i++)
            {
                if (i >= Spots.Count) continue;
                Spot s = Spots[i];
                string id = "row:" + i;
                string tail = s.Detail.Length > 0 ? "   " + s.Detail : "";
                Pad(id, MenuText.Cut(s.Name, Math.Max(6, chars - tail.Length)) + tail, Ink);
                Lit(id, _pick != null && _pick.Id == s.Id);
            }
            int pages = Math.Max(1, (_spotTotal + ListRows - 1) / ListRows);
            int page = _spotAt / ListRows + 1;
            Pad("prev", "Prev", _spotAt > 0 ? Ink : Grey);
            Pad("next", "Next", page < pages ? Ink : Grey);
            Lit("prev", false);
            Lit("next", false);
            _pageText.Show(_spotLoading ? "Asking the bot" : (_spotTotal == 0 ? "" : "Page " + page + " of " + pages + "  (" + _spotTotal + ")"), Grey);
            _moveName.Visible(true);
            _moveName.Show(_pick == null ? "Pick something on the left" : MenuText.Cut(_pick.Name, MenuText.CharsFor(PanelW, StatusText)) + " (" + _pick.Id + ")", _pick == null ? Grey : Ink);
            _detailInfo.Visible(true);
            _detailInfo.Show(Prefs.Compass ? "North is +Z, turns use its own axes" : "Moves follow where you look", Grey);
            MenuText.Put(_detailInfo, PanelX, 0.188f, TextZ, SmallText);
            for (int i = 0; i < MoveDirs.Length; i++)
            {
                Pad("mv:" + MoveDirs[i], MoveLabels[i], _pick != null ? Ink : Grey);
                Lit("mv:" + MoveDirs[i], false);
            }
            for (int i = 0; i < CompassDirs.Length; i++)
            {
                Pad("mv:" + CompassDirs[i], CompassLabels[i], _pick != null ? Ink : Grey);
                Lit("mv:" + CompassDirs[i], false);
            }
            Pad("step:-", "-", _stepValue > Steps[0] + 1e-4f ? Ink : Grey);
            Pad("step:+", "+", _stepValue < Steps[Steps.Length - 1] - 1e-4f ? Ink : Grey);
            Pad("deg:-", "-", _degValue > Degrees[0] + 1e-4f ? Ink : Grey);
            Pad("deg:+", "+", _degValue < Degrees[Degrees.Length - 1] - 1e-4f ? Ink : Grey);
            Pad("step:val", _numFor == "step" ? "Step " + _num + "_ m" : "Step " + Num(_stepValue, "0.###") + " m", _numFor == "step" ? Gold : Ink);
            Pad("deg:val", _numFor == "deg" ? "Angle " + _num + "_ deg" : "Angle " + Num(_degValue, "0.#") + " deg", _numFor == "deg" ? Gold : Ink);
            foreach (string n in NumberPads) Lit(n, n == _numFor + ":val");
            Pad("mvundo", "Undo move", _pick != null ? Ink : Grey);
            bool rm = _removeUntil > 0f && Time.unscaledTime < _removeUntil;
            Pad("remove", rm ? "Tap again" : "Remove", _pick != null ? (rm ? Gold : Ink) : Grey);
            Lit("remove", rm);
            Lit("mvundo", false);
        }

        internal static string Drive(string verb, string arg)
        {
            if (verb == "room") return Room.Drive(arg ?? "");
            if (verb == "handles") return Handles.Drive(arg ?? "");
            if (verb == "sky") return Sky.Drive(arg ?? "");
            if (verb == "prefs") return Prefs.Line();
            if (verb == "look") return Look.Drive(arg ?? "");
            if (verb == "mirror") return Mirror.Drive(arg ?? "");
            if (verb == "open")
            {
                Request(arg);
                return "requested " + (arg ?? "prefab");
            }
            if (!IsOpen) return "closed";
            if (verb == "press")
            {
                string id = PadByLabel(arg);
                if (id == null) return "no pad " + arg;
                Pressed(id);
                return "pressed " + id;
            }
            if (verb == "type")
            {
                if (!_kbShown) ShowKeyboard();
                if (_kb != null && _kbShown) _kb.Input = arg ?? "";
                OnTyped(arg ?? "");
                return "typed " + _search + " n=" + _results.Count;
            }
            if (verb == "where")
            {
                string id = PadByLabel(arg);
                MenuPad p;
                if (id == null || !Pads.TryGetValue(id, out p)) return "no pad " + arg;
                Vector3 w = _root.transform.TransformPoint(new Vector3(p.X, p.Y, -0.004f));
                Vector3 n = _root.transform.TransformDirection(new Vector3(0f, 0f, -1f));
                return "at " + V(w) + " normal " + V(n) + " id " + id;
            }
            if (verb == "state") return State();
            if (verb == "home")
            {
                _pinned = true;
                Home();
                return "home";
            }
            return "unknown " + verb;
        }

        static string V(Vector3 v)
        {
            return v.x.ToString("0.0000", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.0000", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.0000", CultureInfo.InvariantCulture);
        }

        static string PadByLabel(string want)
        {
            if (string.IsNullOrEmpty(want)) return null;
            if (Pads.ContainsKey(want)) return want;
            foreach (MenuPad p in PadList)
                if (p.Shown && p.Label != null && string.Equals(p.Label.Text, want, StringComparison.OrdinalIgnoreCase)) return p.Id;
            foreach (MenuPad p in PadList)
                if (p.Shown && p.Label != null && p.Label.Text.StartsWith(want, StringComparison.OrdinalIgnoreCase)) return p.Id;
            foreach (Tile t in TileList)
                if (t.Shows != null && string.Equals(t.Shows.Name, want, StringComparison.OrdinalIgnoreCase)) return t.Pad.Id;
            return null;
        }

        static string State()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("tab=").Append(TabName(_tab)).Append(" search=").Append(Token(_search)).Append(" results=").Append(_results.Count)
                .Append(" page=").Append(_page + 1).Append("/").Append(Pages)
                .Append(" selected=").Append(_selected == null ? "-" : _selected.Hash + ":" + Token(_selected.Name))
                .Append(" amount=").Append(AmountNow()).Append(" material=").Append(_material > 0 ? MaterialValues[_material] : "none")
                .Append(" forged=").Append(_forged ? 1 : 0).Append(" keyboard=").Append(_kbShown ? 1 : 0)
                .Append(" live=").Append(Icons.Live).Append(" decoded=").Append(Icons.Decoded)
                .Append(" spots=").Append(Spots.Count).Append("/").Append(_spotTotal)
                .Append(" pick=").Append(_pick == null ? "-" : _pick.Id + ":" + _pick.Hash)
                .Append(" typed=").Append(Token(_typed)).Append(" typeopt=").Append(Token(_typeName))
                .Append(" pinned=").Append(_pinned ? 1 : 0).Append(" follow=").Append(FollowError().ToString("0.000", CultureInfo.InvariantCulture))
                .Append(" step=").Append(Num(_stepValue, "0.###")).Append(" deg=").Append(Num(_degValue, "0.#")).Append(" numfor=").Append(Token(_numFor))
                .Append(" made=").Append(_justMade == null ? "-" : _justMade.Id + ":" + _justMade.Hash)
                .Append(" ").Append(Prefs.Line()).Append(" ").Append(Handles.Brief())
                .Append(" status=").Append(Token(_statusText));
            if (_kbShown && _kb != null) sb.Append(" kbat=").Append(V(_kb.transform.position)).Append(" kbhalf=").Append(_kbHalf.ToString("0.000", CultureInfo.InvariantCulture));
            int pics = 0, letters = 0;
            foreach (Tile t in TileList)
            {
                if (t.Shows == null) continue;
                if (t.Picture.gameObject.activeSelf) pics++;
                else letters++;
            }
            sb.Append(" tilepics=").Append(pics).Append(" tileletters=").Append(letters);
            sb.Append(" tiles=");
            for (int i = 0; i < TileList.Count; i++)
                if (TileList[i].Shows != null) sb.Append(i == 0 ? "" : "|").Append(TileList[i].Shows.Hash);
            sb.Append(" tilenames=");
            for (int i = 0; i < TileList.Count; i++)
                if (TileList[i].Shows != null) sb.Append(i == 0 ? "" : "|").Append(Token(TileList[i].Shows.Name));
            sb.Append(" rows=");
            for (int i = 0; i < Spots.Count; i++) sb.Append(i == 0 ? "" : "|").Append(Spots[i].Id).Append(":").Append(Token(Spots[i].Name));
            if (_root != null)
            {
                PlayerController pc = PlayerController.Current;
                float d = pc != null && pc.Head != null ? Vector3.Distance(pc.Head.position, _root.transform.position) : -1f;
                sb.Append(" board=").Append(V(_root.transform.position)).Append(" dist=").Append(d.ToString("0.00", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }
    }
}
