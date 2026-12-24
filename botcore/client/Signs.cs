using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace BotCore.Client
{
    internal static class Signs
    {
        internal const uint Kind = 5;
        const float Near = 40f, Width = 0.9f, Height = 0.56f, Lift = 1.45f, PostW = 0.075f, Out = 1.5f, Reach = 3f, Again = 1.5f;
        const int MaxPlots = 200;

        internal sealed class Plot
        {
            internal string Name = "", Owner = "", Access = "-", Mode = "eject", Board = "-";
            internal readonly List<string> Chunks = new List<string>();
            internal bool HasSpot;
            internal Vector3 At;
            internal Quaternion Rot = Quaternion.identity;
        }

        sealed class Sign
        {
            internal Plot P;
            internal string Made = "";
            internal GameObject Root;
            internal Transform Face, Staging;
            internal MenuLabel Title, Owner, Mode, Hint;
        }

        static readonly List<Plot> Plots = new List<Plot>();
        static readonly Dictionary<string, Plot> ByChunk = new Dictionary<string, Plot>();
        static readonly Dictionary<string, Sign> Built = new Dictionary<string, Sign>();
        static TextRenderer _donor;
        static float _nextLook, _touchAt, _donorAt = -100f;
        static TextRenderer _title;
        static float _titleAt = -100f;
        static readonly HashSet<int> Rejected = new HashSet<int>();
        internal static int Gen;

        internal static void OnPlots(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return;
            string[] parts = payload.Replace("\r", "").Split('\n');
            if (parts[0] == "full") Plots.Clear();
            else if (parts[0] != "add") return;
            for (int i = 1; i < parts.Length && Plots.Count < MaxPlots; i++)
            {
                string[] f = parts[i].Split('|');
                if (f.Length != 6 || f[0].Length == 0 || f[0].Length > 40) continue;
                Plot p = new Plot { Name = f[0], Owner = f[1], Access = f[2], Mode = f[3], Board = f[5] };
                foreach (string c in f[4].Split(',')) if (c.Length > 0 && c.Length <= 12) p.Chunks.Add(c);
                Spot(p);
                Plots.Add(p);
            }
            ByChunk.Clear();
            foreach (Plot p in Plots) foreach (string c in p.Chunks) ByChunk[c] = p;
            Gen++;
            _nextLook = 0f;
            Mod.Ev("plots", "kind=" + parts[0] + " plots=" + Plots.Count + " chunks=" + ByChunk.Count + " signs=" + Count());
        }

        static int Count()
        {
            int n = 0;
            foreach (Plot p in Plots) if (p.HasSpot) n++;
            return n;
        }

        static void Spot(Plot p)
        {
            string b = p.Board ?? "-";
            int at = b.IndexOf('@');
            string[] v = (at >= 0 ? b.Substring(0, at) : b).Split(',');
            float x, y, z, yaw;
            if (v.Length != 3 || !float.TryParse(v[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !float.TryParse(v[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                || !float.TryParse(v[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z)) return;
            Vector3 stand = new Vector3(x, y, z);
            if (at >= 0 && float.TryParse(b.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out yaw))
            {
                p.Rot = Quaternion.Euler(0f, yaw, 0f);
                p.At = stand + p.Rot * Vector3.forward * Out;
            }
            else
            {
                p.At = stand + Vector3.forward * Out;
                p.Rot = Quaternion.identity;
            }
            p.HasSpot = true;
        }

        internal static Plot PlotOf(int cx, int cz)
        {
            Plot p;
            return ByChunk.TryGetValue(cx.ToString(CultureInfo.InvariantCulture) + "-" + cz.ToString(CultureInfo.InvariantCulture), out p) ? p : null;
        }

        internal static void Reset()
        {
            Plots.Clear();
            ByChunk.Clear();
            Clear();
            Gen++;
        }

        static void Clear()
        {
            foreach (Sign s in Built.Values) if (s.Root != null) UnityEngine.Object.Destroy(s.Root);
            Built.Clear();
        }

        internal static TextRenderer Donor()
        {
            if (MenuText.Failed && _donor != null)
            {
                Rejected.Add(_donor.GetInstanceID());
                Mod.Ev("sign-donor-dropped", "from=" + _donor.name.Replace(' ', '_'));
                _donor = null;
                MenuText.Failed = false;
                MenuText.Forget();
            }
            float now = Time.unscaledTime;
            if (now - _titleAt >= 1f && (_title == null || _title.Font == null || !_title.gameObject.activeInHierarchy))
            {
                _titleAt = now;
                TextRenderer any = null;
                foreach (SocialTablet st in Resources.FindObjectsOfTypeAll<SocialTablet>())
                {
                    if (st == null || !st.IsLocalPlayer) continue;
                    foreach (TextRenderer tr in st.GetComponentsInChildren<TextRenderer>(false))
                    {
                        if (tr == null || tr.Font == null || Letters(tr.Text) < 1) continue;
                        if (tr.name == "Title") { any = tr; break; }
                        if (any == null) any = tr;
                    }
                    if (any != null && any.name == "Title") break;
                }
                if (any != null)
                {
                    if (_title != any) Mod.Ev("sign-title", "from=" + any.name.Replace(' ', '_'));
                    _title = any;
                }
            }
            if (_title != null && _title.gameObject.activeInHierarchy) MenuText.Keep(_title);
            TextRenderer t = BotTablet.TextDonor();
            if (t != null) return t;
            if (_donor != null && _donor.Font != null) return _donor;
            if (now - _donorAt < 2f && _donorAt != now) return null;
            _donorAt = now;
            TextRenderer best = null;
            foreach (SocialTablet st in Resources.FindObjectsOfTypeAll<SocialTablet>())
            {
                if (st == null || !st.IsLocalPlayer) continue;
                foreach (TextRenderer tr in st.GetComponentsInChildren<TextRenderer>(true))
                {
                    if (tr == null || tr.Font == null || tr.name.StartsWith("Bot") || Rejected.Contains(tr.GetInstanceID())) continue;
                    if (tr.name == "Title") { best = tr; break; }
                }
                if (best != null) break;
            }
            if (best == null)
                foreach (TextRenderer one in Resources.FindObjectsOfTypeAll<TextRenderer>())
                    if (one != null && one.Font != null && !one.name.StartsWith("Bot") && !Rejected.Contains(one.GetInstanceID()) && one.gameObject.activeInHierarchy && one.CurrentHeight > 0f && Letters(one.Text) >= 3)
                    {
                        best = one;
                        break;
                    }
            if (best == null) return null;
            _donor = best;
            Mod.Ev("sign-donor", "from=" + best.name.Replace(' ', '_'));
            return _donor;
        }

        static bool Inked(TextRenderer d)
        {
            return d != null && MenuText.Measured && !MenuText.Failed;
        }

        static int Letters(string s)
        {
            int n = 0;
            if (s != null) foreach (char c in s) if (char.IsLetter(c)) n++;
            return n;
        }

        internal static void Tick()
        {
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.Head == null)
            {
                if (Built.Count > 0) Clear();
                return;
            }
            float now = Time.unscaledTime;
            if (now >= _nextLook)
            {
                _nextLook = now + 1f;
                Scan(pc.Head.position);
            }
            if (Built.Count > 0) Touch(pc, now);
        }

        static void Scan(Vector3 eye)
        {
            TextRenderer d = Donor();
            if (d != null && !MenuText.Measured && _title != null && _title.gameObject.activeInHierarchy) MenuText.Measure(d);
            string ink = Inked(d) ? d.GetInstanceID().ToString() : "-";
            HashSet<string> keep = new HashSet<string>();
            foreach (Plot p in Plots)
            {
                if (!p.HasSpot || (p.At - eye).sqrMagnitude > Near * Near) continue;
                keep.Add(p.Name);
                string made = p.Name + "|" + p.Owner + "|" + p.Access + "|" + p.Mode + "|" + p.Board + "|" + ink;
                Sign s;
                if (Built.TryGetValue(p.Name, out s) && s.Made == made && s.Root != null) continue;
                if (s != null && s.Root != null) UnityEngine.Object.Destroy(s.Root);
                Built.Remove(p.Name);
                s = Make(p);
                if (s == null) return;
                s.Made = made;
                Built[p.Name] = s;
            }
            List<string> drop = new List<string>();
            foreach (KeyValuePair<string, Sign> kv in Built) if (!keep.Contains(kv.Key)) drop.Add(kv.Key);
            foreach (string k in drop)
            {
                if (Built[k].Root != null) UnityEngine.Object.Destroy(Built[k].Root);
                Built.Remove(k);
            }
        }

        static Sign Make(Plot p)
        {
            if (!MenuPaint.Ready || !MenuText.Ready) return null;
            TextRenderer donor = Donor();
            bool letters = Inked(donor);
            Sign s = new Sign { P = p };
            s.Root = new GameObject("BotCore Plot Sign " + p.Name);
            s.Root.transform.position = p.At;
            s.Root.transform.rotation = p.Rot;
            GameObject st = new GameObject("staging");
            st.SetActive(false);
            st.transform.SetParent(s.Root.transform, false);
            s.Staging = st.transform;
            Color wood = new Color(0.86f, 0.76f, 0.62f, 1f), dark = new Color(0.36f, 0.25f, 0.16f, 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Collider col = post.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
                post.name = "Post";
                post.transform.SetParent(s.Root.transform, false);
                float tall = Lift + Height / 2f + 0.08f;
                post.transform.localPosition = new Vector3(side * (Width / 2f - 0.02f), tall / 2f - 0.1f, 0.03f);
                post.transform.localScale = new Vector3(PostW, tall + 0.2f, PostW);
                MeshRenderer pr = post.GetComponent<MeshRenderer>();
                Material pm = Theme.Tiled(Theme.Wood, 0.2f, 1.2f, new Color(0.62f, 0.5f, 0.38f, 1f), 0) ?? MenuPaint.Flat(dark, 2990);
                if (pr != null && pm != null) pr.sharedMaterial = pm;
            }
            GameObject face = new GameObject("Face");
            face.transform.SetParent(s.Root.transform, false);
            face.transform.localPosition = new Vector3(0f, Lift, 0f);
            s.Face = face.transform;
            Theme.Plank(s.Face, "Planks", Theme.Wood, Width, Height, Vector3.zero, 0.3f, wood, 2990, wood);
            Transform back = Theme.Plank(s.Face, "Back", Theme.Wood, Width, Height, new Vector3(0f, 0f, 0.012f), 0.3f, new Color(0.7f, 0.6f, 0.48f, 1f), 2990, dark);
            if (back != null) back.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Theme.Frame(s.Face, Width, Height, 0.03f, -0.001f, 2991);
            if (!letters)
            {
                Mod.Ev("sign-made", "plot=" + p.Name.Replace(' ', '_') + " at=" + V(p.At) + " access=" + p.Access + " text=0");
                return s;
            }
            Color ink = new Color(0.96f, 0.9f, 0.76f, 1f);
            s.Title = Label(s, donor, "Title");
            s.Owner = Label(s, donor, "Owner");
            s.Mode = Label(s, donor, "Mode");
            s.Hint = Label(s, donor, "Hint");
            MenuText.Put(s.Title, 0f, 0.16f, -0.006f, 0.075f);
            MenuText.Put(s.Owner, 0f, 0.05f, -0.006f, 0.045f);
            MenuText.Put(s.Mode, 0f, -0.04f, -0.006f, 0.038f);
            MenuText.Put(s.Hint, 0f, -0.18f, -0.006f, 0.032f);
            s.Title.Show(MenuText.Cut(p.Name, 22), ink);
            s.Owner.Show("Owner: " + MenuText.Cut(p.Owner == "-" ? "nobody" : p.Owner, 20), ink);
            string you = p.Access == "mine" ? "This is your plot" : p.Access == "trusted" ? "You are trusted here" : p.Access == "staff" ? "Staff" : p.Mode == "eject" ? "Private plot" : "Visitors welcome";
            s.Mode.Show(you, p.Access == "mine" ? new Color(0.62f, 0.95f, 0.55f, 1f) : p.Access == "-" && p.Mode == "eject" ? new Color(1f, 0.58f, 0.48f, 1f) : ink);
            s.Hint.Show("Touch the sign for the plot panel", new Color(0.88f, 0.8f, 0.64f, 1f));
            Mod.Ev("sign-made", "plot=" + p.Name.Replace(' ', '_') + " at=" + V(p.At) + " access=" + p.Access + " text=1");
            return s;
        }

        static MenuLabel Label(Sign s, TextRenderer donor, string name)
        {
            return new MenuLabel(MenuText.Make(donor, s.Staging, s.Face, name, TextAlignment.Center, Quaternion.Euler(0f, 180f, 0f)));
        }

        static void Touch(PlayerController pc, float now)
        {
            if (now < _touchAt || Room.IsOpen) return;
            IHasFingertips hf = pc as IHasFingertips;
            FingerTipSettings f = hf == null ? null : hf.FingerTips;
            if (f == null) return;
            foreach (Sign s in Built.Values)
            {
                if (s.Face == null || (s.Face.position - pc.Head.position).sqrMagnitude > Reach * Reach) continue;
                for (int hand = 0; hand < 2; hand++)
                {
                    Transform tip = null;
                    try { tip = f.GetFingerTip(hand == 0); }
                    catch (Exception) { }
                    if (tip == null || !Hands.CanPress(pc, hand)) continue;
                    Vector3 l = s.Face.InverseTransformPoint(tip.position);
                    if (l.z < -0.03f || l.z > 0.05f || Mathf.Abs(l.x) > Width / 2f || Mathf.Abs(l.y) > Height / 2f) continue;
                    _touchAt = now + Again;
                    Hands.Buzz(pc, hand);
                    Open(s.P, "touch");
                    return;
                }
            }
        }

        static void Open(Plot p, string how)
        {
            Sign s;
            Vector3 at = p.At + Vector3.up * Lift;
            Quaternion rot = p.Rot;
            if (Built.TryGetValue(p.Name, out s) && s.Face != null)
            {
                at = s.Face.position + s.Face.rotation * new Vector3(0f, 0.15f, -0.05f);
                rot = s.Face.rotation;
            }
            Mod.Ev("sign-open", "plot=" + p.Name.Replace(' ', '_') + " how=" + how);
            Room.OpenPlot(p.Name, at, rot);
        }

        static string V(Vector3 v)
        {
            return v.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.0", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.0", CultureInfo.InvariantCulture);
        }

        internal static string Drive(string arg)
        {
            string[] a = (arg ?? "").Trim().Split(new char[] { ' ' }, 2);
            if (a[0] == "touch" && a.Length == 2)
            {
                foreach (Plot p in Plots)
                    if (string.Equals(p.Name, a[1], StringComparison.OrdinalIgnoreCase))
                    {
                        Open(p, "drive");
                        return "opened " + p.Name;
                    }
                return "no plot " + a[1];
            }
            StringBuilder b = new StringBuilder();
            b.Append("plots=").Append(Plots.Count).Append(" chunks=").Append(ByChunk.Count).Append(" built=").Append(Built.Count).Append(" gen=").Append(Gen);
            foreach (Plot p in Plots)
            {
                Sign s;
                bool up = Built.TryGetValue(p.Name, out s) && s.Root != null;
                b.Append(" | ").Append(p.Name).Append(" owner=").Append(p.Owner).Append(" access=").Append(p.Access).Append(" mode=").Append(p.Mode)
                    .Append(" chunks=").Append(string.Join(",", p.Chunks.ToArray())).Append(" sign=").Append(p.HasSpot ? V(p.At) : "-").Append(" built=").Append(up ? 1 : 0);
                if (up && s.Face != null) b.Append(" face=").Append(V(s.Face.position));
            }
            return b.ToString();
        }
    }
}
