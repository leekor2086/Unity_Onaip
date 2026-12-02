using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

// 오선 위에 악보 한 줄을 그려 준다. (타이틀 화면, 스토리 컷씬의 악보)
// 형식: "C5:1 E5:.5 G5:.5 | A5:1 ..."  (음이름:박, R = 쉼표, | = 마디 구분)
public static class OnaipStaff
{
    public class Note
    {
        public int midi = -1;     // -1 = 쉼표
        public int step;          // 오선 위치: 0 = 맨 아래 줄(미4), 1칸 올라갈 때마다 +1
        public float beat, len;
        public bool sharp;
        public Vector2 pos;
        public readonly List<Graphic> parts = new List<Graphic>();
        public void Tint(Color c) { foreach (var g in parts) if (g) g.color = c; }
    }

    public class Score
    {
        public RectTransform root;
        public readonly List<Note> notes = new List<Note>();
        public float gap, totalBeats;
    }

    static Font symbolFont;
    public static Font SymbolFont
    {
        get
        {
            if (symbolFont == null)
                symbolFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Symbol", "Segoe UI Emoji", "Arial Unicode MS", "Noto Music" }, 64);
            return symbolFont;
        }
    }

    static Sprite headFilled, headHollow;
    static float HeadOuter(float x, float y) => Mathf.Clamp01(0.5f - OnaipUI.Ell(x, y, 32, 24, 27, 18, 22));
    static Sprite HeadFilled
    {
        get
        {
            if (headFilled == null) headFilled = OnaipUI.MakeSprite(OnaipUI.Tex(64, 48, HeadOuter), 0);
            return headFilled;
        }
    }
    static Sprite HeadHollow
    {
        get
        {
            if (headHollow == null)
                headHollow = OnaipUI.MakeSprite(OnaipUI.Tex(64, 48, (x, y) =>
                    Mathf.Min(HeadOuter(x, y), Mathf.Clamp01(0.5f + OnaipUI.Ell(x, y, 32, 24, 19, 8, 32)))), 0);
            return headHollow;
        }
    }

    public static Score Draw(Transform parent, Vector2 center, float width, float gap, string score, Color ink,
        bool clef = true, bool timeSig = true, int beatsPerBar = 4)
    {
        var s = new Score { gap = gap };
        var root = OnaipUI.Node("Staff", parent, center, new Vector2(width, gap * 8));
        s.root = root;
        float x0 = -width / 2f, x1 = width / 2f;
        float lw = Mathf.Max(2f, gap * 0.08f);
        float staffH = gap * 4f + lw;

        for (int i = 0; i < 5; i++)
            OnaipUI.Img(root, "StaffLine", OnaipUI.White, ink, new Vector2(0, (i - 2) * gap), new Vector2(width, lw));
        OnaipUI.Img(root, "StartBar", OnaipUI.White, ink, new Vector2(x0 + lw / 2f, 0), new Vector2(lw, staffH));

        float nx = x0 + gap * 1.2f;
        if (clef)
        {
            OnaipUI.Img(root, "TrebleClef", TrebleClef, ink, new Vector2(x0 + gap * 1.9f, -gap + ClefCenterY * gap), new Vector2(ClefW * gap, ClefH * gap));
            nx = x0 + gap * 4.2f;
        }
        if (timeSig)
        {
            foreach (float yy in new[] { gap, -gap })
                OnaipUI.Label(root, beatsPerBar.ToString(), Mathf.RoundToInt(gap * 2.6f), ink, new Vector2(nx + gap * 0.8f, yy), new Vector2(gap * 3, gap * 2.4f), TextAnchor.MiddleCenter);
            nx += gap * 2.4f;
        }

        var bars = score.Split('|');
        float barW = (x1 - nx) / bars.Length;
        for (int b = 0; b < bars.Length; b++)
        {
            float bx = nx + b * barW;
            var inBar = new List<Note>();
            float beat = 0;
            foreach (var tok in bars[b].Trim().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var p = tok.Split(':');
                var n = new Note { len = float.Parse(p[1], CultureInfo.InvariantCulture), beat = b * beatsPerBar + beat };
                float x = bx + gap * 1.5f + beat / beatsPerBar * (barW - gap * 2.4f);
                if (p[0] != "R") { n.midi = Midi(p[0]); n.step = Diatonic(p[0]) - 30; n.sharp = p[0].Contains("#"); }
                n.pos = new Vector2(x, n.midi < 0 ? 0 : (n.step - 4) * gap * 0.5f);
                inBar.Add(n);
                s.notes.Add(n);
                beat += n.len;
            }
            DrawBar(root, inBar, gap, ink, lw);

            if (b == bars.Length - 1)
            {
                OnaipUI.Img(root, "EndBarThin", OnaipUI.White, ink, new Vector2(x1 - gap * 0.6f, 0), new Vector2(lw, staffH));
                OnaipUI.Img(root, "EndBarThick", OnaipUI.White, ink, new Vector2(x1 - gap * 0.2f, 0), new Vector2(gap * 0.4f, staffH));
            }
            else OnaipUI.Img(root, "BarLine", OnaipUI.White, ink, new Vector2(bx + barW, 0), new Vector2(lw, staffH));
        }
        s.totalBeats = bars.Length * beatsPerBar;
        return s;
    }

