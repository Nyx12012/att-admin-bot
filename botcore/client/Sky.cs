using System;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BotCore.Client
{
    internal static class Sky
    {
        internal const float Half = 5f, WallH = 3.2f;
        const float Thick = 0.4f, WallT = 0.3f, VoidSize = 60f, Arrive = 3f, Gone = 40f, Guard = 12f;
        const int Idle = 0, Planning = 1, Going = 2, In = 3, Leaving = 4;

        static GameObject _root;
        static Vector3 _spot, _seat;
        static int _state;
        static float _until, _guardAt;
        static int _layer = -1, _wallLayer = -1;
        static SmoothLocomotion _legs;
        static bool _safeWas = true, _safeSet;

        internal static bool Inside
        {
            get { return _state == In || _state == Leaving; }
        }

        internal static Vector3 Spot
        {
            get { return _spot; }
        }

        internal static void Repaint()
        {
            if (_root == null) return;
            foreach (MeshRenderer r in _root.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                Color c = n == "Floor" ? Look.Floor : n == "Void" ? Look.Void : Look.Walls;
                r.sharedMaterial = Paint(n, c, n == "Void");
            }
            Mod.Ev("sky-paint", "floor=" + Look.Rgb(Look.Floor) + " walls=" + Look.Rgb(Look.Walls) + " void=" + Look.Rgb(Look.Void));
        }

        internal static void Request()
        {
            if (_state == Planning || _state == Going || _state == Leaving)
            {
                Mod.Say("The control room is on its way.");
                return;
            }
            if (_state == In)
            {
                Room.SkyMode = true;
                Room.Request();
                return;
            }
            _state = Planning;
            Mod.Ev("sky-plan", "step=ask");
            Net.Ask("players/sky?go=plan", 0, 1, delegate(JObject a)
            {
                if (_state != Planning) return;
                Vector3 spot, seat;
                if (!BotPages.Ok(a) || !Vec(BotPages.Str(a, "spot"), out spot) || !Vec(BotPages.Str(a, "seat"), out seat))
                {
                    _state = Idle;
                    string t = BotPages.Str(a, "text");
                    Mod.Ev("sky-plan", "step=refused text=" + Token(t));
                    Mod.Say(t.Length > 0 ? t : "The bot did not give a spot for the control room.");
                    return;
                }
                _spot = spot;
                _seat = seat;
                if (!Build())
                {
                    _state = Idle;
                    Mod.Say("The control room floor could not be made here, so you stay where you are. See the log.");
                    return;
                }
                Remember(true);
                Room.SkyMode = true;
                Room.Request();
                Mod.Ev("sky-plan", "step=floor spot=" + V(_spot) + " seat=" + V(_seat) + " layer=" + _layer);
                Net.Ask("players/sky?go=enter", 0, 1, delegate(JObject b)
                {
                    if (_state != Planning) return;
                    string t = BotPages.Str(b, "text");
                    if (!BotPages.Ok(b))
                    {
                        Mod.Ev("sky-enter", "ok=0 text=" + Token(t));
                        Mod.Say(t.Length > 0 ? t : "The bot did not move you.");
                        Room.SkyMode = false;
                        Room.Close();
                        Drop("refused");
                        return;
                    }
                    _state = Going;
                    _until = Time.unscaledTime + 15f;
                    Mod.Ev("sky-enter", "ok=1 text=" + Token(t));
                });
            });
        }

        internal static void Leave()
        {
            if (_state != In)
            {
                if (_state == Idle) Room.Close();
                return;
            }
            _state = Leaving;
            _until = Time.unscaledTime + 15f;
            Mod.Ev("sky-leave", "step=ask");
            Net.Ask("players/sky?go=leave", 0, 1, delegate(JObject a)
            {
                string t = BotPages.Str(a, "text");
                Mod.Ev("sky-leave", "step=answer ok=" + (BotPages.Ok(a) ? 1 : 0) + " text=" + Token(t));
                if (BotPages.Ok(a)) return;
                if (_state == Leaving) _state = In;
                Mod.Say(t.Length > 0 ? t : "The bot did not move you back.");
            });
        }

        internal static void Tick()
        {
            PlayerController pc = PlayerController.Current;
            float now = Time.unscaledTime;
            if (pc == null)
            {
                if (_state != Idle) Drop("no player");
                return;
            }
            Vector3 at = pc.transform.position;
            if (_state == Going)
            {
                if ((at - _seat).sqrMagnitude < Arrive * Arrive)
                {
                    _state = In;
                    Safe(false);
                    Room.SkyMode = true;
                    Room.Request();
                    Mod.Ev("sky-in", "at=" + V(at) + " seat=" + V(_seat));
                }
                else if (now >= _until)
                {
                    Mod.Ev("sky-timeout", "at=" + V(at));
                    Mod.Say("The move up did not happen.");
                    Room.SkyMode = false;
                    Room.Close();
                    Drop("timeout");
                }
                return;
            }
            if (_state == In || _state == Leaving)
            {
                if (Far(at, _spot, Gone))
                {
                    Mod.Ev("sky-out", "at=" + V(at) + " why=" + (_state == Leaving ? "left" : "moved"));
                    Room.SkyMode = false;
                    Room.Close();
                    Drop(_state == Leaving ? "left" : "moved away");
                    return;
                }
                if (_state == Leaving && now >= _until)
                {
                    _state = In;
                    Mod.Say("The move back did not happen. Tap Leave again.");
                }
                return;
            }
            if (_state == Idle && now >= _guardAt)
            {
                _guardAt = now + 0.5f;
                Vector3 last;
                if (!Vec(Prefs.Room, out last) || Far(at, last, Guard)) return;
                _spot = last;
                _seat = at;
                if (!Build()) return;
                _state = Leaving;
                _until = now + 30f;
                Safe(false);
                Mod.Ev("sky-guard", "at=" + V(at) + " spot=" + V(_spot));
            }
        }

        static bool Far(Vector3 a, Vector3 b, float d)
        {
            Vector3 f = a - b;
            return Mathf.Abs(f.y) > d || new Vector2(f.x, f.z).sqrMagnitude > d * d;
        }

        static void Remember(bool on)
        {
            string v = on ? V(_spot) : "";
            if (Prefs.Room == v) return;
            Prefs.Room = v;
            Prefs.Save();
        }

        static void Drop(string why)
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null;
            if (_state != Idle) Mod.Ev("sky-drop", "why=" + why.Replace(' ', '-'));
            _state = Idle;
            Safe(true);
            Remember(false);
        }

        static void Safe(bool on)
        {
            try
            {
                if (_legs == null) _legs = UnityEngine.Object.FindObjectOfType<SmoothLocomotion>();
                if (_legs == null) return;
                if (!on)
                {
                    if (!_safeSet)
                    {
                        _safeWas = _legs.IsSafe;
                        _safeSet = true;
                    }
                    _legs.IsSafe = false;
                }
                else if (_safeSet)
                {
                    _legs.IsSafe = _safeWas;
                    _safeSet = false;
                }
            }
            catch (Exception e) { Mod.Warn("sky-safe", "The safe-spot switch failed: " + e.Message); }
        }

        static int Layer()
        {
            if (_layer >= 0) return _layer;
            int mask = 0;
            try { mask = SmoothLocomotionSettings.Instance.StandableMask.value; }
            catch (Exception) { mask = 0; }
            int ground = LayerMask.NameToLayer("Ground");
            if (ground >= 0 && (mask == 0 || (mask & (1 << ground)) != 0)) _layer = ground;
            else
            {
                for (int i = 0; i < 32 && _layer < 0; i++) if ((mask & (1 << i)) != 0) _layer = i;
                if (_layer < 0) _layer = 0;
            }
            _wallLayer = LayerMask.NameToLayer("Wall");
            if (_wallLayer < 0 || (mask != 0 && (mask & (1 << _wallLayer)) == 0)) _wallLayer = _layer;
            Mod.Ev("sky-layer", "layer=" + _layer + " name=" + Token(LayerMask.LayerToName(_layer)) + " wall=" + _wallLayer + " mask=" + mask);
            return _layer;
        }

        static bool Build()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null;
            if (!MenuPaint.Ready) return false;
            try
            {
                int layer = Layer();
                _root = new GameObject("BotCore Sky Room");
                _root.transform.position = _spot;
                Box("Floor", new Vector3(0f, -Thick / 2f, 0f), new Vector3(Half * 2f, Thick, Half * 2f), Look.Floor, true, true, layer);
                for (int s = 0; s < 4; s++)
                {
                    Vector3 dir = s == 0 ? Vector3.forward : s == 1 ? Vector3.back : s == 2 ? Vector3.right : Vector3.left;
                    Vector3 size = s < 2 ? new Vector3(Half * 2f + WallT * 2f, WallH, WallT) : new Vector3(WallT, WallH, Half * 2f + WallT * 2f);
                    Box("Wall " + s, dir * (Half + WallT / 2f) + Vector3.up * (WallH / 2f), size, Look.Walls, true, true, _wallLayer >= 0 ? _wallLayer : layer);
                }
                Box("Void", Vector3.up * (VoidSize / 2f - 10f), Vector3.one * VoidSize, Look.Void, true, false, layer);
                Physics.SyncTransforms();
                return true;
            }
            catch (Exception e)
            {
                Mod.Warn("sky-build", "The control room floor could not be made: " + e.Message);
                if (_root != null) UnityEngine.Object.Destroy(_root);
                _root = null;
                return false;
            }
        }

        static GameObject Box(string name, Vector3 at, Vector3 size, Color c, bool shown, bool solid, int layer)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.layer = layer;
            g.transform.SetParent(_root.transform, false);
            g.transform.localPosition = at;
            g.transform.localScale = size;
            if (!solid)
            {
                Collider col = g.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            MeshRenderer r = g.GetComponent<MeshRenderer>();
            if (r != null)
            {
                r.enabled = shown;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.sharedMaterial = Paint(name, c, name == "Void");
            }
            return g;
        }

        static Material Paint(string name, Color c, bool inner)
        {
            Material m = null;
            try
            {
                Shader s = Shader.Find("Hidden/Internal-Colored");
                if (s != null)
                {
                    m = new Material(s);
                    m.SetInt("_Cull", inner ? 1 : 0);
                    m.SetInt("_ZWrite", 1);
                    m.SetInt("_ZTest", 4);
                    m.color = c;
                }
            }
            catch (Exception) { m = null; }
            if (m == null) m = MenuPaint.Make("BotCore Sky " + name, c, 2500);
            m.renderQueue = inner ? 2500 : 2600;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return m;
        }

        static bool Vec(string s, out Vector3 v)
        {
            v = Vector3.zero;
            string[] p = (s ?? "").Split(',');
            float x, y, z;
            if (p.Length != 3 || !float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                || !float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                || !float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z)) return false;
            v = new Vector3(x, y, z);
            return true;
        }

        static string V(Vector3 v)
        {
            return v.x.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.##", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.##", CultureInfo.InvariantCulture);
        }

        static string Token(string s)
        {
            string t = Mod.Clean(s, 80).Replace(' ', '_');
            return t.Length > 0 ? t : "-";
        }

        internal static string Drive(string arg)
        {
            if (arg == "enter")
            {
                Request();
                return "requested";
            }
            if (arg == "leave")
            {
                Leave();
                return "leaving";
            }
            PlayerController pc = PlayerController.Current;
            Vector3 at = pc != null ? pc.transform.position : Vector3.zero;
            int solid = 0;
            if (_root != null) foreach (Collider c in _root.GetComponentsInChildren<Collider>()) if (c.enabled) solid++;
            return "state=" + _state + " floor=" + (_root != null ? 1 : 0) + " solid=" + solid + " layer=" + _layer + " spot=" + V(_spot) + " seat=" + V(_seat) + " at=" + V(at)
                + " safe=" + (_legs != null ? (_legs.IsSafe ? 1 : 0) : -1) + " remembered=" + Token(Prefs.Room) + " room=" + (Room.IsOpen ? 1 : 0) + " skymode=" + (Room.SkyMode ? 1 : 0);
        }
    }
}
