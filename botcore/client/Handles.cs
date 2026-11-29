using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Alta.Networking;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BotCore.Client
{
    internal static class Handles
    {
        const int Segments = 36;
        const float Reach = 0.06f, KnobReach = 0.075f, ShaftW = 0.014f, KnobD = 0.07f, RingW = 0.012f, Beyond = 0.14f;
        const float OpenBelow = 0.35f, CloseAbove = 0.6f, MinRing = 0.04f;
        static readonly Vector3[] Basis = new Vector3[] { Vector3.right, Vector3.up, Vector3.forward };
        static readonly Color[] Tints = new Color[] { new Color(0.92f, 0.3f, 0.28f, 1f), new Color(0.38f, 0.86f, 0.38f, 1f), new Color(0.33f, 0.52f, 1f, 1f) };
        static readonly Color Held = new Color(1f, 0.82f, 0.3f, 1f);
        static readonly string[] Names = new string[] { "x", "y", "z", "rx", "ry", "rz" };

        static GameObject _root;
        static readonly Transform[] Shafts = new Transform[3], Knobs = new Transform[3];
        static readonly List<Transform>[] Rings = new List<Transform>[] { new List<Transform>(), new List<Transform>(), new List<Transform>() };
        static readonly int[] Painted = new int[] { -1, -1, -1, -1, -1, -1 };
        static readonly bool[] Closed = new bool[2];
        static Material[] _mats;
        static Shader _over;
        static bool _overTried;
        static float _failedAt = -100f, _layoutFor = -1f;

        static uint _id, _hash;
        static string _name = "";
        static Transform _target;
        static float _lookAt, _holdUntil, _radius = 0.4f;
        static int _hover = -1, _drag = -1, _hand = -1, _fight;
        static Vector3 _startPos, _pos, _handStart, _ringPrev, _lastSet;
        static Quaternion _startRot = Quaternion.identity, _rot = Quaternion.identity;
        static float _angle;
        static bool _waiting, _ghost;

        internal static bool Dragging
        {
            get { return _drag >= 0; }
        }

        internal static void Tick(PlayerController pc, uint id, uint hash, string name)
        {
            if (id == 0 || !Prefs.Handles || pc == null)
            {
                Hide();
                return;
            }
            if (id != _id || hash != _hash)
            {
                Hide();
                _id = id;
                _hash = hash;
                _name = name ?? "";
                _target = null;
                _lookAt = 0f;
                _ghost = false;
            }
            float now = Time.unscaledTime;
            if (_target == null && now >= _lookAt)
            {
                _lookAt = now + 1f;
                _target = Find(id);
                if (_target != null)
                {
                    _radius = Size(_target);
                    _pos = _target.position;
                    _rot = _target.rotation;
                    Mod.Ev("handles-on", "id=" + id + " hash=" + hash + " radius=" + F(_radius) + " axes=" + (Prefs.OwnAxes ? "own" : "world") + " at=" + V(_pos));
                }
            }
            if (_target == null)
            {
                if (_drag >= 0) Cancel("the thing is out of reach");
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                return;
            }
            if (!Build()) return;
            if (_drag < 0 && !_waiting && now >= _holdUntil)
            {
                _pos = _target.position;
                _rot = _target.rotation;
            }
            Place();
            if (!_root.activeSelf) _root.SetActive(true);
            Feel(pc);
            Paint();
        }

        internal static void Hide()
        {
            if (_drag >= 0) Cancel("hidden");
            if (_root != null && _root.activeSelf) _root.SetActive(false);
            _id = 0;
            _hash = 0;
            _target = null;
            _hover = -1;
            Closed[0] = Closed[1] = false;
        }

        static Transform Find(uint id)
        {
            try
            {
                INetworkScene s = NetworkSceneManager.Current;
                NetworkEntity e = s == null ? null : s.GetEntity(id);
                return e == null ? null : e.transform;
            }
            catch (Exception) { return null; }
        }

        static float Size(Transform t)
        {
            Bounds b = new Bounds(t.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled) continue;
                if (!any) b = r.bounds;
                else b.Encapsulate(r.bounds);
                any = true;
            }
            float e = any ? Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z)) : 0.3f;
            return Mathf.Clamp(e * 0.9f + 0.15f, 0.3f, 1.2f);
        }

        static bool Build()
        {
            if (_root != null) return true;
            if (Time.unscaledTime - _failedAt < 10f || !MenuPaint.Ready) return false;
            try
            {
                _root = new GameObject("BotCore Handles");
                _root.SetActive(false);
                _mats = new Material[9];
                for (int a = 0; a < 3; a++)
                {
                    _mats[a * 3] = Mat(Tints[a]);
                    _mats[a * 3 + 1] = Mat(Color.Lerp(Tints[a], Color.white, 0.5f));
                    _mats[a * 3 + 2] = Mat(Held);
                }
                for (int a = 0; a < 3; a++)
                {
                    Shafts[a] = Part(PrimitiveType.Cylinder, "Shaft " + Names[a], _mats[a * 3]);
                    Knobs[a] = Part(PrimitiveType.Sphere, "Knob " + Names[a], _mats[a * 3]);
                    Rings[a].Clear();
                    for (int j = 0; j < Segments; j++) Rings[a].Add(Part(PrimitiveType.Cube, "Ring " + Names[a] + " " + j, _mats[a * 3]));
                }
                for (int i = 0; i < Painted.Length; i++) Painted[i] = -1;
                _layoutFor = -1f;
                Mod.Ev("handles-build", "shader=" + (_over != null ? "overlay" : "menu"));
                return true;
            }
            catch (Exception e)
            {
                _failedAt = Time.unscaledTime;
                Mod.Warn("handles", "The grab handles could not be made: " + e.Message);
                if (_root != null) UnityEngine.Object.Destroy(_root);
                _root = null;
                return false;
            }
        }

        static Material Mat(Color c)
        {
            if (!_overTried)
            {
                _overTried = true;
                try { _over = Shader.Find("Hidden/Internal-Colored"); }
                catch (Exception) { _over = null; }
            }
            Material m;
            if (_over != null)
            {
                m = new Material(_over);
                m.SetInt("_SrcBlend", 5);
                m.SetInt("_DstBlend", 10);
                m.SetInt("_Cull", 0);
                m.SetInt("_ZWrite", 0);
                m.SetInt("_ZTest", 8);
                m.color = c;
                m.renderQueue = 2980;
            }
            else m = MenuPaint.Make("BotCore Handle", c, 2980);
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return m;
        }

        static Transform Part(PrimitiveType type, string name, Material m)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            Collider col = g.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            g.name = name;
            g.transform.SetParent(_root.transform, false);
            MeshRenderer r = g.GetComponent<MeshRenderer>();
            if (r != null)
            {
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return g.transform;
        }

        static void Layout(float radius)
        {
            if (Mathf.Abs(radius - _layoutFor) < 0.001f) return;
            _layoutFor = radius;
            float len = radius + Beyond;
            float seg = 2f * Mathf.PI * radius / Segments * 0.8f;
            for (int a = 0; a < 3; a++)
            {
                Vector3 d = Basis[a], u = Basis[(a + 1) % 3], v = Basis[(a + 2) % 3];
                Shafts[a].localPosition = d * (len / 2f);
                Shafts[a].localRotation = Quaternion.FromToRotation(Vector3.up, d);
                Shafts[a].localScale = new Vector3(ShaftW, len / 2f, ShaftW);
                Knobs[a].localPosition = d * len;
                Knobs[a].localScale = Vector3.one * KnobD;
                for (int j = 0; j < Segments; j++)
                {
                    float th = 2f * Mathf.PI * j / Segments;
                    Transform s = Rings[a][j];
                    s.localPosition = (u * Mathf.Cos(th) + v * Mathf.Sin(th)) * radius;
                    s.localRotation = Quaternion.LookRotation(-u * Mathf.Sin(th) + v * Mathf.Cos(th), d);
                    s.localScale = new Vector3(RingW, RingW, seg);
                }
            }
        }

        static Quaternion Frame()
        {
            if (!Prefs.OwnAxes) return Quaternion.identity;
            return _drag >= 0 ? _startRot : _rot;
        }

        static Vector3 Axis(int k)
        {
            return Frame() * Basis[k % 3];
        }

        static void Place()
        {
            _root.transform.position = _pos;
            _root.transform.rotation = Frame();
            Layout(_radius);
        }

        static int Hit(Vector3 world, out float best)
        {
            Vector3 p = _root.transform.InverseTransformPoint(world);
            float len = _radius + Beyond;
            int hit = -1;
            best = float.MaxValue;
            for (int a = 0; a < 3; a++)
            {
                Vector3 d = Basis[a];
                float along = Vector3.Dot(p, d);
                float knob = (p - d * len).magnitude - 0.01f;
                float shaft = along < len * 0.25f ? float.MaxValue : (p - d * Mathf.Clamp(along, 0f, len)).magnitude;
                float arrow = Mathf.Min(knob <= KnobReach ? knob : float.MaxValue, shaft <= Reach ? shaft : float.MaxValue);
                if (arrow < best)
                {
                    best = arrow;
                    hit = a;
                }
                float radial = (p - d * along).magnitude;
                float ring = Mathf.Sqrt((radial - _radius) * (radial - _radius) + along * along);
                if (ring <= Reach && ring + 0.005f < best)
                {
                    best = ring;
                    hit = a + 3;
                }
            }
            return hit;
        }

        static void Feel(PlayerController pc)
        {
            _hover = -1;
            float nearest = float.MaxValue;
            for (int h = 0; h < 2; h++)
            {
                Controller c = Hands.Of(pc, h);
                float g = Hands.Grip(c);
                bool was = Closed[h];
                bool shut = was ? g > OpenBelow : g >= CloseAbove;
                Closed[h] = shut;
                Vector3Box palm = Hands.Palm(c);
                if (_drag >= 0 && _hand == h)
                {
                    if (Hands.Holding(c)) Cancel("the hand took hold of something");
                    else if (!shut) Commit();
                    else if (palm.Ok) Move(palm.Value);
                    continue;
                }
                if (_drag >= 0 || _waiting || !palm.Ok) continue;
                float d;
                int k = Hit(palm.Value, out d);
                if (k < 0) continue;
                if (d < nearest)
                {
                    nearest = d;
                    _hover = k;
                }
                if (shut && !was && !Hands.Holding(c))
                {
                    Begin(k, h, palm.Value);
                    Hands.Buzz(pc, h);
                }
            }
        }

        static void Begin(int k, int hand, Vector3 at)
        {
            _drag = k;
            _hand = hand;
            _startPos = _pos;
            _startRot = _rot;
            _handStart = at;
            _angle = 0f;
            _fight = 0;
            _lastSet = _startPos;
            _ringPrev = k >= 3 ? Flat(at - _startPos, Axis(k)) : Vector3.zero;
            Mod.Ev("handle-grab", "id=" + _id + " handle=" + Names[k] + " hand=" + (hand == 0 ? "left" : "right") + " axes=" + (Prefs.OwnAxes ? "own" : "world") + " snap=" + (Prefs.Snap ? 1 : 0));
        }

        static void Move(Vector3 at)
        {
            Vector3 a = Axis(_drag);
            if (_drag < 3)
            {
                float d = Vector3.Dot(at - _handStart, a);
                if (Prefs.Snap) d = Mathf.Round(d / Prefs.Step) * Prefs.Step;
                _pos = _startPos + a * d;
                _rot = _startRot;
            }
            else
            {
                Vector3 v = Flat(at - _startPos, a);
                bool long1 = v.sqrMagnitude >= MinRing * MinRing, long0 = _ringPrev.sqrMagnitude >= MinRing * MinRing;
                if (long1 && long0) _angle += Signed(_ringPrev, v, a);
                if (long1) _ringPrev = v;
                float ang = Prefs.Snap ? Mathf.Round(_angle / Prefs.Angle) * Prefs.Angle : _angle;
                _rot = Quaternion.AngleAxis(ang, a) * _startRot;
                _pos = _startPos;
            }
            Preview();
        }

        static Vector3 Flat(Vector3 v, Vector3 axis)
        {
            return v - axis * Vector3.Dot(v, axis);
        }

        static float Signed(Vector3 from, Vector3 to, Vector3 axis)
        {
            return Mathf.Atan2(Vector3.Dot(Vector3.Cross(from, to), axis), Vector3.Dot(from, to)) * Mathf.Rad2Deg;
        }

        static void Preview()
        {
            if (_target == null || _ghost) return;
            if ((_target.position - _lastSet).sqrMagnitude > 1e-6f && ++_fight > 3)
            {
                _ghost = true;
                Mod.Ev("handles-ghost", "id=" + _id + " why=server-moves-it");
                return;
            }
            _target.position = _pos;
            _target.rotation = _rot;
            _lastSet = _pos;
        }

        static void Restore()
        {
            _pos = _startPos;
            _rot = _startRot;
            if (_target != null && !_ghost)
            {
                _target.position = _startPos;
                _target.rotation = _startRot;
            }
        }

        static void Cancel(string why)
        {
            int k = _drag;
            Restore();
            _drag = -1;
            _hand = -1;
            Mod.Ev("handle-cancel", "id=" + _id + " handle=" + (k >= 0 ? Names[k] : "-") + " why=" + why.Replace(' ', '-'));
            BigMenu.Tell("Drag cancelled: " + why + ".", false);
        }

        static void Commit()
        {
            int k = _drag;
            _drag = -1;
            _hand = -1;
            float moved = Vector3.Distance(_pos, _startPos), turned = Quaternion.Angle(_rot, _startRot);
            Vector3 e = _rot.eulerAngles;
            Mod.Ev("handle-drop", "id=" + _id + " handle=" + Names[k] + " moved=" + F(moved) + " turned=" + F1(turned) + " pos=" + V(_pos) + " rot=" + V(e) + " ghost=" + (_ghost ? 1 : 0));
            if (moved < 0.001f && turned < 0.1f) return;
            uint id = _id;
            Vector3 sp = _startPos;
            Quaternion sr = _startRot;
            _waiting = true;
            BigMenu.Tell("Asking the bot.", true);
            Net.Ask("move/set?id=" + _id + "&h=" + _hash + "&p=" + V(_pos) + "&e=" + V(e), 0, 1, delegate(JObject a)
            {
                _waiting = false;
                bool ok = BotPages.Ok(a);
                string text = BotPages.Str(a, "text");
                Mod.Ev("menu-answer", "what=drag ok=" + (ok ? 1 : 0) + " text=" + Mod.Clean(text, 80).Replace(' ', '_'));
                if (id == _id)
                {
                    if (ok) _holdUntil = Time.unscaledTime + 1.5f;
                    else
                    {
                        _startPos = sp;
                        _startRot = sr;
                        Restore();
                    }
                }
                BigMenu.Tell(text.Length > 0 ? text : (ok ? "Placed." : "Nothing was moved."), ok);
            });
        }

        static void Paint()
        {
            for (int i = 0; i < 6; i++)
            {
                int state = _drag == i ? 2 : _hover == i ? 1 : 0;
                if (Painted[i] == state) continue;
                Painted[i] = state;
                Material m = _mats[(i % 3) * 3 + state];
                if (i < 3)
                {
                    Tint(Shafts[i], m);
                    Tint(Knobs[i], m);
                }
                else foreach (Transform t in Rings[i - 3]) Tint(t, m);
            }
        }

        static void Tint(Transform t, Material m)
        {
            if (t == null) return;
            MeshRenderer r = t.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = m;
        }

        static string F(float v)
        {
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        static string F1(float v)
        {
            return v.ToString("0.#", CultureInfo.InvariantCulture);
        }

        static string V(Vector3 v)
        {
            return F(v.x) + "," + F(v.y) + "," + F(v.z);
        }

        internal static string Brief()
        {
            return "shown=" + (_root != null && _root.activeSelf ? 1 : 0) + " hid=" + _id + " hover=" + (_hover >= 0 ? Names[_hover] : "-") + " drag=" + (_drag >= 0 ? Names[_drag] : "-")
                + " ghost=" + (_ghost ? 1 : 0) + " waiting=" + (_waiting ? 1 : 0);
        }

        internal static string Drive(string arg)
        {
            string[] p = (arg ?? "").Split(' ');
            string verb = p.Length > 0 ? p[0] : "";
            if (verb == "state")
            {
                StringBuilder b = new StringBuilder(Brief());
                b.Append(" target=").Append(_target != null ? 1 : 0).Append(" radius=").Append(F(_radius)).Append(" axes=").Append(Prefs.OwnAxes ? "own" : "world");
                if (_target != null) b.Append(" pos=").Append(V(_target.position)).Append(" rot=").Append(V(_target.rotation.eulerAngles));
                if (_root != null) b.Append(" root=").Append(V(_root.transform.position));
                return b.ToString();
            }
            if (verb == "palms")
            {
                PlayerController pc = PlayerController.Current;
                StringBuilder b = new StringBuilder();
                for (int h = 0; h < 2; h++)
                {
                    Controller c = Hands.Of(pc, h);
                    Vector3Box palm = Hands.Palm(c);
                    float d = -1f;
                    int k = palm.Ok && _root != null && _root.activeSelf ? Hit(palm.Value, out d) : -1;
                    b.Append(h == 0 ? "L " : " R ").Append(palm.Ok ? V(palm.Value) : "none").Append(" grip=").Append(F(Hands.Grip(c))).Append(" index=").Append(F(Hands.Index(c)))
                        .Append(" holding=").Append(Hands.Holding(c) ? 1 : 0).Append(" press=").Append(Hands.CanPress(pc, h) ? 1 : 0).Append(" near=").Append(k >= 0 ? Names[k] : "-");
                }
                return b.ToString();
            }
            if (verb == "knob" && p.Length > 1)
            {
                int k = Array.IndexOf(Names, p[1]);
                if (k < 0 || _root == null) return "no handle " + p[1];
                return "at " + V(GrabPoint(k));
            }
            if ((verb == "drag" || verb == "cancel") && p.Length > 1)
            {
                int k = Array.IndexOf(Names, p[1]);
                if (k < 0) return "no handle " + p[1];
                if (_target == null || _root == null || !_root.activeSelf) return "no handles shown";
                if (_drag >= 0 || _waiting) return "busy";
                float amount = 0f;
                if (verb == "drag" && (p.Length < 3 || !float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out amount))) return "drag needs an amount";
                Vector3 at = GrabPoint(k);
                float d;
                int found = Hit(at, out d);
                Begin(k, 1, at);
                if (verb == "cancel")
                {
                    Move(at + Axis(k) * 0.3f);
                    Cancel("test");
                    return "cancelled " + Names[k] + " hit=" + (found >= 0 ? Names[found] : "-");
                }
                Vector3 centre = _startPos, a = Axis(k);
                int steps = k < 3 ? 10 : Math.Max(4, (int)Math.Ceiling(Math.Abs(amount) / 15f));
                for (int i = 1; i <= steps; i++)
                {
                    float f = (float)i / steps;
                    Move(k < 3 ? at + a * (amount * f) : centre + Quaternion.AngleAxis(amount * f, a) * (at - centre));
                }
                Commit();
                return "dragged " + Names[k] + " by " + F(amount) + " hit=" + (found >= 0 ? Names[found] : "-") + " pos=" + V(_pos) + " rot=" + V(_rot.eulerAngles);
            }
            return "unknown handles " + verb;
        }

        static Vector3 GrabPoint(int k)
        {
            float len = _radius + Beyond;
            Vector3 local = k < 3 ? Basis[k] * len : Basis[(k - 3 + 1) % 3] * _radius;
            return _root.transform.TransformPoint(local);
        }
    }
}
