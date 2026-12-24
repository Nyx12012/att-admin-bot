using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
#if QUEST
using Il2Cpp;
using Il2CppAlta.Networking;
using Il2CppAlta.Utilities;
#else
using Alta.Networking;
using Alta.Utilities;
#endif

namespace BotCore.Client
{
    internal static class Effects
    {
        internal const uint Kind = 8;
        const float Hear = 90f, ArriveDelay = 0.35f, Rescan = 30f, LentLife = 6f, LentGrace = 10f, FarFire = 700f, Spawned = 6f, EntryAgain = 30f;
        const float BannerW = 1.15f, BannerH = 0.36f, BannerOut = 1.6f, BannerDrop = 0.22f, Pop = 0.22f;
        const int Origin = -2048, ChunkSize = 64;

        internal static string LeaveFx = "Cave Depth Teleporter Leave Effect", ArriveFx = "Cave Depth Teleporter Use Effect";
        internal static string LeaveSound = "Teleport Depart Sounds", ArriveSound = "Teleport Arrive Sounds";
        internal static string FireFx = "Firework Explosion", FireSound = "Firework Explosion Sounds";
        internal static string PingFx = "Skill Dependency Ping Effect", PopupFx = "Larger TextPopup";
        internal static string BellSound = "Shrine Activate Sounds", EntrySound = "Health Upgrade Pip Sounds";

        sealed class Lent
        {
            internal PooledObject Fx;
            internal float Until;
            internal bool Back, Asked;
        }

        sealed class Arrival
        {
            internal uint Who;
            internal bool Me;
            internal Vector3 To;
            internal float At, Until;
        }

        sealed class Burst
        {
            internal Vector3 At;
            internal float When;
        }

        sealed class Banner
        {
            internal GameObject Root;
            internal Transform Face;
            internal Lent Pop;
            internal UnityEngine.UI.Text Text;
            internal MenuLabel Head, Body;
            internal string HeadText = "", BodyText = "", Kind = "";
            internal float Born, Until, End;
            internal int Left = -1;
            internal bool Count;
        }

        sealed class Ray
        {
            internal uint Who;
            internal string Name = "";
            internal float Until, NextPing, NextLook;
            internal Vector3 At;
            internal bool HasAt;
            internal GameObject Root;
            internal Transform Follow;
            internal Material Glow, Core;
        }

        static readonly Dictionary<string, PooledObjectDefinition> FxDefs = new Dictionary<string, PooledObjectDefinition>();
        static readonly Dictionary<string, SoundEffectSet> SndDefs = new Dictionary<string, SoundEffectSet>();
        static readonly HashSet<string> Said = new HashSet<string>();
        static readonly List<Lent> Out = new List<Lent>();
        static readonly List<Arrival> Arrivals = new List<Arrival>();
        static readonly List<Burst> Bursts = new List<Burst>();
        static readonly Dictionary<string, float> EntrySeen = new Dictionary<string, float>();
        static float _fxScanAt = -100f, _sndScanAt = -100f, _nextEntry, _spawnAt = -100f;
        static Banner _banner;
        static Ray _ray;
        static Material _glowTemplate;
        static bool _glowAdditive;
        static string _inPlot;
        static PlayerController _seenPc;
        internal static int Moves, Leaves, ArrivesShown, Bells, Counts, Fires, BurstsShown, Pings, Entries, FxCount, Sounds, Missing, Banners, PopupText, BoardText, PlainText;

        internal static void OnShow(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return;
            foreach (string raw in payload.Replace("\r", "").Split('\n'))
            {
                string[] f = raw.Split('|');
                try
                {
                    if (f[0] == "move" && f.Length == 4) OnMove(f);
                    else if ((f[0] == "bell" || f[0] == "count") && f.Length >= 3) OnBell(f);
                    else if (f[0] == "fire" && f.Length == 5) OnFire(f);
                    else if (f[0] == "ping" && f.Length == 4) OnPing(f);
                    else if (f[0] == "pingat" && f.Length == 3) OnPingAt(f);
                }
                catch (Exception e) { Mod.Warn("show", "A show line could not be drawn: " + e.Message); }
            }
        }

        static float F(string s)
        {
            float v;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0f;
        }

        static bool Vec(string s, out Vector3 v)
        {
            v = Vector3.zero;
            string[] p = (s ?? "").Split(',');
            if (p.Length != 3) return false;
            v = new Vector3(F(p[0]), F(p[1]), F(p[2]));
            return true;
        }

