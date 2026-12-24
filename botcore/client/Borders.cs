using System;
using System.Globalization;
using UnityEngine;

namespace BotCore.Client
{
    internal static class Borders
    {
        const int Size = 64, Origin = -2048, Reach = 2;
#if QUEST
        const float Below = 2f, Above = 6f, Thin = 0.035f, Step = 16f, Rise = 1.5f, Wall = 0.07f, Row = 4f;
#else
        const float Below = 2f, Above = 6f, Thin = 0.035f, Step = 8f, Rise = 1.5f, Wall = 0.07f, Row = 2f;
#endif
        const int Queue = 3000;

        static readonly Color Grid = new Color(1f, 0.93f, 0.72f, 0.5f), Corner = new Color(1f, 0.8f, 0.42f, 0.65f);
        static readonly Color Mine = new Color(0.45f, 1f, 0.55f, 1f), Trusted = new Color(1f, 0.8f, 0.3f, 1f), Staff = new Color(0.55f, 0.75f, 1f, 1f), Other = new Color(1f, 0.42f, 0.35f, 1f);

        static GameObject _root;
        static int _cx = int.MinValue, _cz, _gen = -1, _quads;
        static float _baseY;

        static bool Wanted
        {
            get { return (BotTablet.InSession || Room.IsOpen || BigMenu.IsOpen) && !Sky.Inside; }
        }

        internal static void Tick()
        {
            PlayerController pc = PlayerController.Current;
            if (!Wanted || pc == null || !MenuPaint.Ready)
            {
                if (_root != null) Clear("closed");
                return;
            }
            Vector3 at = pc.transform.position;
            int cx = Mathf.FloorToInt((at.x - Origin) / Size), cz = Mathf.FloorToInt((at.z - Origin) / Size);
            if (_root != null && cx == _cx && cz == _cz && Mathf.Abs(at.y - _baseY) < Rise && _gen == Signs.Gen) return;
            Build(cx, cz, at.y);
        }

        static void Clear(string why)
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null;
            _cx = int.MinValue;
            Mod.Ev("borders", "off why=" + why);
        }

        static void Build(int cx, int cz, float y)
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _cx = cx;
            _cz = cz;
            _baseY = y;
            _gen = Signs.Gen;
            _quads = 0;
            _root = new GameObject("BotCore Chunk Borders");
            float x0 = Origin + cx * Size, z0 = Origin + cz * Size;
            _root.transform.position = new Vector3(x0, y, z0);
            Transform r = _root.transform;
            Material grid = MenuPaint.Flat(Grid, Queue), corner = MenuPaint.Flat(Corner, Queue);
            float tall = Below + Above, mid = (Above - Below) / 2f;
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float fixedAt = side % 2 == 0 ? 0f : Size;
                for (float s = 0f; s <= Size + 0.01f; s += Step)
                    Line(r, grid, alongX ? new Vector3(s, mid, fixedAt) : new Vector3(fixedAt, mid, s), alongX, Thin, tall);
                for (float h = -Below; h <= Above + 0.01f; h += Row)
                    Line(r, grid, alongX ? new Vector3(Size / 2f, h, fixedAt) : new Vector3(fixedAt, h, Size / 2f), alongX, Size, Thin);
            }
            for (int i = -1; i <= 2; i++)
                for (int j = -1; j <= 2; j++)
                {
                    if ((i == 0 || i == 1) && (j == 0 || j == 1)) continue;
                    Vector3 p = new Vector3(i * Size, mid, j * Size);
                    Line(r, corner, p, true, Thin * 1.6f, tall);
                    Line(r, corner, p, false, Thin * 1.6f, tall);
                }
            int walls = 0;
            for (int i = -Reach; i <= Reach; i++)
                for (int j = -Reach; j <= Reach; j++)
                {
                    Signs.Plot p = Signs.PlotOf(cx + i, cz + j);
                    if (p == null) continue;
                    Color c = p.Access == "mine" ? Mine : p.Access == "trusted" ? Trusted : p.Access == "staff" ? Staff : Other;
                    Material fill = MenuPaint.Flat(new Color(c.r, c.g, c.b, Wall), Queue), edge = MenuPaint.Flat(new Color(c.r, c.g, c.b, 0.8f), Queue);
                    for (int side = 0; side < 4; side++)
                    {
                        int ni = cx + i + (side == 2 ? -1 : side == 3 ? 1 : 0), nj = cz + j + (side == 0 ? -1 : side == 1 ? 1 : 0);
                        if (Signs.PlotOf(ni, nj) == p) continue;
                        bool alongX = side < 2;
                        float ox = i * Size + (side == 3 ? Size : 0f), oz = j * Size + (side == 1 ? Size : 0f);
                        Vector3 centre = alongX ? new Vector3(ox + Size / 2f, mid, oz) : new Vector3(ox, mid, oz + Size / 2f);
                        Line(r, fill, centre, alongX, Size, tall);
                        Line(r, edge, centre + Vector3.up * (tall / 2f), alongX, Size, Thin * 2f);
                        Line(r, edge, centre - Vector3.up * (tall / 2f), alongX, Size, Thin * 2f);
                        Line(r, edge, centre + Vector3.up * (Above - mid - 2.5f), alongX, Size, Thin);
                        walls++;
                    }
                }
            Mod.Ev("borders", "on chunk=" + cx.ToString(CultureInfo.InvariantCulture) + "-" + cz.ToString(CultureInfo.InvariantCulture) + " y=" + y.ToString("0.0", CultureInfo.InvariantCulture) + " quads=" + _quads + " plotwalls=" + walls);
        }

        static void Line(Transform parent, Material m, Vector3 at, bool alongX, float w, float h)
        {
            if (m == null) return;
            Transform q = MenuPaint.Quad(parent, "Edge", m, w, h, at);
            if (!alongX) q.localRotation = Quaternion.Euler(0f, 90f, 0f);
            _quads++;
        }

        internal static string Drive(string arg)
        {
            return "on=" + (_root != null ? 1 : 0) + " wanted=" + (Wanted ? 1 : 0) + " chunk=" + (_root != null ? _cx + "-" + _cz : "-") + " quads=" + _quads + " gen=" + _gen;
        }
    }
}
