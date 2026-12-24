using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BotCore.Client
{
    internal static class Mirror
    {
        const int Rows = 6;
        const float SendEvery = 0.5f, FindEvery = 5f, Lift = 0.004f;
        const float TextZ = -0.003f, StripZ = -0.0015f;
        static readonly string[] PageNames = new string[] { "shop", "sell", "me", "plots", "actions", "players", "spawn", "move", "cleanup", "server", "commands" };

        sealed class Shown
        {
            internal int Owner;
            internal string Name = "", Area = "", Title = "", Status = "";
            internal readonly List<string[]> Lines = new List<string[]>();
            internal bool Self;
            internal SocialTablet Tablet;
            internal GameObject Root;
            internal MenuLabel Head, Foot;
            internal readonly MenuLabel[] Names = new MenuLabel[Rows], Details = new MenuLabel[Rows];
            internal readonly List<MenuLabel> Labels = new List<MenuLabel>();
            internal int Look;
        }

        static readonly Dictionary<int, Shown> All = new Dictionary<int, Shown>();
        static readonly List<SocialTablet> Tablets = new List<SocialTablet>();
        static string _sent, _want;
        static float _sendAt, _findAt, _scanAt;
        static bool _showing, _measured;
        static Vector3 _centre, _up, _out, _right;
        static float _w, _h;
        static int _seenRebuilds, _shownCount;

        internal static void Measure(SocialTablet t, Transform screen, Vector3 title, Vector3 lastRow, float rowWidth)
        {
            try
            {
                if (t == null || screen == null) return;
                Transform root = t.transform;
                Vector3 a = root.InverseTransformPoint(title), b = root.InverseTransformPoint(lastRow);
                Vector3 up = a - b;
                if (up.sqrMagnitude < 1e-8f) return;
                float span = up.magnitude;
                up /= span;
                Vector3 n = root.InverseTransformDirection(screen.forward).normalized;
                PlayerController pc = PlayerController.Current;
                if (pc != null && pc.Head != null && Vector3.Dot(screen.forward, pc.Head.position - screen.position) < 0f) n = -n;
                n = Vector3.ProjectOnPlane(n, up).normalized;
                if (n.sqrMagnitude < 0.5f) return;
                float scale = Mathf.Abs(root.lossyScale.y) > 1e-6f ? Mathf.Abs(root.lossyScale.y) : 1f;
                _up = up;
                _out = n;
                _right = Vector3.Cross(up, n).normalized;
                _h = span * 1.45f * scale;
                _w = Mathf.Max(rowWidth * 1.08f, _h * 1.25f);
                _centre = (a + b) / 2f;
                _measured = true;
                Mod.Ev("mirror-measure", "w=" + _w.ToString("0.000", CultureInfo.InvariantCulture) + " h=" + _h.ToString("0.000", CultureInfo.InvariantCulture));
            }
            catch (Exception e) { Mod.Warn("mirror-measure", "The tablet screen could not be measured for mirrors: " + e.Message); }
        }

        internal static void Faded(SocialTablet t)
        {
            if (t == null) return;
            for (int i = Tablets.Count - 1; i >= 0; i--) if (Tablets[i] == null) Tablets.RemoveAt(i);
            if (!Tablets.Contains(t)) Tablets.Add(t);
        }

        internal static void Reset()
        {
            foreach (Shown s in All.Values) Drop(s);
            All.Clear();
            _sent = null;
            _want = null;
            _showing = false;
        }

        static string AreaOf(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            int cut = key.IndexOfAny(new char[] { '/', '?' });
            return (cut < 0 ? key : key.Substring(0, cut)).ToLowerInvariant();
        }

        internal static string RowArea(Row r, string page)
        {
            if (r == null || r.IsText) return page;
            string a = AreaOf(r.Id);
            if (Array.IndexOf(PageNames, a) >= 0) return a;
            if (a == "room" || a == "sky") return "staff";
            if (a == "item" || a == "prefab") return "spawn";
            if (a == "settings" || a == "back") return "";
            return page;
        }

        internal static void Report(string area, string title, string status, List<string[]> lines, int page)
        {
            JObject o = new JObject();
            o["a"] = string.IsNullOrEmpty(area) ? "home" : area;
            o["p"] = page;
            o["t"] = Mod.Clean(title, 40);
            o["s"] = Mod.Clean(status, 60);
            JArray rows = new JArray();
            foreach (string[] l in lines)
            {
                if (rows.Count >= 8) break;
                JArray one = new JArray();
                one.Add(Mod.Clean(l[0], 40));
                one.Add(Mod.Clean(l[1], 40));
                one.Add(l[2] ?? "");
                rows.Add(one);
            }
            o["r"] = rows;
            _want = o.ToString(Formatting.None);
            _showing = true;
        }

        internal static void Showing(bool on)
        {
            if (on || !_showing) return;
            _showing = false;
            _want = "{\"off\":1}";
        }

        internal static void OnMirror(string json)
        {
            JObject o;
            try { o = JObject.Parse(json); }
            catch (Exception) { return; }
            int owner = BotPages.Int(o, "o", 0);
            bool self = BotPages.Int(o, "self", 0) == 1;
            Shown s;
            All.TryGetValue(owner, out s);
            if (o["off"] != null)
            {
                if (s != null)
                {
                    Drop(s);
                    All.Remove(owner);
                    Mod.Ev("mirror-off", "owner=" + owner + " name=" + Tok(s.Name));
                }
                return;
            }
            if (s == null)
            {
                s = new Shown { Owner = owner };
                All[owner] = s;
            }
            s.Self = self;
            s.Name = Mod.Clean(BotPages.Str(o, "n"), 32);
            s.Area = Mod.Clean(BotPages.Str(o, "a"), 16);
            s.Title = Mod.Clean(BotPages.Str(o, "t"), 40);
            s.Status = Mod.Clean(BotPages.Str(o, "s"), 60);
            s.Lines.Clear();
            JArray rows = o["r"] as JArray;
            if (rows != null)
                foreach (JToken t in rows)
                {
                    JArray r = t as JArray;
                    if (r == null || s.Lines.Count >= Rows) continue;
                    s.Lines.Add(new string[] { Mod.Clean(Item(r, 0), 40), Mod.Clean(Item(r, 1), 40) });
                }
            StringBuilder names = new StringBuilder();
            foreach (string[] l in s.Lines) names.Append(names.Length == 0 ? "" : "|").Append(Tok(l[0]));
            Mod.Ev("mirror-show", "owner=" + owner + " name=" + Tok(s.Name) + " self=" + (self ? 1 : 0) + " area=" + Tok(s.Area) + " title=" + Tok(s.Title) + " rows=" + names);
            Paint(s);
        }

        static string Item(JArray r, int i)
        {
            try { return r.Count > i && r[i] != null ? (string)r[i] : ""; }
            catch (Exception) { return ""; }
        }

        internal static void Tick()
        {
            float now = Time.unscaledTime;
            if (_want != null && _want != _sent && now >= _sendAt && Net.CanMirror)
            {
                if (Net.SendView(_want))
                {
                    _sent = _want;
                    _sendAt = now + SendEvery;
                }
            }
            if (All.Count == 0) return;
            bool lost = false;
            foreach (Shown s in All.Values)
            {
                if (s.Root != null && (s.Tablet == null || !s.Tablet.gameObject.activeInHierarchy))
                {
                    UnityEngine.Object.Destroy(s.Root);
                    s.Root = null;
                }
                if (s.Root == null) lost = true;
                else if (s.Look != Look.Generation) Paint(s);
            }
            if (lost && now >= _findAt)
            {
                _findAt = now + 1f;
                foreach (Shown s in All.Values) if (s.Root == null) Paint(s);
            }
            if (MenuText.Rebuilds != _seenRebuilds)
            {
                _seenRebuilds = MenuText.Rebuilds;
                foreach (Shown s in All.Values) foreach (MenuLabel l in s.Labels) l.Refresh();
            }
        }

        static SocialTablet TabletOf(int owner, bool self)
        {
            for (int i = Tablets.Count - 1; i >= 0; i--)
            {
                SocialTablet t = Tablets[i];
                if (t == null)
                {
                    Tablets.RemoveAt(i);
                    continue;
                }
                if (t.gameObject.activeInHierarchy && t.IsLocalPlayer == self && t.Owner == owner) return t;
            }
            float now = Time.unscaledTime;
            if (now < _scanAt) return null;
            _scanAt = now + FindEvery;
            foreach (SocialTablet t in UnityEngine.Object.FindObjectsOfType<SocialTablet>())
            {
                Faded(t);
                if (t != null && t.gameObject.activeInHierarchy && t.IsLocalPlayer == self && t.Owner == owner) return t;
            }
            if (self && BotTablet.Local != null) Mod.Ev("mirror-owner", "match=0 owner=" + owner + " local=" + BotTablet.Local.Owner);
            return null;
        }

        static void Drop(Shown s)
        {
            if (s.Root != null) UnityEngine.Object.Destroy(s.Root);
            s.Root = null;
            s.Labels.Clear();
        }

        static void Paint(Shown s)
        {
            if (!_measured || !MenuPaint.Ready || !MenuText.Ready) return;
            TextRenderer donor = BotTablet.TextDonor();
            if (donor == null)
            {
                Mod.Warn("mirror-wait", "A mirrored tablet waits: take your own tablet out once so its text can be copied.");
                return;
            }
            SocialTablet t = s.Tablet != null && s.Tablet.gameObject.activeInHierarchy ? s.Tablet : TabletOf(s.Owner, s.Self);
            if (t == null) return;
            bool fresh = s.Root == null || s.Tablet != t || s.Look != Look.Generation;
            s.Tablet = t;
            try
            {
                if (fresh) Build(s, donor);
                Fill(s);
            }
            catch (Exception e)
            {
                Mod.Warn("mirror-paint", "A mirrored tablet could not be drawn: " + e.Message);
                Drop(s);
            }
        }

        static void Build(Shown s, TextRenderer donor)
        {
            Drop(s);
            MenuText.Hook();
            if (!MenuText.Measured) MenuText.Measure(donor);
            Transform tr = s.Tablet.transform;
            s.Root = new GameObject("BotCore Mirror " + s.Owner);
            GameObject staging = new GameObject("staging");
            staging.SetActive(false);
            staging.transform.SetParent(s.Root.transform, false);
            s.Root.transform.SetParent(tr, false);
            float k = Mathf.Abs(tr.lossyScale.y) > 1e-6f ? 1f / Mathf.Abs(tr.lossyScale.y) : 1f;
            Vector3 at = _centre + _out * (Lift * k);
            if (s.Self) at += _right * ((_w * 1.08f) * k);
            s.Root.transform.localPosition = at;
            s.Root.transform.localRotation = Quaternion.LookRotation(-_out, _up);
            s.Root.transform.localScale = Vector3.one * k;
            Transform r = s.Root.transform;
            Material bg = Theme.Board(BigMenu.PanelBg, _w, _h, MenuPaint.QueuePanel);
            if (bg != null) MenuPaint.Quad(r, "Back", bg, _w, _h, Vector3.zero);
            Material strip = MenuPaint.Flat(BigMenu.Faces[BigMenu.TileCard], MenuPaint.QueueFace);
            float pitch = _h / (Rows + 2.4f), text = pitch * 0.42f;
            float top = _h / 2f - pitch * 0.75f;
            s.Head = Label(s, donor, staging.transform, "Head", TextAlignment.Left);
            MenuText.Put(s.Head, -_w / 2f + _w * 0.04f, top, TextZ, text * 1.15f);
            for (int i = 0; i < Rows; i++)
            {
                float y = top - pitch * (i + 1.15f);
                if (strip != null) MenuPaint.Quad(r, "Strip " + i, strip, _w * 0.94f, pitch * 0.86f, new Vector3(0f, y, StripZ));
                s.Names[i] = Label(s, donor, staging.transform, "Name " + i, TextAlignment.Left);
                s.Details[i] = Label(s, donor, staging.transform, "Detail " + i, TextAlignment.Right);
                MenuText.Put(s.Names[i], -_w / 2f + _w * 0.06f, y, TextZ, text);
                MenuText.Put(s.Details[i], _w / 2f - _w * 0.06f, y, TextZ, text * 0.8f);
            }
            s.Foot = Label(s, donor, staging.transform, "Foot", TextAlignment.Left);
            MenuText.Put(s.Foot, -_w / 2f + _w * 0.04f, -_h / 2f + pitch * 0.55f, TextZ, text * 0.8f);
            s.Look = Look.Generation;
            _shownCount++;
            Mod.Ev("mirror-build", "owner=" + s.Owner + " self=" + (s.Self ? 1 : 0) + " tablet=" + Tok(s.Tablet.name) + " tabletowner=" + s.Tablet.Owner + " n=" + _shownCount);
        }

        static MenuLabel Label(Shown s, TextRenderer donor, Transform staging, string name, TextAlignment align)
        {
            MenuLabel l = new MenuLabel(MenuText.Make(donor, staging, s.Root.transform, name, align, Quaternion.Euler(0f, 180f, 0f)));
            s.Labels.Add(l);
            return l;
        }

        static void Fill(Shown s)
        {
            if (s.Root == null) return;
            int chars = MenuText.CharsFor(_w * 0.62f, _h / (Rows + 2.4f) * 0.42f);
            s.Head.Show(MenuText.Cut(s.Title.Length > 0 ? s.Title : "Bot Menu", chars + 6), BigMenu.Gold);
            for (int i = 0; i < Rows; i++)
            {
                bool on = i < s.Lines.Count;
                s.Names[i].Visible(on);
                s.Details[i].Visible(on && s.Lines[i][1].Length > 0);
                if (!on) continue;
                s.Names[i].Show(MenuText.Cut(s.Lines[i][0], chars), BigMenu.Ink);
                if (s.Lines[i][1].Length > 0) s.Details[i].Show(MenuText.Cut(s.Lines[i][1], chars / 2), BigMenu.Grey);
            }
            string foot = s.Area == "me" ? "A personal page" : s.Name.Length > 0 ? s.Name + "'s tablet" : "";
            if (s.Lines.Count == 0 && s.Area != "me") foot = (s.Status.Length > 0 ? s.Status + ". " : "") + foot;
            s.Foot.Show(MenuText.Cut(foot, chars + 6), BigMenu.Grey);
        }

        static string Tok(string s)
        {
            return string.IsNullOrEmpty(s) ? "-" : s.Replace(' ', '_');
        }

        internal static string Drive(string arg)
        {
            if (arg == "kept on" || arg == "kept off")
            {
                BotTablet.KeptOnly = arg == "kept on";
                foreach (Shown s in All.Values) Drop(s);
            }
            StringBuilder b = new StringBuilder();
            b.Append("kept=").Append(MenuText.Kept != null ? 1 : 0).Append(" keptonly=").Append(BotTablet.KeptOnly ? 1 : 0).Append(" local=").Append(BotTablet.Local != null ? 1 : 0).Append(" ");
            b.Append("measured=").Append(_measured ? 1 : 0).Append(" can=").Append(Net.CanMirror ? 1 : 0).Append(" showing=").Append(_showing ? 1 : 0)
                .Append(" sent=").Append(Tok(_sent)).Append(" tablets=").Append(Tablets.Count).Append(" shown=").Append(All.Count);
            foreach (Shown s in All.Values)
            {
                b.Append(" | owner=").Append(s.Owner).Append(" name=").Append(Tok(s.Name)).Append(" self=").Append(s.Self ? 1 : 0).Append(" area=").Append(Tok(s.Area))
                    .Append(" title=").Append(Tok(s.Title)).Append(" drawn=").Append(s.Root != null ? 1 : 0).Append(" rows=");
                for (int i = 0; i < s.Lines.Count; i++) b.Append(i == 0 ? "" : ";").Append(Tok(s.Lines[i][0]));
                if (s.Root != null)
                {
                    Vector3 p = s.Root.transform.position;
                    b.Append(" at=").Append(p.x.ToString("0.000", CultureInfo.InvariantCulture)).Append(",").Append(p.y.ToString("0.000", CultureInfo.InvariantCulture)).Append(",").Append(p.z.ToString("0.000", CultureInfo.InvariantCulture));
                }
            }
            return b.ToString();
        }
    }
}