        static string V(Vector3 v)
        {
            return v.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.0", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.0", CultureInfo.InvariantCulture);
        }

        static Vector3 Eye()
        {
            PlayerController pc = PlayerController.Current;
            return pc != null && pc.Head != null ? pc.Head.position : Vector3.zero;
        }

        static uint MyId()
        {
            try
            {
                PlayerController pc = PlayerController.Current;
                Player p = pc != null ? pc.NetworkPlayer : null;
                return p != null ? p.Identifier : 0u;
            }
            catch (Exception) { return 0u; }
        }

        static PlayerController BodyOf(uint who)
        {
            return BodyOf(who, null);
        }

        static PlayerController BodyOf(uint who, string name)
        {
            int step = 0;
            try
            {
                PlayerController me = PlayerController.Current;
                Player mp = me != null ? me.NetworkPlayer : null;
                if (mp == null) return null;
                if (mp.Identifier == who) { step = 5; return me; }
                step = 1;
                INetworkScene s = NetworkSceneManager.Current;
                NetworkEntity e = s != null ? s.GetEntity(who) : null;
                if (e == null && mp.Scene != null) e = mp.Scene.GetEntity(who);
                step = e != null ? 2 : 1;
                Player them = e != null ? e.GetComponent<Player>() : null;
                if (them != null) step = 3;
                if (them != null && them.PlayerController != null) { step = 5; return them.PlayerController; }
                if (string.IsNullOrEmpty(name)) return null;
                foreach (Player p in UnityEngine.Object.FindObjectsOfType<Player>())
                {
                    if (p == null || p.UserInfo == null || !string.Equals(p.UserInfo.Username, name, StringComparison.OrdinalIgnoreCase)) continue;
                    step = p.PlayerController != null ? 5 : 4;
                    if (p.PlayerController != null) return p.PlayerController;
                }
                foreach (PlayerController pc in UnityEngine.Object.FindObjectsOfType<PlayerController>())
                {
                    Player np = pc != null ? pc.NetworkPlayer : null;
                    if (np == null || np == mp) continue;
                    bool same = np.Identifier == who;
                    if (!same && np.UserInfo != null) same = string.Equals(np.UserInfo.Username, name, StringComparison.OrdinalIgnoreCase);
                    if (!same) continue;
                    step = 5;
                    return pc;
                }
                return null;
            }
            catch (Exception ex)
            {
                SayOnce("a player body lookup failed: " + ex.Message);
                return null;
            }
            finally
            {
                if (name != null && step < 5) SayOnce("ping: no body yet for " + name + " (" + who + "), reached step " + step);
            }
        }

        static void SayOnce(string text)
        {
            if (Said.Add(text)) Mod.Log.Msg("show: " + text);
        }

        static PooledObjectDefinition FxDef(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            PooledObjectDefinition d;
            if (FxDefs.TryGetValue(name, out d) && d != null) return d;
            if (Time.unscaledTime - _fxScanAt > Rescan)
            {
                _fxScanAt = Time.unscaledTime;
                foreach (PooledObjectDefinition x in Resources.FindObjectsOfTypeAll<PooledObjectDefinition>())
                    if (x != null) FxDefs[x.name] = x;
            }
            if (FxDefs.TryGetValue(name, out d) && d != null) return d;
            Missing++;
            SayOnce("the game has no effect named " + name + "; it is skipped.");
            return null;
        }

        static SoundEffectSet SndDef(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            SoundEffectSet s;
            if (SndDefs.TryGetValue(name, out s) && s != null) return s;
            if (Time.unscaledTime - _sndScanAt > Rescan)
            {
                _sndScanAt = Time.unscaledTime;
                foreach (SoundEffectSet x in Resources.FindObjectsOfTypeAll<SoundEffectSet>())
                    if (x != null) SndDefs[x.name] = x;
            }
            if (SndDefs.TryGetValue(name, out s) && s != null) return s;
            Missing++;
            SayOnce("the game has no sound named " + name + "; it is skipped.");
            return null;
        }

        static Lent Fx(string name, Vector3 at, Quaternion rot, float life)
        {
            PooledObjectDefinition d = FxDef(name);
            if (d == null) return null;
            try
            {
                PooledObject o = d.Get(at, rot);
                if (o == null) return null;
                FxCount++;
                return Keep(o, life);
            }
            catch (Exception e)
            {
                SayOnce("the effect " + name + " failed: " + e.Message);
                return null;
            }
        }

