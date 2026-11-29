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
        const float Radius = 1.25f, Lower = 0.2f, Tilt = 8f, Leave = 3.5f, MapEvery = 4f, Scale = 1.4f;
        const int Per = 7, Dots = 16, BackMost = 12;
        const float TextZ = -0.009f, PictureZ = -0.008f, ShineZ = -0.0075f, FaceZ = -0.007f, FrameZ = -0.006f, ShadowZ = -0.005f, PanelZ = -0.003f;
        const float Sink = 0.003f, Edge = 0.002f, Drop = 0.0045f, ShineH = 0.0035f;
        const float HeadY = 0.272f, BodyTop = 0.236f, RowTop = 0.19f, RowPitch = 0.056f, RowH = 0.046f, PagerY = -0.2f, StatusY = -0.272f;
        const float MapX = -0.19f, MapY = -0.02f, MapSide = 0.44f, SideX = 0.25f, DotSize = 0.022f;
        const float PadText = 0.018f, SmallText = 0.0135f, TitleText = 0.03f, StatusText = 0.016f;
        static readonly string[] Slots = new string[] { "players", "map", "cleanup", "commands", "spawn", "server" };
        static readonly string[] SlotTitles = new string[] { "Players", "Map", "Cleanup", "Commands", "Spawn", "Server" };
        static readonly float[] Ranges = new float[] { 0f, 1000f, 200f, 50f };
        static readonly string[] RangeNames = new string[] { "Whole", "1 km", "200 m", "50 m" };
        static readonly Color MapBg = new Color(0.035f, 0.04f, 0.05f, 1f);
        static readonly Color MapTint = new Color(0.62f, 0.62f, 0.62f, 1f);
        static readonly Color GridC = new Color(0.12f, 0.13f, 0.16f, 1f);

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
            internal int Slot;
            internal GameObject Root;
            internal Transform Staging, Picture, YouMark;
            internal Mesh PictureMesh;
            internal Vector4 Uv = new Vector4(-1f, -1f, -1f, -1f);
            internal readonly MenuTouch Touch = new MenuTouch();
            internal readonly List<MenuPad> Pads = new List<MenuPad>();
            internal readonly Dictionary<string, MenuPad> ById = new Dictionary<string, MenuPad>();
            internal readonly List<MenuLabel> Labels = new List<MenuLabel>();
            internal MenuLabel Title, Status, PageText, You, North, Scale;
            internal readonly MenuLabel[] Names = new MenuLabel[Per], Details = new MenuLabel[Per], Facts = new MenuLabel[5];
            internal readonly MenuLabel[] DotNames = new MenuLabel[Dots];
            internal View Now;
            internal readonly List<View> Back = new List<View>();
            internal bool Loading, Dirty;
            internal int Gen;
            internal string Armed, Flash, LastDown, Note = "";
            internal float ArmedUntil, FlashUntil, NoteUntil;
            internal Color NoteColour = Color.white;
        }

        internal static bool IsOpen, SkyMode;
        static bool _want;
        static readonly List<Board> Boards = new List<Board>();
        static readonly List<Dot> DotList = new List<Dot>();
        static readonly float[] Xs = new float[2], Ys = new float[2], Zs = new float[2];
        static Vector3 _centre;
        static Quaternion _facing = Quaternion.identity;
        static int _range = 2, _seenRebuilds, _mapGen;
        static float _mapAt, _mapDrawAt, _refreshAt, _refreshAt2;
        static bool _mapLoading, _mapTried, _rangeSet;
        static Texture _mapTex;
        static Material _mapMat;
        static Vector2 _mapMin, _mapMax;

        static bool HasMap
        {
            get { return _mapMat != null; }
        }
        static string _health = "";

        internal static void Request()
        {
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
            if (!SkyMode && flat.sqrMagnitude > Leave * Leave)
            {
                Shut("walked away");
                return;
            }
            float now = Time.unscaledTime;
            Fingers(pc, now);
            if (!IsOpen) return;
            Board map = Find("map");
            if (map != null && !_mapLoading && now >= _mapAt) FetchMap();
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
            if (m == null || !m.Pages.Contains("players"))
            {
                Mod.Say("The control room is for staff who can open the Players page.");
                Mod.Ev("room-refused", "why=no-players-page");
                return;
            }
            if (!MenuPaint.Ready || !MenuText.Ready)
            {
                Mod.Say("The control room cannot be drawn in this game version.");
                return;
            }
            TextRenderer donor = BotTablet.TextDonor();
            if (donor == null)
            {
                Mod.Say("Open the bot tablet first, then press Control room there.");
                Mod.Ev("room-refused", "why=no-tablet-text");
                return;
            }
            MenuText.Hook();
            if (!MenuText.Measured) MenuText.Measure(donor);
            Aim(pc);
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
            IsOpen = true;
            Place();
            foreach (Board b in Boards) b.Root.SetActive(true);
            _seenRebuilds = MenuText.Rebuilds;
            _refreshAt = Time.unscaledTime + 0.4f;
            _refreshAt2 = Time.unscaledTime + 2f;
            _mapAt = 0f;
            _mapLoading = false;
            StringBuilder names = new StringBuilder();
            foreach (Board b in Boards)
            {
                names.Append(names.Length == 0 ? "" : ",").Append(b.Area);
                if (b.Area != "map") Fetch(b, b.Area, 0, 0);
            }
            Mod.Ev("room-open", "boards=" + names);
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
            foreach (Board b in Boards)
            {
                Quaternion yaw = _facing * Quaternion.Euler(0f, 60f * b.Slot, 0f);
                b.Root.transform.position = _centre + yaw * Vector3.forward * Radius + Vector3.down * Lower;
                b.Root.transform.rotation = yaw * Quaternion.Euler(Tilt, 0f, 0f);
            }
        }

        static void Recentre()
        {
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.Head == null) return;
            Aim(pc);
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
        }

        static Board Find(string area)
        {
            foreach (Board b in Boards) if (b.Area == area) return b;
            return null;
        }

        static void Build(TextRenderer donor, Menu m)
        {
            Clear();
            for (int i = 0; i < Slots.Length; i++)
            {
                string area = Slots[i];
                if (!m.Pages.Contains(area == "map" ? "players" : area)) continue;
                Boards.Add(area == "map" ? MapBoard(donor, i) : PageBoard(donor, area, i));
            }
        }

        static Board Frame(TextRenderer donor, string area, int slot)
        {
            Board b = new Board { Area = area, Slot = slot, Name = SlotTitles[slot] };
            b.Root = new GameObject("BotCore Room " + area);
            b.Root.SetActive(false);
            GameObject st = new GameObject("staging");
            st.SetActive(false);
            st.transform.SetParent(b.Root.transform, false);
            b.Staging = st.transform;
            b.Touch.Width = W;
            b.Touch.Height = H;
            Transform r = b.Root.transform;
            Material sm = MenuPaint.Flat(BigMenu.Slate, 2990);
            if (sm != null) MenuPaint.Quad(r, "Slate", sm, W + 0.02f, H + 0.02f, new Vector3(0f, 0f, 0.002f));
            Panel(r, "Panel Head", 0f, HeadY, W - 0.02f, 0.056f, BigMenu.PanelBg);
            Panel(r, "Panel Body", 0f, (BodyTop + PagerY - 0.03f) / 2f, W - 0.02f, BodyTop - PagerY + 0.03f, BigMenu.PanelBg);
            b.Title = Label(b, donor, "Title", TextAlignment.Left);
            b.Status = Label(b, donor, "Status", TextAlignment.Left);
            AddPad(b, donor, "back", 0.17f, HeadY, 0.1f, 0.04f);
            AddPad(b, donor, "home", 0.28f, HeadY, 0.1f, 0.04f);
            AddPad(b, donor, "close", 0.39f, HeadY, 0.1f, 0.04f).Role = BigMenu.Danger;
            MenuText.Put(b.Title, -0.432f, HeadY, TextZ, TitleText);
            MenuText.Put(b.Status, -0.44f, StatusY, TextZ, StatusText);
            r.localScale = Vector3.one * Scale;
            return b;
        }

        static Board PageBoard(TextRenderer donor, string area, int slot)
        {
            Board b = Frame(donor, area, slot);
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

        static Board MapBoard(TextRenderer donor, int slot)
        {
            Board b = Frame(donor, "map", slot);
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
            b.Scale = Label(b, donor, "Scale", TextAlignment.Left);
            MenuText.Put(b.You, MapX + 0.014f, MapY - 0.016f, TextZ, SmallText);
            MenuText.Put(b.North, MapX, MapY + MapSide / 2f - 0.016f, TextZ, StatusText);
            MenuText.Put(b.Scale, MapX - MapSide / 2f + 0.01f, MapY - MapSide / 2f + 0.014f, TextZ, SmallText);
            for (int i = 0; i < Ranges.Length; i++) AddPad(b, donor, "range:" + i, SideX + (i - 1.5f) * 0.085f, 0.19f, 0.078f, 0.04f).Role = BigMenu.TabRole;
            if (!HasMap) Show(b.ById["range:0"], false);
            for (int i = 0; i < b.Facts.Length; i++)
            {
                b.Facts[i] = Label(b, donor, "Fact " + i, TextAlignment.Left);
                MenuText.Put(b.Facts[i], SideX - 0.12f, 0.12f - i * 0.05f, TextZ, i == 0 ? PadText : StatusText);
            }
            return b;
        }

        static void Panel(Transform r, string name, float x, float y, float w, float h, Color c)
        {
            Material m = MenuPaint.Flat(c, MenuPaint.QueuePanel);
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
            if (id == "home")
            {
                b.Back.Clear();
                b.Armed = null;
                if (b.Area == "map") _mapAt = 0f;
                else Fetch(b, b.Area, 0, 1);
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
            int i = Index(id, "range:");
            if (i >= 0)
            {
                if (i == 0 && !HasMap) return;
                _range = i;
                Mod.Ev("room-range", "m=" + (i == 0 ? "whole" : Ranges[i].ToString("0", CultureInfo.InvariantCulture)));
                return;
            }
            i = Index(id, "dot:");
            if (i >= 0 && i < DotList.Count)
            {
                Board pb = Find("players");
                if (pb == null) return;
                Mod.Ev("room-dot", "name=" + Tok(DotList[i].Name));
                Fetch(pb, DotList[i].Key, 0, 2);
                Say(b, DotList[i].Name + " is open on the Players board.", BigMenu.Grey);
                return;
            }
            i = Index(id, "row:");
            if (i >= 0 && b.Now != null && i < b.Now.Lines.Count) Go(b, b.Now.Lines[i]);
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
            b.Loading = true;
            b.Dirty = true;
            int mine = ++b.Gen;
            Mod.Ev("room-ask", "board=" + b.Area + " go=" + Tok(Route(route)) + " at=" + at);
            Net.Ask(route, Math.Max(0, at), Per, delegate(JObject a) { Answer(b, a, route, at, how, mine); }, true);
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
            Net.Ask("players/map", 0, 8, delegate(JObject a)
            {
                if (mine != _mapGen) return;
                _mapLoading = false;
                _mapAt = Time.unscaledTime + MapEvery;
                Board b = Find("map");
                if (!IsOpen || b == null) return;
                if (!BotPages.Ok(a))
                {
                    Say(b, BotPages.Str(a, "text"), BigMenu.Bad);
                    return;
                }
                DotList.Clear();
                _health = BotPages.Str(a, "status");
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
                b.Dirty = true;
                if (!_mapLogged)
                {
                    _mapLogged = true;
                    Mod.Ev("room-map", "dots=" + DotList.Count + " health=" + Tok(_health));
                }
            }, true);
        }

        static bool _mapLogged;

        static void Draw(Board b, PlayerController pc)
        {
            b.Dirty = false;
            if (b.Area != "map") Pad(b, "back", "Back", b.Back.Count > 0 ? BigMenu.Ink : BigMenu.Grey, false);
            Pad(b, "home", b.Area == "map" ? "Refresh" : "Home", BigMenu.Ink, false);
            Pad(b, "close", SkyMode ? "Leave" : "Close", BigMenu.Ink, false);
            string status = b.Note.Length > 0 ? b.Note : b.Loading ? "Asking the bot" : b.Now != null ? b.Now.Status : "";
            Color sc = b.Note.Length > 0 ? b.NoteColour : b.Now != null && b.Now.Bad ? BigMenu.Bad : BigMenu.Grey;
            b.Status.Show(MenuText.Cut(status, MenuText.CharsFor(W - 0.02f, StatusText)), sc);
            if (b.Area == "map")
            {
                DrawMap(b, pc);
                return;
            }
            View v = b.Now;
            string title = v != null && v.Title.Length > 0 ? v.Title : b.Name;
            b.Title.Show(MenuText.Cut(b.Name == title ? title : b.Name + ": " + title, MenuText.CharsFor(0.55f, TitleText)), BigMenu.Ink);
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
            b.Title.Show("Map and server", BigMenu.Ink);
            for (int i = HasMap ? 0 : 1; i < Ranges.Length; i++)
            {
                Pad(b, "range:" + i, RangeNames[i], BigMenu.Ink, i == _range);
            }
            b.North.Show("N", BigMenu.Grey);
            b.You.Show("You", BigMenu.Gold);
            b.Scale.Show(_range == 0 ? "Whole map" : RangeNames[_range] + " to the edge", BigMenu.Grey);
            string[] facts = _health.Length > 0 ? _health.Split(new string[] { ", " }, StringSplitOptions.RemoveEmptyEntries) : new string[] { _mapLoading ? "Asking the bot" : "No answer yet" };
            for (int i = 0; i < b.Facts.Length; i++)
            {
                b.Facts[i].Visible(i < facts.Length);
                if (i < facts.Length) b.Facts[i].Show(MenuText.Cut(facts[i], 22), i == 0 ? BigMenu.Ink : BigMenu.Grey);
            }
            Vector3 me = pc.Head.position;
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
                Lit(b, p.Id, false);
                n.Visible(true);
                string text = MenuText.Cut(d.Name, 16) + " " + Far(dist) + (d.Hp >= 0 && d.Hp < 100 ? " " + d.Hp + "%" : "");
                float wide = MenuText.CharW * MenuText.ScaleFor(SmallText) * text.Length;
                bool right = mx + 0.016f + wide < half;
                MenuText.Put(n, right ? p.X + 0.016f : p.X - 0.016f - wide, p.Y, TextZ, SmallText);
                n.Show(text, "dot:" + i == b.Flash ? BigMenu.Gold : d.Hp >= 0 && d.Hp < 35 ? BigMenu.Bad : BigMenu.Ink);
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

        static string PadOf(Board b, string want)
        {
            if (string.IsNullOrEmpty(want)) return null;
            if (b.ById.ContainsKey(want)) return want;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < Per && b.Names[i] != null; i++)
                {
                    MenuPad p = b.ById["row:" + i];
                    string t = b.Names[i].Text;
                    if (p.Shown && (pass == 0 ? string.Equals(t, want, StringComparison.OrdinalIgnoreCase) : t.StartsWith(want, StringComparison.OrdinalIgnoreCase))) return p.Id;
                }
                for (int i = 0; i < Dots && b.DotNames[i] != null; i++)
                {
                    MenuPad p = b.ById["dot:" + i];
                    if (p.Shown && b.DotNames[i].Text.StartsWith(want, StringComparison.OrdinalIgnoreCase)) return p.Id;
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
            sb.Append("open=").Append(IsOpen ? 1 : 0).Append(" boards=").Append(Boards.Count).Append(" centre=").Append(V(_centre))
                .Append(" range=").Append(Ranges[_range].ToString("0", CultureInfo.InvariantCulture)).Append(" dots=").Append(DotList.Count)
                .Append(" health=").Append(Tok(_health)).Append(" maptex=").Append(HasMap ? 1 : 0);
            foreach (Board b in Boards)
            {
                View v = b.Now;
                sb.Append(" ").Append(b.Area).Append("=").Append(Tok(v != null ? v.Title : "-"))
                    .Append("|rows=").Append(v != null ? v.Lines.Count : 0).Append("|back=").Append(b.Back.Count)
                    .Append("|loading=").Append(b.Loading ? 1 : 0).Append("|first=").Append(Tok(v != null && v.Lines.Count > 0 ? v.Lines[0].Label : "-"))
                    .Append("|at=").Append(V(b.Root.transform.position));
            }
            sb.Append(" names=");
            for (int i = 0; i < DotList.Count; i++) sb.Append(i == 0 ? "" : "|").Append(Tok(DotList[i].Name));
            return sb.ToString();
        }
    }
}
