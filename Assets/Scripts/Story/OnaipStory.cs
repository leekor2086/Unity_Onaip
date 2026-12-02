using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

// 오프닝 컷씬: 어릴 적 피아노 학원 (1인칭).
// 반짝반짝 작은 별 연주 → 연습 기록장 사과 1개 → 다시 연주 → [1개 / 3개] 선택
//   1개: 다시 연주하고 같은 선택지
//   3개: 사과 3개를 칠하는 순간 화면이 유리처럼 깨지며 꿈에서 깨어남 → 오나이프의 악보 세계(Main)
// 클릭 / Space / Enter = 대사 넘기기,  Esc = 컷씬 건너뛰기
public class OnaipStory : MonoBehaviour
{
    [Tooltip("컷씬이 끝나면 넘어갈 씬 (악장 선택)")] public string nextScene = "Select";
    [Tooltip("반짝반짝 작은 별 빠르기")] public float bpm = 116f;

    const string Twinkle = "C4:1 C4:1 G4:1 G4:1 | A4:1 A4:1 G4:2 | F4:1 F4:1 E4:1 E4:1 | D4:1 D4:1 C4:2";
    static readonly string[] Bass = { "C3", "C3", "F3", "C3", "F3", "C3", "G3", "C3" };   // 반 마디씩
    const int FruitCount = 10;
    const int KeyCount = 15;            // 흰 건반 C3 ~ C5
    const int FirstKeyDiatonic = 21;    // C3
    const float KeyW = 128f;

    static readonly Color WallCol = new Color(0.96f, 0.91f, 0.83f);
    static readonly Color Wood = new Color(0.34f, 0.19f, 0.11f);
    static readonly Color WoodDark = new Color(0.19f, 0.1f, 0.06f);
    static readonly Color Ivory = new Color(1f, 0.98f, 0.93f);
    static readonly Color KeyDown = new Color(0.82f, 0.79f, 0.72f);
    static readonly Color Skin = new Color(1f, 0.84f, 0.72f);
    static readonly Color SkinShade = new Color(0.93f, 0.72f, 0.6f);
    static readonly Color Accent = new Color(0.9f, 0.3f, 0.28f);
    static readonly Color AppleRed = new Color(0.9f, 0.18f, 0.2f);
    static readonly Color Brass = new Color(0.86f, 0.7f, 0.42f);
    static readonly Vector2 BookPos = new Vector2(520, 192);

    OnaipSynth synth;
    AudioSource sfx;
    AudioClip dialogueClip;
    RectTransform view, overlayRoot, shakeExtra;
    readonly Image[] whiteKeys = new Image[KeyCount];
    readonly float[] keyFlash = new float[KeyCount];
    OnaipStaff.Score score;
    int litNote = -1;
    readonly Image[] fruitBack = new Image[FruitCount];
    readonly Image[] fruitFill = new Image[FruitCount];
    int painted, totalPainted;
    Text brand, pageLabel;
    Image redTint, captionBox, fade;
    Text caption, nextMark, nameText;
    Image namePlate;

    // 말하는 사람 (이름표 색, 말할 때 통통 튀는 캐릭터)
    class Speaker
    {
        public string name;
        public Color color;
        public RectTransform rt;
        public Vector2 home;
        public float jump;
        public Face face;
    }
    static readonly Speaker Me = new Speaker { name = "나", color = new Color(0.32f, 0.45f, 0.78f) };
    readonly Speaker Onaip = new Speaker { name = "오나이프", color = new Color(0.16f, 0.13f, 0.2f) };
    static readonly Speaker Everyone = new Speaker { name = "모두", color = new Color(0.85f, 0.6f, 0.2f) };
    Speaker[] symbols;

    // 손: 0 왼손(베이스), 1 오른손(멜로디)
    readonly RectTransform[] hands = new RectTransform[2];
    readonly float[] handX = new float[2], handTarget = new float[2], press = new float[2];
    const float HandY = -470f;

    Vector2 camPos;
    float camScale = 1f, shakeT, shakeAmp;
    bool leaving, scoreLocked;
    Coroutine run;

    readonly List<(RectTransform rt, Vector2 vel, float spin, Graphic g)> floaters = new List<(RectTransform, Vector2, float, Graphic)>();