        static Lent FxOn(string name, Transform parent, float life)
        {
            PooledObjectDefinition d = FxDef(name);
            if (d == null || parent == null) return null;
            try
            {
                PooledObject o = d.Get(parent);
                if (o == null) return null;
                FxCount++;
                return Keep(o, life);
            }
            catch (Exception e)
            {
                SayOnce("the effect " + name + " failed: " + e.Message);
                return null;
            }
        }

        static void Sound(string name, Vector3 at)
        {
            SoundEffectSet s = SndDef(name);
            if (s == null) return;
            try
            {
                s.PlayAtPosition(at);
                Sounds++;
            }
            catch (Exception e) { SayOnce("the sound " + name + " failed: " + e.Message); }
        }

        static Lent Keep(PooledObject o, float life)
        {
            Lent s = new Lent { Fx = o, Until = Time.unscaledTime + life };
#if !QUEST
            PoolChangedHandler back = null;
            back = delegate(PooledObject x)
            {
                s.Back = true;
                if (x != null) x.Released -= back;
            };
            o.Released += back;
#endif
            Out.Add(s);
            return s;
        }

        static bool Lit(Lent s)
        {
            return s != null && !s.Back && s.Fx != null && !s.Fx.IsReleased;
        }

        static void GiveBack(Lent s)
        {
            if (!Lit(s) || s.Asked) return;
            s.Asked = true;
            try { s.Fx.Release(); }
            catch (Exception e) { SayOnce("an effect could not go back to the game: " + e.Message); }
        }

        static void TickLent(float now)
        {
            for (int i = Out.Count - 1; i >= 0; i--)
            {
                Lent s = Out[i];
                if (s.Fx != null && s.Fx.IsReleased) s.Back = true;
                if (!Lit(s) || now > s.Until + LentGrace)
                {
                    Out.RemoveAt(i);
                    continue;
                }
                if (now >= s.Until) GiveBack(s);
            }
        }

