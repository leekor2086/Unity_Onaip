using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

// 런타임에 UI·도형·음악 기호 스프라이트를 만들어 주는 도우미.
// 아트가 준비되면 스프라이트만 교체하면 된다.
public static class OnaipUI
{
    public static readonly Color Ink = new Color(0.13f, 0.12f, 0.16f);
    public static readonly Color Paper = new Color(0.99f, 0.97f, 0.92f);
    public static readonly Color Soft = new Color(0.45f, 0.42f, 0.42f);
    public static readonly Color Danger = new Color(0.86f, 0.22f, 0.24f);
    public static readonly Color Good = new Color(0.22f, 0.62f, 0.35f);

    static Font font;
    public static Font Font
    {
        get
        {
            // 게임용 폰트: Assets/Resources/Fonts/Jua-Regular.ttf (SIL OFL). 없으면 OS 폰트.
            if (font == null) font = Resources.Load<Font>("Fonts/Jua-Regular");
            if (font == null)
                font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI Symbol", "Segoe UI", "Arial" }, 40);
            return font;
        }
    }

    // ---------- 텍스처 생성 ----------
    public static Texture2D Tex(int w, int h, Func<float, float, float> alpha)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255));
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    public static Sprite MakeSprite(Texture2D t, float border) =>
        Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));

    static float Cov(float d) => Mathf.Clamp01(0.5f - d);

    public static float Seg(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay, wx = px - ax, wy = py - ay;
        float t = Mathf.Clamp01((wx * vx + wy * vy) / (vx * vx + vy * vy));
        float dx = wx - vx * t, dy = wy - vy * t;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    public static float Ell(float px, float py, float cx, float cy, float rx, float ry, float rotDeg)
    {
        float a = rotDeg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        float x = (px - cx) * c + (py - cy) * s, y = -(px - cx) * s + (py - cy) * c;
        float k = Mathf.Sqrt((x / rx) * (x / rx) + (y / ry) * (y / ry));
        return (k - 1f) * Mathf.Min(rx, ry);
    }

    static float Circ(float x, float y, float cx, float cy, float r) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;

    static Sprite white, circle, rounded;
    public static Sprite White { get { if (white == null) white = MakeSprite(Tex(8, 8, (x, y) => 1f), 0); return white; } }
    public static Sprite Circle { get { if (circle == null) circle = MakeSprite(Tex(128, 128, (x, y) => Cov(Circ(x, y, 64, 64, 62))), 0); return circle; } }
    public static Sprite Rounded
    {
        get
        {
            if (rounded == null)
                rounded = MakeSprite(Tex(64, 64, (x, y) =>
                {
                    float qx = Mathf.Max(Mathf.Abs(x - 32) - 12, 0), qy = Mathf.Max(Mathf.Abs(y - 32) - 12, 0);
                    return Cov(Mathf.Sqrt(qx * qx + qy * qy) - 19.5f);
                }), 22);
            return rounded;
        }
    }

    // ---------- 분위기용 텍스처 ----------
    static Sprite glow, vignette, gradTop, ring;

    // 가운데가 밝고 바깥으로 사라지는 빛 (스포트라이트, 후광, 반짝임)
    public static Sprite Glow
    {
        get
        {
            if (glow == null)
                glow = MakeSprite(Tex(256, 256, (x, y) =>
                {
                    float r = Mathf.Sqrt((x - 128) * (x - 128) + (y - 128) * (y - 128)) / 128f;
                    return Mathf.Pow(Mathf.Clamp01(1f - r), 2f);
                }), 0);
            return glow;
        }
    }

    // 가운데는 투명, 가장자리로 갈수록 어두워지는 비네트 (검정으로 칠해서 사용)
    public static Sprite Vignette
    {
        get
        {
            if (vignette == null)
                vignette = MakeSprite(Tex(256, 256, (x, y) =>
                {
                    float dx = (x - 128) / 128f, dy = (y - 128) / 128f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, r));
                }), 0);
            return vignette;
        }
    }

    // 위는 진하고 아래로 사라지는 세로 그라데이션
    public static Sprite GradTop
    {
        get
        {
            if (gradTop == null)
                gradTop = MakeSprite(Tex(4, 256, (x, y) => Mathf.SmoothStep(0f, 1f, y / 256f)), 0);
            return gradTop;
        }
    }

    // 고리 (후광, 판정 원)
    public static Sprite Ring
    {
        get
        {
            if (ring == null)
                ring = MakeSprite(Tex(256, 256, (x, y) =>
                {
                    float d = Mathf.Abs(Circ(x, y, 128, 128, 108)) - 14f;
                    return Cov(d);
                }), 0);
            return ring;
        }
    }

    // 글자에 그림자를 달아 입체감을 준다
    public static Text Shadowed(Text t, float dist = 3f, float alpha = 0.45f)
    {
        var s = t.gameObject.AddComponent<Shadow>();
        s.effectColor = new Color(0, 0, 0, alpha);
        s.effectDistance = new Vector2(dist, -dist);
        return t;
    }

    // 작은 빛 조각이 사방으로 튀는 효과
    public static void Burst(Transform parent, Vector2 pos, Color c, int count = 14, float speed = 520f, float size = 22f)
    {
        for (int i = 0; i < count; i++)
        {
            float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float sp = speed * UnityEngine.Random.Range(0.45f, 1f);
            var im = Img(parent, "Spark", Glow, c, pos, Vector2.one * size * UnityEngine.Random.Range(0.8f, 1.8f));
            var p = im.gameObject.AddComponent<OnaipParticle>();
            p.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp;
            p.life = UnityEngine.Random.Range(0.35f, 0.65f);
            p.drag = 3f;
        }
    }

    // ---------- 오나이프 시선: 위쪽 꼭짓점에서 아래로 퍼지는 부채꼴 빛 ----------
    static Sprite fan;
    public static Sprite Fan
    {
        get
        {
            if (fan != null) return fan;
            const int S = 256;
            const float half = 32f * Mathf.Deg2Rad;
            fan = MakeSprite(Tex(S, S, (x, y) =>
            {
                float dx = x - S / 2f, dy = S - y;          // 꼭짓점 = 위 가운데
                float r = Mathf.Sqrt(dx * dx + dy * dy) / S;
                if (r > 1f || dy <= 0) return 0f;
                float ang = Mathf.Abs(Mathf.Atan2(dx, dy));
                float edge = Mathf.Clamp01((half - ang) / (6f * Mathf.Deg2Rad)); // 가장자리 부드럽게
                float fall = Mathf.Pow(1f - r, 0.7f);
                return edge * fall;
            }), 0);
            return fan;
        }
    }

    // ---------- 음악 기호 ----------
    public enum Sym { Quarter, Half, Whole, Rest }
    static readonly Sprite[] syms = new Sprite[4];
    public static Sprite Symbol(Sym s)
    {
        int i = (int)s;
        if (syms[i] != null) return syms[i];
        Func<float, float, float> f;
        switch (s)
        {
            case Sym.Quarter:
                f = (x, y) => Mathf.Max(Cov(Ell(x, y, 52, 44, 25, 17, 25)), Cov(Seg(x, y, 74, 50, 74, 180) - 3.5f));
                break;
            case Sym.Half:
                f = (x, y) => Mathf.Max(Mathf.Min(Cov(Ell(x, y, 52, 44, 25, 17, 25)), Cov(-Ell(x, y, 52, 44, 18, 8, 25))), Cov(Seg(x, y, 74, 50, 74, 180) - 3.5f));
                break;
            case Sym.Whole:
                f = (x, y) => Mathf.Min(Cov(Ell(x, y, 64, 96, 34, 22, 0)), Cov(-Ell(x, y, 64, 96, 13, 18, -35)));
                break;
            default:
                f = (x, y) =>
                {
                    float d = Seg(x, y, 58, 176, 82, 142) - 5f;
                    d = Mathf.Min(d, Seg(x, y, 82, 142, 58, 112) - 5f);
                    d = Mathf.Min(d, Seg(x, y, 58, 112, 84, 80) - 9f);
                    d = Mathf.Min(d, Seg(x, y, 84, 80, 60, 64) - 5f);
                    d = Mathf.Min(d, Seg(x, y, 60, 64, 72, 40) - 5f);
                    return Cov(d);
                };
                break;
        }
        syms[i] = MakeSprite(Tex(128, 192, f), 0);
        return syms[i];
    }

    // 4분음표 스프라이트에서 음표 머리 중심 (피벗용)
    public static readonly Vector2 NoteheadPivot = new Vector2(52f / 128f, 44f / 192f);

    // ---------- 과일 ----------
    public enum Fruit { Apple, Grape, Banana, Strawberry }
    static readonly Sprite[] fruits = new Sprite[4];
    public static Sprite FruitSprite(Fruit fr)
    {
        int i = (int)fr;
        if (fruits[i] != null) return fruits[i];
        Func<float, float, float> f;
        switch (fr)
        {
            case Fruit.Apple:
                f = (x, y) =>
                {
                    float d = Mathf.Min(Ell(x, y, 48, 56, 32, 38, 0), Ell(x, y, 80, 56, 32, 38, 0));
                    d = Mathf.Min(d, Seg(x, y, 64, 88, 70, 114) - 4f);
                    d = Mathf.Min(d, Ell(x, y, 86, 106, 16, 7, 25));
                    return Cov(d);
                };
                break;
            case Fruit.Grape:
                f = (x, y) =>
                {
                    float d = Circ(x, y, 64, 26, 16);
                    d = Mathf.Min(d, Circ(x, y, 46, 50, 17)); d = Mathf.Min(d, Circ(x, y, 82, 50, 17));
                    d = Mathf.Min(d, Circ(x, y, 30, 76, 17)); d = Mathf.Min(d, Circ(x, y, 64, 76, 17)); d = Mathf.Min(d, Circ(x, y, 98, 76, 17));
                    d = Mathf.Min(d, Seg(x, y, 64, 92, 68, 120) - 3.5f);
                    d = Mathf.Min(d, Ell(x, y, 84, 108, 14, 6, 20));
                    return Cov(d);
                };
                break;
            case Fruit.Banana:
                f = (px, py) =>
                {
                    // 45도 기울여 세운 바나나 + 살짝 휜 꼭지
                    const float tilt = -45f * Mathf.Deg2Rad;
                    float c = Mathf.Cos(tilt), sn = Mathf.Sin(tilt);
                    float x0 = px - 64f - 18f, y0 = py - 64f + 21.5f;   // 그림을 가운데로
                    float x = x0 * c + y0 * sn + 64f, y = -x0 * sn + y0 * c + 64f;
                    const float cx = 8f, cy = 64f, R = 50f, A = 62f * Mathf.Deg2Rad;
                    float dx = x - cx, dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy), ang = Mathf.Atan2(dy, dx);
                    float d = 1e9f;
                    if (Mathf.Abs(ang) <= A)
                    {
                        float u = ang / A;
                        float w = 2.5f + 13f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(u * Mathf.PI / 2f)), 0.9f);   // 가운데 통통, 끝은 가늘게
                        d = Mathf.Abs(r - R) - w;
                    }
                    float ex1 = cx + R * Mathf.Cos(A), ey1 = cy + R * Mathf.Sin(A);
                    float ex2 = cx + R * Mathf.Cos(-A), ey2 = cy + R * Mathf.Sin(-A);
                    d = Mathf.Min(d, Mathf.Sqrt((x - ex1) * (x - ex1) + (y - ey1) * (y - ey1)) - 2.5f);
                    d = Mathf.Min(d, Mathf.Sqrt((x - ex2) * (x - ex2) + (y - ey2) * (y - ey2)) - 2.5f);
                    float tx = -Mathf.Sin(A), ty = Mathf.Cos(A);
                    float mx = ex1 + tx * 7f, my = ey1 + ty * 7f;
                    d = Mathf.Min(d, Seg(x, y, ex1, ey1, mx, my) - 4.2f);
                    d = Mathf.Min(d, Seg(x, y, mx, my, mx + tx * 5f - ty * 2f, my + ty * 5f + tx * 2f) - 3.6f);
                    return Cov(d);
                };
                break;
            default:
                f = (x, y) =>
                {
                    float body = Ell(x, y, 64, 70, 42, 42, 0);
                    float ax = 64, ay = 10;
                    float lx = 18, ly = 96, rx = 110, ry = 96;
                    float lenL = Mathf.Sqrt((lx - ax) * (lx - ax) + (ly - ay) * (ly - ay));
                    float sl = -(((x - ax) * (ly - ay) - (y - ay) * (lx - ax)) / lenL);
                    float lenR = Mathf.Sqrt((rx - ax) * (rx - ax) + (ry - ay) * (ry - ay));
                    float sr = ((x - ax) * (ry - ay) - (y - ay) * (rx - ax)) / lenR;
                    float tri = Mathf.Max(Mathf.Max(sl, sr), y - 96);
                    float d = Mathf.Min(body, tri);
                    d = Mathf.Min(d, Ell(x, y, 50, 108, 16, 7, -20));
                    d = Mathf.Min(d, Ell(x, y, 78, 108, 16, 7, 20));
                    d = Mathf.Min(d, Seg(x, y, 64, 104, 64, 120) - 3f);
                    return Cov(d);
                };
                break;
        }
        fruits[i] = MakeSprite(Tex(128, 128, f), 0);
        return fruits[i];
    }

    // ---------- UI 빌더 ----------
    public static Canvas MakeCanvas(string name, int order, Transform parent = null)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (parent) go.transform.SetParent(parent, false);
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        var s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080);
        s.matchWidthOrHeight = 0.5f;
        return c;
    }

    public static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    public static RectTransform Node(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(string name, Transform parent)
    {
        var rt = Node(name, parent, Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static Image Img(Transform parent, string name, Sprite s, Color c, Vector2 pos, Vector2 size, bool raycast = false)
    {
        var rt = Node(name, parent, pos, size);
        var im = rt.gameObject.AddComponent<Image>();
        im.sprite = s;
        im.color = c;
        im.raycastTarget = raycast;
        if (s == rounded && rounded != null) im.type = Image.Type.Sliced;
        return im;
    }

    public static Text Label(Transform parent, string text, int size, Color c, Vector2 pos, Vector2 box,
        TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
    {
        var rt = Node("Label", parent, pos, box);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Font;
        t.text = text;
        t.fontSize = size;
        t.color = c;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    public static OnaipClickable Click(Component target)
    {
        var c = target.GetComponent<OnaipClickable>();
        if (!c) c = target.gameObject.AddComponent<OnaipClickable>();
        var g = target.GetComponent<Graphic>();
        if (g) g.raycastTarget = true;
        return c;
    }

    public static Image Bar(Transform parent, Vector2 pos, Vector2 size, Color back, Color fill, out Image fillImg)
    {
        var bg = Img(parent, "Bar", Rounded, back, pos, size);
        fillImg = Img(bg.transform, "Fill", White, fill, Vector2.zero, size - new Vector2(10, 10));
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillAmount = 0f;
        return bg;
    }
}
