using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Alta.QuickAccessActions;
using HarmonyLib;
using MelonLoader.Utils;
using UnityEngine;

namespace BotCore.Client
{
    internal static class Badges
    {
        internal const uint Kind = 4, PicsKind = 6, PicKind = 7, AskPic = 4;
        const float Size = 0.2f, Gap = 0.05f;
        const int MaxPlayers = 500, MaxPics = 40, MaxParts = 64, MaxBytes = 65536;

        sealed class Tag
        {
            internal NameBoard Board;
            internal TextRenderer Text;
            internal Transform Icon;
            internal string Shown = "";
        }

        static readonly System.Reflection.FieldInfo NameField = AccessTools.Field(typeof(NameBoard), "userNameRenderer");
        static readonly Dictionary<string, string> Lines = new Dictionary<string, string>();
        static readonly List<Tag> Tags = new List<Tag>();
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        static readonly HashSet<string> Missing = new HashSet<string>();
        static readonly Dictionary<string, string> PicSha = new Dictionary<string, string>();
        static readonly Dictionary<string, string[]> Parts = new Dictionary<string, string[]>();
        static readonly HashSet<string> Asked = new HashSet<string>();
        static int _drawn;

        static string Cache
        {
            get { return Path.Combine(Path.Combine(MelonEnvironment.UserDataDirectory, "BotCore.Client"), "icons"); }
        }

        internal static void OnIcons(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return;
            string[] parts = payload.Replace("\r", "").Split('\n');
            if (parts[0] == "full") Lines.Clear();
            else if (parts[0] != "add") return;
            int set = 0, gone = 0;
            for (int i = 1; i < parts.Length; i++)
            {
                string[] f = parts[i].Split('|');
                if (f.Length != 3 || f[0].Length == 0 || f[0].Length > 40) continue;
                string who = f[0].ToLowerInvariant();
                string job = Key(f[1]), staff = Key(f[2]);
                string pick = staff.Length > 0 ? staff : job;
                if (pick.Length == 0)
                {
                    if (Lines.Remove(who)) gone++;
                    continue;
                }
                if (!Lines.ContainsKey(who) && Lines.Count >= MaxPlayers) continue;
                Lines[who] = pick;
                set++;
            }
            Mod.Ev("icons", "kind=" + parts[0] + " set=" + set + " gone=" + gone + " players=" + Lines.Count);
        }

        internal static void OnPics(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return;
            string[] parts = payload.Replace("\r", "").Split('\n');
            if (parts[0] == "full") PicSha.Clear();
            else if (parts[0] != "add") return;
            int asked = 0;
            for (int i = 1; i < parts.Length; i++)
            {
                string[] f = parts[i].Split('|');
                if (f.Length != 2 || Key(f[0]).Length == 0 || !IsSha(f[1]) || (PicSha.Count >= MaxPics && !PicSha.ContainsKey(f[0]))) continue;
                PicSha[f[0]] = f[1];
                if (File.Exists(CacheFile(f[1])) || Asked.Contains(f[1])) continue;
                Asked.Add(f[1]);
                if (Net.SendKind(AskPic, f[1])) asked++;
            }
            Forget();
            Mod.Ev("icon-pics", "kind=" + parts[0] + " pictures=" + PicSha.Count + " asked=" + asked);
        }