        static void OnMove(string[] f)
        {
            uint who;
            Vector3 from, to;
            if (!uint.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out who) || !Vec(f[2], out from) || !Vec(f[3], out to)) return;
            Moves++;
            bool me = who != 0u && who == MyId();
            Vector3 eye = Eye();
            if (me || (from - eye).sqrMagnitude <= Hear * Hear)
            {
                Fx(LeaveFx, from, Quaternion.identity, LentLife);
                Sound(LeaveSound, from + Vector3.up);
                Leaves++;
            }
            float now = Time.unscaledTime;
            Arrivals.Add(new Arrival { Who = who, Me = me, To = to, At = now + ArriveDelay, Until = now + 4f });
            Mod.Ev("show-move", "who=" + who + " me=" + (me ? 1 : 0) + " from=" + V(from) + " to=" + V(to));
        }

        static void TickArrivals(float now)
        {
            for (int i = Arrivals.Count - 1; i >= 0; i--)
            {
                Arrival a = Arrivals[i];
                if (now < a.At) continue;
                Vector3 at = a.To;
                if (a.Me)
                {
                    PlayerController pc = PlayerController.Current;
                    Vector3 feet = pc != null ? pc.PlayerFeetPosition : a.To;
                    if ((feet - a.To).sqrMagnitude > 16f && now < a.Until) continue;
                    if ((feet - a.To).sqrMagnitude <= 16f) at = feet;
                }
                else
                {
                    PlayerController them = BodyOf(a.Who);
                    if (them != null && (them.PlayerFeetPosition - a.To).sqrMagnitude <= 16f) at = them.PlayerFeetPosition;
                }
                Arrivals.RemoveAt(i);
                if (!a.Me && (at - Eye()).sqrMagnitude > Hear * Hear) continue;
                Fx(ArriveFx, at, Quaternion.identity, LentLife);
                Sound(ArriveSound, at + Vector3.up);
                ArrivesShown++;
                Mod.Ev("show-arrive", "who=" + a.Who + " me=" + (a.Me ? 1 : 0) + " at=" + V(at));
            }
        }

        static void OnBell(string[] f)
        {
            bool count = f[0] == "count";
            float secs = Mathf.Clamp(F(f[1]), 3f, 600f);
            string text = string.Join("|", f, 2, f.Length - 2).Trim();
            if (text.Length == 0) return;
            if (count) Counts++;
            else Bells++;
            Sound(BellSound, Eye());
            string head = count ? "Restart" : "Notice", body = text;
            if (!count)
            {
                int colon = text.IndexOf(": ", StringComparison.Ordinal);
                if (colon > 0 && colon <= 24) { head = text.Substring(0, colon); body = text.Substring(colon + 2); }
            }
            Open(count ? "count" : "bell", head, body, secs, count);
            Mod.Ev("show-bell", "count=" + (count ? 1 : 0) + " secs=" + secs.ToString("0", CultureInfo.InvariantCulture) + " text=" + Mod.Clean(text, 60).Replace(' ', '_'));
        }

        static void OnFire(string[] f)
        {
            Vector3 at;
            if (!Vec(f[1], out at)) return;
            float secs = Mathf.Clamp(F(f[2]), 3f, 120f);
            int n = Mathf.Clamp((int)F(f[3]), 1, 300);
            int seed = (int)F(f[4]);
            Fires++;
            if ((at - Eye()).sqrMagnitude > FarFire * FarFire)
            {
                Mod.Ev("show-fire", "far=1 at=" + V(at));
                return;
            }
            System.Random r = new System.Random(seed);
            float now = Time.unscaledTime;
            for (int i = 0; i < n; i++)
            {
                double a = r.NextDouble() * Math.PI * 2.0, d = 4.0 + r.NextDouble() * 20.0;
                Vector3 p = at + new Vector3((float)(Math.Cos(a) * d), 26f + (float)r.NextDouble() * 20f, (float)(Math.Sin(a) * d));
                float when = now + 0.6f + (secs - 1f) * i / Mathf.Max(1, n) + (float)r.NextDouble() * 0.5f;
                Bursts.Add(new Burst { At = p, When = when });
                if (r.NextDouble() < 0.25) Bursts.Add(new Burst { At = p + new Vector3((float)(r.NextDouble() * 6.0 - 3.0), (float)(r.NextDouble() * 4.0), (float)(r.NextDouble() * 6.0 - 3.0)), When = when + 0.15f });
            }
            Mod.Ev("show-fire", "at=" + V(at) + " secs=" + secs.ToString("0", CultureInfo.InvariantCulture) + " bursts=" + Bursts.Count);
        }

        static void TickBursts(float now)
        {
            for (int i = Bursts.Count - 1; i >= 0; i--)
            {
                Burst b = Bursts[i];
                if (now < b.When) continue;
                Bursts.RemoveAt(i);
                Fx(FireFx, b.At, Quaternion.identity, LentLife);
                Sound(FireSound, b.At);
                BurstsShown++;
            }
        }

        static void OnPing(string[] f)
        {
            uint who;
            if (!uint.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out who)) return;
            float secs = Mathf.Clamp(F(f[3]), 0f, 120f);
            DropRay();
            if (secs <= 0f)
            {
                Mod.Ev("show-ping", "off");
                return;
            }
            Pings++;
            float now = Time.unscaledTime;
            _ray = new Ray { Who = who, Name = f[2], Until = now + secs };
            Mod.Ev("show-ping", "who=" + who + " name=" + Mod.Clean(f[2], 30).Replace(' ', '_') + " secs=" + secs.ToString("0", CultureInfo.InvariantCulture));
        }

        static void OnPingAt(string[] f)
        {
            uint who;
            Vector3 at;
            if (_ray == null || !uint.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out who) || who != _ray.Who || !Vec(f[2], out at)) return;
            _ray.At = at + Vector3.up * 1.6f;
            _ray.HasAt = true;
        }

        static Material Glow(Color c)
        {
            if (_glowTemplate == null)
            {
                foreach (string n in new string[] { "Legacy Shaders/Particles/Additive", "Mobile/Particles/Additive" })
                {
                    Shader sh = Shader.Find(n);
                    if (sh == null) continue;
                    _glowTemplate = new Material(sh);
                    _glowAdditive = true;
                    break;
                }
                if (_glowTemplate == null)
                {
                    Shader sh = Shader.Find("Sprites/Default");
                    if (sh != null) _glowTemplate = new Material(sh);
                }
                if (_glowTemplate != null)
                {
#if QUEST
                    _glowTemplate.hideFlags = HideFlags.DontUnloadUnusedAsset;
#endif
                    Mod.Ev("show-glow", "additive=" + (_glowAdditive ? 1 : 0) + " shader=" + _glowTemplate.shader.name.Replace(' ', '_'));
                }
            }
            if (_glowTemplate == null) return MenuPaint.Flat(c, 3000);
            Material m = new Material(_glowTemplate);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
            if (m.HasProperty("_Color")) m.color = c;
            m.renderQueue = 3050;
            return m;
        }

        static GameObject Rod(Transform parent, string name, Material m, float width, float tall, float lift)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Collider col = g.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localScale = new Vector3(width, tall / 2f, width);
            g.transform.localPosition = new Vector3(0f, lift + tall / 2f, 0f);
            MeshRenderer r = g.GetComponent<MeshRenderer>();
            if (r != null && m != null)
            {
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return g;
        }

        static void BuildRay(Ray b, PlayerController them)
        {
            b.Root = new GameObject("BotCore Ping " + b.Name);
            b.Glow = Glow(new Color(1f, 0.78f, 0.32f, 0.55f));
            b.Core = Glow(new Color(1f, 0.95f, 0.8f, 0.9f));
            Rod(b.Root.transform, "Glow", b.Glow, 0.55f, 60f, 0.5f);
            Rod(b.Root.transform, "Core", b.Core, 0.16f, 60f, 0.5f);
            Rod(b.Root.transform, "Halo", b.Glow, 1.1f, 0.04f, 0.45f);
            b.Follow = them == null ? null : (them.Head != null ? them.Head : them.transform);
            Mod.Ev("show-ping-built", "name=" + Mod.Clean(b.Name, 30).Replace(' ', '_') + " at=" + V(b.Follow != null ? b.Follow.position : b.At) + (b.Follow == null ? " far=1" : ""));
        }

        static void DropRay()
        {
            if (_ray != null && _ray.Root != null) UnityEngine.Object.Destroy(_ray.Root);
            if (_ray != null)
            {
                if (_ray.Glow != null) UnityEngine.Object.Destroy(_ray.Glow);
                if (_ray.Core != null) UnityEngine.Object.Destroy(_ray.Core);
            }
            _ray = null;
        }

        static void TickRay(float now)
        {
            Ray b = _ray;
            if (b == null) return;
            if (now >= b.Until)
            {
                DropRay();
                Mod.Ev("show-ping", "ended");
                return;
            }
            if (b.Follow == null && now >= b.NextLook)
            {
                b.NextLook = now + 0.5f;
                PlayerController them = BodyOf(b.Who, b.Name);
                if (them == null && b.HasAt && b.Root == null) BuildRay(b, null);
                else if (them != null && b.Root == null) BuildRay(b, them);
                else if (them != null) b.Follow = them.Head != null ? them.Head : them.transform;
            }
            if (b.Root == null || (b.Follow == null && !b.HasAt)) return;
            b.Root.transform.position = b.Follow != null ? b.Follow.position : b.At;
            float pulse = 1f + 0.12f * Mathf.Sin(now * 4f);
            Transform glow = b.Root.transform.Find("Glow");
            if (glow != null) glow.localScale = new Vector3(0.55f * pulse, glow.localScale.y, 0.55f * pulse);
            if (now >= b.NextPing)
            {
                b.NextPing = now + 2.5f;
                if (b.Follow != null) FxOn(PingFx, b.Follow, 2.4f);
                else Fx(PingFx, b.At, Quaternion.identity, 2.4f);
            }
        }

        internal static void Entered(Signs.Plot p, float now)
        {
            float last;
            if (EntrySeen.TryGetValue(p.Name, out last) && now - last < EntryAgain) return;
            EntrySeen[p.Name] = now;
            if (_banner != null && _banner.Count) return;
            Entries++;
            Sound(EntrySound, Eye());
            string owner = string.IsNullOrEmpty(p.Owner) || p.Owner == "-" ? "Nobody" : p.Owner;
            Open("plot", p.Name, owner + "'s plot", 3.5f, false);
            Mod.Ev("show-entry", "plot=" + p.Name.Replace(' ', '_') + " owner=" + owner.Replace(' ', '_') + " access=" + p.Access);
        }

        static void TickEntry(float now)
        {
            if (now < _nextEntry) return;
            _nextEntry = now + 0.25f;
            PlayerController pc = PlayerController.Current;
            if (pc == null || !pc.IsLocalPlayer)
            {
                _inPlot = null;
                _seenPc = null;
                return;
            }
            if (_seenPc == null || pc != _seenPc)
            {
                _seenPc = pc;
                _spawnAt = now;
                _inPlot = null;
            }
            Vector3 at = pc.PlayerFeetPosition;
            int cx = Mathf.FloorToInt((at.x - Origin) / ChunkSize), cz = Mathf.FloorToInt((at.z - Origin) / ChunkSize);
            Signs.Plot p = Signs.PlotOf(cx, cz);
            string here = p != null ? p.Name : null;
            if (here == _inPlot) return;
            _inPlot = here;
            if (p == null || Sky.Inside || now - _spawnAt < Spawned) return;
            if (p.Access == "-" && p.Mode == "eject") return;
            Entered(p, now);
        }

        static void Open(string kind, string head, string body, float secs, bool count)
        {
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.Head == null) return;
            Close();
            float now = Time.unscaledTime;
            Banner b = new Banner { Kind = kind, HeadText = head, BodyText = body, Born = now, Until = now + secs, End = now + secs, Count = count };
            b.Root = new GameObject("BotCore Banner " + kind);
            Place(b, pc, true);
            GameObject face = new GameObject("Face");
            face.transform.SetParent(b.Root.transform, false);
            b.Face = face.transform;
            Color wood = new Color(0.86f, 0.76f, 0.62f, 1f), dark = new Color(0.36f, 0.25f, 0.16f, 1f);
            Theme.Plank(b.Face, "Planks", Theme.Wood, BannerW, BannerH, Vector3.zero, 0.3f, wood, 2990, wood);
            Transform back = Theme.Plank(b.Face, "Back", Theme.Wood, BannerW, BannerH, new Vector3(0f, 0f, 0.012f), 0.3f, new Color(0.7f, 0.6f, 0.48f, 1f), 2990, dark);
            if (back != null) back.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Theme.Frame(b.Face, BannerW, BannerH, 0.025f, -0.001f, 2991);
            _banner = b;
            Banners++;
            Letter(b);
            Mod.Ev("show-banner", "kind=" + kind + " head=" + Mod.Clean(head, 40).Replace(' ', '_') + " text=" + (b.Text != null ? "popup" : b.Head != null ? "board" : "plain"));
        }

        static string Words(Banner b)
        {
            string body = b.BodyText;
            if (b.Count)
            {
                int left = Mathf.Max(0, Mathf.CeilToInt(b.End - Time.unscaledTime));
                body = b.BodyText.Replace("{t}", (left / 60).ToString(CultureInfo.InvariantCulture) + ":" + (left % 60).ToString("00", CultureInfo.InvariantCulture));
                b.Left = left;
            }
            return body;
        }

        static void Letter(Banner b)
        {
            string body = Words(b);
            if (Popup(b, body)) return;
            TextRenderer donor = Signs.Donor();
            if (donor != null && MenuText.Ready && MenuText.Measured && !MenuText.Failed)
            {
                GameObject st = new GameObject("staging");
                st.SetActive(false);
                st.transform.SetParent(b.Root.transform, false);
                b.Head = new MenuLabel(MenuText.Make(donor, st.transform, b.Face, "Head", TextAlignment.Center, Quaternion.Euler(0f, 180f, 0f)));
                b.Body = new MenuLabel(MenuText.Make(donor, st.transform, b.Face, "Body", TextAlignment.Center, Quaternion.Euler(0f, 180f, 0f)));
                MenuText.Put(b.Head, 0f, 0.07f, -0.006f, 0.075f);
                MenuText.Put(b.Body, 0f, -0.07f, -0.006f, 0.05f);
                b.Head.Show(MenuText.Cut(b.HeadText, 26), new Color(1f, 0.86f, 0.5f, 1f));
                b.Body.Show(MenuText.Cut(body, 40), new Color(0.96f, 0.9f, 0.76f, 1f));
                BoardText++;
                return;
            }
            PlainText++;
            try
            {
                PlayerController pc = PlayerController.Current;
                if (pc != null && pc.MessageDisplay != null) pc.MessageDisplay.Display(b.HeadText + "\n" + body, Mathf.Min(8f, b.Until - b.Born));
            }
            catch (Exception) { }
        }

        static bool Popup(Banner b, string body)
        {
            PooledObjectDefinition d = FxDef(PopupFx);
            if (d == null) return false;
            try
            {
                PooledObject o = d.Get(b.Face);
                if (o == null) return false;
                b.Pop = Keep(o, 9999f);
                TextPopup tp = o.GetComponent<TextPopup>();
                if (tp == null) tp = o.GetComponentInChildren<TextPopup>(true);
                if (tp != null) tp.enabled = false;
                UnityEngine.UI.Text t = o.GetComponentInChildren<UnityEngine.UI.Text>(true);
                if (t == null)
                {
                    SayOnce("the game's popup has no text; the banner uses other lettering.");
                    GiveBack(b.Pop);
                    b.Pop = null;
                    return false;
                }
                o.gameObject.SetActive(true);
                foreach (Canvas c in o.GetComponentsInChildren<Canvas>(true)) c.enabled = true;
                t.enabled = true;
                t.gameObject.SetActive(true);
                o.transform.localPosition = new Vector3(0f, 0f, -0.012f);
                o.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                o.transform.localScale = Vector3.one;
                t.supportRichText = true;
                t.alignment = TextAnchor.MiddleCenter;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                b.Text = t;
                Fill(b, body);
                PopupText++;
                return true;
            }
            catch (Exception e)
            {
                SayOnce("the game's popup text failed: " + e.Message);
                if (b.Pop != null) GiveBack(b.Pop);
                b.Pop = null;
                b.Text = null;
                return false;
            }
        }

        static void Fill(Banner b, string body)
        {
            UnityEngine.UI.Text t = b.Text;
            if (t == null) return;
            int big = Mathf.Max(8, t.fontSize), small = Mathf.Max(6, Mathf.RoundToInt(big * 0.62f));
            string head = MenuText.Cut(b.HeadText, 28), line = MenuText.Cut(body, 44);
            t.text = "<color=#FFDB80>" + Esc(head) + "</color>\n<size=" + small.ToString(CultureInfo.InvariantCulture) + ">" + Esc(line) + "</size>";
            t.color = new Color(0.96f, 0.9f, 0.76f, 1f);
            Transform o = b.Pop != null && b.Pop.Fx != null ? b.Pop.Fx.transform : t.transform;
            o.localScale = Vector3.one;
            Vector3 ls = t.rectTransform.lossyScale;
            float w = t.preferredWidth * Mathf.Abs(ls.x), h = t.preferredHeight * Mathf.Abs(ls.y);
            if (w <= 0.0001f || h <= 0.0001f) return;
            float s = Mathf.Min((BannerW - 0.14f) / w, (BannerH - 0.07f) / h);
            o.localScale = Vector3.one * s;
        }

        static string Esc(string s)
        {
            return (s ?? "").Replace("<", "(").Replace(">", ")");
        }

        static void Place(Banner b, PlayerController pc, bool snap)
        {
            Vector3 fwd = pc.Head.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 want = pc.Head.position + fwd * BannerOut + Vector3.down * BannerDrop;
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            if (snap)
            {
                b.Root.transform.position = want;
                b.Root.transform.rotation = rot;
                return;
            }
            Vector3 have = b.Root.transform.position;
            float off = Quaternion.Angle(b.Root.transform.rotation, rot);
            if ((want - have).magnitude > 0.9f || off > 40f)
            {
                b.Root.transform.position = Vector3.Lerp(have, want, 0.12f);
                b.Root.transform.rotation = Quaternion.Slerp(b.Root.transform.rotation, rot, 0.12f);
            }
        }

        static void TickBanner(float now)
        {
            Banner b = _banner;
            if (b == null) return;
            PlayerController pc = PlayerController.Current;
            if (pc == null || pc.Head == null || b.Root == null || now >= b.Until + Pop)
            {
                Close();
                return;
            }
            Place(b, pc, false);
            float grow = Mathf.Clamp01((now - b.Born) / Pop), shrink = Mathf.Clamp01((b.Until + Pop - now) / Pop);
            float s = Mathf.SmoothStep(0.6f, 1f, Mathf.Min(grow, shrink));
            b.Face.localScale = new Vector3(s, s, 1f);
            if (b.Count)
            {
                int left = Mathf.Max(0, Mathf.CeilToInt(b.End - now));
                if (left != b.Left)
                {
                    string body = Words(b);
                    if (b.Text != null) Fill(b, body);
                    else if (b.Body != null) b.Body.Show(MenuText.Cut(body, 40), new Color(0.96f, 0.9f, 0.76f, 1f));
                    if (left == 10 || left == 3) Sound(BellSound, Eye());
                }
            }
        }

        static void Close()
        {
            Banner b = _banner;
            _banner = null;
            if (b == null) return;
            if (b.Pop != null && Lit(b.Pop))
            {
                try
                {
                    TextPopup tp = b.Pop.Fx.GetComponent<TextPopup>();
                    if (tp == null) tp = b.Pop.Fx.GetComponentInChildren<TextPopup>(true);
                    b.Pop.Fx.transform.SetParent(null, true);
                    b.Pop.Fx.transform.localScale = Vector3.one;
                    if (tp != null) tp.enabled = true;
                }
                catch (Exception) { }
                GiveBack(b.Pop);
            }
            if (b.Root != null) UnityEngine.Object.Destroy(b.Root);
        }

        internal static void Reset()
        {
            Close();
            DropRay();
            Arrivals.Clear();
            Bursts.Clear();
            EntrySeen.Clear();
            _inPlot = null;
        }

        internal static void Tick()
        {
            float now = Time.unscaledTime;
            TickLent(now);
            if (Arrivals.Count > 0) TickArrivals(now);
            if (Bursts.Count > 0) TickBursts(now);
            TickRay(now);
            TickEntry(now);
            TickBanner(now);
        }

        internal static string Drive(string arg)
        {
            string[] a = (arg ?? "").Trim().Split(new char[] { ' ' }, 2);
            if (a[0] == "test" && a.Length == 2)
            {
                OnShow(a[1]);
                return "shown " + a[1];
            }
            Vector3 front = Eye();
            PlayerController pc = PlayerController.Current;
            if (pc != null && pc.Head != null)
            {
                Vector3 fwd = pc.Head.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.0001f) front = pc.Head.position + fwd.normalized * 2.5f;
            }
            if (a[0] == "fx" && a.Length == 2)
            {
                Lent l = Fx(a[1], front, Quaternion.identity, LentLife);
                return l != null ? "fx " + a[1] + " at " + V(front) : "no fx " + a[1];
            }
            if (a[0] == "snd" && a.Length == 2)
            {
                int was = Sounds;
                Sound(a[1], front);
                return Sounds > was ? "snd " + a[1] : "no snd " + a[1];
            }
            if (a[0] == "banner" && a.Length == 2)
            {
                string[] hb = a[1].Split('/');
                Open("test", hb[0], hb.Length > 1 ? hb[1] : "", 8f, false);
                return "banner " + a[1];
            }
            if (a[0] == "close")
            {
                Close();
                DropRay();
                return "closed";
            }
            if (a[0] == "sound" && a.Length == 2)
            {
                string[] kv = a[1].Split(new char[] { '=' }, 2);
                if (kv.Length == 2 && kv[0] == "bell") BellSound = kv[1];
                else if (kv.Length == 2 && kv[0] == "entry") EntrySound = kv[1];
                else return "sound bell=<name> or entry=<name>";
                return "sound " + a[1];
            }
            StringBuilder s = new StringBuilder();
            s.Append("moves=").Append(Moves).Append(" leaves=").Append(Leaves).Append(" arrives=").Append(ArrivesShown).Append(" bells=").Append(Bells).Append(" counts=").Append(Counts)
                .Append(" fires=").Append(Fires).Append(" bursts=").Append(BurstsShown).Append(" queued=").Append(Bursts.Count).Append(" pings=").Append(Pings).Append(" entries=").Append(Entries)
                .Append(" effects=").Append(FxCount).Append(" sounds=").Append(Sounds).Append(" missing=").Append(Missing).Append(" lent=").Append(Out.Count)
                .Append(" banners=").Append(Banners).Append(" popup=").Append(PopupText).Append(" board=").Append(BoardText).Append(" plain=").Append(PlainText)
                .Append(" inplot=").Append(_inPlot ?? "-");
            Banner b = _banner;
            if (b != null && b.Root != null)
            {
                s.Append(" banner=").Append(b.Kind).Append(" at=").Append(V(b.Face.position)).Append(" left=").Append(b.Left);
                if (b.Text != null) s.Append(" words=").Append(Mod.Clean(b.Text.text, 120).Replace(' ', '_')).Append(" font=").Append(b.Text.font != null ? b.Text.font.name.Replace(' ', '_') : "-")
                    .Append(" size=").Append(b.Text.fontSize).Append(" scale=").Append((b.Pop != null && b.Pop.Fx != null ? b.Pop.Fx.transform.localScale.x : 0f).ToString("0.####", CultureInfo.InvariantCulture));
            }
            else s.Append(" banner=-");
            Ray r = _ray;
            if (r != null) s.Append(" ray=").Append(r.Name.Replace(' ', '_')).Append(" built=").Append(r.Root != null ? 1 : 0).Append(r.Root != null ? " ray_at=" + V(r.Root.transform.position) : "");
            else s.Append(" ray=-");
            return s.ToString();
        }
    }
}