    static void DrawBar(Transform root, List<Note> ns, float gap, Color ink, float lw)
    {
        for (int i = 0; i < ns.Count; i++)
        {
            var n = ns[i];
            if (n.midi < 0)
            {
                n.parts.Add(OnaipUI.Img(root, "Rest", OnaipUI.Symbol(OnaipUI.Sym.Rest), ink, new Vector2(n.pos.x, -gap * 0.3f), new Vector2(gap * 2.6f, gap * 3.9f)));
                continue;
            }

            bool pair = Mathf.Approximately(n.len, 0.5f) && i + 1 < ns.Count && Mathf.Approximately(ns[i + 1].len, 0.5f)
                        && ns[i + 1].midi >= 0 && Mathf.Approximately(n.beat % 1f, 0f);
            if (pair)
            {
                // 8분음표 두 개를 빔으로 묶는다
                var m = ns[i + 1];
                bool up = (n.step + m.step) * 0.5f < 4f;
                float dir = up ? 1f : -1f;
                float ya = n.pos.y + dir * gap * 3.3f, yb = m.pos.y + dir * gap * 3.3f;
                float mid = (ya + yb) * 0.5f, half = Mathf.Clamp((yb - ya) * 0.5f, -gap * 0.5f, gap * 0.5f);
                ya = mid - half; yb = mid + half;
                float push = up
                    ? Mathf.Max(0f, Mathf.Max(n.pos.y, m.pos.y) + gap * 2.6f - Mathf.Min(ya, yb))
                    : -Mathf.Max(0f, Mathf.Max(ya, yb) - (Mathf.Min(n.pos.y, m.pos.y) - gap * 2.6f));
                ya += push; yb += push;
                DrawHead(root, n, gap, ink, lw);
                DrawHead(root, m, gap, ink, lw);
                float sxA = n.pos.x + dir * gap * 0.6f, sxB = m.pos.x + dir * gap * 0.6f;
                n.parts.Add(Stem(root, sxA, n.pos.y, ya, gap, ink));
                m.parts.Add(Stem(root, sxB, m.pos.y, yb, gap, ink));
                float th = gap * 0.5f, sw = StemW(gap) * 0.5f;
                Line(root, new Vector2(sxA - sw, ya - dir * th * 0.5f), new Vector2(sxB + sw, yb - dir * th * 0.5f), th, ink);
                i++;
                continue;
            }

            DrawHead(root, n, gap, ink, lw);
            if (n.len < 4f)
            {
                bool up = n.step < 4;
                float dir = up ? 1f : -1f;
                float sx = n.pos.x + dir * gap * 0.6f;
                float ey = n.pos.y + dir * gap * 3.4f;
                n.parts.Add(Stem(root, sx, n.pos.y, ey, gap, ink));
                if (n.len <= 0.5f)
                    n.parts.Add(Line(root, new Vector2(sx, ey), new Vector2(sx + gap * 0.9f, ey - dir * gap * 1.7f), gap * 0.35f, ink));
            }
        }
    }

    static float StemW(float gap) => Mathf.Max(2f, gap * 0.11f);

    static Image Stem(Transform root, float x, float y0, float y1, float gap, Color ink) =>
        OnaipUI.Img(root, "Stem", OnaipUI.White, ink, new Vector2(x, (y0 + y1) * 0.5f), new Vector2(StemW(gap), Mathf.Abs(y1 - y0)));

    static void DrawHead(Transform root, Note n, float gap, Color ink, float lw)
    {
        for (int s = -2; s >= n.step; s -= 2)
            OnaipUI.Img(root, "Ledger", OnaipUI.White, ink, new Vector2(n.pos.x, (s - 4) * gap * 0.5f), new Vector2(gap * 2.3f, lw));
        for (int s = 10; s <= n.step; s += 2)
            OnaipUI.Img(root, "Ledger", OnaipUI.White, ink, new Vector2(n.pos.x, (s - 4) * gap * 0.5f), new Vector2(gap * 2.3f, lw));
        n.parts.Add(OnaipUI.Img(root, "Head", n.len >= 2f ? HeadHollow : HeadFilled, ink, n.pos, new Vector2(gap * 1.6f, gap * 1.2f)));
        if (n.sharp)
            n.parts.Add(OnaipUI.Label(root, "♯", Mathf.RoundToInt(gap * 2.4f), ink, n.pos + new Vector2(-gap * 1.45f, gap * 0.1f), new Vector2(gap * 2f, gap * 3f)));
        if (Mathf.Approximately(n.len, 1.5f) || Mathf.Approximately(n.len, 3f) || Mathf.Approximately(n.len, 0.75f))
        {
            // 점: 줄 위의 음표면 바로 위 칸에 찍는다
            float dy = (n.step % 2 == 0) ? gap * 0.5f : 0f;
            n.parts.Add(OnaipUI.Img(root, "Dot", OnaipUI.Circle, ink, n.pos + new Vector2(gap * 1.15f, dy), new Vector2(gap * 0.4f, gap * 0.4f)));
        }
    }