        internal static void OnPic(string payload)
        {
            string[] f = (payload ?? "").Split('|');
            int i, n;
            if (f.Length != 4 || !IsSha(f[0]) || !int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out i)
                || !int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 1 || n > MaxParts || i < 0 || i >= n) return;
            string[] got;
            if (!Parts.TryGetValue(f[0], out got) || got.Length != n)
            {
                if (Parts.Count > 8) Parts.Clear();
                got = new string[n];
                Parts[f[0]] = got;
            }
            got[i] = f[3];
            foreach (string g in got) if (g == null) return;
            Parts.Remove(f[0]);
            byte[] bytes;
            try
            {
                string t = string.Concat(got).Replace('-', '+').Replace('_', '/');
                while (t.Length % 4 != 0) t += "=";
                bytes = Convert.FromBase64String(t);
            }
            catch (Exception)
            {
                Mod.Warn("icon-pic", "An icon picture from the server did not decode.");
                return;
            }
            if (bytes.Length == 0 || bytes.Length > MaxBytes || Sha(bytes) != f[0])
            {
                Mod.Warn("icon-pic", "An icon picture from the server did not match its hash.");
                return;
            }
            try
            {
                Directory.CreateDirectory(Cache);
                string tmp = CacheFile(f[0]) + ".tmp";
                File.WriteAllBytes(tmp, bytes);
                if (File.Exists(CacheFile(f[0]))) File.Delete(CacheFile(f[0]));
                File.Move(tmp, CacheFile(f[0]));
            }
            catch (Exception e)
            {
                Mod.Warn("icon-pic", "An icon picture could not be kept: " + e.Message);
                return;
            }
            Forget();
            Mod.Ev("icon-pic", "sha=" + f[0] + " bytes=" + bytes.Length);
        }

        static void Forget()
        {
            Mats.Clear();
            Missing.Clear();
            foreach (Tag t in Tags) t.Shown = "\u0001";
        }

        static string CacheFile(string sha)
        {
            return Path.Combine(Cache, sha + ".png");
        }

        static bool IsSha(string s)
        {
            if (s == null || s.Length != 16) return false;
            foreach (char ch in s) if (!(ch >= '0' && ch <= '9') && !(ch >= 'a' && ch <= 'f')) return false;
            return true;
        }

        static string Sha(byte[] bytes)
        {
            using (SHA256 h = SHA256.Create())
            {
                byte[] d = h.ComputeHash(bytes);
                StringBuilder b = new StringBuilder();
                for (int i = 0; i < 8; i++) b.Append(d[i].ToString("x2", CultureInfo.InvariantCulture));
                return b.ToString();
            }
        }

