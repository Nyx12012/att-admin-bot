using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BotCore.Client
{
    internal static class Room
    {
        const float W = BigMenu.W, H = BigMenu.H;
        const float Radius = 1.25f, Lower = 0.2f, Tilt = 8f, Leave = 3.5f, MapEvery = 4f, RingScale = 1.4f;
        const float WallGap = 0.35f, WallOff = 0.06f, BoardY = 1.35f, MapY0 = 1.5f, Snap = 0.4f, ArrangeFor = 20f;
        const float OpenBelow = 0.35f, CloseAbove = 0.6f;
        const int Per = 7, Dots = 16, BackMost = 12, ListRows = 6;
        const float TextZ = -0.009f, PictureZ = -0.008f, ShineZ = -0.0075f, FaceZ = -0.007f, FrameZ = -0.006f, ShadowZ = -0.005f, PanelZ = -0.003f;
        const float Sink = 0.003f, Edge = 0.002f, Drop = 0.0045f, ShineH = 0.0035f;
        const float HeadY = 0.272f, BodyTop = 0.236f, RowTop = 0.19f, RowPitch = 0.056f, RowH = 0.046f, PagerY = -0.2f, StatusY = -0.272f;
        const float MapX = -0.19f, MapY = -0.02f, MapSide = 0.44f, SideX = 0.25f, SideW = 0.4f, DotSize = 0.022f;
        const float ListTop = 0.1f, ListPitch = 0.048f, ListH = 0.04f, ListHeadY = 0.148f, ListPagerY = -0.19f;
        const float PadText = 0.018f, SmallText = 0.0135f, TitleText = 0.03f, StatusText = 0.016f;
        static readonly string[] RingAreas = new string[] { "players", "map", "cleanup", "commands", "spawn", "server" };
        static readonly string[][] WallAreas = new string[][]
        {
            new string[] { "map" },
            new string[] { "players", "cleanup", "server" },
            new string[] { "commands", "actions", "plots" },
            new string[] { "spawn", "shop", "sell" },
        };
        static readonly Vector3[] WallDirs = new Vector3[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        static readonly float[] Ranges = new float[] { 0f, 1000f, 200f, 50f };
        static readonly string[] RangeNames = new string[] { "Whole", "1 km", "200 m", "50 m" };
        static readonly Color MapTint = new Color(0.62f, 0.62f, 0.62f, 1f);
        static readonly Color GridC = new Color(0.25f, 0.18f, 0.11f, 1f);
        static readonly Color MapBg = new Color(0.1f, 0.07f, 0.045f, 1f);

        sealed class Line
        {
            internal string Key = "", Mode = "", Label = "", Detail = "";
            internal bool Confirm, Warn, Text;
        }

        sealed class View
        {
            internal string Route = "", Title = "", Status = "";
            internal readonly List<Line> Lines = new List<Line>();
            internal int At, Total;
            internal bool Paged, Bad;
        }

        sealed class Dot
        {
            internal string Key = "", Name = "";
            internal float X, Z;
            internal int Hp;
        }

        sealed class Board
        {
            internal string Area = "", Name = "";
            internal int Slot, Wall = -1;
            internal float Scale = RingScale;
            internal GameObject Root;
            internal Transform Staging, Picture, YouMark;
            internal Mesh PictureMesh;
            internal Vector4 Uv = new Vector4(-1f, -1f, -1f, -1f);
            internal readonly MenuTouch Touch = new MenuTouch();
            internal readonly List<MenuPad> Pads = new List<MenuPad>();
            internal readonly Dictionary<string, MenuPad> ById = new Dictionary<string, MenuPad>();
            internal readonly List<MenuLabel> Labels = new List<MenuLabel>();
            internal MenuLabel Title, Status, PageText, You, North, ScaleText, ListHead;
            internal readonly MenuLabel[] Names = new MenuLabel[Per], Details = new MenuLabel[Per];
            internal readonly MenuLabel[] DotNames = new MenuLabel[Dots];
            internal View Now;
            internal readonly List<View> Back = new List<View>();
            internal bool Loading, Dirty;
            internal int Gen;
            internal string Armed, Flash, LastDown, Note = "", RetryRoute, Home;
            internal float ArmedUntil, FlashUntil, NoteUntil, RetryAt;
            internal int RetryAtRow, RetryHow, Retries;
            internal Color NoteColour = Color.white;
        }

        internal static bool IsOpen, SkyMode;
        internal static string PlotName;
        static Vector3 _plotAt;
        static Quaternion _plotRot = Quaternion.identity;
        static bool _want;
        static readonly List<Board> Boards = new List<Board>();
        static readonly List<Dot> DotList = new List<Dot>();
        static readonly float[] Xs = new float[2], Ys = new float[2], Zs = new float[2];
        static Vector3 _centre;
        static Quaternion _facing = Quaternion.identity;
        static int _range = 2, _seenRebuilds, _mapGen, _setAt, _setTotal, _listPage;
        static float _mapAt, _mapDrawAt, _refreshAt, _refreshAt2;
        static bool _mapLoading, _mapTried, _rangeSet;
        static Texture _mapTex;
        static Material _mapMat;
        static Vector2 _mapMin, _mapMax;
        static List<int> _filter;
        static string _ring;
        static float _ringUntil;
        static Board _arr;
        static float _arrUntil;
        static int _dragHand = -1;
        static bool _dragVirtual;
        static Vector3 _dragOff;
        const string Slow = "Slow down a little.";
        static readonly bool[] Closed = new bool[2];

        static bool HasMap
        {
            get { return _mapMat != null; }
        }
        static string _health = "";

        internal static void Request()
        {
            _want = true;
        }

        internal static void OpenPlot(string plot, Vector3 at, Quaternion rot)
        {
            if (IsOpen) Shut("plot board");
            SkyMode = false;
            PlotName = plot;
            _plotAt = at;
            _plotRot = rot;
            _want = true;
        }

        internal static void Repaint()
        {
            if (!IsOpen) return;
            bool sky = SkyMode;
            Shut("repaint");
            SkyMode = sky;
            _want = true;
        }

        internal static void Tick()
        {
            if (_want)
            {
                _want = false;
                if (IsOpen) Recentre();
                else Open();
            }
            if (!IsOpen) return;
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.Head == null || Boards.Count == 0)
            {
                Shut("gone");
                return;
            }
            Vector3 flat = pc.Head.position - _centre;
            flat.y = 0f;
            float away = PlotName != null ? Leave + 1.5f : Leave;
            if (!SkyMode && flat.sqrMagnitude > away * away && _arr == null)
            {
                Shut("walked away");
                return;
            }
            float now = Time.unscaledTime;
            Fingers(pc, now);
            if (!IsOpen) return;
            Carry(pc, now);
            Board map = Find("map");
            if (map != null && !_mapLoading && now >= _mapAt) FetchMap();
            if (_ring != null && now >= _ringUntil)
            {
                _ring = null;
                if (map != null) map.Dirty = true;
            }
            foreach (Board b in Boards)
            {
                Settle(b);
                if (b.Flash != null && now >= b.FlashUntil)
                {
                    b.Flash = null;
                    b.Dirty = true;
                }
                if (b.Armed != null && now >= b.ArmedUntil)
                {
                    b.Armed = null;
                    b.Dirty = true;
                }
                if (b.NoteUntil > 0f && now >= b.NoteUntil)
                {
                    b.NoteUntil = 0f;
                    b.Note = "";
                    b.Dirty = true;
                }
                if (b.RetryRoute != null && now >= b.RetryAt)
                {
                    string route = b.RetryRoute;
                    b.RetryRoute = null;
                    Fetch(b, route, b.RetryAtRow, b.RetryHow, b.Retries);
                }
                if (b.Area == "map" && now >= _mapDrawAt)
                {
                    b.Dirty = true;
                    _mapDrawAt = now + 0.1f;
                }
                if (b.Dirty) Draw(b, pc);
            }
            if (MenuText.Rebuilds != _seenRebuilds || (_refreshAt > 0f && now >= _refreshAt) || (_refreshAt2 > 0f && now >= _refreshAt2))
            {
                _seenRebuilds = MenuText.Rebuilds;
                if (_refreshAt > 0f && now >= _refreshAt) _refreshAt = 0f;
                else if (_refreshAt2 > 0f && now >= _refreshAt2) _refreshAt2 = 0f;
                foreach (Board b in Boards) foreach (MenuLabel l in b.Labels) l.Refresh();
            }
        }

        static void Open()
        {
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.Head == null)
            {
                Mod.Say("The control room opens once you are in a world.");
                return;
            }
            Menu m = Net.Current;
            if (m == null || (PlotName == null && !m.Pages.Contains("players")))
            {
                Mod.Say(PlotName != null ? "The bot is not on this server right now." : "The control room is for staff who can open the Players page.");
                Mod.Ev("room-refused", "why=no-players-page");
                PlotName = null;
                return;
            }
            if (!MenuPaint.Ready || !MenuText.Ready)
            {
                Mod.Say("The control room cannot be drawn in this game version.");
                return;
            }
            TextRenderer donor = BotTablet.TextDonor() ?? Signs.Donor();
            if (donor == null)
            {
                Mod.Say(PlotName != null ? "Open your bot tablet once, then touch the sign again." : "Open the bot tablet first, then press Control room there.");
                Mod.Ev("room-refused", "why=no-tablet-text");
                PlotName = null;
                return;
            }
            Prefs.Load();
            MenuText.Hook();
            if (!MenuText.Measured) MenuText.Measure(donor);
            Aim(pc);
            if (PlotName != null) _centre = _plotAt;
            FindMap(pc);
            if (!_rangeSet)
            {
                _rangeSet = true;
                _range = HasMap ? 0 : 2;
            }
            if (!HasMap && _range == 0) _range = 2;
            try { Build(donor, m); }
            catch (Exception e)
            {
                Mod.Log.Error("Building the control room failed: " + e);
                Clear();
                Mod.Say("The control room could not be built here, see the log.");
                return;
            }
            if (Boards.Count == 0)
            {
                Mod.Say("Every board is hidden. Settings, Room: Show hidden boards.");
                return;
            }
            IsOpen = true;
            Place();
            foreach (Board b in Boards) b.Root.SetActive(true);
            _seenRebuilds = MenuText.Rebuilds;
            _refreshAt = Time.unscaledTime + 0.4f;
            _refreshAt2 = Time.unscaledTime + 2f;
            _mapAt = 0f;
            _mapLoading = false;
            _filter = null;
            StringBuilder names = new StringBuilder();
            foreach (Board b in Boards)
            {
                names.Append(names.Length == 0 ? "" : ",").Append(b.Area);
                if (b.Area != "map") Fetch(b, b.Home ?? b.Area, 0, 0);
            }
            Mod.Ev("room-open", "boards=" + names + " mode=" + (SkyMode ? "walls" : "ring") + " scale=" + Look.BoardScale.ToString("0.0", CultureInfo.InvariantCulture)
                + " map=" + (SkyMode ? Look.MapScale : Look.BoardScale).ToString("0.0", CultureInfo.InvariantCulture) + " moved=" + Prefs.Layout.Count + " hidden=" + Prefs.Hidden.Count);
        }

        static void Aim(PlayerController pc)
        {
            _centre = pc.Head.position;
            Vector3 f = Vector3.ProjectOnPlane(pc.Head.forward, Vector3.up);
            if (f.sqrMagnitude < 0.01f) f = Vector3.ProjectOnPlane(pc.transform.forward, Vector3.up);
            if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
            _facing = Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        static void Place()
        {
            if (PlotName != null)
            {
                foreach (Board b in Boards)
                {
                    b.Root.transform.position = _plotAt;
                    b.Root.transform.rotation = _plotRot;
                }
                return;
            }
            if (SkyMode)
            {
                PlaceWalls();
                return;
            }
            float r = Radius * Look.BoardScale / RingScale;
            foreach (Board b in Boards)
            {
                Quaternion yaw = _facing * Quaternion.Euler(0f, 60f * b.Slot, 0f);
                b.Root.transform.position = _centre + yaw * Vector3.forward * r + Vector3.down * Lower;
                b.Root.transform.rotation = yaw * Quaternion.Euler(Tilt, 0f, 0f);
            }
        }

        static void PlaceWalls()
        {
            Vector3 spot = Sky.Spot;
            float half = Sky.Half - WallOff;
            for (int w = 0; w < WallAreas.Length; w++)
            {
                List<Board> on = new List<Board>();
                foreach (string a in WallAreas[w])
                {
                    Board b = Find(a);
                    if (b != null) on.Add(b);
                }
                float total = 0f;
                foreach (Board b in on) total += W * b.Scale;
                total += WallGap * Math.Max(0, on.Count - 1);
                float x = -total / 2f;
                Quaternion rot = Quaternion.LookRotation(WallDirs[w], Vector3.up);
                foreach (Board b in on)
                {
                    float bw = W * b.Scale;
                    float along = x + bw / 2f;
                    x += bw + WallGap;
                    float y = b.Area == "map" ? Mathf.Max(MapY0, H * b.Scale / 2f + 0.35f) : BoardY;
                    b.Wall = w;
                    b.Root.transform.rotation = rot;
                    b.Root.transform.position = spot + Vector3.up * y + WallDirs[w] * half + rot * new Vector3(along, 0f, 0f);
                    Vector3 off;
                    float yaw;
                    if (Saved(b.Area, out off, out yaw))
                    {
                        b.Wall = -1;
                        b.Root.transform.position = spot + off;
                        b.Root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    }
                }
            }
        }

        static bool Saved(string area, out Vector3 off, out float yaw)
        {
            off = Vector3.zero;
            yaw = 0f;
            string v;
            if (!Prefs.Layout.TryGetValue(area, out v)) return false;
            string[] p = v.Split(',');
            float x, y, z, a;
            if (p.Length != 4 || !float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                || !float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z) || !float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out a)) return false;
            if (Mathf.Abs(x) > 20f || Mathf.Abs(z) > 20f || y < -2f || y > 8f) return false;
            off = new Vector3(x, y, z);
            yaw = a;
            return true;
        }

        static void Recentre()
        {
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.Head == null) return;
            Aim(pc);
            if (PlotName != null) _centre = _plotAt;
            Place();
            Mod.Ev("room-move", "why=again");
        }

        internal static void Close()
        {
            Shut("close");
        }

        static void Shut(string why)
        {
            bool was = IsOpen;
            IsOpen = false;
            PlotName = null;
            _arr = null;
            _dragHand = -1;
            Clear();
            if (was) Mod.Ev("room-close", "why=" + why.Replace(' ', '-'));
        }

        static void Clear()
        {
            foreach (Board b in Boards)
            {
                if (b.Root != null) UnityEngine.Object.Destroy(b.Root);
                if (b.PictureMesh != null) UnityEngine.Object.Destroy(b.PictureMesh);
            }
            Boards.Clear();
            DotList.Clear();
            _health = "";
            _filter = null;
        }

        static Board Find(string area)
        {
            foreach (Board b in Boards) if (b.Area == area) return b;
            return null;
        }

        static string TitleOf(string area)
        {
            switch (area)
            {
                case "players": return "Players";
                case "map": return "Map";
                case "cleanup": return "Cleanup";
                case "commands": return "Commands";
                case "spawn": return "Spawn";
                case "server": return "Server";
                case "actions": return "Actions";
                case "plots": return "Plots";
                case "shop": return "Shop";
                case "sell": return "Sell";
                default: return area;
            }
        }

        static void Build(TextRenderer donor, Menu m)
        {
            Clear();
            if (PlotName != null)
            {
                Board pb = PageBoard(donor, "plots", 0, Look.BoardScale);
                pb.Home = "plots/b?p=" + Uri.EscapeDataString(PlotName);
                pb.Name = "Plot " + PlotName;
                Show(pb.ById["move"], false);
                Boards.Add(pb);
                return;
            }
            List<string> areas = new List<string>();
            if (SkyMode) foreach (string[] wall in WallAreas) areas.AddRange(wall);
            else areas.AddRange(RingAreas);
            for (int i = 0; i < areas.Count; i++)
            {
                string area = areas[i];
                if (!m.Pages.Contains(area == "map" ? "players" : area) || Prefs.Hidden.Contains(area)) continue;
                int slot = SkyMode ? i : Array.IndexOf(RingAreas, area);
                float scale = area == "map" && SkyMode ? Look.MapScale : Look.BoardScale;
                Boards.Add(area == "map" ? MapBoard(donor, slot, scale) : PageBoard(donor, area, slot, scale));
            }
        }

        static Board Frame(TextRenderer donor, string area, int slot, float scale)
        {
            Board b = new Board { Area = area, Slot = slot, Name = TitleOf(area), Scale = scale };
            b.Root = new GameObject("BotCore Room " + area);
            b.Root.SetActive(false);
            GameObject st = new GameObject("staging");
            st.SetActive(false);
            st.transform.SetParent(b.Root.transform, false);
            b.Staging = st.transform;
            b.Touch.Width = W;
            b.Touch.Height = H;
            Transform r = b.Root.transform;
            Theme.Plank(r, "Slate", Theme.Wood, W + 0.02f, H + 0.02f, new Vector3(0f, 0f, 0.002f), 0.35f, new Color(0.78f, 0.68f, 0.58f, 1f), 2990, BigMenu.Slate);
            Theme.Frame(r, W + 0.02f, H + 0.02f, 0.022f, 0.001f, 2991);
            Panel(r, "Panel Head", 0f, HeadY, W - 0.02f, 0.056f, BigMenu.PanelBg);
            Panel(r, "Panel Body", 0f, (BodyTop + PagerY - 0.03f) / 2f, W - 0.02f, BodyTop - PagerY + 0.03f, BigMenu.PanelBg);
            b.Title = Label(b, donor, "Title", TextAlignment.Left);
            b.Status = Label(b, donor, "Status", TextAlignment.Left);
            AddPad(b, donor, "back", 0.06f, HeadY, 0.1f, 0.04f);
            AddPad(b, donor, "home", 0.17f, HeadY, 0.1f, 0.04f);
            AddPad(b, donor, "move", 0.28f, HeadY, 0.1f, 0.04f);
            AddPad(b, donor, "close", 0.39f, HeadY, 0.1f, 0.04f).Role = BigMenu.Danger;
            MenuText.Put(b.Title, -0.432f, HeadY, TextZ, TitleText);
            MenuText.Put(b.Status, -0.44f, StatusY, TextZ, StatusText);
            r.localScale = Vector3.one * scale;
            return b;
        }

        static Board PageBoard(TextRenderer donor, string area, int slot, float scale)
        {
            Board b = Frame(donor, area, slot, scale);
            for (int i = 0; i < Per; i++)
            {
                float y = RowTop - i * RowPitch;
                MenuPad p = AddPad(b, donor, "row:" + i, 0f, y, W - 0.06f, RowH);
                p.Role = BigMenu.TileCard;
                p.Label.Visible(false);
                b.Names[i] = Label(b, donor, "Name " + i, TextAlignment.Left);
                b.Details[i] = Label(b, donor, "Detail " + i, TextAlignment.Right);
                MenuText.Put(b.Names[i], -0.41f, y, TextZ, PadText);
                MenuText.Put(b.Details[i], 0.41f, y, TextZ, SmallText);
            }
            AddPad(b, donor, "prev", -0.33f, PagerY, 0.14f, 0.038f);
            AddPad(b, donor, "next", 0.33f, PagerY, 0.14f, 0.038f);
            b.PageText = Label(b, donor, "Page", TextAlignment.Center);
            MenuText.Put(b.PageText, 0f, PagerY, TextZ, StatusText);
            return b;
        }

        static Board MapBoard(TextRenderer donor, int slot, float scale)
        {
            Board b = Frame(donor, "map", slot, scale);
            Transform r = b.Root.transform;
            if (HasMap)
            {
                b.Picture = MenuPaint.Quad(r, "Map Picture", _mapMat, MapSide, MapSide, new Vector3(MapX, MapY, -0.004f));
                MeshFilter mf = b.Picture.GetComponent<MeshFilter>();
                if (mf != null) b.PictureMesh = mf.mesh;
            }
            Material bg = HasMap ? null : MenuPaint.Flat(MapBg, MenuPaint.QueueShadow);
            if (bg != null) MenuPaint.Quad(r, "Map", bg, MapSide, MapSide, new Vector3(MapX, MapY, ShadowZ));
            Material grid = HasMap ? null : MenuPaint.Flat(GridC, MenuPaint.QueueFrame);
            if (grid != null)
            {
                MenuPaint.Quad(r, "Grid H", grid, MapSide, 0.002f, new Vector3(MapX, MapY, FrameZ));
                MenuPaint.Quad(r, "Grid V", grid, 0.002f, MapSide, new Vector3(MapX, MapY, FrameZ));
                MenuPaint.Quad(r, "Ring H1", grid, MapSide / 2f, 0.0015f, new Vector3(MapX, MapY + MapSide / 4f, FrameZ));
                MenuPaint.Quad(r, "Ring H2", grid, MapSide / 2f, 0.0015f, new Vector3(MapX, MapY - MapSide / 4f, FrameZ));
                MenuPaint.Quad(r, "Ring V1", grid, 0.0015f, MapSide / 2f, new Vector3(MapX + MapSide / 4f, MapY, FrameZ));
                MenuPaint.Quad(r, "Ring V2", grid, 0.0015f, MapSide / 2f, new Vector3(MapX - MapSide / 4f, MapY, FrameZ));
            }
            for (int i = 0; i < Dots; i++)
            {
                MenuPad p = AddPad(b, donor, "dot:" + i, MapX, MapY, DotSize, DotSize);
                p.Role = BigMenu.Primary;
                p.Label.Visible(false);
                Show(p, false);
                b.DotNames[i] = Label(b, donor, "Dot " + i, TextAlignment.Left);
                b.DotNames[i].Visible(false);
            }
            Show(b.ById["back"], false);
            Material you = MenuPaint.Flat(BigMenu.FramePick, MenuPaint.QueuePicture);
            if (you != null) b.YouMark = MenuPaint.Quad(r, "You", you, 0.016f, 0.016f, new Vector3(MapX, MapY, PictureZ));
            b.You = Label(b, donor, "You Name", TextAlignment.Left);
            b.North = Label(b, donor, "North", TextAlignment.Center);
            b.ScaleText = Label(b, donor, "Scale", TextAlignment.Left);
            MenuText.Put(b.You, MapX + 0.014f, MapY - 0.016f, TextZ, SmallText);
            MenuText.Put(b.North, MapX, MapY + MapSide / 2f - 0.016f, TextZ, StatusText);
            MenuText.Put(b.ScaleText, MapX - MapSide / 2f + 0.01f, MapY - MapSide / 2f + 0.014f, TextZ, SmallText);
            for (int i = 0; i < Ranges.Length; i++) AddPad(b, donor, "range:" + i, SideX + (i - 1.5f) * 0.1f, 0.19f, 0.092f, 0.04f).Role = BigMenu.TabRole;
            if (!HasMap) Show(b.ById["range:0"], false);
            b.ListHead = Label(b, donor, "List Head", TextAlignment.Left);
            MenuText.Put(b.ListHead, SideX - SideW / 2f + 0.005f, ListHeadY, TextZ, SmallText);
            AddPad(b, donor, "all", SideX + SideW / 2f - 0.04f, ListHeadY, 0.08f, 0.032f);
            for (int i = 0; i < ListRows; i++)
            {
                float y = ListTop - i * ListPitch;
                MenuPad p = AddPad(b, donor, "row:" + i, SideX, y, SideW, ListH);
                p.Role = BigMenu.TileCard;
                p.Label.Visible(false);
                b.Names[i] = Label(b, donor, "Name " + i, TextAlignment.Left);
                b.Details[i] = Label(b, donor, "Detail " + i, TextAlignment.Right);
                MenuText.Put(b.Names[i], SideX - SideW / 2f + 0.012f, y, TextZ, PadText);
                MenuText.Put(b.Details[i], SideX + SideW / 2f - 0.012f, y, TextZ, SmallText);
            }
            AddPad(b, donor, "prev", SideX - 0.14f, ListPagerY, 0.11f, 0.036f);
            AddPad(b, donor, "next", SideX + 0.14f, ListPagerY, 0.11f, 0.036f);
            b.PageText = Label(b, donor, "Page", TextAlignment.Center);
            MenuText.Put(b.PageText, SideX, ListPagerY, TextZ, SmallText);
            return b;
        }

        static void Panel(Transform r, string name, float x, float y, float w, float h, Color c)
        {
            Material m = Theme.Board(c, w, h, MenuPaint.QueuePanel);
            if (m != null) MenuPaint.Quad(r, name, m, w, h, new Vector3(x, y, PanelZ));
        }

        static MenuLabel Label(Board b, TextRenderer donor, string name, TextAlignment align)
        {
            MenuLabel l = new MenuLabel(MenuText.Make(donor, b.Staging, b.Root.transform, name, align, Quaternion.Euler(0f, 180f, 0f)));
            b.Labels.Add(l);
            return l;
        }

        static MenuPad AddPad(Board b, TextRenderer donor, string id, float x, float y, float w, float h)
        {
            Transform r = b.Root.transform;
            MenuPad p = new MenuPad { Id = id, X = x, Y = y, W = w, H = h };
            Material shadow = MenuPaint.Flat(BigMenu.ShadowC, MenuPaint.QueueShadow), frame = MenuPaint.Flat(BigMenu.Frames[BigMenu.Plain], MenuPaint.QueueFrame);
            Material face = MenuPaint.Flat(BigMenu.Faces[BigMenu.Plain], MenuPaint.QueueFace), shine = MenuPaint.Flat(BigMenu.Shines[BigMenu.Plain], MenuPaint.QueueShine);
            if (shadow != null && frame != null && face != null && shine != null)
            {
                p.Shadow = MenuPaint.Quad(r, "Shadow " + id, shadow, w + 2f * Edge, h + 2f * Edge, new Vector3(x, y - Drop, ShadowZ));
                p.Frame = MenuPaint.Quad(r, "Frame " + id, frame, w + 2f * Edge, h + 2f * Edge, new Vector3(x, y, FrameZ));
                p.Face = MenuPaint.Quad(r, "Face " + id, face, w, h, new Vector3(x, y, FaceZ));
                p.Shine = MenuPaint.Quad(r, "Shine " + id, shine, w, ShineH, new Vector3(x, y + h / 2f - ShineH / 2f, ShineZ));
            }
            p.Label = Label(b, donor, "Pad " + id, TextAlignment.Center);
            b.ById[id] = p;
            b.Pads.Add(p);
            Sit(p, false);
            return p;
        }

        static void Sit(MenuPad p, bool down)
        {
            float sink = down ? Sink : 0f;
            MenuText.Put(p.Label, p.X, p.Y, TextZ + sink, p.Size > 0f ? p.Size : PadText);
            if (p.Face == null) return;
            p.Shadow.localPosition = new Vector3(p.X, p.Y - Drop, ShadowZ);
            p.Frame.localPosition = new Vector3(p.X, p.Y, FrameZ);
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
            if (!p.Id.StartsWith("row:") && !p.Id.StartsWith("dot:")) p.Label.Visible(on);
        }

        static void Active(Transform t, bool on)
        {
            if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }

        static void Lit(Board b, string id, bool on)
        {
            MenuPad p;
            if (!b.ById.TryGetValue(id, out p) || p.Face == null) return;
            bool down = b.Touch.Down == id;
            Color face = BigMenu.Faces[p.Role], frame = BigMenu.Frames[p.Role], shine = BigMenu.Shines[p.Role];
            if (down)
            {
                face = BigMenu.FaceDown;
                frame = BigMenu.FrameDown;
                shine = BigMenu.FaceDown;
            }
            else if (on)
            {
                face = BigMenu.FaceOn;
                frame = BigMenu.FramePick;
                shine = BigMenu.ShineOn;
            }
            else if (p.Dim)
            {
                face = BigMenu.FaceDim;
                frame = BigMenu.FrameDim;
                shine = BigMenu.FaceDim;
            }
            MenuPaint.Tint(p.Face, face, MenuPaint.QueueFace);
            MenuPaint.Tint(p.Frame, frame, MenuPaint.QueueFrame);
            MenuPaint.Tint(p.Shine, shine, MenuPaint.QueueShine);
            Active(p.Shadow, p.Shown && !down);
        }

        static void Pad(Board b, string id, string text, Color c, bool on)
        {
            MenuPad p;
            if (!b.ById.TryGetValue(id, out p)) return;
            p.Dim = c == BigMenu.Grey;
            p.Label.Show(text, id == b.Flash ? BigMenu.Gold : c);
            Lit(b, id, on);
        }

        static float _fistSaid;

        static void Fingers(PlayerController pc, float now)
        {
            IHasFingertips hf = pc as IHasFingertips;
            FingerTipSettings f = hf == null ? null : hf.FingerTips;
            if (f == null) return;
            Transform l = null, r = null;
            try
            {
                l = f.GetFingerTip(true);
                r = f.GetFingerTip(false);
            }
            catch (Exception) { }
            foreach (Board b in Boards.ToArray())
            {
                if (!IsOpen || b.Root == null) return;
                if (b == _arr && _dragHand >= 0) continue;
                for (int hand = 0; hand < 2; hand++)
                {
                    Transform tip = hand == 0 ? l : r;
                    Vector3 p = tip == null ? new Vector3(0f, 0f, 1000f) : b.Root.transform.InverseTransformPoint(tip.position);
                    if (tip != null && !Hands.CanPress(pc, hand))
                    {
                        if (b.Touch.Covers(p.x, p.y, p.z) && now >= _fistSaid)
                        {
                            _fistSaid = now + 1f;
                            Mod.Ev("room-fist", "board=" + b.Area + " hand=" + (hand == 0 ? "left" : "right"));
                        }
                        p = new Vector3(0f, 0f, 1000f);
                    }
                    Xs[hand] = p.x;
                    Ys[hand] = p.y;
                    Zs[hand] = p.z;
                }
                string id = b.Touch.Update(Xs, Ys, Zs, 2, b.Pads, now);
                if (id == null) continue;
                Mod.Ev("room-touch", "board=" + b.Area + " pad=" + id + " hand=" + (b.Touch.DownTouch == 0 ? "left" : "right"));
                Hands.Buzz(pc, b.Touch.DownTouch);
                Pressed(b, id);
            }
        }

        static void Carry(PlayerController pc, float now)
        {
            if (_arr == null) return;
            if (!Boards.Contains(_arr) || _arr.Root == null)
            {
                _arr = null;
                _dragHand = -1;
                return;
            }
            for (int h = 0; h < 2; h++)
            {
                Controller c = Hands.Of(pc, h);
                float g = Hands.Grip(c);
                bool was = Closed[h];
                bool shut = was ? g > OpenBelow : g >= CloseAbove;
                Closed[h] = shut;
                Vector3Box palm = Hands.Palm(c);
                if (_dragHand == h)
                {
                    if (_dragVirtual) continue;
                    if (!shut || Hands.Holding(c)) Release(pc, "hand opened");
                    else if (palm.Ok) Follow(palm.Value);
                    continue;
                }
                if (_dragHand >= 0 || !palm.Ok) continue;
                if (shut && !was && !Hands.Holding(c) && Near(_arr, palm.Value))
                {
                    Grab(h, palm.Value);
                    Hands.Buzz(pc, h);
                }
            }
            if (_arr != null && _dragHand < 0 && now >= _arrUntil) StopArrange("timeout");
        }

        static bool Near(Board b, Vector3 palm)
        {
            Vector3 p = b.Root.transform.InverseTransformPoint(palm);
            return Mathf.Abs(p.x) <= W / 2f + 0.04f && Mathf.Abs(p.y) <= H / 2f + 0.04f && Mathf.Abs(p.z * b.Scale) <= 0.2f;
        }

        static void StartArrange(Board b)
        {
            if (_arr != null && _arr != b) StopArrange("other board");
            _arr = b;
            _dragHand = -1;
            _arrUntil = Time.unscaledTime + ArrangeFor;
            b.Dirty = true;
            Say(b, "Close your hand on this board and carry it. Open your hand to let go.", BigMenu.Gold);
            Mod.Ev("room-arrange", "board=" + b.Area + " step=start");
        }

        static void StopArrange(string why)
        {
            Board b = _arr;
            _arr = null;
            _dragHand = -1;
            _dragVirtual = false;
            if (b == null) return;
            b.Dirty = true;
            Mod.Ev("room-arrange", "board=" + b.Area + " step=stop why=" + why.Replace(' ', '-'));
        }

        static void Grab(int hand, Vector3 palm)
        {
            if (_arr == null) return;
            _dragHand = hand;
            _dragVirtual = false;
            _dragOff = _arr.Root.transform.position - palm;
            _arrUntil = Time.unscaledTime + ArrangeFor;
            Mod.Ev("room-grab", "board=" + _arr.Area + " hand=" + (hand == 0 ? "left" : "right") + " at=" + V(_arr.Root.transform.position));
        }

        static void Follow(Vector3 palm)
        {
            if (_arr == null) return;
            Vector3 to = palm + _dragOff;
            if (SkyMode)
            {
                Vector3 s = Sky.Spot;
                float lim = Sky.Half - WallOff;
                to.x = Mathf.Clamp(to.x, s.x - lim, s.x + lim);
                to.z = Mathf.Clamp(to.z, s.z - lim, s.z + lim);
                to.y = Mathf.Clamp(to.y, s.y + 0.3f, s.y + Sky.WallH + 1.5f);
            }
            _arr.Root.transform.position = to;
        }

        static void Release(PlayerController pc, string why)
        {
            Board b = _arr;
            if (b == null) return;
            _dragHand = -1;
            _dragVirtual = false;
            Vector3 at = b.Root.transform.position;
            Vector3 head = pc != null && pc.Head != null ? pc.Head.position : at - b.Root.transform.forward;
            Vector3 look = at - head;
            look.y = 0f;
            Quaternion rot = look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look.normalized, Vector3.up) : Quaternion.Euler(0f, b.Root.transform.eulerAngles.y, 0f);
            int wall = -1;
            if (SkyMode)
            {
                Vector3 rel = at - Sky.Spot;
                float lim = Sky.Half - WallOff;
                for (int w = 0; w < WallDirs.Length; w++)
                {
                    float d = Vector3.Dot(rel, WallDirs[w]);
                    if (Mathf.Abs(lim - d) <= Snap)
                    {
                        wall = w;
                        rel += WallDirs[w] * (lim - 0.025f - d);
                        rot = Quaternion.LookRotation(WallDirs[w], Vector3.up);
                        break;
                    }
                }
                at = Sky.Spot + rel;
                b.Root.transform.position = at;
                float yaw = rot.eulerAngles.y;
                Prefs.Layout[b.Area] = F2(rel.x) + "," + F2(rel.y) + "," + F2(rel.z) + "," + yaw.ToString("0.#", CultureInfo.InvariantCulture);
                Prefs.Save();
            }
            b.Root.transform.rotation = rot;
            b.Wall = wall;
            Mod.Ev("room-place", "board=" + b.Area + " at=" + V(at) + " yaw=" + rot.eulerAngles.y.ToString("0", CultureInfo.InvariantCulture) + " wall=" + wall + " saved=" + (SkyMode ? 1 : 0) + " why=" + why.Replace(' ', '-'));
            Say(b, SkyMode ? (wall >= 0 ? "On the wall. It stays here for you." : "It stays here for you.") : "Here until the room closes.", BigMenu.Grey);
            StopArrange("placed");
        }

        static void Hide(Board b)
        {
            if (Boards.Count <= 1)
            {
                Say(b, "Keep one board: Leave is on every board.", BigMenu.Bad);
                return;
            }
            if (!Prefs.Hidden.Contains(b.Area)) Prefs.Hidden.Add(b.Area);
            Prefs.Save();
            if (_arr == b) StopArrange("hidden");
            Boards.Remove(b);
            if (b.Root != null) UnityEngine.Object.Destroy(b.Root);
            if (b.PictureMesh != null) UnityEngine.Object.Destroy(b.PictureMesh);
            Mod.Ev("room-hide", "board=" + b.Area + " hidden=" + string.Join("|", Prefs.Hidden.ToArray()));
            Mod.Say(b.Name + " is hidden. Settings, Room: Show hidden boards brings it back.");
        }

        static void Settle(Board b)
        {
            foreach (MenuPad p in b.Pads)
            {
                bool down = p.Shown && b.Touch.Down == p.Id;
                if (down == p.Down) continue;
                p.Down = down;
                Sit(p, down);
            }
            if (b.Touch.Down != b.LastDown) b.Dirty = true;
            b.LastDown = b.Touch.Down;
        }

        static void Say(Board b, string text, Color c)
        {
            b.Note = text ?? "";
            b.NoteColour = c;
            b.NoteUntil = Time.unscaledTime + 5f;
            b.Dirty = true;
        }

        static int Index(string id, string head)
        {
            int i;
            return id.StartsWith(head) && int.TryParse(id.Substring(head.Length), out i) ? i : -1;
        }

        static void Pressed(Board b, string id)
        {
            MenuPad pad;
            if (b.ById.TryGetValue(id, out pad) && !pad.Shown) return;
            b.Flash = id;
            b.FlashUntil = Time.unscaledTime + 0.2f;
            b.Dirty = true;
            if (id == "close")
            {
                if (SkyMode) Sky.Leave();
                else Shut("close");
                return;
            }
            if (id == "move")
            {
                if (_arr == b) StopArrange("done");
                else StartArrange(b);
                return;
            }
            if (id == "home" && _arr == b)
            {
                Hide(b);
                return;
            }
            if (id == "home")
            {
                b.Back.Clear();
                b.Armed = null;
                if (b.Area == "map") _mapAt = 0f;
                else Fetch(b, b.Home ?? b.Area, 0, 1);
                return;
            }
            if (b.Area == "map")
            {
                MapPressed(b, id);
                return;
            }
            if (id == "back")
            {
                if (b.Back.Count == 0) return;
                View v = b.Back[b.Back.Count - 1];
                b.Back.RemoveAt(b.Back.Count - 1);
                b.Now = v;
                b.Armed = null;
                if (v.Paged && v.Route.Length > 0) Fetch(b, v.Route, v.At, 1);
                return;
            }
            if ((id == "prev" || id == "next") && b.Now != null && b.Now.Paged)
            {
                int at = b.Now.At + (id == "next" ? Per : -Per);
                if (at < 0 || at >= b.Now.Total) return;
                Fetch(b, b.Now.Route, at, 1);
                return;
            }
            int i = Index(id, "row:");
            if (i >= 0 && b.Now != null && i < b.Now.Lines.Count) Go(b, b.Now.Lines[i]);
        }

        static List<int> Listed()
        {
            List<int> list = new List<int>();
            if (_filter != null)
            {
                foreach (int k in _filter) if (k < DotList.Count && list.Count < ListRows) list.Add(k);
                return list;
            }
            for (int k = _listPage * ListRows; k < DotList.Count && list.Count < ListRows; k++) list.Add(k);
            return list;
        }

        static void MapPressed(Board b, string id)
        {
            int i = Index(id, "range:");
            if (i >= 0)
            {
                if (i == 0 && !HasMap) return;
                _range = i;
                Mod.Ev("room-range", "m=" + (i == 0 ? "whole" : Ranges[i].ToString("0", CultureInfo.InvariantCulture)));
                return;
            }
            if (id == "all")
            {
                _filter = null;
                Mod.Ev("room-list", "filter=all");
                return;
            }
            if (id == "next" || id == "prev")
            {
                _filter = null;
                int pages = Math.Max(1, (DotList.Count + ListRows - 1) / ListRows);
                if (id == "next")
                {
                    if (_listPage + 1 < pages) _listPage++;
                    else if (_setAt + DotList.Count < _setTotal)
                    {
                        _setAt += DotList.Count;
                        _listPage = 0;
                        _mapAt = 0f;
                    }
                }
                else
                {
                    if (_listPage > 0) _listPage--;
                    else if (_setAt > 0)
                    {
                        _setAt = Math.Max(0, _setAt - Dots);
                        _listPage = 0;
                        _mapAt = 0f;
                    }
                }
                Mod.Ev("room-list", "page=" + (_listPage + 1) + " set=" + _setAt);
                return;
            }
            i = Index(id, "dot:");
            if (i >= 0 && i < DotList.Count)
            {
                MenuPad me = b.ById[id];
                List<int> near = new List<int>();
                for (int k = 0; k < DotList.Count && k < Dots; k++)
                {
                    MenuPad o = b.ById["dot:" + k];
                    if (!o.Shown) continue;
                    float dx = o.X - me.X, dy = o.Y - me.Y;
                    if (dx * dx + dy * dy <= DotSize * DotSize * 1.69f) near.Add(k);
                }
                if (near.Count > 1)
                {
                    _filter = near;
                    Mod.Ev("room-dot", "name=" + Tok(DotList[i].Name) + " crowd=" + near.Count);
                    Say(b, near.Count + " players in that spot: pick one in the list.", BigMenu.Gold);
                    return;
                }
                Mod.Ev("room-dot", "name=" + Tok(DotList[i].Name));
                Pick(b, DotList[i]);
                return;
            }
            i = Index(id, "row:");
            List<int> listed = Listed();
            if (i >= 0 && i < listed.Count)
            {
                Dot d = DotList[listed[i]];
                Mod.Ev("room-list", "pick=" + Tok(d.Name));
                Pick(b, d);
            }
        }

        static void Pick(Board b, Dot d)
        {
            _ring = d.Name;
            _ringUntil = Time.unscaledTime + 4f;
            Board pb = Find("players");
            if (pb == null)
            {
                Say(b, "The Players board is hidden or not open to you.", BigMenu.Bad);
                return;
            }
            Fetch(pb, d.Key, 0, 2);
            Say(b, d.Name + " is open on the Players board.", BigMenu.Grey);
        }

        static void Go(Board b, Line l)
        {
            if (l.Text) return;
            if (l.Mode == "o")
            {
                if (l.Key == "room")
                {
                    Recentre();
                    Say(b, "The room is around you again.", BigMenu.Grey);
                    return;
                }
                BigMenu.Request(l.Key);
                Say(b, "The big menu is open.", BigMenu.Grey);
                Mod.Ev("room-menu", "what=" + Tok(l.Key));
                return;
            }
            if (l.Mode == "k")
            {
                BigMenu.TypeFor(l.Key, l.Label, l.Detail);
                Board to = b;
                BigMenu.TypedTo = delegate(JObject a) { Answer(to, a, "", 0, BotPages.Ok(a) ? 1 : 2, to.Gen); };
                Say(b, "Type it in the big menu, the answer comes back here.", BigMenu.Grey);
                return;
            }
            if (l.Mode == "f" || l.Mode == "g")
            {
                Board back = b;
                Action<JObject> show = delegate(JObject a) { Answer(back, a, "", 0, BotPages.Ok(a) ? 1 : 2, back.Gen); };
                if (l.Mode == "f") StringFile.Upload(l.Key, show);
                else StringFile.Download(l.Key, show);
                Say(b, l.Mode == "f" ? "Sending strings.txt to the bot." : "Copying it into strings.txt.", BigMenu.Grey);
                Mod.Ev("room-strings", "what=" + (l.Mode == "f" ? "up" : "down"));
                return;
            }
            float now = Time.unscaledTime;
            if (l.Confirm && !(b.Armed == l.Key && now < b.ArmedUntil))
            {
                b.Armed = l.Key;
                b.ArmedUntil = now + 3f;
                Say(b, "Tap " + l.Label + " again to do it.", BigMenu.Gold);
                Mod.Ev("room-arm", "board=" + b.Area + " go=" + Tok(Route(l.Key)));
                return;
            }
            b.Armed = null;
            Fetch(b, l.Key, 0, l.Mode == "s" ? 1 : l.Mode == "u" ? 3 : 2);
        }

        static string Route(string key)
        {
            int cut = key.IndexOf('?');
            return cut < 0 ? key : key.Substring(0, cut);
        }

        static void Fetch(Board b, string route, int at, int how)
        {
            Fetch(b, route, at, how, 0);
        }

        static void Fetch(Board b, string route, int at, int how, int tries)
        {
            b.Loading = true;
            b.Dirty = true;
            b.RetryRoute = null;
            int mine = ++b.Gen;
            Mod.Ev("room-ask", "board=" + b.Area + " go=" + Tok(Route(route)) + " at=" + at + (tries > 0 ? " try=" + (tries + 1) : ""));
            Net.Ask(route, Math.Max(0, at), Per, delegate(JObject a)
            {
                if (!BotPages.Ok(a) && BotPages.Str(a, "text") == Slow && tries < 5 && IsOpen && Boards.Contains(b) && mine == b.Gen)
                {
                    b.RetryRoute = route;
                    b.RetryAtRow = at;
                    b.RetryHow = how;
                    b.Retries = tries + 1;
                    b.RetryAt = Time.unscaledTime + 0.6f + 0.4f * tries;
                    return;
                }
                Answer(b, a, route, at, how, mine);
            }, true);
        }

        static void Answer(Board b, JObject a, string route, int at, int how, int mine)
        {
            if (!IsOpen || !Boards.Contains(b) || mine != b.Gen) return;
            b.Loading = false;
            b.Dirty = true;
            View v = new View();
            bool ok = BotPages.Ok(a);
            v.Title = BotPages.Str(a, "title");
            v.Status = BotPages.Str(a, "status");
            string r = BotPages.Str(a, "r");
            if (ok && r.Length > 0)
            {
                v.Paged = true;
                v.Route = r;
                v.Total = BotPages.Int(a, "total", 0);
                v.At = BotPages.Int(a, "at", 0);
            }
            JArray rows = a == null ? null : a["rows"] as JArray;
            if (rows != null)
                foreach (JToken t in rows)
                {
                    JObject o = t as JObject;
                    if (o == null) continue;
                    Line l = new Line { Key = BotPages.Str(o, "k"), Mode = BotPages.Str(o, "m"), Label = BotPages.Str(o, "t"), Detail = BotPages.Str(o, "d") };
                    l.Confirm = BotPages.Int(o, "c", 0) == 1;
                    l.Warn = BotPages.Int(o, "w", 0) == 1;
                    l.Text = l.Mode == "x" || l.Key.Length == 0;
                    v.Lines.Add(l);
                }
            string text = BotPages.Str(a, "text");
            if (text.Length > 0 || (!v.Paged && v.Lines.Count == 0))
                foreach (string s in Mod.Wrap(text.Length > 0 ? text : (ok ? "Done." : "Nothing was done."), 60))
                    v.Lines.Add(new Line { Label = s, Text = true, Warn = !ok });
            if (v.Title.Length == 0) v.Title = ok ? "Done" : "Could not do that";
            v.Bad = !ok;
            if (!v.Paged && v.Lines.Count > Per) v.Lines.RemoveRange(Per, v.Lines.Count - Per);
            if (how == 2 || !ok)
            {
                if (b.Now != null) b.Back.Add(b.Now);
                if (b.Back.Count > BackMost) b.Back.RemoveAt(0);
            }
            else if (how == 3 && b.Back.Count > 0) b.Back.RemoveAt(b.Back.Count - 1);
            b.Now = v;
            Mod.Ev("room-answer", "board=" + b.Area + " ok=" + (ok ? 1 : 0) + " rows=" + v.Lines.Count + " title=" + Tok(v.Title));
        }

        static void FetchMap()
        {
            _mapLoading = true;
            int mine = ++_mapGen;
            Net.Ask("players/map", _setAt, Dots, delegate(JObject a)
            {
                if (mine != _mapGen) return;
                _mapLoading = false;
                _mapAt = Time.unscaledTime + MapEvery;
                Board b = Find("map");
                if (!IsOpen || b == null) return;
                if (!BotPages.Ok(a))
                {
                    if (BotPages.Str(a, "text") == Slow) _mapAt = Time.unscaledTime + 1f;
                    else Say(b, BotPages.Str(a, "text"), BigMenu.Bad);
                    return;
                }
                List<string> kept = null;
                if (_filter != null)
                {
                    kept = new List<string>();
                    foreach (int k in _filter) if (k < DotList.Count) kept.Add(DotList[k].Name);
                }
                DotList.Clear();
                _health = BotPages.Str(a, "status");
                _setTotal = BotPages.Int(a, "total", 0);
                JArray rows = a["rows"] as JArray;
                if (rows != null)
                    foreach (JToken t in rows)
                    {
                        JObject o = t as JObject;
                        if (o == null || DotList.Count >= Dots) continue;
                        string[] parts = BotPages.Str(o, "d").Split(',');
                        float x, z;
                        int hp;
                        string name = BotPages.Str(o, "t");
                        if (parts.Length < 3 || name.Length == 0 || !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                            || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out z)
                            || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out hp)) continue;
                        DotList.Add(new Dot { Key = "players/v?p=" + Uri.EscapeDataString(name), Name = name, X = x, Z = z, Hp = hp });
                    }
                if (_setTotal < _setAt + DotList.Count) _setTotal = _setAt + DotList.Count;
                if (kept != null)
                {
                    List<int> again = new List<int>();
                    for (int k = 0; k < DotList.Count; k++) if (kept.Contains(DotList[k].Name)) again.Add(k);
                    _filter = again.Count > 0 ? again : null;
                }
                int pages = Math.Max(1, (DotList.Count + ListRows - 1) / ListRows);
                if (_listPage >= pages) _listPage = pages - 1;
                b.Dirty = true;
                if (!_mapLogged)
                {
                    _mapLogged = true;
                    Mod.Ev("room-map", "dots=" + DotList.Count + " total=" + _setTotal + " health=" + Tok(_health));
                }
            }, true);
        }

        static bool _mapLogged;

        static void Draw(Board b, PlayerController pc)
        {
            b.Dirty = false;
            bool arranging = _arr == b;
            if (b.Area != "map") Pad(b, "back", "Back", b.Back.Count > 0 ? BigMenu.Ink : BigMenu.Grey, false);
            Pad(b, "home", arranging ? "Hide" : b.Area == "map" ? "Refresh" : "Home", BigMenu.Ink, arranging);
            Pad(b, "move", arranging ? "Done" : "Move", BigMenu.Ink, arranging);
            Pad(b, "close", SkyMode ? "Leave" : "Close", BigMenu.Ink, false);
            string status = b.Note.Length > 0 ? b.Note : b.Loading ? "Asking the bot" : b.Area == "map" ? _health : b.Now != null ? b.Now.Status : "";
            Color sc = b.Note.Length > 0 ? b.NoteColour : b.Now != null && b.Now.Bad ? BigMenu.Bad : BigMenu.Grey;
            b.Status.Show(MenuText.Cut(status, MenuText.CharsFor(W - 0.02f, StatusText)), sc);
            if (b.Area == "map")
            {
                DrawMap(b, pc);
                return;
            }
            View v = b.Now;
            string title = v != null && v.Title.Length > 0 ? v.Title : b.Name;
            b.Title.Show(MenuText.Cut(b.Name == title ? title : b.Name + ": " + title, MenuText.CharsFor(0.46f, TitleText)), BigMenu.Ink);
            int nameChars = MenuText.CharsFor(0.56f, PadText), detailChars = MenuText.CharsFor(0.26f, SmallText);
            for (int i = 0; i < Per; i++)
            {
                Line l = v != null && i < v.Lines.Count ? v.Lines[i] : null;
                MenuPad p = b.ById["row:" + i];
                Show(p, l != null && !l.Text);
                b.Names[i].Visible(l != null);
                b.Details[i].Visible(l != null && !l.Text && l.Detail.Length > 0);
                if (l == null) continue;
                bool armed = b.Armed != null && b.Armed == l.Key;
                Color c = l.Text ? (l.Warn ? BigMenu.Bad : BigMenu.Ink) : armed ? BigMenu.Gold : l.Warn ? BigMenu.Bad : BigMenu.Ink;
                b.Names[i].Show(MenuText.Cut(armed ? "Tap again: " + l.Label : l.Label, l.Text ? MenuText.CharsFor(W - 0.06f, PadText) : nameChars), "row:" + i == b.Flash ? BigMenu.Gold : c);
                if (!l.Text) b.Details[i].Show(MenuText.Cut(l.Detail, detailChars), BigMenu.Grey);
                Lit(b, "row:" + i, armed);
            }
            bool paged = v != null && v.Paged && v.Total > Per;
            Show(b.ById["prev"], paged);
            Show(b.ById["next"], paged);
            b.PageText.Visible(paged);
            if (paged)
            {
                int page = v.At / Per + 1, pages = (v.Total + Per - 1) / Per;
                Pad(b, "prev", "Prev", page > 1 ? BigMenu.Ink : BigMenu.Grey, false);
                Pad(b, "next", "Next", page < pages ? BigMenu.Ink : BigMenu.Grey, false);
                b.PageText.Show("Page " + page + " of " + pages, BigMenu.Grey);
            }
        }

        static void DrawMap(Board b, PlayerController pc)
        {
            b.Title.Show("Map and players", BigMenu.Ink);
            for (int i = HasMap ? 0 : 1; i < Ranges.Length; i++) Pad(b, "range:" + i, RangeNames[i], BigMenu.Ink, i == _range);
            b.North.Show("N", BigMenu.Grey);
            b.You.Show("You", BigMenu.Gold);
            b.ScaleText.Show(_range == 0 ? "Whole map" : RangeNames[_range] + " to the edge", BigMenu.Grey);
            List<int> listed = Listed();
            int pages = Math.Max(1, (DotList.Count + ListRows - 1) / ListRows);
            string head;
            if (_filter != null) head = listed.Count + " in that spot";
            else if (DotList.Count == 0) head = _mapLoading ? "Asking the bot" : "Nobody to show";
            else
            {
                int from = _setAt + _listPage * ListRows + 1, to = _setAt + _listPage * ListRows + listed.Count;
                head = "Players " + from + " to " + to + " of " + Math.Max(_setTotal, to) + ", nearest first";
            }
            b.ListHead.Show(MenuText.Cut(head, MenuText.CharsFor(SideW - 0.09f, SmallText)), _filter != null ? BigMenu.Gold : BigMenu.Grey);
            Show(b.ById["all"], _filter != null);
            if (_filter != null) Pad(b, "all", "All", BigMenu.Ink, true);
            Vector3 me = pc.Head.position;
            int nameChars = MenuText.CharsFor(SideW * 0.62f, PadText);
            for (int i = 0; i < ListRows; i++)
            {
                MenuPad p = b.ById["row:" + i];
                bool on = i < listed.Count;
                Show(p, on);
                b.Names[i].Visible(on);
                b.Details[i].Visible(on);
                if (!on) continue;
                Dot d = DotList[listed[i]];
                float dist = Mathf.Sqrt((d.X - me.x) * (d.X - me.x) + (d.Z - me.z) * (d.Z - me.z));
                bool ringed = _ring != null && d.Name == _ring;
                b.Names[i].Show(MenuText.Cut(d.Name, nameChars), "row:" + i == b.Flash || ringed ? BigMenu.Gold : BigMenu.Ink);
                b.Details[i].Show(Far(dist) + (d.Hp >= 0 && d.Hp < 100 ? " " + d.Hp + "%" : ""), d.Hp >= 0 && d.Hp < 35 ? BigMenu.Bad : BigMenu.Grey);
                Lit(b, "row:" + i, ringed);
            }
            bool paged = _filter == null && (pages > 1 || _setTotal > DotList.Count);
            Show(b.ById["prev"], paged);
            Show(b.ById["next"], paged);
            b.PageText.Visible(paged);
            if (paged)
            {
                bool more = _listPage + 1 < pages || _setAt + DotList.Count < _setTotal, less = _listPage > 0 || _setAt > 0;
                Pad(b, "prev", "Prev", less ? BigMenu.Ink : BigMenu.Grey, false);
                Pad(b, "next", "Next", more ? BigMenu.Ink : BigMenu.Grey, false);
                int all = Math.Max(1, (Math.Max(_setTotal, DotList.Count) + ListRows - 1) / ListRows), at = _setAt / ListRows + _listPage + 1;
                b.PageText.Show(Math.Min(at, all) + " of " + all, BigMenu.Grey);
            }
            float cx = me.x, cz = me.z, s = Ranges[_range];
            if (HasMap)
            {
                if (_range == 0)
                {
                    cx = (_mapMin.x + _mapMax.x) / 2f;
                    cz = (_mapMin.y + _mapMax.y) / 2f;
                    s = Mathf.Max(_mapMax.x - _mapMin.x, _mapMax.y - _mapMin.y) / 2f;
                }
                else
                {
                    cx = Fit(cx, s, _mapMin.x, _mapMax.x);
                    cz = Fit(cz, s, _mapMin.y, _mapMax.y);
                }
                Uvs(b, cx, cz, s);
            }
            float edge = MapSide / 2f, half = edge - 0.014f, k = edge / s;
            float yx = Mathf.Clamp((me.x - cx) * k, -half, half), yy = Mathf.Clamp((me.z - cz) * k, -half, half);
            if (b.YouMark != null) b.YouMark.localPosition = new Vector3(MapX + yx, MapY + yy, PictureZ);
            bool youRight = yx + 0.014f + 0.05f < half;
            MenuText.Put(b.You, youRight ? MapX + yx + 0.014f : MapX + yx - 0.054f, MapY + yy - 0.016f, TextZ, SmallText);
            for (int i = 0; i < Dots; i++)
            {
                MenuPad p = b.ById["dot:" + i];
                MenuLabel n = b.DotNames[i];
                if (i >= DotList.Count)
                {
                    if (p.Shown) Show(p, false);
                    n.Visible(false);
                    continue;
                }
                Dot d = DotList[i];
                float dx = d.X - me.x, dz = d.Z - me.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                float mx = Mathf.Clamp((d.X - cx) * k, -half, half), my = Mathf.Clamp((d.Z - cz) * k, -half, half);
                p.X = MapX + mx;
                p.Y = MapY + my;
                if (!p.Shown) Show(p, true);
                Sit(p, p.Down);
                bool ringed = _ring != null && d.Name == _ring;
                bool inList = _filter != null && _filter.Contains(i);
                Lit(b, p.Id, ringed || inList);
                n.Visible(true);
                string text = MenuText.Cut(d.Name, 16) + " " + Far(dist) + (d.Hp >= 0 && d.Hp < 100 ? " " + d.Hp + "%" : "");
                float wide = MenuText.CharW * MenuText.ScaleFor(SmallText) * text.Length;
                bool right = mx + 0.016f + wide < half;
                MenuText.Put(n, right ? p.X + 0.016f : p.X - 0.016f - wide, p.Y, TextZ, SmallText);
                n.Show(text, "dot:" + i == b.Flash || ringed ? BigMenu.Gold : d.Hp >= 0 && d.Hp < 35 ? BigMenu.Bad : BigMenu.Ink);
            }
        }

        static float Fit(float c, float s, float lo, float hi)
        {
            if (hi - lo <= 2f * s) return (lo + hi) / 2f;
            return Mathf.Clamp(c, lo + s, hi - s);
        }

        static void Uvs(Board b, float cx, float cz, float s)
        {
            if (b.PictureMesh == null) return;
            float w = _mapMax.x - _mapMin.x, h = _mapMax.y - _mapMin.y;
            Vector4 uv = new Vector4((cx - s - _mapMin.x) / w, (cz - s - _mapMin.y) / h, (cx + s - _mapMin.x) / w, (cz + s - _mapMin.y) / h);
            if ((uv - b.Uv).sqrMagnitude < 1e-10f) return;
            b.Uv = uv;
            Vector3[] vs = b.PictureMesh.vertices;
            Vector2[] us = new Vector2[vs.Length];
            for (int i = 0; i < vs.Length; i++) us[i] = new Vector2(Mathf.Lerp(uv.x, uv.z, vs[i].x + 0.5f), Mathf.Lerp(uv.y, uv.w, vs[i].y + 0.5f));
            b.PictureMesh.uv = us;
        }

        static void FindMap(PlayerController pc)
        {
            if (_mapTried) return;
            _mapTried = true;
            try
            {
                FieldInfo texF = AccessTools.Field(typeof(Alta.Map.MapBoardDirectRenderer), "map");
                FieldInfo boardF = AccessTools.Field(typeof(Alta.Map.MapBoardDirectRenderer), "mapBoard");
                Alta.Map.MapBoardDirectRenderer[] found = Resources.FindObjectsOfTypeAll<Alta.Map.MapBoardDirectRenderer>();
                foreach (Alta.Map.MapBoardDirectRenderer d in found)
                {
                    Texture tex = d == null || texF == null ? null : texF.GetValue(d) as Texture;
                    Alta.Map.MapBoard board = d == null || boardF == null ? null : boardF.GetValue(d) as Alta.Map.MapBoard;
                    Alta.Map.Map map = board != null ? board.Map : null;
                    if (tex == null || map == null) continue;
                    Vector2 lo = map.WorldPositionBottomLeft, hi = map.WorldPositionTopRight;
                    if (hi.x - lo.x < 10f || hi.y - lo.y < 10f) continue;
                    Material m = MenuPaint.Make("BotCore Room Map", MapTint, MenuPaint.QueueShadow - 1);
                    m.mainTexture = tex;
                    _mapTex = tex;
                    _mapMat = m;
                    _mapMin = lo;
                    _mapMax = hi;
                    Vector3 p = pc.Head.position;
                    Vector2 game = board.WorldToMapPosition(new Vector2(p.x, p.z));
                    Mod.Ev("room-maptex", "ok=1 tex=" + Tok(tex.name) + " size=" + tex.width + "x" + tex.height + " min=" + lo.x.ToString("0", CultureInfo.InvariantCulture) + "," + lo.y.ToString("0", CultureInfo.InvariantCulture)
                        + " max=" + hi.x.ToString("0", CultureInfo.InvariantCulture) + "," + hi.y.ToString("0", CultureInfo.InvariantCulture) + " found=" + found.Length
                        + " uv=" + ((p.x - lo.x) / (hi.x - lo.x)).ToString("0.000", CultureInfo.InvariantCulture) + "," + ((p.z - lo.y) / (hi.y - lo.y)).ToString("0.000", CultureInfo.InvariantCulture)
                        + " game=" + game.x.ToString("0.000", CultureInfo.InvariantCulture) + "," + game.y.ToString("0.000", CultureInfo.InvariantCulture));
                    return;
                }
                Mod.Ev("room-maptex", "ok=0 found=" + found.Length);
            }
            catch (Exception e) { Mod.Warn("maptex", "The game's map picture could not be found, the map board shows a grid: " + e.Message); }
        }

        static string Far(float m)
        {
            return m >= 1000f ? (m / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km" : Mathf.RoundToInt(m) + " m";
        }

        static string Tok(string s)
        {
            return string.IsNullOrEmpty(s) ? "-" : s.Replace(' ', '_');
        }

        static string F2(float f)
        {
            return f.ToString("0.##", CultureInfo.InvariantCulture);
        }

        internal static string Drive(string arg)
        {
            string a = (arg ?? "").Trim();
            int sp = a.IndexOf(' ');
            string verb = sp > 0 ? a.Substring(0, sp) : a, rest = sp > 0 ? a.Substring(sp + 1).Trim() : "";
            if (verb == "open")
            {
                Request();
                return "requested room";
            }
            if (verb == "state") return State();
            if (!IsOpen) return "closed";
            if (verb == "close")
            {
                Shut("close");
                return "closed";
            }
            int sp2 = rest.IndexOf(' ');
            string area = sp2 > 0 ? rest.Substring(0, sp2) : rest, want = sp2 > 0 ? rest.Substring(sp2 + 1).Trim() : "";
            Board b = Find(area);
            if (b == null) return "no board " + area;
            if (verb == "arrange") return Arrange(b, want);
            string id = PadOf(b, want);
            if (verb == "press")
            {
                if (id == null) return "no pad " + want;
                Pressed(b, id);
                return "pressed " + area + " " + id;
            }
            if (verb == "where")
            {
                MenuPad p;
                if (id == null || !b.ById.TryGetValue(id, out p)) return "no pad " + want;
                Vector3 w = b.Root.transform.TransformPoint(new Vector3(p.X, p.Y, -0.004f));
                Vector3 n = b.Root.transform.TransformDirection(new Vector3(0f, 0f, -1f));
                return "at " + V(w) + " normal " + V(n) + " id " + id;
            }
            return "unknown " + verb;
        }

        static string Arrange(Board b, string want)
        {
            string[] p = want.Split(' ');
            string step = p.Length > 0 ? p[0] : "";
            if (step == "start")
            {
                StartArrange(b);
                return "arranging " + b.Area;
            }
            if (step == "grab")
            {
                if (_arr != b) StartArrange(b);
                Grab(1, b.Root.transform.position);
                _dragVirtual = true;
                return "grabbed " + b.Area + " at " + V(b.Root.transform.position);
            }
            if (step == "move" && p.Length > 1)
            {
                Vector3 to;
                if (_arr != b || _dragHand < 0) return "not held";
                if (!Vec(p[1], out to)) return "move needs x,y,z";
                Vector3 from = b.Root.transform.position - _dragOff;
                for (int i = 1; i <= 10; i++) Follow(Vector3.Lerp(from, to, i / 10f));
                return "carried " + b.Area + " to " + V(b.Root.transform.position);
            }
            if (step == "drop")
            {
                if (_arr != b || _dragHand < 0) return "not held";
                Release(PlayerController.Current, "test");
                Vector3 off;
                float yaw;
                bool saved = Saved(b.Area, out off, out yaw);
                return "placed " + b.Area + " at " + V(b.Root.transform.position) + " yaw " + b.Root.transform.eulerAngles.y.ToString("0", CultureInfo.InvariantCulture) + " wall " + b.Wall + " saved " + (saved ? 1 : 0);
            }
            if (step == "hide")
            {
                Hide(b);
                return Boards.Contains(b) ? "kept " + b.Area : "hidden " + b.Area;
            }
            return "unknown arrange " + step;
        }

        static bool Vec(string s, out Vector3 v)
        {
            v = Vector3.zero;
            string[] p = (s ?? "").Split(',');
            float x, y, z;
            if (p.Length != 3 || !float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                || !float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z)) return false;
            v = new Vector3(x, y, z);
            return true;
        }

        static string PadOf(Board b, string want)
        {
            if (string.IsNullOrEmpty(want)) return null;
            if (b.ById.ContainsKey(want)) return want;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < Dots && b.DotNames[i] != null; i++)
                {
                    MenuPad p = b.ById["dot:" + i];
                    if (p.Shown && b.DotNames[i].Text.StartsWith(want, StringComparison.OrdinalIgnoreCase)) return p.Id;
                }
                for (int i = 0; i < Per && b.Names[i] != null; i++)
                {
                    MenuPad p = b.ById["row:" + i];
                    string t = b.Names[i].Text;
                    if (p.Shown && (pass == 0 ? string.Equals(t, want, StringComparison.OrdinalIgnoreCase) : t.StartsWith(want, StringComparison.OrdinalIgnoreCase))) return p.Id;
                }
                foreach (MenuPad p in b.Pads)
                {
                    if (!p.Shown || p.Label == null || p.Id.StartsWith("row:") || p.Id.StartsWith("dot:")) continue;
                    if (pass == 0 ? string.Equals(p.Label.Text, want, StringComparison.OrdinalIgnoreCase) : p.Label.Text.StartsWith(want, StringComparison.OrdinalIgnoreCase)) return p.Id;
                }
            }
            return null;
        }

        static string V(Vector3 v)
        {
            return v.x.ToString("0.0000", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.0000", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.0000", CultureInfo.InvariantCulture);
        }

        static string State()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("open=").Append(IsOpen ? 1 : 0).Append(" mode=").Append(SkyMode ? "walls" : "ring").Append(" boards=").Append(Boards.Count).Append(" centre=").Append(V(_centre))
                .Append(" range=").Append(Ranges[_range].ToString("0", CultureInfo.InvariantCulture)).Append(" dots=").Append(DotList.Count).Append(" total=").Append(_setTotal)
                .Append(" setat=").Append(_setAt).Append(" listpage=").Append(_listPage + 1).Append(" filter=").Append(_filter == null ? "-" : _filter.Count.ToString())
                .Append(" ring=").Append(Tok(_ring)).Append(" arranging=").Append(_arr != null ? _arr.Area : "-").Append(" held=").Append(_dragHand)
                .Append(" health=").Append(Tok(_health)).Append(" maptex=").Append(HasMap ? 1 : 0);
            foreach (Board b in Boards)
            {
                View v = b.Now;
                sb.Append(" ").Append(b.Area).Append("=").Append(Tok(v != null ? v.Title : "-"))
                    .Append("|rows=").Append(v != null ? v.Lines.Count : 0).Append("|back=").Append(b.Back.Count)
                    .Append("|loading=").Append(b.Loading ? 1 : 0).Append("|first=").Append(Tok(v != null && v.Lines.Count > 0 ? v.Lines[0].Label : "-"))
                    .Append("|at=").Append(V(b.Root.transform.position)).Append("|yaw=").Append(b.Root.transform.eulerAngles.y.ToString("0", CultureInfo.InvariantCulture))
                    .Append("|scale=").Append(b.Scale.ToString("0.0", CultureInfo.InvariantCulture)).Append("|wall=").Append(b.Wall);
            }
            sb.Append(" names=");
            for (int i = 0; i < DotList.Count; i++) sb.Append(i == 0 ? "" : "|").Append(Tok(DotList[i].Name));
            List<int> listed = Listed();
            sb.Append(" listed=");
            for (int i = 0; i < listed.Count; i++) sb.Append(i == 0 ? "" : "|").Append(Tok(DotList[listed[i]].Name));
            return sb.ToString();
        }
    }
}