    void Awake()
    {
        OnaipUI.EnsureEventSystem();
        var cam = Camera.main;
        if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; }
        synth = OnaipSynth.I;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        dialogueClip = Resources.Load<AudioClip>("Audio/dialogue");
        Build();
    }

    void Start()
    {
        int part = OnaipProgress.StoryPart;
        OnaipProgress.StoryPart = 0;
        run = StartCoroutine(part == 1 ? RunAfterMovement1() : part == 2 ? RunAfterMovement2() : part == 3 ? RunAfterMovement3() : part == 4 ? RunEnding() : Run());
    }

    static float KeyX(int k) => -896f + k * KeyW;

    // ======================= 화면 만들기 =======================
    void Build()
    {
        var canvas = OnaipUI.MakeCanvas("StoryCanvas", 0, transform);
        view = OnaipUI.Stretch("View", canvas.transform);
        var v = view;

        // 벽과 조명
        OnaipUI.Img(v, "Wall", OnaipUI.White, WallCol, Vector2.zero, new Vector2(5000, 5000));
        OnaipUI.Img(v, "Lamp", OnaipUI.Glow, new Color(1f, 0.85f, 0.55f, 0.5f), new Vector2(-300, 640), new Vector2(1800, 700));

        // 업라이트 피아노 앞판
        OnaipUI.Img(v, "PianoBody", OnaipUI.White, Wood, new Vector2(0, 190), new Vector2(2800, 580));
        OnaipUI.Img(v, "PianoGloss", OnaipUI.GradTop, new Color(1, 1, 1, 0.1f), new Vector2(0, 380), new Vector2(2800, 200));
        OnaipUI.Img(v, "PianoTop", OnaipUI.White, WoodDark, new Vector2(0, 478), new Vector2(2800, 14));
        for (int i = 0; i < 9; i++)
            OnaipUI.Img(v, "Grain", OnaipUI.White, new Color(0, 0, 0, 0.05f), new Vector2(-1200 + i * 300, 190), new Vector2(3, 560));
        OnaipUI.Img(v, "Ledge", OnaipUI.White, WoodDark, new Vector2(0, -12), new Vector2(2800, 36));
        OnaipUI.Img(v, "LedgeShine", OnaipUI.White, new Color(1, 1, 1, 0.12f), new Vector2(0, 4), new Vector2(2800, 3));

        // 보면대 위 악보
        OnaipUI.Img(v, "SheetShadow", OnaipUI.Rounded, new Color(0, 0, 0, 0.3f), new Vector2(-306, 196), new Vector2(1070, 420));
        var sheet = OnaipUI.Img(v, "Sheet", OnaipUI.Rounded, Ivory, new Vector2(-320, 205), new Vector2(1060, 410)).transform;
        OnaipUI.Label(sheet, "반짝반짝 작은 별", 44, OnaipUI.Ink, new Vector2(0, 150), new Vector2(700, 60));
        OnaipUI.Label(sheet, "프랑스 민요", 22, OnaipUI.Soft, new Vector2(400, 112), new Vector2(200, 30), TextAnchor.MiddleRight);
        score = OnaipStaff.Draw(sheet, new Vector2(0, 0), 960, 20, Twinkle, OnaipUI.Ink);
        for (int i = 0; i < 5; i++)
            OnaipUI.Img(sheet, "EmptyLine", OnaipUI.White, new Color(0.13f, 0.12f, 0.16f, 0.25f), new Vector2(0, -140 + (i - 2) * 20), new Vector2(960, 2));

        BuildBook(v);

        // 건반 뚜껑 + 상표
        OnaipUI.Img(v, "KeySlip", OnaipUI.White, WoodDark, new Vector2(0, -125), new Vector2(2800, 52));
        brand = OnaipUI.Label(v, "Onaip", 28, Brass, new Vector2(0, -124), new Vector2(300, 40), TextAnchor.MiddleCenter, FontStyle.Italic);

        // 건반
        OnaipUI.Img(v, "KeyBed", OnaipUI.White, new Color(0.1f, 0.08f, 0.07f), new Vector2(0, -345), new Vector2(2800, 390));
        for (int k = 0; k < KeyCount; k++)
            whiteKeys[k] = OnaipUI.Img(v, "WhiteKey", OnaipUI.White, Ivory, new Vector2(KeyX(k), -345), new Vector2(KeyW - 5, 390));
        for (int k = 0; k < KeyCount - 1; k++)
        {
            int d = (FirstKeyDiatonic + k) % 7;     // 미(2)·시(6) 오른쪽엔 검은 건반 없음
            if (d == 2 || d == 6) continue;
            var bk = OnaipUI.Img(v, "BlackKey", OnaipUI.White, new Color(0.08f, 0.07f, 0.07f), new Vector2(KeyX(k) + KeyW / 2, -240), new Vector2(74, 180));
            OnaipUI.Img(bk.transform, "Shine", OnaipUI.White, new Color(1, 1, 1, 0.12f), new Vector2(0, -70), new Vector2(54, 26));
        }
        OnaipUI.Img(v, "KeyShadow", OnaipUI.GradTop, new Color(0, 0, 0, 0.35f), new Vector2(0, -175), new Vector2(2800, 60));

        // 두 손
        hands[0] = MakeHand(v, true);
        hands[1] = MakeHand(v, false);
        handX[0] = handTarget[0] = KeyX(0);
        handX[1] = handTarget[1] = KeyX(7);

        // 화면 위 레이어 (줌의 영향을 받지 않음)
        var oc = OnaipUI.MakeCanvas("StoryOverlay", 60, transform);
        overlayRoot = OnaipUI.Stretch("Overlay", oc.transform);
        OnaipUI.Img(overlayRoot, "Vignette", OnaipUI.Vignette, new Color(0, 0, 0, 0.4f), Vector2.zero, new Vector2(1920 * 1.2f, 1080 * 1.3f));
        redTint = OnaipUI.Img(overlayRoot, "RedTint", OnaipUI.Vignette, new Color(0.8f, 0f, 0f, 0f), Vector2.zero, new Vector2(1920 * 1.15f, 1080 * 1.25f));
        captionBox = OnaipUI.Img(overlayRoot, "CaptionBox", OnaipUI.Rounded, new Color(0.05f, 0.04f, 0.07f, 0.78f), new Vector2(0, 478), new Vector2(1440, 108));
        caption = OnaipUI.Label(captionBox.transform, "", 40, new Color(1f, 0.96f, 0.88f), new Vector2(0, 0), new Vector2(1320, 100));
        nextMark = OnaipUI.Label(captionBox.transform, "▼", 26, new Color(1f, 0.82f, 0.42f), new Vector2(675, -32), new Vector2(40, 40));
        nextMark.gameObject.AddComponent<OnaipBlink>().speed = 6f;
        namePlate = OnaipUI.Img(captionBox.transform, "NamePlate", OnaipUI.Rounded, Color.gray, new Vector2(-575, 66), new Vector2(230, 52));
        nameText = OnaipUI.Label(namePlate.transform, "", 30, Color.white, Vector2.zero, new Vector2(220, 50));
        namePlate.gameObject.SetActive(false);
        captionBox.gameObject.SetActive(false);
        OnaipUI.Label(overlayRoot, "Esc  건너뛰기", 24, new Color(1, 1, 1, 0.5f), new Vector2(780, -510), new Vector2(300, 36), TextAnchor.MiddleRight);

        var fc = OnaipUI.MakeCanvas("Fade", 100, transform);
        fade = OnaipUI.Img(fc.transform, "Fade", OnaipUI.White, Color.black, Vector2.zero, new Vector2(8000, 8000));
    }

    void BuildBook(Transform v)
    {
        OnaipUI.Img(v, "BookShadow", OnaipUI.Rounded, new Color(0, 0, 0, 0.3f), BookPos + new Vector2(14, -14), new Vector2(670, 440));
        var cover = OnaipUI.Img(v, "BookCover", OnaipUI.Rounded, new Color(0.3f, 0.55f, 0.42f), BookPos, new Vector2(670, 440));
        var page = OnaipUI.Img(cover.transform, "Page", OnaipUI.Rounded, new Color(1f, 0.99f, 0.95f), Vector2.zero, new Vector2(640, 412)).transform;
        for (int k = 0; k < 7; k++)
            OnaipUI.Img(page, "Rule", OnaipUI.White, new Color(0.3f, 0.5f, 0.8f, 0.1f), new Vector2(0, 160 - k * 55), new Vector2(620, 2));
        OnaipUI.Label(page, "연습 기록장", 40, OnaipUI.Ink, new Vector2(0, 165), new Vector2(400, 54));
        pageLabel = OnaipUI.Label(page, "곡: 반짝반짝 작은 별  ·  한 번 칠 때마다 사과 1개", 22, OnaipUI.Soft, new Vector2(0, 122), new Vector2(600, 34));
        var apple = OnaipUI.FruitSprite(OnaipUI.Fruit.Apple);
        for (int i = 0; i < FruitCount; i++)
        {
            var pos = new Vector2(-232 + (i % 5) * 116, i < 5 ? 38 : -86);
            fruitBack[i] = OnaipUI.Img(page, "Apple", apple, new Color(0.86f, 0.85f, 0.83f), pos, new Vector2(100, 100));
            OnaipUI.Img(fruitBack[i].transform, "Inner", apple, Color.white, Vector2.zero, new Vector2(88, 88));
            fruitFill[i] = OnaipUI.Img(fruitBack[i].transform, "Paint", apple, AppleRed, Vector2.zero, new Vector2(100, 100));
            fruitFill[i].type = Image.Type.Filled;
            fruitFill[i].fillMethod = Image.FillMethod.Vertical;
            fruitFill[i].fillOrigin = (int)Image.OriginVertical.Bottom;
            fruitFill[i].fillAmount = 0f;
        }
        OnaipUI.Label(page, "선생님 확인 (       )", 22, OnaipUI.Soft, new Vector2(90, -172), new Vector2(440, 34), TextAnchor.MiddleRight);
    }

    RectTransform MakeHand(Transform parent, bool left)
    {
        var h = OnaipUI.Node(left ? "LeftHand" : "RightHand", parent, new Vector2(0, HandY), new Vector2(320, 320));
        if (left) h.localScale = new Vector3(-1, 1, 1);
        OnaipUI.Img(h, "Shadow", OnaipUI.Glow, new Color(0, 0, 0, 0.3f), new Vector2(0, 40), new Vector2(320, 260));
        OnaipUI.Img(h, "Sleeve", OnaipUI.Rounded, new Color(0.42f, 0.55f, 0.86f), new Vector2(15, -235), new Vector2(280, 200));
        // 손가락: 엄지, 검지, 중지(건반 치는 손가락), 약지, 새끼
        Vector2[] pos = { new Vector2(-122, -50), new Vector2(-60, 50), new Vector2(0, 72), new Vector2(58, 52), new Vector2(108, 14) };
        Vector2[] size = { new Vector2(54, 120), new Vector2(48, 150), new Vector2(50, 176), new Vector2(48, 150), new Vector2(42, 112) };
        float[] rot = { 32, 4, 0, -4, -10 };
        for (int i = 0; i < 5; i++)
        {
            var f = OnaipUI.Img(h, "Finger", OnaipUI.Rounded, Skin, pos[i], size[i]);
            f.rectTransform.localRotation = Quaternion.Euler(0, 0, rot[i]);
            OnaipUI.Img(f.transform, "Knuckle", OnaipUI.Rounded, SkinShade, new Vector2(0, -size[i].y * 0.12f), new Vector2(size[i].x * 0.5f, 6));
            OnaipUI.Img(f.transform, "Nail", OnaipUI.Rounded, new Color(1f, 0.92f, 0.88f), new Vector2(0, size[i].y * 0.5f - 18), new Vector2(size[i].x * 0.6f, 24));
        }
        OnaipUI.Img(h, "Palm", OnaipUI.Circle, Skin, new Vector2(0, -88), new Vector2(250, 210));
        OnaipUI.Img(h, "PalmShade", OnaipUI.Glow, new Color(SkinShade.r, SkinShade.g, SkinShade.b, 0.6f), new Vector2(0, -150), new Vector2(220, 120));
        return h;
    }

    // ======================= 이야기 진행 =======================
    IEnumerator Run()
    {
        yield return FadeTo(0f, 1.4f);
        yield return Say("…오늘도 피아노 학원.");
        yield return Say("선생님 말씀: 한 번 칠 때마다, 기록장의 사과를 하나씩 칠할 것.");
        HideCaption();
        yield return PlayPiece();

        // 첫 번째·두 번째 사과는 그냥 1개씩
        yield return Cam(BookPos, 1.55f);
        yield return Paint(1, 0.7f);
        yield return Say("하나.");
        yield return Say("…아직 아홉 개나 남았네.");
        HideCaption();
        yield return Cam(Vector2.zero, 1f);
        yield return PlayPiece();

        yield return Cam(BookPos, 1.55f);
        yield return Paint(1, 0.7f);
        yield return Say("둘.");
        yield return Say("…이걸 언제 열 번이나 치지?");
        HideCaption();
        yield return Cam(Vector2.zero, 1f);
        yield return PlayPiece();

        // 세 번째 사과부터 [1개 / 3개] 선택지
        yield return Cam(BookPos, 1.55f);
        while (true)
        {
            int pick = 0;
            yield return Choice(v => pick = v);
            if (pick == 3) break;

            yield return Paint(1, 0.7f);
            if (painted >= FruitCount)
            {
                yield return Say("열! 다 칠했다…!");
                yield return Say("…선생님이 새 장을 펼쳐 주셨다.");
                yield return NewPage();
            }
            else
            {
                yield return Say(Count(painted) + ".");
                string extra = painted == 4 ? "…손가락이 아프다." : painted == 6 ? "아직도 네 개나 남았어…" : painted >= 7 ? "…몇 개쯤 더 칠해 버려도 모르지 않을까?" : null;
                if (extra != null) yield return Say(extra);
            }
            HideCaption();
            yield return Cam(Vector2.zero, 1f);
            yield return PlayPiece();
            yield return Cam(BookPos, 1.55f);
        }

        // ----- 사과 3개 -----
        yield return Paint(3, 0.28f);
        yield return Say("…헤헤. 아무도 못 봤겠지?");
        HideCaption();
        yield return Ominous();
        yield return Shatter();
        yield return AfterDream();
    }

    // 꿈이 깨진 뒤부터
    IEnumerator AfterDream()
    {
        // ----- 꿈에서 깨어남 (이제부터 대사 창은 화면 아래) -----
        captionBox.rectTransform.anchoredPosition = new Vector2(0, -430);
        yield return new WaitForSeconds(0.8f);
        yield return Say("……!!");
        yield return Say("꿈…이었나. 어릴 적 피아노 학원 꿈.");
        HideCaption();
        yield return RevealWorld();
        yield return Say("그런데 여긴… 우리 집이 아니잖아?", Me);
        HideCaption();
        yield return MeetOnaip();
        yield return MeetSymbols();
        yield return Leave();
    }

    // ----- 연주 -----
    IEnumerator PlayPiece()
    {
        float spb = 60f / bpm;
        double t0 = AudioSettings.dspTime + 0.4;
        var evs = new List<(double t, int hand, int key, int note)>();
        for (int i = 0; i < score.notes.Count; i++)
        {
            var n = score.notes[i];
            if (n.midi < 0) continue;
            double at = t0 + n.beat * spb;
            synth.Play(synth.Piano(n.midi, n.len * spb * 0.92f), at, 0.75f);
            evs.Add((at, 1, n.step + 30 - FirstKeyDiatonic, i));
        }
        for (int j = 0; j < Bass.Length; j++)
        {
            double at = t0 + j * 2 * spb;
            synth.Play(synth.Piano(OnaipStaff.Midi(Bass[j]), 2 * spb * 0.95f), at, 0.38f);
            evs.Add((at, 0, OnaipStaff.Diatonic(Bass[j]) - FirstKeyDiatonic, -1));
        }
        evs.Sort((a, b) => a.t.CompareTo(b.t));
        foreach (int hd in new[] { 0, 1 })
            foreach (var e in evs) if (e.hand == hd) { handTarget[hd] = KeyX(e.key); break; }

        double end = t0 + score.totalBeats * spb;
        int k = 0;
        while (AudioSettings.dspTime < end + 0.3)
        {
            double now = AudioSettings.dspTime;
            while (k < evs.Count && now >= evs[k].t)
            {
                var e = evs[k];
                if (e.key >= 0 && e.key < KeyCount) keyFlash[e.key] = 1f;
                press[e.hand] = 1f;
                if (e.note >= 0) litNote = e.note;
                k++;
                for (int j = k; j < evs.Count; j++)
                    if (evs[j].hand == e.hand) { handTarget[e.hand] = KeyX(evs[j].key); break; }
            }
            yield return null;
        }
        litNote = -1;
    }

    // ----- 사과 칠하기 -----
    IEnumerator Paint(int count, float per)
    {
        for (int c = 0; c < count && painted < FruitCount; c++)
        {
            var f = fruitFill[painted];
            synth.PlayNow(Pencil(per), 0.9f);
            float t = 0;
            while (t < per)
            {
                t += Time.deltaTime;
                f.fillAmount = Mathf.Clamp01(t / per);
                yield return null;
            }
            f.fillAmount = 1f;
            OnaipPop.Play(fruitBack[painted].transform, 0.25f, 0.85f);
            painted++;
            totalPainted++;
            yield return new WaitForSeconds(count > 1 ? 0.05f : 0.15f);
        }
    }

    // 화면 가장자리만 빨갛게 물드는 테두리
    static Sprite edgeGlow;
    static Sprite EdgeGlow
    {
        get
        {
            if (edgeGlow != null) return edgeGlow;
            edgeGlow = OnaipUI.MakeSprite(OnaipUI.Tex(256, 144, (x, y) =>
            {
                float dx = Mathf.Abs(x / 128f - 1f), dy = Mathf.Abs(y / 72f - 1f);
                float ex = Mathf.Clamp01((dx - 0.8f) / 0.2f), ey = Mathf.Clamp01((dy - 0.68f) / 0.32f);
                float e = Mathf.Max(ex, ey);
                return e * e;
            }), 0);
            return edgeGlow;
        }
    }

    // 아래를 가리키는 삼각형 화살표
    static Sprite downArrow;
    static Sprite DownArrow
    {
        get
        {
            if (downArrow != null) return downArrow;
            float la = Mathf.Sqrt(48f * 48f + 28f * 28f);
            downArrow = OnaipUI.MakeSprite(OnaipUI.Tex(64, 56, (x, y) =>
            {
                float top = y - 52f;
                float left = ((x - 4f) * -48f + (y - 52f) * -28f) / la;
                float right = ((x - 60f) * 48f + (y - 52f) * -28f) / la;
                return Mathf.Clamp01(0.5f - Mathf.Max(top, Mathf.Max(left, right)));
            }), 0);
            return downArrow;
        }
    }

    static string Count(int n)
    {
        string[] k = { "하나", "둘", "셋", "넷", "다섯", "여섯", "일곱", "여덟", "아홉", "열" };
        return n >= 1 && n <= k.Length ? k[n - 1] : n.ToString();
    }

    IEnumerator NewPage()
    {
        for (int i = 0; i < FruitCount; i++) fruitFill[i].fillAmount = 0f;
        painted = 0;
        pageLabel.text = "곡: 반짝반짝 작은 별  ·  (두 번째 장)";
        synth.PlayNow(Pencil(0.2f), 0.5f);
        yield return new WaitForSeconds(0.3f);
    }

    // ----- 선택지 -----
    IEnumerator Choice(Action<int> result)
    {
        HideCaption();
        var panel = OnaipUI.Stretch("Choice", overlayRoot);
        OnaipUI.Img(panel, "Dim", OnaipUI.White, new Color(0.03f, 0.02f, 0.05f, 0.95f), Vector2.zero, new Vector2(8000, 8000), true);
        var ask = OnaipUI.Img(panel, "AskBox", OnaipUI.Rounded, new Color(0.05f, 0.04f, 0.07f, 0.85f), new Vector2(0, 265), new Vector2(720, 100));
        OnaipUI.Label(ask.transform, "사과를 몇 개 칠할까?", 50, new Color(1f, 0.96f, 0.88f), Vector2.zero, new Vector2(700, 90));
        int sel = 0, picked = -1;
        var btn = new Image[2];
        int[] counts = { 1, 3 };
        // 「3개」는 처음엔 희미하다가, 사과를 칠할수록 또렷해진다 (세 번째 사과 = 희미, 일곱 개 이상 = 완전히 보임 + 화살표)
        float lure = Mathf.Clamp01((totalPainted - 2) / 5f);
        bool arrowOn = totalPainted >= 7;
        Image lureGlow = null;
        if (arrowOn)
            lureGlow = OnaipUI.Img(panel, "LureGlow", OnaipUI.Glow, new Color(1f, 0.4f, 0.3f, 0.7f), new Vector2(300, -10), new Vector2(900, 620));
        for (int i = 0; i < 2; i++)
        {
            var b = OnaipUI.Img(panel, "Option", OnaipUI.Rounded, Ivory, new Vector2(i == 0 ? -300 : 300, -10), new Vector2(480, 230), true);
            if (i == 1) b.gameObject.AddComponent<CanvasGroup>().alpha = Mathf.Lerp(0.18f, 1f, lure);
            for (int a = 0; a < counts[i]; a++)
                OnaipUI.Img(b.transform, "Apple", OnaipUI.FruitSprite(OnaipUI.Fruit.Apple), AppleRed,
                    new Vector2((a - (counts[i] - 1) * 0.5f) * 92, 34), new Vector2(84, 84));
            OnaipUI.Label(b.transform, $"{counts[i]}개 칠하기", 44, OnaipUI.Ink, new Vector2(0, -66), new Vector2(440, 60));
            int k = i;
            var c = OnaipUI.Click(b);
            c.onEnter = () => sel = k;
            if (k == 1) c.onExit = () => { if (sel == 1) sel = 0; };
            c.onDown = () => { sel = k; picked = k; };
            btn[i] = b;
            OnaipPop.Play(b.transform, 0.35f, 0.6f);
        }
        OnaipUI.Label(panel, "← →  선택     Enter  결정", 26, new Color(1, 1, 1, 0.6f), new Vector2(0, -175), new Vector2(800, 40));
        // 「3개」에 마우스를 올리면(또는 선택하면) 화면 테두리가 빨개지고 심장이 두근거린다
        var edge = OnaipUI.Img(panel, "DangerEdge", EdgeGlow, new Color(0.9f, 0f, 0.05f, 0f), Vector2.zero, new Vector2(1920, 1080));
        edge.transform.SetSiblingIndex(1);
        float heat = 0f, pulse = 0f, beatT = 0f;
        float beatInterval = Mathf.Lerp(0.9f, 0.55f, lure);   // 사과를 많이 칠했을수록 심장이 빨리 뛴다
        RectTransform arrow = null;
        if (arrowOn)
        {
            arrow = OnaipUI.Node("Arrow", panel, new Vector2(300, 165), new Vector2(110, 96));
            OnaipUI.Img(arrow, "Shadow", DownArrow, new Color(0, 0, 0, 0.4f), new Vector2(5, -6), new Vector2(110, 96));
            OnaipUI.Img(arrow, "Outline", DownArrow, Color.white, Vector2.zero, new Vector2(110, 96));
            OnaipUI.Img(arrow, "Fill", DownArrow, Accent, new Vector2(0, 5), new Vector2(84, 72));
            OnaipPop.Play(arrow, 0.4f, 0.3f);
        }
        float tt = 0;
        yield return null;
        while (picked < 0)
        {
            tt += Time.deltaTime;
            if (arrow) arrow.anchoredPosition = new Vector2(300, 165 + Mathf.Abs(Mathf.Sin(tt * 5f)) * 26f);
            if (lureGlow) lureGlow.color = new Color(1f, 0.4f, 0.3f, 0.55f + 0.3f * Mathf.Sin(tt * 4f));
            bool tense = sel == 1;
            heat = Mathf.MoveTowards(heat, tense ? 1f : 0f, Time.deltaTime * 3f);
            if (tense)
            {
                beatT -= Time.deltaTime;
                if (beatT <= 0f) { synth.PlayNow(Heartbeat, 1.2f); beatT = beatInterval; pulse = 1f; }
            }
            else beatT = 0f;
            pulse = Mathf.Max(0f, pulse - Time.deltaTime * 3.5f);
            edge.color = new Color(0.95f, 0f, 0.05f, heat * (0.7f + 0.3f * pulse));
            edge.transform.localScale = Vector3.one * (1f - 0.03f * pulse * heat);
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) sel = 0;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) sel = 1;
                if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) picked = sel;
            }
            for (int i = 0; i < 2; i++)
            {
                btn[i].color = i == sel ? Color.white : new Color(0.85f, 0.83f, 0.8f);
                float s = Mathf.Lerp(btn[i].transform.localScale.x, i == sel ? 1.07f : 0.96f, 1f - Mathf.Exp(-Time.deltaTime * 14f));
                if (!btn[i].GetComponent<OnaipPop>() || !btn[i].GetComponent<OnaipPop>().enabled) btn[i].transform.localScale = Vector3.one * s;
            }
            yield return null;
        }
        synth.PlayNow(synth.Piano(picked == 0 ? 72 : 78, 0.3f), 0.5f);
        Destroy(panel.gameObject);
        result(counts[picked]);
    }

    // ----- 불길한 순간 -----
    IEnumerator Ominous()
    {
        scoreLocked = true;
        yield return Cam(Vector2.zero, 1f, 0.9f);
        yield return new WaitForSeconds(0.3f);
        var clip = Resources.Load<AudioClip>("Audio/piano_E2_fermata");
        if (clip) sfx.PlayOneShot(clip, 1f);
        else synth.PlayChord(new[] { 28, 40, 47 }, 2.5f, 1f);
        Shake(0.5f, 10f);
        float t = 0;
        while (t < 1.6f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 1.2f);
            redTint.color = new Color(0.8f, 0f, 0f, k * 0.55f);
            brand.color = Color.Lerp(Brass, new Color(1f, 0.15f, 0.15f), k);
            brand.transform.localScale = Vector3.one * (1f + 0.3f * Mathf.Sin(k * Mathf.PI));
            for (int i = 0; i < score.notes.Count; i++) score.notes[i].Tint(Color.Lerp(OnaipUI.Ink, Accent, k));
            yield return null;
        }
        yield return Say("……어?");
        HideCaption();
        yield return new WaitForSeconds(0.2f);
    }

    // ----- 유리창 깨지는 연출 -----
    // Esc: 피아노 학원 꿈을 건너뛰고 꿈이 깨지는 순간으로
    bool dreamOver;
    IEnumerator SkipToBreak()
    {
        dreamOver = true;
        var choice = overlayRoot.Find("Choice");
        if (choice) Destroy(choice.gameObject);
        HideCaption();
        synth.StopAll();
        sfx.Stop();
        litNote = -1;
        scoreLocked = true;
        for (int i = 0; i < score.notes.Count; i++) score.notes[i].Tint(Accent);
        brand.color = new Color(1f, 0.15f, 0.15f);
        for (int i = 0; i < FruitCount; i++) fruitFill[i].fillAmount = i < Mathf.Max(painted, 5) ? 1f : 0f;
        camScale = 1.25f;
        camPos = -new Vector2(BookPos.x * 0.5f, BookPos.y * 0.5f) * 1.25f;
        fade.color = Color.clear;
        redTint.color = new Color(0.8f, 0f, 0f, 0.55f);
        var clip = Resources.Load<AudioClip>("Audio/piano_E2_fermata");
        if (clip) sfx.PlayOneShot(clip, 1f);
        yield return new WaitForSeconds(0.5f);
        yield return Shatter();
        yield return AfterDream();
    }

    IEnumerator Shatter()
    {
        dreamOver = true;
        HideCaption();
        yield return OnaipGlass.Shatter(this, 40, () =>
        {
            // 화면을 찍은 직후: 피아노 학원 장면을 치운다
            view.gameObject.SetActive(false);
            redTint.color = Color.clear;
        });
    }

    // ----- 악보 세계 -----
    RectTransform world;

    IEnumerator RevealWorld()
    {
        var wc = OnaipUI.MakeCanvas("ScoreWorld", 45, transform);
        world = OnaipUI.Stretch("World", wc.transform);
        shakeExtra = world;
        var bg = OnaipUI.Img(world, "Paper", OnaipUI.White, new Color(1, 1, 1, 0), Vector2.zero, new Vector2(8000, 8000));
        var lines = new List<Image>();
        var staffs = OnaipUI.Node("Staffs", world, Vector2.zero, new Vector2(2400, 1200));
        staffs.localRotation = Quaternion.Euler(0, 0, -8);
        foreach (float y in new[] { 330f, 30f, -270f })
            for (int i = 0; i < 5; i++)
                lines.Add(OnaipUI.Img(staffs, "WorldLine", OnaipUI.White, new Color(0.13f, 0.12f, 0.16f, 0), new Vector2(0, y + (i - 2) * 34), new Vector2(3000, 4)));

        var syms = new[] { OnaipUI.Sym.Quarter, OnaipUI.Sym.Half, OnaipUI.Sym.Whole, OnaipUI.Sym.Rest };
        var rnd = new System.Random(5);
        for (int i = 0; i < 18; i++)
        {
            var s = syms[rnd.Next(syms.Length)];
            float sz = 70f + (float)rnd.NextDouble() * 90f;
            var im = OnaipUI.Img(world, "Floater", OnaipUI.Symbol(s), new Color(0.13f, 0.12f, 0.16f, 0),
                new Vector2(-900 + (float)rnd.NextDouble() * 1800, -600 + (float)rnd.NextDouble() * 1100), new Vector2(sz * 0.67f, sz));
            im.rectTransform.localRotation = Quaternion.Euler(0, 0, (float)rnd.NextDouble() * 40f - 20f);
            floaters.Add((im.rectTransform, new Vector2(((float)rnd.NextDouble() - 0.5f) * 30f, 20f + (float)rnd.NextDouble() * 40f), ((float)rnd.NextDouble() - 0.5f) * 20f, im));
        }

        // 맑은 아르페지오와 함께 하얗게 밝아진다
        double at = AudioSettings.dspTime + 0.05;
        int[] arp = { 72, 76, 79, 84, 88, 91, 96 };
        for (int i = 0; i < arp.Length; i++) synth.Play(synth.Piano(arp[i], 1.6f), at + i * 0.11, 0.45f);
        float t = 0;
        while (t < 1.8f)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0, 1, t / 1.8f);
            bg.color = new Color(1, 1, 1, k);
            foreach (var l in lines) l.color = new Color(0.13f, 0.12f, 0.16f, k * 0.35f);
            foreach (var f in floaters) { var c = f.g.color; c.a = k * 0.3f; f.g.color = c; }
            yield return null;
        }
    }

    // ======================= 오나이프 등장 =======================
    RectTransform onaipRt;
    Image onaipArt;
    CanvasGroup onaipGroup;
    Image eyeGlowL, eyeGlowR;
    bool onaipAngry, onaipMoving;
    float onaipY = 70f, angerLevel;

    IEnumerator MeetOnaip()
    {
        yield return OnaipDescend();
        yield return Say("…드디어 깨어났느냐.", Onaip);
        yield return Say("누, 누구세요? …피아노가 말을 해?", Me);
        yield return Say("나는 오나이프. 이 악보 세계를 다스리는 피아노의 신이다.", Onaip);
        SetAngry(true);
        yield return Say("기억나느냐? 어린 시절, 곡을 한 번 치고 사과를 세 개나 칠했던 것을.", Onaip);
        yield return Say("그 괘씸한 과일 삥땅의 죗값으로, 너를 나의 악보 세계로 끌고 왔다!", Onaip);
        yield return Say("그, 그건 어릴 때 일이잖아요…!", Me);
        SetAngry(false);
        yield return Say("원래 세상으로 돌아가고 싶다면, 방법은 단 하나.", Onaip);
        yield return Say("이 세계의 음악 기호들과 함께, 곡 하나를 끝까지 연주해 내는 것이다.", Onaip);
        yield return Say("…지켜보고 있겠다.", Onaip);
        HideCaption();
        yield return OnaipAscend();
        yield return new WaitForSeconds(0.6f);
        yield return Say("…가 버렸다.", Me);
        HideCaption();
    }

    // 오나이프가 위에서 "쿵!" 하고 내려온다
    IEnumerator OnaipDescend(bool gentle = false)
    {
        onaipRt = OnaipUI.Node("Onaip", world, new Vector2(0, 1100), new Vector2(700, 820));
        onaipRt.localScale = Vector3.one * 0.72f;
        onaipGroup = onaipRt.gameObject.AddComponent<CanvasGroup>();
        OnaipUI.Img(onaipRt, "Aura", OnaipUI.Glow, new Color(1f, 0.82f, 0.42f, 0.55f), new Vector2(0, 80), new Vector2(1400, 1250));
        OnaipUI.Img(onaipRt, "Halo", OnaipUI.Ring, new Color(1f, 0.82f, 0.42f), new Vector2(0, 470), new Vector2(260, 70));
        OnaipUI.Img(onaipRt, "Shadow", OnaipUI.Glow, new Color(0, 0, 0, 0.45f), new Vector2(0, -430), new Vector2(820, 120));
        var front = Resources.Load<Sprite>("Onaip/onaip_front");
        if (front)
        {
            onaipArt = OnaipUI.Img(onaipRt, "Art", front, Color.white, Vector2.zero, new Vector2(700, 820));
            onaipArt.preserveAspect = true;
        }
        // 화가 나면 눈(페르마타)이 빨갛게 빛난다 — 본 게임과 같은 위치
        eyeGlowL = OnaipUI.Img(onaipRt, "EyeGlowL", OnaipUI.Glow, new Color(1f, 0.1f, 0.1f, 0f), new Vector2(-162, 113), new Vector2(200, 200));
        eyeGlowR = OnaipUI.Img(onaipRt, "EyeGlowR", OnaipUI.Glow, new Color(1f, 0.1f, 0.1f, 0f), new Vector2(166, 117), new Vector2(200, 200));
        Onaip.rt = onaipRt;

        onaipMoving = true;
        if (gentle) synth.PlayChord(new[] { 60, 64, 67, 72 }, 2.5f, 0.4f);   // 엔딩: 부드럽게 내려온다
        else synth.PlayChord(new[] { 36, 43, 48 }, 2.5f, 0.6f);
        float dur = gentle ? 2.2f : 1f;
        float t = 0;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            float e = gentle ? Mathf.SmoothStep(0, 1, k) : 1f - Mathf.Pow(1f - k, 3f);
            onaipRt.anchoredPosition = new Vector2(0, Mathf.Lerp(1100f, onaipY, e));
            yield return null;
        }
        onaipMoving = false;
        if (!gentle)
        {
            synth.PlayChord(new[] { 24, 31, 36, 43 }, 1.5f, 1f);
            Shake(0.45f, 22f);
        }
        yield return new WaitForSeconds(gentle ? 0.5f : 0.9f);
    }

    // 위로 떠오르며 사라진다
    IEnumerator OnaipAscend(bool quiet = false)
    {
        onaipMoving = true;
        onaipAngry = false;
        double at = AudioSettings.dspTime + 0.05;
        if (quiet)
        {
            // 아무 말 없이: 낮고 쓸쓸한 화음 하나
            int[] chord = { 45, 52, 57, 60, 64 };
            for (int i = 0; i < chord.Length; i++) synth.Play(synth.Piano(chord[i], 2.5f), at + i * 0.12, 0.35f);
        }
        else
        {
            int[] up = { 48, 55, 60, 67, 72, 79 };
            for (int i = 0; i < up.Length; i++) synth.Play(synth.Piano(up[i], 1.2f), at + i * 0.09, 0.5f);
        }
        float dur = quiet ? 2.2f : 1.3f;
        float t = 0, y0 = onaipRt.anchoredPosition.y;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            onaipRt.anchoredPosition = new Vector2(0, Mathf.Lerp(y0, 1200f, k * k));
            onaipGroup.alpha = 1f - k;
            yield return null;
        }
        Destroy(onaipRt.gameObject);
        onaipRt = null;
        redTint.color = Color.clear;
    }

    void SetAngry(bool on)
    {
        onaipAngry = on;
        if (!on) return;
        var clip = Resources.Load<AudioClip>("Audio/piano_E2_fermata");
        if (clip) sfx.PlayOneShot(clip, 0.9f);
        Shake(0.5f, 14f);
    }

    // ======================= 음악 기호 4명 =======================
    // 음악 기호 4명이 하나씩 "뽁" 하고 나타난다
    IEnumerator SpawnSymbols()
    {
        string[] names = { "변화표", "음표·쉼표", "빠르기말", "셈여림" };
        string[] glyphs = { "♯♭", null, "Allegro", "mf" };
        Color[] colors = { new Color(0.93f, 0.33f, 0.33f), new Color(0.62f, 0.42f, 0.9f), new Color(0.96f, 0.74f, 0.15f), new Color(0.97f, 0.45f, 0.6f) };
        float[] xs = SymbolX;
        symbols = new Speaker[4];
        for (int i = 0; i < 4; i++)
        {
            var face = BuildMascot(world, new Vector2(xs[i], -70), colors[i], glyphs[i]);
            var rt = face.root;
            OnaipUI.Label(rt, names[i], 46, Color.Lerp(colors[i], Color.black, 0.35f), new Vector2(0, -235), new Vector2(400, 60));
            rt.localScale = Vector3.one * 0.72f;
            OnaipPop.Play(rt, 0.4f, 0.2f);
            synth.PlayNow(synth.Pop, 0.8f);
            symbols[i] = new Speaker { name = names[i], color = colors[i], rt = rt, home = rt.anchoredPosition, face = face };
            yield return new WaitForSeconds(0.3f);
        }
        yield return new WaitForSeconds(0.4f);
    }

    // 기호들을 새 자리로 옮긴다
    IEnumerator MoveSymbols(float[] xs, float dur)
    {
        var from = new Vector2[symbols.Length];
        for (int i = 0; i < symbols.Length; i++) from[i] = symbols[i].home;
        float t = 0;
        while (t < dur)
        {
            t += Time.deltaTime;
            float e = Mathf.SmoothStep(0, 1, t / dur);
            for (int i = 0; i < symbols.Length; i++) symbols[i].home = Vector2.Lerp(from[i], new Vector2(xs[i], from[i].y), e);
            yield return null;
        }
    }

    // 다 같이 폴짝
    void Cheer(bool big = true)
    {
        synth.PlayChord(big ? new[] { 60, 64, 67, 72, 76 } : new[] { 67, 72, 76 }, 1.2f, big ? 0.7f : 0.45f);
        foreach (var sb in symbols)
        {
            sb.jump = 1f;
            if (big) OnaipUI.Burst(world, sb.home + new Vector2(0, 40), sb.color, 16, 600f, 26f);
        }
    }

    IEnumerator MeetSymbols()
    {
        symMood = Expr.Worried;     // 배가 고파서 시무룩
        yield return SpawnSymbols();
        Speaker key = symbols[0], note = symbols[1], tempo = symbols[2], dyn = symbols[3];
        yield return Say("저기… 괜찮아? 우리는 이 악보 세계의 음악 기호들이야.", key);
        synth.PlayNow(Growl, 1f);
        yield return Say("사실 우리… 너무 배고파.", note);
        yield return Say("오나이프 님이 ‘과일 삥땅 금지령’을 내린 뒤로, 과일이 거의 들어오지 않거든.", tempo);
        yield return Say("배가 고프니까 자기 역할도 깜빡깜빡 잊어버려서… 연주를 자꾸 망쳤어.", dyn);
        yield return Say("그러면 오나이프 님은 더 화가 나서, 과일을 더 꽁꽁 막아 버리고…", key);
        yield return Say("우린 더 배고파지고, 연주는 더 엉망이 되고…", note);
        yield return Say("이런 악순환이 계속되고 있어.", tempo);
        yield return Say("부탁이야… 우리를 도와줘!", dyn);
        yield return Say("…과일 칠하기라면 누구보다 자신 있지.", Me);
        yield return Say("좋아. 오나이프 몰래, 내가 직접 과일을 그려 줄게!", Me);
        symMood = Expr.Neutral;

        // 조언: 오나이프의 시선
        yield return Say("고마워! 그런데 꼭 조심해야 해.", key);
        yield return Say("오나이프 님은 보통 등을 돌린 채로 우리 연주를 들으시는데…", tempo);
        yield return Say("가끔씩 홱— 돌아서 우리 쪽을 쳐다보셔.", dyn);
        yield return Say("그때 과일 칠하는 걸 들키면… 오나이프 님이 엄청 화내실 거야!", note);
        yield return Say("그러면 오나이프가 쳐다볼 때는 기록장을 내려야 한다, 그거지?", Me);
        Cheer(false);
        yield return Say("맞아!", Everyone);
        yield return Say("좋아. 그럼 다 같이, 이 곡을 끝까지 연주해 보자!", Me);

        Cheer();
        yield return Say("와아—!", Everyone);
        HideCaption();
        yield return new WaitForSeconds(0.3f);
    }

    // ======================= 엔딩: 4악장을 마친 뒤 =======================
    IEnumerator RunEnding()
    {
        dreamOver = true;
        view.gameObject.SetActive(false);
        captionBox.rectTransform.anchoredPosition = new Vector2(0, -430);
        // (본 게임에서 화면이 유리처럼 깨진 직후: 검은 화면에서 시작)
        yield return new WaitForSeconds(0.6f);
        yield return Say("……");
        yield return Say("(쨍그랑— 무언가가 깨지는 소리와 함께, 폭풍이 그쳤다.)");
        HideCaption();
        fade.color = Color.clear;
        yield return RevealWorld();
        symMood = Expr.Neutral;
        yield return SpawnSymbols();
        Speaker key = symbols[0], note = symbols[1], tempo = symbols[2], dyn = symbols[3];
        yield return Say("…비가, 그쳤어.", note);
        HideCaption();

        // 오나이프가 조용히 내려온다
        yield return MoveSymbols(new[] { -780f, -520f, 520f, 780f }, 0.7f);
        yield return OnaipDescend(true);

        // 오나이프의 참회
        yield return Say("……훌륭한 연주였다.", Onaip);
        yield return Say("4악장 같은 건 처음부터 없었다. 너희를 붙잡아 두려던… 내 고집이 만든 악장이었지.", Onaip);
        yield return Say("과일 삥땅을 막겠다며 금지령을 내리고, 화를 내고, 방해하고…", Onaip);
        yield return Say("음악을 지키겠다던 내가, 정작 음악을 가장 망치고 있었구나.", Onaip);
        yield return Say("…미안하다. 모두에게.", Onaip);
        symMood = Expr.Surprised;
        yield return Say("오나이프 님…!", key);

        // 음악 기호들의 반성
        symMood = Expr.Sad;
        yield return Say("아니에요. 저희도 잘못했어요.", note);
        yield return Say("과일을 몰래 받아먹으면서, 정작 자기 역할은 게을리했으니까요.", tempo);
        yield return Say("배고프다는 건 핑계였어요. 저희가 나태했던 거예요.", dyn);
        yield return Say("죄송해요, 오나이프 님.", key);

        // 주인공의 사과
        yield return Say("저도요. 어릴 때 과일을 삥땅칠 게 아니라, 정정당당하게 피아노 연습을 했어야 했어요.", Me);
        yield return Say("…정말 죄송합니다.", Me);

        // 쌓인 감정을 푼다
        yield return Say("……", Onaip);
        yield return Say("흠. 다들 사과만 하고 있으니, 이거 원.", Onaip);
        yield return Say("그럼 이걸로 서로 비긴 걸로 하지.", Onaip);
        symMood = Expr.Neutral;
        Cheer(false);
        yield return Say("하하하!", Everyone);
        yield return Say("예전처럼… 다시 함께 연주해 볼까.", Onaip);
        Cheer();
        yield return Say("네!", Everyone);

        // 작별
        yield return Say("그리고 너. 이제 돌아갈 시간이다.", Onaip);
        yield return Say("…네.", Me);
        yield return Say("가끔은 우리 생각도 해 줘!", key);
        yield return Say("연습은 꼬박꼬박 하고!", tempo);
        yield return Say("이번엔 진짜로, 한 번 치면 과일 하나씩만 칠하기야!", dyn);
        yield return Say("또 만나!", note);
        yield return Say("정정당당한 연주, 기대하고 있겠다.", Onaip);
        yield return Say("다들 고마웠어. …안녕!", Me);
        Cheer();
        yield return Say("잘 가—!", Everyone);
        HideCaption();

        // 하얗게 밝아지며 원래 세계로
        double at = AudioSettings.dspTime + 0.05;
        int[] arp = { 60, 64, 67, 72, 76, 79, 84, 88 };
        for (int i = 0; i < arp.Length; i++) synth.Play(synth.Piano(arp[i], 2f), at + i * 0.13, 0.45f);
        var whiteC = OnaipUI.MakeCanvas("WhiteOut", 90, transform);
        var white = OnaipUI.Img(whiteC.transform, "White", OnaipUI.White, new Color(1, 1, 1, 0), Vector2.zero, new Vector2(8000, 8000));
        float t = 0;
        while (t < 2.2f) { t += Time.deltaTime; white.color = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, t / 2.2f)); yield return null; }

        // 다시, 피아노 앞 (오프닝과 짝)
        world.parent.gameObject.SetActive(false);
        symbols = null;
        view.gameObject.SetActive(true);
        camPos = Vector2.zero; camScale = 1f;
        scoreLocked = false; litNote = -1;
        brand.color = Brass; brand.transform.localScale = Vector3.one;
        redTint.color = Color.clear;
        for (int i = 0; i < FruitCount; i++) fruitFill[i].fillAmount = 0f;
        painted = 0;
        captionBox.rectTransform.anchoredPosition = new Vector2(0, 478);
        t = 0;
        while (t < 1.6f) { t += Time.deltaTime; white.color = new Color(1, 1, 1, 1f - Mathf.SmoothStep(0, 1, t / 1.6f)); yield return null; }
        Destroy(whiteC.gameObject);
        yield return Say("…눈을 떠 보니, 다시 피아노 앞이었다.");
        yield return Say("꿈이었을까? …아니, 손끝에 아직 그 곡이 남아 있다.");
        HideCaption();
        yield return PlayPiece();
        yield return Cam(BookPos, 1.55f);
        yield return Paint(1, 0.8f);
        yield return Say("한 번 치고, 사과 하나.");
        yield return Say("이번엔 정정당당하게.");
        HideCaption();
        yield return Cam(Vector2.zero, 1f, 1.2f);

        // 끝
        yield return EndCard();
    }

    IEnumerator EndCard()
    {
        var ec = OnaipUI.MakeCanvas("EndCard", 95, transform);
        var bg = OnaipUI.Img(ec.transform, "Paper", OnaipUI.White, new Color(1, 1, 1, 0), Vector2.zero, new Vector2(8000, 8000), true);
        var group = ec.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        bg.color = Color.white;
        for (int i = 0; i < 5; i++)
            OnaipUI.Img(ec.transform, "Line", OnaipUI.White, new Color(0.5f, 0.58f, 0.74f, 0.2f), new Vector2(0, 170 + (i - 2) * 13), new Vector2(1500, 2));
        OnaipUI.Label(ec.transform, "오나이프의 악보 세계", 100, OnaipUI.Ink, new Vector2(0, 170), new Vector2(1600, 130));
        OnaipUI.Label(ec.transform, "— 끝 —", 52, OnaipUI.Soft, new Vector2(0, 30), new Vector2(800, 70));
        OnaipUI.Label(ec.transform, "플레이해 주셔서 감사합니다", 36, OnaipUI.Soft, new Vector2(0, -60), new Vector2(1000, 50));
        var hint = OnaipUI.Label(ec.transform, "클릭해서 타이틀로", 32, new Color(0.68f, 0.66f, 0.66f), new Vector2(0, -330), new Vector2(800, 50));
        hint.gameObject.AddComponent<OnaipBlink>();
        synth.PlayChord(new[] { 48, 55, 60, 64, 67, 72 }, 3f, 0.5f);
        float t = 0;
        while (t < 1.5f) { t += Time.deltaTime; group.alpha = Mathf.Clamp01(t / 1.5f); yield return null; }
        yield return new WaitForSeconds(0.5f);
        while (!Pressed()) yield return null;
        nextScene = "Title";
        yield return Leave();
    }

    // ======================= 3악장을 마친 뒤 =======================
    IEnumerator RunAfterMovement3()
    {
        dreamOver = true;
        view.gameObject.SetActive(false);
        captionBox.rectTransform.anchoredPosition = new Vector2(0, -430);
        fade.color = Color.clear;
        yield return RevealWorld();
        symMood = Expr.Neutral;
        yield return SpawnSymbols();
        Speaker key = symbols[0], note = symbols[1], tempo = symbols[2], dyn = symbols[3];

        // 1. 모든 악장을 끝냈다!
        Cheer();
        yield return Say("끝났다…! 3악장까지 전부 연주했어!", note);
        yield return Say("1악장, 2악장, 3악장… 진짜로 다 해냈어!", tempo);
        yield return Say("이제 넌 원래 세상으로 돌아갈 수 있어!", dyn);
        yield return Say("다들 고마워. 너희 덕분이야!", Me);
        yield return Say("무슨 소리야, 네가 과일을 그려 준 덕분이지!", key);
        Cheer();
        yield return Say("와아—!", Everyone);
        HideCaption();

        // 2. 오나이프가 와서 고민하더니…
        yield return new WaitForSeconds(0.4f);
        symMood = Expr.Surprised;
        synth.PlayNow(synth.Alert, 0.6f);
        yield return MoveSymbols(new[] { -780f, -520f, 520f, 780f }, 0.6f);
        yield return OnaipDescend();
        yield return Say("……", Onaip);
        var side = Resources.Load<Sprite>("Onaip/onaip_side");
        var front = Resources.Load<Sprite>("Onaip/onaip_front");
        var back = Resources.Load<Sprite>("Onaip/onaip_back");
        if (side && onaipArt) onaipArt.sprite = side;      // 고개를 돌려 고민
        HideCaption();
        yield return new WaitForSeconds(1.2f);
        yield return Say("……", Onaip);
        if (front && onaipArt) onaipArt.sprite = front;
        yield return Say("…아니. 아직 모든 악장이 끝난 게 아니다.", Onaip);

        // 3. 음악 기호들의 반발, 무시하는 오나이프
        yield return Say("네?! 무슨 말씀이세요?", key);
        yield return Say("오나이프 소나타 제1번은 3악장까지잖아요!", tempo);
        yield return Say("우리가 제일 잘 알아요. 4악장 같은 건 없어요!", dyn);
        SetAngry(true);
        yield return Say("조용히 해라.", Onaip);
        yield return Say("4악장을 연주해라. 그게 끝나야 돌아갈 수 있다.", Onaip);
        SetAngry(false);

        // 4. 중얼거리고, 떠난다
        if (side && onaipArt) onaipArt.sprite = side;
        yield return Say("(…저 녀석의 방식으로 제대로 된 연주가 되어 버린다면…)", Onaip);
        yield return Say("(내가 지금까지 해 온 일은… 어떻게 되는 거지.)", Onaip);
        yield return Say("…네? 방금 뭐라고—", Me);
        if (front && onaipArt) onaipArt.sprite = front;
        yield return Say("……", Onaip);
        yield return Say("…연주를 기다리겠다.", Onaip);
        HideCaption();
        if (back && onaipArt) onaipArt.sprite = back;
        yield return new WaitForSeconds(0.6f);
        yield return OnaipAscend(true);

        // 5. 마지막 부탁
        symMood = Expr.Sad;
        yield return MoveSymbols(SymbolX, 0.8f);
        yield return new WaitForSeconds(0.4f);
        yield return Say("…4악장이라니. 그런 악장은 처음부터 없었는데.", note);
        yield return Say("부탁이야. 마지막으로 한 번만 더 우리를 도와줘.", key);
        yield return Say("오나이프 님이 저렇게 되신 데에는… 우리 잘못이 커.", dyn);
        yield return Say("배고프다는 핑계로 연주를 망치기만 했으니까…", tempo);

        // 6. 주인공의 결심
        yield return Say("…아니야. 처음에 내가 과일을 삥땅치지만 않았어도, 이런 일은 없었을 거야.", Me);
        yield return Say("그러니까 이건 내 책임이야. 내가 끝까지 책임질게.", Me);
        symMood = Expr.Neutral;
        yield return Say("마지막 4악장, 같이 준비하자!", Me);
        Cheer(false);
        yield return Say("응!", Everyone);
        HideCaption();
        yield return Leave();
    }

    // ======================= 2악장을 마친 뒤 =======================
    IEnumerator RunAfterMovement2()
    {
        dreamOver = true;
        view.gameObject.SetActive(false);
        captionBox.rectTransform.anchoredPosition = new Vector2(0, -430);
        fade.color = Color.clear;
        yield return RevealWorld();
        symMood = Expr.Neutral;
        yield return SpawnSymbols();
        Speaker key = symbols[0], note = symbols[1], tempo = symbols[2], dyn = symbols[3];

        // 1. 다 같이 기뻐함
        Cheer();
        yield return Say("해냈다! 2악장도 끝까지 연주했어!", note);
        yield return Say("이제 한 악장만 남았어!", dyn);
        yield return Say("조금만 더 하면, 너도 원래 세상으로 돌아갈 수 있겠다!", tempo);
        yield return Say("우리 정말 최고의 팀이야!", key);
        Cheer();
        yield return Say("와아—!", Everyone);
        HideCaption();

        // 2. 위화감
        yield return new WaitForSeconds(0.6f);
        yield return Say("(…그런데, 뭔가 이상하다.)", Me);
        yield return Say("(오나이프는 내가 몰래 과일을 칠하고 있다는 걸 분명히 알고 있어.)", Me);
        yield return Say("(마음만 먹으면 연주를 당장 멈춰 버릴 수도 있을 텐데…)", Me);
        yield return Say("(왜 매번, 내가 충분히 대처할 수 있을 만큼만 방해하는 걸까?)", Me);
        HideCaption();

        // 3. 오나이프 등장
        symMood = Expr.Surprised;
        synth.PlayNow(synth.Alert, 0.6f);
        yield return MoveSymbols(new[] { -780f, -520f, 520f, 780f }, 0.6f);
        yield return OnaipDescend();
        yield return Say("…2악장까지 왔군.", Onaip);
        yield return Say("마지막 악장도 과연 잘 해낼 수 있을지, 지켜보겠다.", Onaip);
        HideCaption();

        // 4. 떠나려는 오나이프를 붙잡는다
        var back = Resources.Load<Sprite>("Onaip/onaip_back");
        if (back && onaipArt) onaipArt.sprite = back;     // 등을 돌린다
        yield return new WaitForSeconds(0.5f);
        Shake(0.2f, 8f);
        yield return Say("잠깐만요!", Me);
        var front = Resources.Load<Sprite>("Onaip/onaip_front");
        if (front && onaipArt) onaipArt.sprite = front;   // 멈춰 서서 돌아본다
        yield return Say("알고 있잖아요. 제가 몰래 과일을 칠하고 있다는 거.", Me);
        yield return Say("그런데 왜… 제가 대처할 수 있을 만큼만 방해하는 거예요?", Me);

        // 5. 대답 없이 떠난다
        yield return Say("……", Onaip);
        HideCaption();
        if (back && onaipArt) onaipArt.sprite = back;
        yield return new WaitForSeconds(0.8f);
        yield return OnaipAscend(true);

        // 6. 시무룩해진 기호들
        symMood = Expr.Sad;
        yield return MoveSymbols(SymbolX, 0.8f);
        yield return new WaitForSeconds(0.4f);
        yield return Say("…아무 말도 없이 가 버렸어.", Me);
        yield return Say("오나이프 님은… 원래 이렇게까지 야박한 신이 아니셨어.", key);
        yield return Say("예전엔 우리 연주를 들으면서 같이 흥얼거리기도 하셨는데.", tempo);
        yield return Say("언제부터 저렇게 되신 걸까…", dyn);
        yield return Say("…조금 슬프다.", note);
        yield return Say("……", Me);

        // 7. 그래도 힘을 내서 3악장으로
        yield return Say("그래도, 여기서 멈출 순 없지.", Me);
        yield return Say("마지막 3악장, 끝까지 해 보자. 그러면 뭔가 알게 될지도 몰라.", Me);
        symMood = Expr.Neutral;
        yield return Say("…응. 그래, 힘내자!", key);
        Cheer(false);
        yield return Say("가자, 3악장!", Everyone);
        HideCaption();
        yield return Leave();
    }

    // ======================= 1악장을 마친 뒤 =======================
    IEnumerator RunAfterMovement1()
    {
        dreamOver = true;
        view.gameObject.SetActive(false);
        captionBox.rectTransform.anchoredPosition = new Vector2(0, -430);
        fade.color = Color.clear;
        yield return RevealWorld();
        symMood = Expr.Neutral;
        yield return SpawnSymbols();
        Speaker key = symbols[0], note = symbols[1], tempo = symbols[2], dyn = symbols[3];
        Cheer();
        yield return Say("해냈다! 1악장, 끝까지 연주했어!", note);
        yield return Say("과일 덕분에 배도 든든하고, 내 빠르기도 안 까먹었어!", tempo);
        yield return Say("정말 고마워. 다들 수고 많았어!", dyn);
        yield return Say("너희도 수고했어! 생각보다 할 만하던데?", Me);
        yield return Say("헤헤, 우리 꽤 좋은 팀인걸?", key);
        Cheer();
        yield return Say("와아—!", Everyone);
        HideCaption();

        // 오나이프 등장: 기호들이 양옆으로 비켜선다
        yield return new WaitForSeconds(0.4f);
        symMood = Expr.Surprised;   // 오나이프다…!
        synth.PlayNow(synth.Alert, 0.6f);
        yield return MoveSymbols(new[] { -780f, -520f, 520f, 780f }, 0.6f);
        yield return OnaipDescend();
        yield return Say("…흥. 1악장 하나 끝냈다고 들뜨기는.", Onaip);
        yield return Say("아직 남은 악장이 많다. 앞으로도 계속 지켜보겠다.", Onaip);
        SetAngry(true);
        yield return Say("그리고… 네 속임수를 내가 모를 거라고는 생각하지 마라.", Onaip);
        yield return Say("(…뜨끔.)", Me);
        SetAngry(false);
        HideCaption();
        yield return OnaipAscend();

        // 오나이프가 떠나면 원래 자리로
        symMood = Expr.Worried;
        yield return MoveSymbols(SymbolX, 0.7f);
        yield return new WaitForSeconds(0.2f);
        yield return Say("…휴, 무서웠다.", key);
        symMood = Expr.Neutral;
        yield return Say("다음 악장도 들키지 않게, 조심해서 가 보자.", Me);
        Cheer(false);
        yield return Say("응!", Everyone);
        HideCaption();
        yield return Leave();
    }

    // ======================= 음악 기호 얼굴 =======================
    enum Expr { Neutral, Worried, Happy, Surprised, Sad }

    class Face
    {
        public RectTransform root;
        public Image mouth, smile, frown;
    }

    // 본 게임 구역 마스코트와 똑같은 모습. 표정은 입만 바뀐다.
    static Face BuildMascot(Transform parent, Vector2 pos, Color color, string glyph)
    {
        var m = OnaipUI.Node("Mascot", parent, pos, new Vector2(340, 340));
        var f = new Face { root = m };
        OnaipUI.Img(m, "Shadow", OnaipUI.Glow, new Color(0, 0, 0, 0.35f), new Vector2(0, -190), new Vector2(360, 90));
        OnaipUI.Img(m, "Body", OnaipUI.Circle, color, Vector2.zero, new Vector2(320, 320));
        OnaipUI.Img(m, "Shine", OnaipUI.Glow, new Color(1, 1, 1, 0.35f), new Vector2(-70, 80), new Vector2(160, 120));
        if (glyph != null)
            OnaipUI.Shadowed(OnaipUI.Label(m, glyph, glyph.Length > 3 ? 64 : 120, Color.white, new Vector2(0, -50), new Vector2(320, 150), TextAnchor.MiddleCenter, FontStyle.Italic), 3f, 0.3f);
        else
        {
            OnaipUI.Img(m, "Quarter", OnaipUI.Symbol(OnaipUI.Sym.Quarter), Color.white, new Vector2(-40, -50), new Vector2(70, 105));
            OnaipUI.Img(m, "Rest", OnaipUI.Symbol(OnaipUI.Sym.Rest), Color.white, new Vector2(40, -50), new Vector2(70, 105));
        }
        foreach (float ex in new[] { -55f, 55f })
        {
            var eye = OnaipUI.Img(m, "Eye", OnaipUI.Circle, Color.white, new Vector2(ex, 70), new Vector2(64, 70));
            OnaipUI.Img(eye.transform, "Pupil", OnaipUI.Circle, OnaipUI.Ink, new Vector2(0, -6), new Vector2(30, 34));
        }
        f.mouth = OnaipUI.Img(m, "Mouth", OnaipUI.Rounded, OnaipUI.Ink, new Vector2(0, 18), new Vector2(46, 12));
        f.smile = OnaipUI.Img(m, "Smile", DownArc, OnaipUI.Ink, new Vector2(0, 10), new Vector2(74, 47));
        f.smile.enabled = false;
        f.frown = OnaipUI.Img(m, "Frown", FrownArc, OnaipUI.Ink, new Vector2(0, 12), new Vector2(50, 26));
        f.frown.enabled = false;
        return f;
    }

    static Sprite downArc, frownArc;
    // ∩ 모양 (시무룩한 입)
    static Sprite FrownArc
    {
        get
        {
            if (frownArc == null)
                frownArc = OnaipUI.MakeSprite(OnaipUI.Tex(64, 34, (x, y) =>
                {
                    if (y < 4f) return 0f;
                    float d = Mathf.Sqrt((x - 32f) * (x - 32f) + (y - 4f) * (y - 4f));
                    return Mathf.Clamp01(0.5f - (Mathf.Abs(d - 24f) - 4f));
                }), 0);
            return frownArc;
        }
    }
    // ‿ 모양 (웃는 입)
    static Sprite DownArc
    {
        get
        {
            if (downArc == null)
                downArc = OnaipUI.MakeSprite(OnaipUI.Tex(64, 40, (x, y) =>
                {
                    // 위는 평평하고 아래는 둥근, 활짝 벌린 웃는 입 (D를 눕힌 모양)
                    float d = Mathf.Sqrt((x - 32f) * (x - 32f) + (y - 36f) * (y - 36f)) - 29f;
                    d = Mathf.Max(d, y - 36f);
                    return Mathf.Clamp01(0.5f - d);
                }), 0);
            return downArc;
        }
    }

    Expr symMood = Expr.Worried;   // 지금 장면에서 기호들의 기본 표정
    Speaker talker;                // 지금 말하는 사람
    static readonly float[] SymbolX = { -600f, -200f, 200f, 600f };

    // 매 프레임 입 모양만 바꾼다
    //  기본 = 본 게임의 납작한 입 / 다 같이 점프·환호 = 웃는 입 / 놀람 = 본 게임에서 배고플 때의 동그랗게 벌린 입
    //  말하는 중이면 동그랗게 열렸다 닫혔다 반복
    void DrawFace(Speaker sb, int index, float t)
    {
        var f = sb.face;
        if (f == null) return;
        Expr e = (sb.jump > 0f || talker == Everyone) ? Expr.Happy : symMood;
        bool open = talker == sb && Mathf.Repeat(t, 0.24f) < 0.12f;
        f.frown.enabled = !open && e == Expr.Sad;
        if (f.frown.enabled)
        {
            f.smile.enabled = false;
            f.mouth.enabled = false;
        }
        else if (open || e == Expr.Surprised)
        {
            f.smile.enabled = false;
            f.mouth.enabled = true;
            f.mouth.rectTransform.sizeDelta = new Vector2(40, 40);
        }
        else if (e == Expr.Happy)
        {
            f.smile.enabled = true;
            f.mouth.enabled = false;
        }
        else
        {
            f.smile.enabled = false;
            f.mouth.enabled = true;
            f.mouth.rectTransform.sizeDelta = new Vector2(46, 12);
        }
    }

    // 꼬르륵
    float[] growl;
    float[] Growl
    {
        get
        {
            if (growl != null) return growl;
            int sr = synth.SampleRate, L = (int)(0.9f * sr);
            growl = new float[L];
            var rnd = new System.Random(4);
            float ph = 0, lp = 0;
            for (int i = 0; i < L; i++)
            {
                float t = i / (float)sr;
                float f = 85f + 35f * Mathf.Sin(2 * Mathf.PI * 7f * t) + 20f * Mathf.Sin(2 * Mathf.PI * 2.3f * t);
                ph += 2 * Mathf.PI * f / sr;
                lp += ((float)(rnd.NextDouble() * 2 - 1) - lp) * 0.05f;
                float env = Mathf.Clamp01(t * 8f) * Mathf.Clamp01((0.9f - t) * 4f) * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 5f * t));
                growl[i] = (Mathf.Sin(ph) * 0.7f + lp * 2.5f) * env * 0.8f;
            }
            return growl;
        }
    }

    IEnumerator Leave()
    {
        if (leaving) yield break;
        leaving = true;
        synth.FadeOut(1f);
        float v0 = sfx.volume;
        float from = fade.color.a, t = 0;
        while (t < 1.1f)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / 1f);
            fade.color = new Color(0, 0, 0, Mathf.Lerp(from, 1f, k));
            sfx.volume = v0 * (1f - k);
            yield return null;
        }
        SceneManager.LoadScene(nextScene);
    }

    // ======================= 도우미 =======================
    IEnumerator Say(string text, Speaker who = null)
    {
        captionBox.gameObject.SetActive(true);
        talker = who;
        namePlate.gameObject.SetActive(who != null);
        if (who != null)
        {
            namePlate.color = Color.Lerp(who.color, Color.black, 0.15f);
            nameText.text = who.name;
            if (who.rt) OnaipPop.Play(who.rt, 0.3f, 0.9f);
            if (who == Everyone && symbols != null) foreach (var sb in symbols) if (sb != null) OnaipPop.Play(sb.rt, 0.3f, 0.9f);
        }
        nextMark.enabled = false;
        caption.text = "";
        if (dialogueClip && !leaving) sfx.PlayOneShot(dialogueClip, 0.8f);
        yield return null;
        float t = 0;
        int shown = 0;
        while (shown < text.Length)
        {
            if (Pressed()) shown = text.Length;
            else { t += Time.deltaTime; shown = Mathf.Min(text.Length, (int)(t / 0.045f)); }
            caption.text = text.Substring(0, shown);
            yield return null;
        }
        nextMark.enabled = true;
        // 글자가 다 나오면 입을 다문다 (모두 함께 하는 환호는 웃는 입 유지)
        talker = who == Everyone ? Everyone : null;
        while (!Pressed()) yield return null;
        talker = null;
        nextMark.enabled = false;
    }

    void HideCaption() => captionBox.gameObject.SetActive(false);

    static bool Pressed()
    {
        var kb = Keyboard.current;
        var m = Mouse.current;
        return (m != null && m.leftButton.wasPressedThisFrame) ||
               (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame));
    }

    IEnumerator FadeTo(float target, float dur)
    {
        float from = fade.color.a, t = 0;
        while (t < dur)
        {
            t += Time.deltaTime;
            fade.color = new Color(0, 0, 0, Mathf.Lerp(from, target, t / dur));
            yield return null;
        }
        fade.color = new Color(0, 0, 0, target);
    }

    IEnumerator Cam(Vector2 focus, float scale, float dur = 0.8f)
    {
        Vector2 p0 = camPos, p1 = -focus * scale;
        float s0 = camScale, t = 0;
        while (t < dur)
        {
            t += Time.deltaTime;
            float e = Mathf.SmoothStep(0, 1, t / dur);
            camPos = Vector2.Lerp(p0, p1, e);
            camScale = Mathf.Lerp(s0, scale, e);
            yield return null;
        }
        camPos = p1; camScale = scale;
    }

    void Shake(float seconds, float amp) { shakeT = seconds; shakeAmp = amp; }

    void Update()
    {
        float dt = Time.deltaTime;
        var kb = Keyboard.current;
        if (!leaving && kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            if (run != null) StopCoroutine(run);
            if (!dreamOver) run = StartCoroutine(SkipToBreak());   // 처음 Esc: 꿈이 깨지는 순간으로
            else StartCoroutine(Leave());                         // 그 뒤 Esc: 컷씬 끝으로
        }

        Vector2 shake = Vector2.zero;
        if (shakeT > 0) { shakeT -= dt; shake = UnityEngine.Random.insideUnitCircle * shakeAmp * Mathf.Clamp01(shakeT * 3f); }
        view.localScale = Vector3.one * camScale;
        view.anchoredPosition = camPos + shake;
        if (shakeExtra) shakeExtra.anchoredPosition = shake;

        for (int k = 0; k < KeyCount; k++)
        {
            keyFlash[k] = Mathf.Max(0, keyFlash[k] - dt * 5f);
            whiteKeys[k].color = Color.Lerp(Ivory, KeyDown, keyFlash[k]);
        }
        for (int h = 0; h < 2; h++)
        {
            handX[h] = Mathf.Lerp(handX[h], handTarget[h], 1f - Mathf.Exp(-dt * 16f));
            press[h] = Mathf.Max(0, press[h] - dt * 6f);
            hands[h].anchoredPosition = new Vector2(handX[h], HandY - press[h] * 16f);
        }
        if (!scoreLocked)
            for (int i = 0; i < score.notes.Count; i++) score.notes[i].Tint(i == litNote ? Accent : OnaipUI.Ink);

        if (onaipRt && !onaipMoving)
            onaipRt.anchoredPosition = new Vector2(0, onaipY + Mathf.Sin(Time.time * 1.6f) * 8f);
        angerLevel = Mathf.MoveTowards(angerLevel, onaipAngry ? 1f : 0f, dt * 2.5f);
        if (eyeGlowL)
        {
            float flick = angerLevel * (0.8f + 0.2f * Mathf.Sin(Time.time * 18f));
            eyeGlowL.color = eyeGlowR.color = new Color(1f, 0.1f, 0.1f, flick);
            if (world) redTint.color = new Color(0.8f, 0f, 0f, angerLevel * 0.6f);
        }
        if (symbols != null)
            for (int i = 0; i < symbols.Length; i++)
            {
                var sb = symbols[i];
                if (sb == null || !sb.rt) continue;   // 하나씩 등장하는 중이라 아직 빈 칸일 수 있다
                float hop = 0f;
                if (sb.jump > 0f)
                {
                    sb.jump = Mathf.Max(0f, sb.jump - dt);
                    hop = Mathf.Abs(Mathf.Sin((1f - sb.jump) / 0.5f * Mathf.PI)) * 90f;
                }
                // 살짝 흔들흔들, 놀라면 덜덜
                sb.rt.anchoredPosition = sb.home + new Vector2(Mathf.Sin(Time.time * 1.3f + i) * 4f, Mathf.Sin(Time.time * 2.2f + i * 1.7f) * 7f + hop);
                DrawFace(sb, i, Time.time);
            }

        foreach (var f in floaters)
        {
            f.rt.anchoredPosition += f.vel * dt;
            f.rt.localRotation = Quaternion.Euler(0, 0, f.rt.localEulerAngles.z + f.spin * dt);
            if (f.rt.anchoredPosition.y > 640) f.rt.anchoredPosition = new Vector2(f.rt.anchoredPosition.x, -640);
        }
    }

    // ======================= 효과음 합성 =======================
    readonly Dictionary<int, float[]> pencilCache = new Dictionary<int, float[]>();

    float[] Pencil(float seconds)
    {
        int key = Mathf.RoundToInt(seconds * 100);
        if (pencilCache.TryGetValue(key, out var hit)) return hit;
        int sr = synth.SampleRate, L = (int)(seconds * sr);
        var b = new float[L];
        var rnd = new System.Random(key);
        float lp = 0, prev = 0;
        for (int i = 0; i < L; i++)
        {
            float t = i / (float)sr;
            float n = (float)(rnd.NextDouble() * 2 - 1);
            lp += (n - lp) * 0.5f;
            float hp = lp - prev; prev = lp;
            float strokes = Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 7f * t));
            float env = Mathf.Clamp01(t * 30f) * Mathf.Clamp01((seconds - t) * 20f);
            b[i] = hp * 0.9f * strokes * env;
        }
        pencilCache[key] = b;
        return b;
    }

    // 두근(쿵)-두근(쿵) 심장 소리
    float[] heartbeat;
    float[] Heartbeat
    {
        get
        {
            if (heartbeat != null) return heartbeat;
            int sr = synth.SampleRate, L = (int)(0.6f * sr);
            heartbeat = new float[L];
            void Thump(float at, float amp)
            {
                int s0 = (int)(at * sr);
                for (int i = 0; s0 + i < L && i < (int)(0.25f * sr); i++)
                {
                    float t = i / (float)sr;
                    float f = Mathf.Lerp(70f, 42f, Mathf.Clamp01(t / 0.12f));
                    float env = (1f - Mathf.Exp(-t * 300f)) * Mathf.Exp(-t * 22f);
                    heartbeat[s0 + i] += (Mathf.Sin(2 * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2 * Mathf.PI * f * 2f * t)) * env * amp;
                }
            }
            Thump(0f, 1f);
            Thump(0.19f, 0.7f);
            return heartbeat;
        }
    }

}