    // ---------- 높은음자리표 (코드로 그림) ----------
    // 단위: 오선 한 칸 = 1, 원점 = 솔(G4) 줄
    const float ClefX0 = -1.45f, ClefX1 = 1.45f, ClefY0 = -3.55f, ClefY1 = 4.45f;
    const float ClefW = ClefX1 - ClefX0, ClefH = ClefY1 - ClefY0, ClefCenterY = (ClefY0 + ClefY1) * 0.5f;
    static Sprite clef;
    static Sprite TrebleClef
    {
        get
        {
            if (clef != null) return clef;
            // (x, y, 두께)
            float[,] k =
            {
                { -0.45f, -2.62f, .08f }, { -0.3f, -2.98f, .09f }, { 0.02f, -3.12f, .1f }, { 0.36f, -2.86f, .11f }, { 0.46f, -2.3f, .11f },
                { 0.38f, -1.0f, .11f }, { 0.27f, 0.5f, .11f }, { 0.14f, 2.0f, .1f }, { 0.08f, 3.0f, .09f }, { 0.2f, 3.72f, .08f },
                { 0.46f, 4.12f, .08f }, { 0.58f, 3.72f, .09f }, { 0.36f, 3.1f, .11f }, { -0.1f, 2.5f, .13f }, { -0.62f, 1.8f, .16f },
                { -0.97f, 1.0f, .18f }, { -1.07f, 0.1f, .18f }, { -0.82f, -0.76f, .15f }, { -0.2f, -1.22f, .11f }, { 0.5f, -1.14f, .11f },
                { 1.0f, -0.6f, .15f }, { 1.06f, 0.15f, .16f }, { 0.66f, 0.72f, .12f }, { 0.04f, 0.8f, .09f }, { -0.4f, 0.42f, .09f },
                { -0.42f, -0.14f, .09f }, { -0.02f, -0.42f, .08f },
            };
            int n = k.GetLength(0);
            var pts = new List<Vector3>();
            const int Sub = 8;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = Row(k, Mathf.Max(i - 1, 0)), p1 = Row(k, i), p2 = Row(k, i + 1), p3 = Row(k, Mathf.Min(i + 2, n - 1));
                for (int j = 0; j < Sub; j++)
                {
                    float t = j / (float)Sub, t2 = t * t, t3 = t2 * t;
                    pts.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            pts.Add(Row(k, n - 1));
            const float Ppu = 48f;
            int w = Mathf.RoundToInt(ClefW * Ppu), h = Mathf.RoundToInt(ClefH * Ppu);
            clef = OnaipUI.MakeSprite(OnaipUI.Tex(w, h, (px, py) =>
            {
                float x = ClefX0 + px / Ppu, y = ClefY0 + py / Ppu;
                float d = Mathf.Sqrt((x + 0.52f) * (x + 0.52f) + (y + 2.55f) * (y + 2.55f)) - 0.3f;   // 아래 동그라미
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector3 a = pts[i], b = pts[i + 1];
                    float vx = b.x - a.x, vy = b.y - a.y, wx = x - a.x, wy = y - a.y;
                    float l2 = vx * vx + vy * vy;
                    float t = l2 > 0 ? Mathf.Clamp01((wx * vx + wy * vy) / l2) : 0f;
                    float dx = wx - vx * t, dy = wy - vy * t;
                    d = Mathf.Min(d, Mathf.Sqrt(dx * dx + dy * dy) - Mathf.Lerp(a.z, b.z, t));
                }
                return Mathf.Clamp01(0.5f - d * Ppu);
            }), 0);
            return clef;
        }
    }

    static Vector3 Row(float[,] k, int i) => new Vector3(k[i, 0], k[i, 1], k[i, 2]);

    // 두 점을 잇는 두께 있는 선 (빔, 금 간 유리 등)
    public static Image Line(Transform parent, Vector2 a, Vector2 b, float thick, Color c)
    {
        var d = b - a;
        var im = OnaipUI.Img(parent, "Line", OnaipUI.White, c, (a + b) * 0.5f, new Vector2(d.magnitude, thick));
        im.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        return im;
    }

    static readonly int[] Semi = { 9, 11, 0, 2, 4, 5, 7 };   // A B C D E F G
    static readonly int[] Deg = { 5, 6, 0, 1, 2, 3, 4 };     // 도=0

    public static int Diatonic(string n)
    {
        int i = 1;
        if (n[i] == '#' || n[i] == 'b') i++;
        return Deg[n[0] - 'A'] + 7 * int.Parse(n.Substring(i));
    }

    public static int Midi(string n)
    {
        int semi = Semi[n[0] - 'A'];
        int i = 1;
        if (n[i] == '#') { semi++; i++; }
        else if (n[i] == 'b') { semi--; i++; }
        return 12 * (int.Parse(n.Substring(i)) + 1) + semi;
    }
}