        static string Key(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0 || s == "-" || s.Length > 24) return "";
            foreach (char ch in s) if (!(ch >= 'a' && ch <= 'z') && !(ch >= '0' && ch <= '9') && ch != '_') return "";
            return s;
        }

        internal static void Reset()
        {
            Lines.Clear();
            PicSha.Clear();
            Parts.Clear();
            Asked.Clear();
            Forget();
        }

        static byte[] Png(string key)
        {
            string sha;
            if (PicSha.TryGetValue(key, out sha))
            {
                try
                {
                    string f = CacheFile(sha);
                    if (File.Exists(f)) return File.ReadAllBytes(f);
                }
                catch (Exception) { }
            }
            return null;
        }

        static Material Mat(string key)
        {
            if (key.Length == 0 || Missing.Contains(key) || !MenuPaint.Ready) return null;
            Material m;
            if (Mats.TryGetValue(key, out m) && m != null) return m;
            byte[] png = Png(key);
            Texture2D tex = null;
            if (png != null)
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                if (!ImageConversion.LoadImage(tex, png))
                {
                    UnityEngine.Object.Destroy(tex);
                    tex = null;
                }
            }
            if (tex == null)
            {
                Missing.Add(key);
                Mod.Warn("icon-" + key, "There is no picture for the icon \"" + key + "\". Put " + key + ".png in the bot's icons folder.");
                return null;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            m = MenuPaint.Make("BotCore Badge " + key, Color.white, MenuPaint.QueuePicture);
            m.mainTexture = tex;
            Mats[key] = m;
            return m;
        }

        internal static void OnBoard(NameBoard board)
        {
            if (board == null || !MenuPaint.Ready) return;
            foreach (Tag t in Tags)
                if (ReferenceEquals(t.Board, board))
                {
                    t.Shown = "\u0001";
                    return;
                }
            Tag tag = new Tag { Board = board, Text = NameField != null ? NameField.GetValue(board) as TextRenderer : null, Shown = "\u0001" };
            tag.Icon = MenuPaint.Quad(board.transform, "BotCore Icon", MenuPaint.Text, Size, Size, Vector3.zero);
            tag.Icon.localRotation = Quaternion.Euler(0f, 180f, 0f);
            tag.Icon.gameObject.SetActive(false);
            Tags.Add(tag);
        }

        internal static void Late()
        {
            if (Tags.Count == 0) return;
            for (int i = Tags.Count - 1; i >= 0; i--)
            {
                Tag t = Tags[i];
                if (t.Board == null || t.Icon == null)
                {
                    Tags.RemoveAt(i);
                    continue;
                }
                if (!t.Board.gameObject.activeInHierarchy) continue;
                string who = (t.Board.CurrentUserName ?? "").ToLowerInvariant();
                string key;
                if (who.Length == 0 || !Lines.TryGetValue(who, out key)) key = "";
                if (key != t.Shown)
                {
                    t.Shown = key;
                    Material m = Mat(key);
                    if (m == null) t.Icon.gameObject.SetActive(false);
                    else
                    {
                        MeshRenderer r = t.Icon.GetComponent<MeshRenderer>();
                        if (r != null) r.sharedMaterial = m;
                        t.Icon.gameObject.SetActive(true);
                        _drawn++;
                        Mod.Ev("icons-show", "name=" + who + " icon=" + key);
                    }
                }
                if (t.Icon.gameObject.activeSelf) t.Icon.localPosition = Beside(t);
            }
        }

        static Vector3 Beside(Tag t)
        {
            if (t.Text == null) return new Vector3(0.5f, 0.07f, 0f);
            Vector2 c = t.Text.CurrentCenter;
            float half = t.Text.CurrentLineWidthScaled * 0.5f;
            Transform text = t.Text.transform, board = t.Board.transform;
            Vector3 a = board.InverseTransformPoint(text.TransformPoint(new Vector3(c.x - half, c.y, 0f)));
            Vector3 b = board.InverseTransformPoint(text.TransformPoint(new Vector3(c.x + half, c.y, 0f)));
            Vector3 end = a.x > b.x ? a : b;
            return new Vector3(end.x + Gap + Size / 2f, end.y, end.z);
        }

        internal static string Drive(string arg)
        {
            StringBuilder b = new StringBuilder();
            b.Append("players=").Append(Lines.Count).Append(" pictures=").Append(PicSha.Count).Append(" boards=").Append(Tags.Count).Append(" drawn=").Append(_drawn);
            foreach (Tag t in Tags)
            {
                if (t.Board == null) continue;
                b.Append(" | ").Append(t.Board.CurrentUserName).Append(" on=").Append(t.Board.gameObject.activeInHierarchy ? 1 : 0)
                    .Append(" icon=").Append(t.Icon != null && t.Icon.gameObject.activeInHierarchy ? t.Shown : "-");
                if (t.Icon != null && t.Text != null)
                {
                    Vector3 i = t.Icon.position, n = t.Text != null ? t.Text.transform.position : t.Board.transform.position;
                    b.Append(" icon_at=").Append(V(i)).Append(" name_at=").Append(V(n));
                    Camera cam = Camera.main;
                    if (cam == null)
                        foreach (Camera c in Camera.allCameras)
                            if (c != null && c.enabled) { cam = c; break; }
                    if (cam != null)
                    {
                        Vector3 si = cam.WorldToScreenPoint(i), sn = cam.WorldToScreenPoint(n);
                        b.Append(" screen_icon=").Append((int)si.x).Append(',').Append((int)si.y).Append(" screen_name=").Append((int)sn.x).Append(',').Append((int)sn.y);
                        if (si.z > 0f && sn.z > 0f) b.Append(" side=").Append(si.x < sn.x ? "left" : "right");
                    }
                }
            }
            foreach (KeyValuePair<string, string> kv in PicSha) b.Append(" pic ").Append(kv.Key).Append(':').Append(kv.Value).Append(File.Exists(CacheFile(kv.Value)) ? "+" : "?");
            return b.ToString();
        }

        static string V(Vector3 v)
        {
            return v.x.ToString("0.00", CultureInfo.InvariantCulture) + "," + v.y.ToString("0.00", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
