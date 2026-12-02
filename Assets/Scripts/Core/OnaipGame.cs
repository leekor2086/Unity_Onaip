using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public enum OnaipZone { KeySignature = 0, NoteRest = 1, Tempo = 2, Dynamics = 3 }

// 1인칭 메인 루프.
// 화면에는 한 번에 한 곳만 보인다. 정중앙 = 오나이프와 피아노.
// 방향키/WASD로 고개를 90도 돌려 좌(변화표) 우(음표·쉼표) 상(빠르기말) 하(셈여림) 구역을 본다.
// Space로 연습 기록장을 펴서 과일을 칠한다. 기록장을 보는 동안엔 오나이프가 안 보인다.
[RequireComponent(typeof(OnaipConductor))]
public class OnaipGame : MonoBehaviour
{
    [Header("분노")]
    public float angerPerProblemPerSec = 3f;
    [Tooltip("help 요청이 하나도 없이 이 시간(초)이 지나면 분노가 줄기 시작")] public float calmDelay = 5f;
    [Tooltip("그 뒤 이 간격(초)마다")] public float calmInterval = 7f;
    [Tooltip("분노가 이만큼 줄어든다")] public float calmAmount = 5f;
    [Tooltip("과일 삥땅 발각 시 분노 상승")] public float caughtAnger = 30f;
    [Tooltip("help 요청이 떠 있을 때 발각되면 분노 상승")] public float caughtAngerDuringHelp = 30f;

    [Header("배고픔")]
    public Vector2 hungerRateRange = new Vector2(2f, 3.5f);
    public float hungerRampAtEnd = 1.5f;
    [Tooltip("구역별 배고픔 속도 배율: 0 변화표, 1 음표·쉼표, 2 빠르기말, 3 셈여림")] public float[] zoneHungerScale = { 1f, 0.6f, 1f, 1f };
    [Tooltip("help가 뜬 구역 1곳마다 다른 구역의 배고픔 속도가 이만큼 줄어듦 (합연산)")] public float slowdownPerHelp = 0.25f;
    public Vector2 startHungerRange = new Vector2(0f, 35f);

    [Header("과일")]
    public float fruitHoldSeconds = 2.5f;
    public float fruitFeed = 50f;

    [Header("오나이프 시선")]
    public Vector2 gazeAwayRange = new Vector2(4f, 8f);
    public float gazeWarnSeconds = 1f;
    public float gazeWatchSeconds = 2f;

    [Header("2악장: 기록장 찢기")]
    [Tooltip("오나이프가 돌아볼 때 (들키지 않았어도) 기록장을 찢을 확률")] [Range(0f, 1f)] public float randomTearChance = 0.2f;

    [Header("3악장: 정전")]
    [Tooltip("시작 후 첫 정전까지 (초)")] public float firstBlackoutDelay = 14f;
    [Tooltip("불이 켜진 뒤 다음 정전까지 (초, 최소~최대)")] public Vector2 blackoutInterval = new Vector2(20f, 32f);
    [Tooltip("불을 켜려면 전등 스위치를 몇 번 눌러야 하나")] public int lightClicksNeeded = 10;
    [Tooltip("연타를 멈추면 충전이 초당 이만큼 줄어든다 (0~1)")] public float lightChargeDecay = 0.12f;

    [Header("4악장: 뒤섞기·이상현상")]
    [Tooltip("오나이프가 돌아볼 때 기록장의 과일 자리가 뒤섞일 확률")] [Range(0f, 1f)] public float bookShuffleChance = 0.25f;
    [Tooltip("시작 후 첫 이상현상까지 (초)")] public float firstAnomalyDelay = 22f;
    [Tooltip("이상현상이 끝난 뒤 다음 이상현상까지 (초, 최소~최대)")] public Vector2 anomalyInterval = new Vector2(20f, 34f);
    [Tooltip("이상현상이 이어지는 시간 (초, 최소~최대)")] public Vector2 anomalyDuration = new Vector2(6f, 9f);
    [Tooltip("화면이 기울어지는 각도")] public float anomalyTilt = 22f;
    [Tooltip("3악장에서만 배고픔 속도 배율 (0.8 = 기존의 80%)")] [Range(0.1f, 1f)] public float movement3HungerScale = 0.8f;
    [Tooltip("4악장에서만 배고픔 속도 배율 (0.75 = 기존의 75%)")] [Range(0.1f, 1f)] public float movement4HungerScale = 0.75f;

    [Header("카메라 이동")]
    public float moveSeconds = 0.3f;

    [Header("아트 교체 슬롯 (비워 두면 코드로 그린 그림 사용)")]
    [Tooltip("오나이프 뒷모습 (피아노 치는 중)")] public Sprite onaipBackSprite;
    [Tooltip("오나이프 옆모습 (돌아서는 중)")] public Sprite onaipSideSprite;
    [Tooltip("오나이프 앞모습 (플레이어를 노려봄)")] public Sprite onaipFrontSprite;
    [Tooltip("정면 벽 배경")] public Sprite centerBackgroundSprite;
    [Tooltip("피아노 (지정하면 건반 불빛 연출은 꺼짐)")] public Sprite pianoSprite;
    [Tooltip("구역 배경: 0 변화표, 1 음표·쉼표, 2 빠르기말, 3 셈여림")] public Sprite[] zoneBackgroundSprites = new Sprite[4];
    [Tooltip("과일: 0 사과, 1 포도, 2 바나나, 3 딸기")] public Sprite[] fruitSprites = new Sprite[4];

    const float ScreenW = 1920f, ScreenH = 1080f;
    const float WallScale = 0.01f;   // 벽 캔버스 1px = 0.01 유닛 → 벽 크기 19.2 x 10.8
    const float WallDist = 8f;       // 플레이어(카메라)에서 벽까지 거리

    static readonly Color Gold = new Color(1f, 0.82f, 0.42f);
    static readonly Color Night = new Color(0.09f, 0.07f, 0.12f);
    static readonly Color Cream = new Color(1f, 0.96f, 0.88f);

    class Zone
    {
        public OnaipZone id;
        public string scene, title, glyph, fruitName, edgeArrow, backHint;
        public OnaipUI.Fruit fruit;
        public Color color;
        public float hunger, rate;
        public bool problem;
        public Image hungerFill, frame;
        public Text status;
        public Text edgeHelp;
        public Image fruitBack, fruitFill;
        public float fruitProgress;
        public bool holding, lockUntilRelease;
        public GameObject wall;
        public RectTransform mascot, mouth;
        public Image mascotBody;
        // 2악장: 찢겨 나간 과일 조각
        public bool torn;
        public RectTransform scrap;      // 구역 벽에 붙은 조각 (클릭해서 되찾기)
        public GameObject tornHole;      // 기록장에 남은 찢긴 자리
        public GameObject edgeScrap;     // 정면에서 그 방향에 "조각" 표시
        public RectTransform bookLabel;  // 기록장의 과일 이름 (4악장: 자리 뒤섞기)
    }

    enum Phase { Intro, Playing, Cutscene, Clear, Dead }
    enum Gaze { Away, Warn, Watch }

    OnaipConductor conductor;
    OnaipSynth synth;
    Zone[] zones;
    Phase phase = Phase.Intro;
    Gaze gaze = Gaze.Away;
    float gazeTimer, anger, shakeT, shakeAmp, flashT, overlayReadyAt, playTime, onaipBeat, calmTimer, calmTick;

    int viewIndex = -1;           // -1 = 중앙, 0~3 = 구역
    int moveTarget = -1;
    bool moving;
    float moveT;
    Quaternion rotFrom, rotTo;
    Camera cam;
    bool bookOpen;
    string loadedScene;
    int minigameZone = -1;

    public int KeyShift { get; private set; } = 1;

    // 지금 연주하는 악장 (1 = Andante, 2 = Moderato: 기록장 찢기 추가)
    int movement = 1;
    bool TearOn => movement >= 2;
    bool BlackoutOn => movement >= 3;
    bool StormOn => movement >= 4;

    // 4악장: 비·번개·붉은 오오라·뒤섞기·이상현상
    readonly List<double> pendingThunder = new List<double>();
    Image lightning, redAura, redAuraRing;
    RectTransform rainLayer, glitchLayer;
    readonly List<RectTransform> rainDrops = new List<RectTransform>();
    float lightningT;
    int[] bookSlot = { 0, 1, 2, 3 };
    int anomaly;                   // 0 없음, 1 상하 반전, 2 좌우 반전, 3 기울어짐
    float anomalyTimer, anomalyLeft, anomalyBlend, glitchT;
    float anomalyRoll => anomaly == 3 || anomalyBlend > 0f && lastAnomaly == 3 ? anomalyTilt * anomalyBlend * tiltSign : 0f;
    int lastAnomaly;
    float tiltSign = 1f;
    Text anomalyText;

    // 디버그 모드 (시연 영상용): 기믹이 저절로 일어나지 않고 숫자 키로만 일어난다
    bool debugMode;
    bool debugTearOnTurn, debugShuffleOnTurn;
    int debugAnomalyNext = 1;
    Text debugHelp;

    // 3악장: 정전
    bool dark, goingDark;
    float blackoutTimer, lightCharge;
    Image darkness, lightFill;
    RectTransform lightButton, bulb;
    Text darkHint;

    GameObject centerWall;
    RectTransform root, bookView, onaip, onaipDrawn, notesLayer, bowTie;
    Image progressFill, angerFill, overlay, watchTint, onaipHair, pupilL, pupilR, browL, browR, gazeFan, bookFan, halo, onaipArt, eyeGlowL, eyeGlowR;
    float onaipBaseY = 150f;
    bool onaipIsArt;
    Text progressLabel, flashText, onaipSay, bookHelpText, hintLabel, calmText;
    float calmShowT, cutsceneT;
    RectTransform cutscene;
    AudioSource sfxSource;
    const float CutsceneSeconds = 3f;

    // 피아노 건반 (곡에 맞춰 불이 들어온다)
    const int WhiteKeys = 17;          // C4 ~ E6
    readonly Image[] whiteKey = new Image[WhiteKeys];
    readonly Image[] blackKey = new Image[WhiteKeys];   // 해당 흰 건반 오른쪽의 검은 건반
    readonly float[] whiteFlash = new float[WhiteKeys];
    readonly float[] blackFlash = new float[WhiteKeys];
    readonly List<(double t, int midi, float dur)> pendingNotes = new List<(double, int, float)>();
    static readonly Color[] NoteColors =
    {
        new Color(1f, 0.55f, 0.55f), new Color(0.75f, 0.6f, 1f), new Color(1f, 0.85f, 0.4f), new Color(1f, 0.6f, 0.8f), new Color(0.6f, 0.9f, 1f),
    };

    public bool IsProblem(OnaipZone z) => zones != null && zones[(int)z].problem;

    // 지휘자가 멜로디 음을 예약할 때 알려 준다 → 그 시각에 건반 불빛과 음표 연출
    public void OnMelodyNote(int midi, double dspTime, float dur) => pendingNotes.Add((dspTime, midi, dur));

    // ---------- 작업 씬 미리보기 (Play 없이 Scene 뷰에서 방 구조 확인) ----------
    const string PreviewName = "EditorPreview (저장 안 됨)";

    [ContextMenu("씬 미리보기 만들기")]
    void BuildEditorPreview()
    {
        ClearEditorPreview();
        var before = new HashSet<Transform>();
        foreach (Transform ch in transform) before.Add(ch);
        SetupCamera();
        BuildUI();
        var holder = new GameObject(PreviewName).transform;
        holder.SetParent(transform, false);
        var made = new List<Transform>();
        foreach (Transform ch in transform) if (!before.Contains(ch) && ch != holder) made.Add(ch);
        foreach (var ch in made) ch.SetParent(holder, true);
        // 미리보기는 Play 시작 시 자동으로 지워진다. 씬에 남기기 싫으면 "씬 미리보기 지우기" 후 저장.
    }

    [ContextMenu("씬 미리보기 지우기")]
    void ClearEditorPreview()
    {
        var p = transform.Find(PreviewName);
        if (p == null) return;
        if (Application.isPlaying) Destroy(p.gameObject);
        else DestroyImmediate(p.gameObject);
    }

    void Awake()
    {
        ClearEditorPreview();
        debugMode = OnaipProgress.DebugMode;
        movement = debugMode ? 4 : Mathf.Clamp(OnaipProgress.CurrentMovement, 1, 4);
        OnaipSong.Use(movement);
        OnaipMinigameBridge.OnResult = OnMinigameResult;
        conductor = GetComponent<OnaipConductor>();
        conductor.game = this;
        conductor.SongFinished += () =>
        {
            if (debugMode) conductor.Begin(AudioSettings.dspTime + 0.3);   // 디버그: 곡이 끝나면 처음부터 다시 (엔딩으로 넘어가지 않음)
            else EndGame(true);
        };
        OnaipUI.EnsureEventSystem();
        synth = OnaipSynth.I;
        SetupCamera();
        BuildUI();
        if (debugMode) BuildDebugHelp();
        ShowWalls(-1);
    }

    void OnDestroy()
    {
        if (OnaipMinigameBridge.OnResult == (System.Action<bool>)OnMinigameResult) OnaipMinigameBridge.OnResult = null;
    }

    void Start()
    {
        conductor.Warm();
        string intro = movement == 4
            ? "<color=#FF6B6B>마지막 4악장.</color>  오나이프의 주변에 붉은 오오라가 일렁인다…\n" +
              "오나이프가 돌아볼 때 가끔 <color=#C9A0FF>기록장의 과일 자리가 뒤섞여요.</color>\n" +
              "이따금 <color=#C9A0FF>이상현상</color>이 일어나 화면이 뒤집히거나 기울어져요. 침착하게!\n" +
              "(정전·기록장 찢기도 계속돼요)\n\n"
            : movement == 3
            ? "<color=#9BB8FF>3악장 새 규칙!</color>  이따금씩 <color=#9BB8FF>불이 꺼져요.</color> 음악 기호들은 어둠 속에서도 연주하지만,\n" +
              "사람인 당신은 어두우면 과일을 칠할 수 없어요. 정면을 보고 <color=#FFD36B>오나이프 위의 전등 스위치를 연타</color>해 불을 켜세요!\n" +
              "(2악장처럼 기록장이 찢길 수도 있어요)\n\n"
            : movement == 2
            ? "<color=#FF9B6B>2악장 새 규칙!</color>  오나이프가 돌아볼 때 기록장을 <color=#FF6B6B>찢어 버릴</color> 때가 있어요.\n" +
              "칠하다 들키면 그 과일이, 들키지 않아도 가끔 아무 과일이나 찢겨 나가요.\n" +
              "찢긴 조각은 그 음악 기호의 구역으로 날아가요. 그 구역을 보고 <color=#FFD36B>조각을 클릭</color>해 되찾아 오세요!\n\n"
            : "배고픈 음악 기호들이 자기 역할을 잊지 않도록, 오나이프 몰래 과일을 칠해 주자!\n" +
              "오나이프의 곡을 끝까지 연주해 내면 1악장 클리어!\n\n";
        if (debugMode)
        {
            ShowOverlay("디버그 모드 · 4악장",
                "기믹은 저절로 일어나지 않고, 아래 키를 눌렀을 때만 일어나요.\n" +
                "(배고픔이 오르지 않아 HELP!도 뜨지 않고, 분노로 게임 오버되지 않아요. 곡은 끝나면 처음부터 반복)\n\n" +
                "<color=#FFD36B>1</color>   연습장 찢기 — 오나이프가 돌아보며 과일 하나를 찢어요\n" +
                "<color=#FFD36B>2</color>   정전 — 정면에서 전등 스위치를 연타해 점등\n" +
                "<color=#FFD36B>3</color>   이상현상 — 누를 때마다 상하 반전 → 좌우 반전 → 기울어짐 순서\n" +
                "<color=#FFD36B>4</color>   과일 배치 변경 — 오나이프가 돌아보며 기록장 과일 자리를 뒤섞어요\n" +
                "<color=#FFD36B>0</color>   이상현상 바로 끝내기        <color=#FFD36B>F1</color>   화면 구석 디버그 안내 숨기기/보이기",
                "클릭해서 시작", StartGame);
            return;
        }
        ShowOverlay($"{movement}악장 · {OnaipSong.TempoName(movement)}",
            intro +
            "<color=#FFD36B>← ↑ → ↓ / WASD</color>   고개를 돌려 구역 보기 — HELP!가 뜬 구역을 보면 미니게임 시작\n" +
            "<color=#FFD36B>Space</color>   연습 기록장 — 과일을 꾹 눌러 칠하면 그 구역의 배고픔이 줄어요\n" +
            "오나이프가 <color=#FF6B6B>뒤돌면 빨간 빛</color>이 비쳐요. 기록장 위로 빛이 새어 들면 얼른 덮으세요! 펼쳐만 둬도 들켜요",
            "클릭해서 시작", StartGame);
    }

    // ======================= 카메라·벽 =======================
    void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var cgo = new GameObject("PlayerCamera");
            cgo.tag = "MainCamera";
            cam = cgo.AddComponent<Camera>();
        }
        cam.orthographic = false;
        cam.fieldOfView = 2f * Mathf.Atan(ScreenH * WallScale * 0.5f / WallDist) * Mathf.Rad2Deg;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 100f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.03f, 0.05f);
        cam.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    static Quaternion ViewRotation(int index)
    {
        switch (index)
        {
            case 0: return Quaternion.Euler(0, -90, 0);  // 왼쪽: 변화표
            case 1: return Quaternion.Euler(0, 90, 0);   // 오른쪽: 음표·쉼표
            case 2: return Quaternion.Euler(-90, 0, 0);  // 위: 빠르기말
            case 3: return Quaternion.Euler(90, 0, 0);   // 아래: 셈여림
            default: return Quaternion.identity;         // 정면: 오나이프와 피아노
        }
    }

    RectTransform MakeWall(string name, Quaternion rot, Color bg)
    {
        var go = new GameObject(name + " Wall", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cam;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(ScreenW, ScreenH);
        rt.localScale = Vector3.one * WallScale;
        rt.SetPositionAndRotation(rot * new Vector3(0, 0, WallDist), rot);
        OnaipUI.Img(rt, "WallBase", OnaipUI.White, bg, Vector2.zero, new Vector2(ScreenW, ScreenH));
        return rt;
    }

    static void AddVignette(Transform wall, float strength)
    {
        OnaipUI.Img(wall, "Vignette", OnaipUI.Vignette, new Color(0, 0, 0, strength), Vector2.zero, new Vector2(ScreenW * 1.15f, ScreenH * 1.25f));
    }

    // 보고 있는 벽만 켠다. 고개를 돌리는 동안에는 출발·도착 벽 두 개를 켠다.
    void ShowWalls(int a, int b = -99)
    {
        if (centerWall) centerWall.SetActive(a == -1 || b == -1);
        if (zones == null) return;
        for (int i = 0; i < zones.Length; i++)
            if (zones[i].wall) zones[i].wall.SetActive(i == a || i == b);
    }

    Sprite FruitArt(int i) => fruitSprites != null && i < fruitSprites.Length && fruitSprites[i] != null ? fruitSprites[i] : OnaipUI.FruitSprite((OnaipUI.Fruit)i);

    // ======================= UI =======================
    void BuildUI()
    {
        var canvas = OnaipUI.MakeCanvas("OnaipCanvas", 0, transform);
        root = OnaipUI.Stretch("Root", canvas.transform);

        zones = new[]
        {
            new Zone { id = OnaipZone.KeySignature, scene = "KeySignature", title = "변화표", glyph = "♯♭", edgeArrow = "◀", backHint = "→ / D",
                       fruit = OnaipUI.Fruit.Apple, fruitName = "사과", color = new Color(0.93f, 0.33f, 0.33f) },
            new Zone { id = OnaipZone.NoteRest, scene = "NoteRest", title = "음표 · 쉼표", glyph = null, edgeArrow = "▶", backHint = "← / A",
                       fruit = OnaipUI.Fruit.Grape, fruitName = "포도", color = new Color(0.62f, 0.42f, 0.9f) },
            new Zone { id = OnaipZone.Tempo, scene = "Tempo", title = "빠르기말", glyph = "Allegro", edgeArrow = "▲", backHint = "↓ / S",
                       fruit = OnaipUI.Fruit.Banana, fruitName = "바나나", color = new Color(0.96f, 0.74f, 0.15f) },
            new Zone { id = OnaipZone.Dynamics, scene = "Dynamics", title = "셈여림", glyph = "mf", edgeArrow = "▼", backHint = "↑ / W",
                       fruit = OnaipUI.Fruit.Strawberry, fruitName = "딸기", color = new Color(0.97f, 0.45f, 0.6f) },
        };

        BuildCenter();
        foreach (var z in zones) BuildZone(z);
        BuildBook();

        // HUD: 위쪽 어두운 띠 + 진행도 / 분노
        OnaipUI.Img(root, "HudShade", OnaipUI.GradTop, new Color(0, 0, 0, 0.6f), new Vector2(0, 440), new Vector2(ScreenW * 1.5f, 220));
        progressLabel = OnaipUI.Shadowed(OnaipUI.Label(root, $"{movement}악장  0%", 32, Cream, new Vector2(-660, 496), new Vector2(400, 44), TextAnchor.MiddleLeft));
        OnaipUI.Bar(root, new Vector2(-560, 456), new Vector2(600, 28), new Color(1, 1, 1, 0.15f), Gold, out progressFill);
        OnaipUI.Shadowed(OnaipUI.Label(root, "오나이프의 분노", 32, Cream, new Vector2(460, 496), new Vector2(400, 44), TextAnchor.MiddleLeft));
        OnaipUI.Bar(root, new Vector2(560, 456), new Vector2(600, 28), new Color(1, 1, 1, 0.15f), new Color(1f, 0.3f, 0.3f), out angerFill);
        flashText = OnaipUI.Shadowed(OnaipUI.Label(root, "", 50, OnaipUI.Danger, new Vector2(0, -300), new Vector2(1400, 70)), 4f, 0.7f);
        calmText = OnaipUI.Shadowed(OnaipUI.Label(root, "", 26, new Color(0.55f, 0.88f, 1f), new Vector2(560, 418), new Vector2(600, 36), TextAnchor.MiddleLeft), 2f, 0.7f);

        if (BlackoutOn) BuildBlackout();
        if (StormOn) BuildStorm();
        ApplyGazeVisual();
    }

    // ======================= 3악장: 어두운 테두리 + 정전 =======================
    void BuildBlackout()
    {
        // 화면 테두리를 어둡게 (단조의 어두운 분위기)
        for (int i = 0; i < 2; i++)
        {
            var edge = OnaipUI.Img(root, "DarkEdge", OnaipUI.Vignette, new Color(0f, 0f, 0.02f, 1f), Vector2.zero, new Vector2(ScreenW * 1.02f, ScreenH * 1.06f));
            edge.transform.SetAsFirstSibling();
        }

        // 정전: 벽과 기록장을 덮는 어둠 (HUD는 그 위)
        darkness = OnaipUI.Img(root, "Darkness", OnaipUI.White, new Color(0.005f, 0.005f, 0.02f, 0f), Vector2.zero, new Vector2(8000, 8000));
        darkness.transform.SetSiblingIndex(bookView.GetSiblingIndex() + 1);

        // 오나이프 위의 전등 스위치 (정전일 때, 정면을 볼 때만)
        lightButton = OnaipUI.Node("LightSwitch", root, new Vector2(0, 330), new Vector2(260, 260));
        OnaipUI.Img(lightButton, "Cord", OnaipUI.White, new Color(0.7f, 0.7f, 0.75f, 0.6f), new Vector2(0, 140), new Vector2(4, 120));
        OnaipUI.Img(lightButton, "Glow", OnaipUI.Glow, new Color(1f, 0.85f, 0.45f, 0.55f), Vector2.zero, new Vector2(440, 440));
        OnaipUI.Img(lightButton, "RingBack", OnaipUI.Ring, new Color(1f, 1f, 1f, 0.15f), Vector2.zero, new Vector2(220, 220));
        lightFill = OnaipUI.Img(lightButton, "RingFill", OnaipUI.Ring, Gold, Vector2.zero, new Vector2(220, 220));
        lightFill.type = Image.Type.Filled;
        lightFill.fillMethod = Image.FillMethod.Radial360;
        lightFill.fillOrigin = (int)Image.Origin360.Top;
        lightFill.fillAmount = 0f;
        var b = OnaipUI.Img(lightButton, "Bulb", OnaipUI.Circle, new Color(1f, 0.92f, 0.65f), Vector2.zero, new Vector2(140, 140), true);
        OnaipUI.Img(b.transform, "Shine", OnaipUI.Glow, new Color(1, 1, 1, 0.6f), new Vector2(-24, 26), new Vector2(70, 60));
        OnaipUI.Img(b.transform, "Base", OnaipUI.Rounded, new Color(0.55f, 0.55f, 0.6f), new Vector2(0, -78), new Vector2(60, 34));
        OnaipUI.Label(b.transform, "ON", 40, new Color(0.45f, 0.3f, 0.1f), new Vector2(0, 4), new Vector2(120, 60));
        bulb = b.rectTransform;
        OnaipUI.Click(b).onDown = OnLightClick;
        var tip = OnaipUI.Shadowed(OnaipUI.Label(lightButton, "연타해서 불 켜기!", 34, Cream, new Vector2(0, -150), new Vector2(500, 50)), 2f, 0.8f);
        tip.gameObject.AddComponent<OnaipBlink>().speed = 6f;
        lightButton.gameObject.SetActive(false);

        darkHint = OnaipUI.Shadowed(OnaipUI.Label(root, "", 38, new Color(0.75f, 0.82f, 1f), new Vector2(0, -360), new Vector2(1700, 60)), 3f, 0.8f);
    }

    // ======================= 4악장: 비·번개·뒤섞기·이상현상 =======================
    void BuildStorm()
    {
        // 비 (벽과 기록장 위, 정전 어둠·HUD 아래)
        rainLayer = OnaipUI.Stretch("Rain", root);
        rainLayer.SetSiblingIndex(bookView.GetSiblingIndex() + 1);
        for (int i = 0; i < 70; i++)
        {
            var d = OnaipUI.Img(rainLayer, "Drop", OnaipUI.White, new Color(0.5f, 0.62f, 0.9f, Random.Range(0.25f, 0.5f)),
                new Vector2(Random.Range(-1000f, 1000f), Random.Range(-600f, 600f)), new Vector2(2.5f, Random.Range(40f, 90f)));
            d.rectTransform.localRotation = Quaternion.Euler(0, 0, 12f);
            rainDrops.Add(d.rectTransform);
        }
        // 번개 섬광 (어둠보다 위, HUD보다 아래)
        lightning = OnaipUI.Img(root, "Lightning", OnaipUI.White, new Color(0.85f, 0.9f, 1f, 0f), Vector2.zero, new Vector2(8000, 8000));
        lightning.transform.SetSiblingIndex(darkness ? darkness.transform.GetSiblingIndex() + 1 : bookView.GetSiblingIndex() + 1);
        // 이상현상: 치지직 줄무늬
        glitchLayer = OnaipUI.Stretch("Glitch", root);
        for (int i = 0; i < 10; i++)
            OnaipUI.Img(glitchLayer, "Bar", OnaipUI.White, new Color(1f, 1f, 1f, 0.3f), Vector2.zero, new Vector2(2400, 20));
        glitchLayer.gameObject.SetActive(false);
        anomalyText = OnaipUI.Shadowed(OnaipUI.Label(root, "", 36, new Color(0.85f, 0.7f, 1f), new Vector2(0, 400), new Vector2(1400, 50)), 3f, 0.8f);
    }

    const float LightningDur = 0.65f;

    // 지휘자가 천둥 음을 예약할 때 알려 준다 → 그 시각에 번쩍
    public void OnThunder(double dspTime) { if (StormOn) pendingThunder.Add(dspTime); }

    void UpdateStorm(float dt)
    {
        if (!StormOn) return;
        float t = Time.time;
        // 비
        foreach (var d in rainDrops)
        {
            var p = d.anchoredPosition + new Vector2(-260f, -1500f) * dt;
            if (p.y < -620f) p = new Vector2(Random.Range(-900f, 1150f), 620f);
            d.anchoredPosition = p;
        }
        // 번개
        double now = AudioSettings.dspTime;
        for (int i = pendingThunder.Count - 1; i >= 0; i--)
            if (now >= pendingThunder[i]) { pendingThunder.RemoveAt(i); lightningT = LightningDur; Shake(0.2f, 6f); }
        if (lightningT > 0f)
        {
            lightningT -= dt;
            float e = LightningDur - lightningT;   // 번개가 친 뒤 지난 시간
            if (e < 0.06f) lightning.color = new Color(0.85f, 0.9f, 1f, 0.75f);                       // 번쩍!
            else if (e < 0.4f) lightning.color = new Color(0f, 0f, 0.01f, 0.99f);                       // 화면이 잠깐 깜깜
            else lightning.color = new Color(0f, 0f, 0.01f, 0.99f * Mathf.Clamp01(lightningT / (LightningDur - 0.4f)));   // 서서히 돌아옴
        }
        else lightning.color = Color.clear;
        // 붉은 오오라: 분노가 높을수록 진하게
        if (redAura)
        {
            float a = 0.55f + 0.25f * (anger / 100f) + 0.12f * Mathf.Sin(t * 3.1f) + 0.06f * Mathf.Sin(t * 13f);
            redAura.color = new Color(1f, 0.06f, 0.08f, a);
            redAura.transform.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(t * 2.3f));
            // 안쪽 오오라: 불꽃처럼 일렁임
            redAuraRing.color = new Color(1f, 0.15f, 0.1f, 0.45f + 0.25f * Mathf.Sin(t * 5.3f) * Mathf.Sin(t * 1.7f));
            redAuraRing.transform.localScale = new Vector3(1f + 0.05f * Mathf.Sin(t * 4.1f), 1f + 0.09f * Mathf.Sin(t * 3.3f + 1f), 1f);
        }
    }

    // 오나이프가 돌아볼 때: 기록장의 과일 자리를 뒤섞는다
    void ShuffleBook()
    {
        var old = (int[])bookSlot.Clone();
        for (int tries = 0; tries < 10; tries++)
        {
            for (int i = bookSlot.Length - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (bookSlot[i], bookSlot[j]) = (bookSlot[j], bookSlot[i]); }
            bool same = true;
            for (int i = 0; i < bookSlot.Length; i++) if (bookSlot[i] != old[i]) same = false;
            if (!same) break;
        }
        synth.PlayNow(synth.Rip, 0.35f);
        Flash("…기록장의 과일 자리가 뒤섞였다?", new Color(0.8f, 0.6f, 1f));
    }

    void UpdateBookSlots(float dt)
    {
        if (!StormOn) return;
        float k = 1f - Mathf.Exp(-dt * 10f);
        foreach (var z in zones)
        {
            float x = -540 + bookSlot[(int)z.id] * 360;
            var fb = z.fruitBack.rectTransform;
            fb.anchoredPosition = new Vector2(Mathf.Lerp(fb.anchoredPosition.x, x, k), fb.anchoredPosition.y);
            if (z.bookLabel) z.bookLabel.anchoredPosition = new Vector2(fb.anchoredPosition.x, z.bookLabel.anchoredPosition.y);
            if (z.tornHole) ((RectTransform)z.tornHole.transform).anchoredPosition = new Vector2(fb.anchoredPosition.x, 50);
        }
    }

    // 이상현상: 상하 반전 / 좌우 반전 / 기울어짐
    void UpdateAnomaly(float dt)
    {
        if (!StormOn) return;
        if (anomaly == 0)
        {
            if (minigameZone < 0 && !debugMode) anomalyTimer -= dt;   // 디버그: 저절로 일어나지 않음
            if (anomalyTimer <= 0f) StartAnomaly(Random.Range(1, 4));
        }
        else
        {
            anomalyLeft -= dt;
            if (anomalyLeft <= 0f) EndAnomaly();
        }
        anomalyBlend = Mathf.MoveTowards(anomalyBlend, anomaly == 3 ? 1f : 0f, dt * 3f);
        var tc = anomalyText.color; tc.a = anomaly != 0 ? 0.6f + 0.4f * Mathf.Sin(Time.time * 6f) : 0f; anomalyText.color = tc;
        // 치지직 줄무늬
        glitchLayer.gameObject.SetActive(glitchT > 0f);
        if (glitchT > 0f)
        {
            glitchT -= dt;
            foreach (RectTransform bar in glitchLayer)
            {
                bar.anchoredPosition = new Vector2(Random.Range(-200f, 200f), Random.Range(-540f, 540f));
                bar.sizeDelta = new Vector2(2400, Random.Range(6f, 40f));
                bar.GetComponent<Image>().color = Random.value < 0.5f ? new Color(1f, 0.2f, 0.4f, 0.35f) : new Color(0.3f, 1f, 1f, 0.3f);
            }
        }
        ApplyAnomalyView();
    }

    // 1 상하 반전, 2 좌우 반전, 3 기울어짐
    void StartAnomaly(int type)
    {
        anomaly = lastAnomaly = type;
        anomalyLeft = Random.Range(anomalyDuration.x, anomalyDuration.y);
        tiltSign = Random.value < 0.5f ? 1f : -1f;
        glitchT = 0.3f;
        synth.PlayNow(synth.Glitch, 0.8f);
        anomalyText.text = anomaly == 1 ? "이상현상!  화면이 위아래로 뒤집혔다" : anomaly == 2 ? "이상현상!  화면이 좌우로 뒤집혔다" : "이상현상!  화면이 기울어졌다";
        OnaipPop.Play(anomalyText.transform, 0.3f, 0.5f);
    }

    void EndAnomaly()
    {
        if (anomaly == 0) return;
        anomaly = 0;
        glitchT = 0.25f;
        synth.PlayNow(synth.Glitch, 0.5f);
        anomalyTimer = Random.Range(anomalyInterval.x, anomalyInterval.y);
        anomalyText.text = "";
    }

    // 카메라(벽)와 기록장에 반전·기울기를 적용
    void ApplyAnomalyView()
    {
        if (!cam) return;
        float fx = anomaly == 2 ? -1f : 1f, fy = anomaly == 1 ? -1f : 1f;
        cam.ResetProjectionMatrix();
        if (fx < 0f || fy < 0f) cam.projectionMatrix = Matrix4x4.Scale(new Vector3(fx, fy, 1f)) * cam.projectionMatrix;
        bookView.localScale = new Vector3(fx, fy, 1f);
        bookView.localRotation = Quaternion.Euler(0, 0, anomalyRoll);
    }

    void UpdateBlackout(float dt)
    {
        if (!BlackoutOn) return;
        if (!dark && !goingDark && minigameZone < 0 && !debugMode)   // 디버그: 저절로 정전되지 않음
        {
            blackoutTimer -= dt;
            if (blackoutTimer <= 0f) StartCoroutine(GoDark());
        }
        if (dark) lightCharge = Mathf.Max(0f, lightCharge - lightChargeDecay * dt);

        bool facingCenter = viewIndex < 0 && !moving && !bookOpen;
        lightButton.gameObject.SetActive(dark && facingCenter);
        lightFill.fillAmount = lightCharge;
        darkHint.text = !dark ? "" :
            bookOpen ? "너무 어두워서 과일을 칠할 수 없어!   Space로 덮고 불을 켜자" :
            viewIndex >= 0 ? "정전!  정면으로 돌아가 오나이프 위의 전등 스위치를 연타하자" : "";
    }

    // 깜빡깜빡… 툭. (정전)
    IEnumerator GoDark()
    {
        goingDark = true;
        for (int i = 0; i < 3; i++)
        {
            darkness.color = new Color(0.005f, 0.005f, 0.02f, 0.9f);
            synth.PlayNow(synth.Tick, 0.5f);
            yield return new WaitForSeconds(0.07f);
            darkness.color = new Color(0.005f, 0.005f, 0.02f, 0f);
            yield return new WaitForSeconds(0.18f + i * 0.08f);
        }
        if (phase != Phase.Playing) { goingDark = false; blackoutTimer = 3f; yield break; }
        darkness.color = new Color(0.005f, 0.005f, 0.02f, 0.985f);
        synth.PlayNow(synth.Caught, 0.5f);
        dark = true;
        goingDark = false;
        lightCharge = 0f;
        foreach (var z in zones) { z.holding = false; }
        Flash("정전!  아무것도 안 보여…", new Color(0.6f, 0.7f, 1f));
    }

    void OnLightClick()
    {
        if (!dark || phase != Phase.Playing) return;
        lightCharge = Mathf.Min(1f, lightCharge + 1f / Mathf.Max(1, lightClicksNeeded));
        synth.PlayNow(synth.Piano(72 + Mathf.RoundToInt(lightCharge * 12f), 0.12f), 0.5f);
        OnaipPop.Play(bulb, 0.15f, 0.8f);
        if (lightCharge >= 0.999f) StartCoroutine(LightsBack());
    }

    IEnumerator LightsBack()
    {
        dark = false;
        lightCharge = 0f;
        blackoutTimer = Random.Range(blackoutInterval.x, blackoutInterval.y);   // 깜빡이는 동안 바로 또 꺼지지 않도록 먼저 정함
        for (int i = 0; i < 2; i++)
        {
            darkness.color = new Color(0.005f, 0.005f, 0.02f, 0f);
            yield return new WaitForSeconds(0.06f);
            darkness.color = new Color(0.005f, 0.005f, 0.02f, 0.7f);
            yield return new WaitForSeconds(0.06f);
        }
        darkness.color = new Color(0.005f, 0.005f, 0.02f, 0f);
        synth.PlayNow(synth.HiTick, 0.9f);
        synth.PlayNow(synth.Pop, 0.7f);
        Flash("불이 켜졌다!", Gold);
    }

    void BuildCenter()
    {
        var c = MakeWall("Center", ViewRotation(-1), Night);
        centerWall = c.gameObject;
        if (centerBackgroundSprite) OnaipUI.Img(c, "BackgroundArt", centerBackgroundSprite, Color.white, Vector2.zero, new Vector2(ScreenW, ScreenH));
        else
        {
            // 커튼 느낌의 세로 주름 + 스포트라이트
            for (int i = 0; i < 16; i++)
                OnaipUI.Img(c, "Drape", OnaipUI.GradTop, new Color(0.35f, 0.08f, 0.14f, i % 2 == 0 ? 0.35f : 0.18f), new Vector2(-900 + i * 120, 120), new Vector2(120, 900));
            OnaipUI.Img(c, "Spotlight", OnaipUI.Glow, new Color(1f, 0.85f, 0.6f, 0.55f), new Vector2(0, 40), new Vector2(1500, 1300));
            OnaipUI.Img(c, "Floor", OnaipUI.White, new Color(0.16f, 0.1f, 0.09f), new Vector2(0, -430), new Vector2(ScreenW, 220));
            OnaipUI.Img(c, "FloorShade", OnaipUI.GradTop, new Color(0, 0, 0, 0.45f), new Vector2(0, -430), new Vector2(ScreenW, 220));
            OnaipUI.Img(c, "FloorLight", OnaipUI.Glow, new Color(1f, 0.8f, 0.5f, 0.25f), new Vector2(0, -400), new Vector2(1200, 260));
        }

        // ----- 오나이프: 눈 달린 그랜드 피아노 (Resources/Onaip 의 앞·옆·뒤 그림) -----
        if (onaipBackSprite == null) onaipBackSprite = Resources.Load<Sprite>("Onaip/onaip_back");
        if (onaipSideSprite == null) onaipSideSprite = Resources.Load<Sprite>("Onaip/onaip_side");
        if (onaipFrontSprite == null) onaipFrontSprite = Resources.Load<Sprite>("Onaip/onaip_front");
        onaipIsArt = onaipBackSprite && onaipFrontSprite;
        onaipBaseY = onaipIsArt ? -60f : 150f;
        float haloY = onaipIsArt ? 450f : 215f;
        onaip = OnaipUI.Node("Onaip", c, new Vector2(0, onaipBaseY), onaipIsArt ? new Vector2(700, 820) : new Vector2(380, 380));
        if (onaipIsArt) OnaipUI.Img(c, "OnaipShadow", OnaipUI.Glow, new Color(0, 0, 0, 0.7f), new Vector2(0, -470), new Vector2(900, 120)).transform.SetSiblingIndex(onaip.GetSiblingIndex());
        OnaipUI.Img(onaip, "HaloGlow", OnaipUI.Glow, new Color(1f, 0.85f, 0.4f, 0.55f), new Vector2(0, haloY - 10), new Vector2(420, 220));
        halo = OnaipUI.Img(onaip, "Halo", OnaipUI.Ring, Gold, new Vector2(0, haloY), new Vector2(240, 64));
        onaipDrawn = OnaipUI.Node("Drawn", onaip, Vector2.zero, new Vector2(380, 380));
        var d = onaipDrawn;
        // 어깨가 둥근 연미복 (반구 모양)
        OnaipUI.Img(d, "Robe", OnaipUI.Circle, new Color(0.16f, 0.17f, 0.34f), new Vector2(0, -290), new Vector2(540, 340));
        OnaipUI.Img(d, "RobeShine", OnaipUI.Glow, new Color(1f, 1f, 1f, 0.08f), new Vector2(-120, -200), new Vector2(260, 200));
        OnaipUI.Img(d, "Collar", OnaipUI.Circle, Cream, new Vector2(0, -175), new Vector2(200, 90));
        OnaipUI.Img(d, "HeadShadow", OnaipUI.Glow, new Color(0, 0, 0, 0.35f), new Vector2(0, -150), new Vector2(380, 120));
        OnaipUI.Img(d, "Head", OnaipUI.Circle, new Color(0.98f, 0.86f, 0.74f), Vector2.zero, new Vector2(360, 360));
        OnaipUI.Img(d, "CheekL", OnaipUI.Glow, new Color(1f, 0.5f, 0.5f, 0.45f), new Vector2(-110, -50), new Vector2(90, 60));
        OnaipUI.Img(d, "CheekR", OnaipUI.Glow, new Color(1f, 0.5f, 0.5f, 0.45f), new Vector2(110, -50), new Vector2(90, 60));
        OnaipUI.Img(d, "EyeWhiteL", OnaipUI.Circle, Color.white, new Vector2(-72, 22), new Vector2(96, 96));
        OnaipUI.Img(d, "EyeWhiteR", OnaipUI.Circle, Color.white, new Vector2(72, 22), new Vector2(96, 96));
        pupilL = OnaipUI.Img(d, "PupilL", OnaipUI.Circle, OnaipUI.Ink, new Vector2(-72, 14), new Vector2(46, 46));
        pupilR = OnaipUI.Img(d, "PupilR", OnaipUI.Circle, OnaipUI.Ink, new Vector2(72, 14), new Vector2(46, 46));
        OnaipUI.Img(pupilL.transform, "Shine", OnaipUI.Circle, Color.white, new Vector2(8, 8), new Vector2(12, 12));
        OnaipUI.Img(pupilR.transform, "Shine", OnaipUI.Circle, Color.white, new Vector2(8, 8), new Vector2(12, 12));
        browL = OnaipUI.Img(d, "BrowL", OnaipUI.Rounded, OnaipUI.Ink, new Vector2(-72, 94), new Vector2(100, 18));
        browR = OnaipUI.Img(d, "BrowR", OnaipUI.Rounded, OnaipUI.Ink, new Vector2(72, 94), new Vector2(100, 18));
        bowTie = OnaipUI.Node("BowTie", d, new Vector2(0, -205), new Vector2(120, 50));
        OnaipUI.Img(bowTie, "L", OnaipUI.Circle, new Color(0.8f, 0.15f, 0.2f), new Vector2(-30, 0), new Vector2(56, 44));
        OnaipUI.Img(bowTie, "R", OnaipUI.Circle, new Color(0.8f, 0.15f, 0.2f), new Vector2(30, 0), new Vector2(56, 44));
        OnaipUI.Img(bowTie, "Knot", OnaipUI.Circle, new Color(0.6f, 0.1f, 0.15f), Vector2.zero, new Vector2(26, 26));
        onaipHair = OnaipUI.Img(d, "Hair", OnaipUI.Circle, new Color(0.3f, 0.21f, 0.2f), Vector2.zero, new Vector2(374, 374));
        OnaipUI.Img(onaipHair.transform, "HairShine", OnaipUI.Glow, new Color(1f, 1f, 1f, 0.12f), new Vector2(-60, 90), new Vector2(200, 120));
        if (onaipIsArt)
        {
            onaipDrawn.gameObject.SetActive(false);
            onaipArt = OnaipUI.Img(onaip, "OnaipArt", onaipBackSprite, Color.white, Vector2.zero, new Vector2(700, 820));
            onaipArt.preserveAspect = true;
            // 노려볼 때 눈동자가 빨갛게 빛난다 (앞모습 그림의 눈동자 위치)
            eyeGlowL = OnaipUI.Img(onaip, "EyeGlowL", OnaipUI.Glow, new Color(1f, 0.1f, 0.1f, 0f), new Vector2(-162, 113), new Vector2(190, 190));
            eyeGlowR = OnaipUI.Img(onaip, "EyeGlowR", OnaipUI.Glow, new Color(1f, 0.1f, 0.1f, 0f), new Vector2(166, 117), new Vector2(190, 190));
        }
        if (movement >= 4)
        {
            redAura = OnaipUI.Img(c, "RedAura", OnaipUI.Glow, new Color(1f, 0.08f, 0.1f, 0.4f), new Vector2(0, onaipBaseY + 40), new Vector2(1250, 1250));
            redAuraRing = OnaipUI.Img(c, "RedAuraInner", OnaipUI.Glow, new Color(1f, 0.15f, 0.1f, 0.5f), new Vector2(0, onaipBaseY + 20), new Vector2(820, 900));
            redAura.transform.SetSiblingIndex(onaip.GetSiblingIndex());
            redAuraRing.transform.SetSiblingIndex(onaip.GetSiblingIndex());
        }
        onaipSay = OnaipUI.Shadowed(OnaipUI.Label(onaip, "", 110, new Color(1f, 0.25f, 0.25f), onaipIsArt ? new Vector2(400, 260) : new Vector2(270, 130), new Vector2(260, 140), TextAnchor.MiddleLeft), 5f, 0.7f);

        // ----- 피아노 -----
        if (onaipIsArt) { }   // 오나이프 자신이 피아노
        else if (pianoSprite)
            OnaipUI.Img(c, "PianoArt", pianoSprite, Color.white, new Vector2(0, -210), new Vector2(1100, 300)).preserveAspect = true;
        else
        {
            OnaipUI.Img(c, "PianoShadow", OnaipUI.Glow, new Color(0, 0, 0, 0.6f), new Vector2(0, -330), new Vector2(1300, 160));
            var piano = OnaipUI.Img(c, "Piano", OnaipUI.Rounded, new Color(0.06f, 0.05f, 0.06f), new Vector2(0, -200), new Vector2(1060, 230));
            OnaipUI.Img(piano.transform, "Gloss", OnaipUI.GradTop, new Color(1, 1, 1, 0.12f), new Vector2(0, 80), new Vector2(1040, 60));
            OnaipUI.Img(piano.transform, "Brand", OnaipUI.Rounded, Gold, new Vector2(0, 92), new Vector2(120, 8));
            for (int k = 0; k < WhiteKeys; k++)
            {
                whiteKey[k] = OnaipUI.Img(piano.transform, "WhiteKey", OnaipUI.Rounded, Cream, new Vector2(-448 + k * 56, -24), new Vector2(52, 140));
                whiteKey[k].type = Image.Type.Simple;
                whiteKey[k].sprite = OnaipUI.White;
            }
            int[] blackAfter = { 0, 1, 3, 4, 5, 7, 8, 10, 11, 12, 14, 15 };
            foreach (var k in blackAfter)
                blackKey[k] = OnaipUI.Img(piano.transform, "BlackKey", OnaipUI.White, new Color(0.08f, 0.07f, 0.08f), new Vector2(-420 + k * 56, 12), new Vector2(32, 86));
        }
        notesLayer = OnaipUI.Node("FloatingNotes", c, Vector2.zero, new Vector2(ScreenW, ScreenH));

        // ----- HELP 신호 (그 방향 가장자리) -----
        Vector2[] edge = { new Vector2(-820, 0), new Vector2(820, 0), new Vector2(0, 340), new Vector2(0, -420) };
        for (int i = 0; i < zones.Length; i++)
        {
            var glowImg = OnaipUI.Img(c, "HelpGlow", OnaipUI.Glow, new Color(1f, 0.2f, 0.2f, 0.7f), edge[i], new Vector2(360, 260));
            zones[i].edgeHelp = OnaipUI.Shadowed(OnaipUI.Label(glowImg.transform, $"{zones[i].edgeArrow}\nHELP!", 46, Color.white, Vector2.zero, new Vector2(240, 120)), 3f, 0.8f);
            glowImg.gameObject.SetActive(false);
        }

        // 2악장: 찢긴 조각이 있는 방향 표시
        Vector2[] scrapHint = { new Vector2(-820, -170), new Vector2(820, -170), new Vector2(260, 340), new Vector2(260, -420) };
        for (int i = 0; i < zones.Length; i++)
        {
            var node = OnaipUI.Node("ScrapHint", c, scrapHint[i], new Vector2(160, 150));
            OnaipUI.Img(node, "Glow", OnaipUI.Glow, new Color(1f, 0.85f, 0.4f, 0.6f), Vector2.zero, new Vector2(200, 180));
            var paper = OnaipUI.Img(node, "Paper", TornPaper, Cream, new Vector2(0, 14), new Vector2(80, 80));
            paper.rectTransform.localRotation = Quaternion.Euler(0, 0, 12);
            OnaipUI.Img(paper.transform, "Fruit", FruitArt(i), zones[i].color, Vector2.zero, new Vector2(46, 46));
            OnaipUI.Shadowed(OnaipUI.Label(node, $"{zones[i].edgeArrow} 조각", 28, Color.white, new Vector2(0, -52), new Vector2(200, 40)), 2f, 0.8f);
            zones[i].edgeScrap = node.gameObject;
            node.gameObject.SetActive(false);
        }

        hintLabel = OnaipUI.Label(c, "← ↑ → ↓  구역 보기        Space  연습 기록장", 26, new Color(1, 1, 1, 0.55f), new Vector2(560, -500), new Vector2(1200, 40));

        // ----- 오나이프의 시선: 빨간 부채꼴 빛 -----
        gazeFan = OnaipUI.Img(c, "GazeLight", OnaipUI.Fan, new Color(1f, 0.1f, 0.1f, 0f), Vector2.zero, new Vector2(1500, 1000));
        gazeFan.rectTransform.pivot = new Vector2(0.5f, 1f);
        gazeFan.rectTransform.anchoredPosition = new Vector2(0, onaipIsArt ? 70 : 175);
        gazeFan.transform.SetSiblingIndex(onaip.GetSiblingIndex());   // 빛은 오나이프 뒤에서 퍼져 나온다
        watchTint = OnaipUI.Img(c, "WatchTint", OnaipUI.Vignette, new Color(1f, 0f, 0f, 0f), Vector2.zero, new Vector2(ScreenW * 1.15f, ScreenH * 1.25f));
        AddVignette(c, 0.75f);
    }

    void BuildZone(Zone z)
    {
        int i = (int)z.id;
        var deep = Color.Lerp(z.color, Color.black, 0.72f);
        var v = MakeWall(z.title, ViewRotation(i), deep);
        z.wall = v.gameObject;
        var bgArt = zoneBackgroundSprites != null && i < zoneBackgroundSprites.Length ? zoneBackgroundSprites[i] : null;
        if (bgArt) OnaipUI.Img(v, "BackgroundArt", bgArt, Color.white, Vector2.zero, new Vector2(ScreenW, ScreenH));
        else
        {
            OnaipUI.Img(v, "Glow", OnaipUI.Glow, new Color(z.color.r, z.color.g, z.color.b, 0.55f), new Vector2(0, 40), new Vector2(1600, 1300));
        }
        z.frame = OnaipUI.Img(v, "Frame", OnaipUI.Vignette, new Color(z.color.r, z.color.g, z.color.b, 0.6f), Vector2.zero, new Vector2(ScreenW * 1.1f, ScreenH * 1.15f));

        OnaipUI.Shadowed(OnaipUI.Label(v, z.title, 64, Cream, new Vector2(0, 380), new Vector2(1200, 90)), 4f);

        // 구역 마스코트: 동그란 몸 + 기호 + 눈 + 입
        z.mascot = OnaipUI.Node("Mascot", v, new Vector2(0, 80), new Vector2(340, 340));
        OnaipUI.Img(z.mascot, "Shadow", OnaipUI.Glow, new Color(0, 0, 0, 0.5f), new Vector2(0, -190), new Vector2(360, 90));
        z.mascotBody = OnaipUI.Img(z.mascot, "Body", OnaipUI.Circle, z.color, Vector2.zero, new Vector2(320, 320));
        OnaipUI.Img(z.mascot, "Shine", OnaipUI.Glow, new Color(1, 1, 1, 0.35f), new Vector2(-70, 80), new Vector2(160, 120));
        if (z.glyph != null)
            OnaipUI.Shadowed(OnaipUI.Label(z.mascot, z.glyph, z.glyph.Length > 3 ? 64 : 120, Color.white, new Vector2(0, -50), new Vector2(320, 150), TextAnchor.MiddleCenter, FontStyle.Italic), 3f, 0.3f);
        else
        {
            OnaipUI.Img(z.mascot, "Quarter", OnaipUI.Symbol(OnaipUI.Sym.Quarter), Color.white, new Vector2(-40, -50), new Vector2(70, 105));
            OnaipUI.Img(z.mascot, "Rest", OnaipUI.Symbol(OnaipUI.Sym.Rest), Color.white, new Vector2(40, -50), new Vector2(70, 105));
        }
        foreach (float ex in new[] { -55f, 55f })
        {
            var eye = OnaipUI.Img(z.mascot, "Eye", OnaipUI.Circle, Color.white, new Vector2(ex, 70), new Vector2(64, 70));
            OnaipUI.Img(eye.transform, "Pupil", OnaipUI.Circle, OnaipUI.Ink, new Vector2(0, -6), new Vector2(30, 34));
        }
        z.mouth = OnaipUI.Img(z.mascot, "Mouth", OnaipUI.Rounded, OnaipUI.Ink, new Vector2(0, 18), new Vector2(46, 12)).rectTransform;

        // 배고픔
        OnaipUI.Img(v, "FruitIcon", FruitArt(i), z.color, new Vector2(-400, -200), new Vector2(70, 70));
        OnaipUI.Bar(v, new Vector2(40, -200), new Vector2(760, 34), new Color(1, 1, 1, 0.15f), z.color, out z.hungerFill);
        z.status = OnaipUI.Shadowed(OnaipUI.Label(v, "", 48, Cream, new Vector2(0, -290), new Vector2(1400, 70)), 3f);
        // 2악장: 찢겨 날아온 기록장 조각 (클릭해서 되찾기)
        z.scrap = OnaipUI.Node("TornScrap", v, new Vector2(560, 110), new Vector2(260, 300));
        OnaipUI.Img(z.scrap, "Glow", OnaipUI.Glow, new Color(1f, 0.85f, 0.4f, 0.7f), Vector2.zero, new Vector2(380, 380));
        OnaipUI.Img(z.scrap, "Shadow", TornPaper, new Color(0, 0, 0, 0.35f), new Vector2(10, 8), new Vector2(230, 230));
        var scrapPaper = OnaipUI.Img(z.scrap, "Paper", TornPaper, Cream, new Vector2(0, 20), new Vector2(230, 230), true);
        OnaipUI.Img(scrapPaper.transform, "Fruit", FruitArt(i), z.color, Vector2.zero, new Vector2(140, 140));
        OnaipUI.Shadowed(OnaipUI.Label(z.scrap, "클릭해서 줍기!", 32, Gold, new Vector2(0, -115), new Vector2(300, 44)), 2f, 0.8f);
        var zr = z;
        OnaipUI.Click(scrapPaper).onDown = () =>
        {
            if (phase == Phase.Playing && zr.torn && !moving && viewIndex == (int)zr.id) Retrieve(zr);
        };
        z.scrap.gameObject.SetActive(false);

        OnaipUI.Label(v, z.backHint + "  돌아보기", 26, new Color(1, 1, 1, 0.45f), new Vector2(0, -480), new Vector2(800, 40));
        AddVignette(v, 0.6f);
    }

    void BuildBook()
    {
        bookView = OnaipUI.Stretch("BookView", root);
        OnaipUI.Img(bookView, "Desk", OnaipUI.White, new Color(0.3f, 0.18f, 0.11f), Vector2.zero, new Vector2(8000, 8000));
        OnaipUI.Img(bookView, "DeskLight", OnaipUI.Glow, new Color(1f, 0.8f, 0.55f, 0.45f), new Vector2(0, -40), new Vector2(2400, 1500));
        OnaipUI.Img(bookView, "BookShadow", OnaipUI.Rounded, new Color(0, 0, 0, 0.45f), new Vector2(14, -60), new Vector2(1560, 800));
        var cover = OnaipUI.Img(bookView, "Cover", OnaipUI.Rounded, new Color(0.25f, 0.38f, 0.68f), new Vector2(0, -40), new Vector2(1560, 800));
        var page = OnaipUI.Img(cover.transform, "Page", OnaipUI.Rounded, new Color(1f, 0.98f, 0.93f), Vector2.zero, new Vector2(1520, 760));
        var p = page.transform;
        for (int k = 0; k < 12; k++)
            OnaipUI.Img(p, "Rule", OnaipUI.White, new Color(0.3f, 0.5f, 0.8f, 0.08f), new Vector2(0, 300 - k * 56), new Vector2(1500, 2));
        OnaipUI.Label(p, "연습 기록장", 60, OnaipUI.Ink, new Vector2(0, 300), new Vector2(1000, 80));
        OnaipUI.Img(p, "Spine", OnaipUI.GradTop, new Color(0, 0, 0, 0.12f), Vector2.zero, new Vector2(10, 740));
        for (int i = 0; i < zones.Length; i++)
        {
            var z = zones[i];
            float x = -540 + i * 360;
            z.fruitBack = OnaipUI.Img(p, "Fruit", FruitArt(i), new Color(0.88f, 0.88f, 0.88f), new Vector2(x, 50), new Vector2(250, 250));
            z.fruitFill = OnaipUI.Img(z.fruitBack.transform, "Paint", FruitArt(i), z.color, Vector2.zero, new Vector2(250, 250));
            z.fruitFill.type = Image.Type.Filled;
            z.fruitFill.fillMethod = Image.FillMethod.Vertical;
            z.fruitFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            z.fruitFill.fillAmount = 0f;
            z.bookLabel = OnaipUI.Label(p, $"{z.fruitName}\n<size=24><color=#8A8580>{z.title}</color></size>", 40, OnaipUI.Ink, new Vector2(x, -140), new Vector2(300, 90)).rectTransform;
            // 2악장: 찢겨 나간 자리 (책상이 보인다)
            var hole = OnaipUI.Node("TornHole", p, new Vector2(x, 50), new Vector2(280, 280));
            OnaipUI.Img(hole, "Hole", TornPaper, new Color(0.3f, 0.18f, 0.11f), Vector2.zero, new Vector2(270, 270));
            OnaipUI.Shadowed(OnaipUI.Label(hole, $"찢겨 나감!\n<size=26>{z.edgeArrow} {z.title}</size>", 36, Cream, Vector2.zero, new Vector2(240, 110)), 2f, 0.6f);
            z.tornHole = hole.gameObject;
            hole.gameObject.SetActive(false);
            var zz = z;
            var click = OnaipUI.Click(z.fruitBack);
            click.onDown = () => { zz.holding = true; };
            click.onUp = () => { zz.holding = false; zz.lockUntilRelease = false; };
        }
        bookHelpText = OnaipUI.Label(p, "", 34, OnaipUI.Danger, new Vector2(0, -250), new Vector2(1200, 50));
        OnaipUI.Label(p, "Space  덮기", 28, new Color(0, 0, 0, 0.35f), new Vector2(0, -330), new Vector2(600, 40));

        // 기록장 너머로 새어 들어오는 오나이프의 빛 (화면 위쪽에서 내려옴)
        bookFan = OnaipUI.Img(bookView, "LeakingLight", OnaipUI.Fan, new Color(1f, 0.1f, 0.1f, 0f), Vector2.zero, new Vector2(2200, 1300));
        bookFan.rectTransform.pivot = new Vector2(0.5f, 1f);
        bookFan.rectTransform.anchoredPosition = new Vector2(0, 760);
        OnaipUI.Img(bookView, "Vignette", OnaipUI.Vignette, new Color(0, 0, 0, 0.7f), Vector2.zero, new Vector2(ScreenW * 1.2f, ScreenH * 1.3f));
        bookView.gameObject.SetActive(false);
    }

    void ShowOverlay(string title, string body, string hint, System.Action onClick)
    {
        if (overlay) Destroy(overlay.gameObject);
        overlay = OnaipUI.Img(root, "Overlay", OnaipUI.White, new Color(0.05f, 0.04f, 0.07f, 0.92f), Vector2.zero, new Vector2(8000, 8000), true);
        var t = overlay.transform;
        OnaipUI.Img(t, "Glow", OnaipUI.Glow, new Color(1f, 0.75f, 0.4f, 0.25f), new Vector2(0, 250), new Vector2(1600, 700));
        var titleText = OnaipUI.Shadowed(OnaipUI.Label(t, title, 96, Gold, new Vector2(0, 340), new Vector2(1700, 130)), 5f, 0.6f);
        OnaipPop.Play(titleText.transform, 0.5f, 0.5f);
        OnaipUI.Label(t, body, 31, new Color(1, 1, 1, 0.9f), new Vector2(0, 10), new Vector2(1600, 500));
        var h = OnaipUI.Label(t, hint, 40, Cream, new Vector2(0, -390), new Vector2(1200, 60));
        h.gameObject.AddComponent<OnaipBlink>();
        overlayReadyAt = Time.unscaledTime + 0.6f;
        OnaipUI.Click(overlay).onDown = () => { if (Time.unscaledTime >= overlayReadyAt) onClick(); };
    }

    // ======================= 진행 =======================
    void StartGame()
    {
        if (overlay) { Destroy(overlay.gameObject); overlay = null; }
        phase = Phase.Playing;
        anger = 0;
        playTime = 0;
        calmTimer = 0; calmTick = 0;
        foreach (var z in zones)
        {
            z.hunger = Random.Range(startHungerRange.x, startHungerRange.y);
            z.rate = Random.Range(hungerRateRange.x, hungerRateRange.y);
            z.problem = false;
            z.fruitProgress = 0;
        }
        dark = false; goingDark = false; lightCharge = 0f;
        anomaly = 0; anomalyBlend = 0f; anomalyTimer = firstAnomalyDelay; pendingThunder.Clear();
        for (int i = 0; i < bookSlot.Length; i++) bookSlot[i] = i;
        blackoutTimer = firstBlackoutDelay;
        if (darkness) darkness.color = Color.clear;
        gaze = Gaze.Away;
        gazeTimer = Random.Range(gazeAwayRange.x, gazeAwayRange.y) + 2f;
        ApplyGazeVisual();
        viewIndex = -1; moving = false; cam.transform.rotation = ViewRotation(-1);
        ShowWalls(-1);
        SetBook(false);
        pendingNotes.Clear();
        conductor.Begin(AudioSettings.dspTime + 0.5);
    }

    void Update()
    {
        var skipKb = Keyboard.current;
        if (!debugMode && skipKb != null && skipKb.rKey.wasPressedThisFrame && (skipKb.leftCtrlKey.isPressed || skipKb.rightCtrlKey.isPressed))
            SkipMovement();
        if (debugMode && debugHelp && skipKb != null && skipKb.f1Key.wasPressedThisFrame)
            debugHelp.gameObject.SetActive(!debugHelp.gameObject.activeSelf);
        UpdateShake();
        UpdateFlash();
        UpdateAmbient();
        UpdateStorm(Time.deltaTime);
        if (calmText)
        {
            calmShowT = Mathf.Max(0f, calmShowT - Time.deltaTime);
            var cc = calmText.color; cc.a = Mathf.Clamp01(calmShowT * 1.5f); calmText.color = cc;
        }
        if (phase == Phase.Cutscene) { UpdateCutscene(); return; }
        if (phase != Phase.Playing) return;

        float dt = Time.deltaTime;
        playTime += dt;
        float prog = conductor.Progress;
        if (debugMode) HandleDebugKeys();
        UpdateGaze(dt);
        UpdateGazeVisual();
        HandleInput();
        UpdateCamera(dt);
        UpdateNotes();

        float ramp = Mathf.Lerp(1f, hungerRampAtEnd, prog);
        int problems = 0;
        foreach (var z in zones) if (z.problem) problems++;
        // help 1곳마다 나머지 구역의 배고픔 속도 -25% (합연산: 3곳이면 -75%)
        float slow = Mathf.Max(0f, 1f - slowdownPerHelp * problems);
        foreach (var z in zones)
        {
            if (z.problem) continue;
            int zi = (int)z.id;
            float scale = zoneHungerScale != null && zi < zoneHungerScale.Length ? zoneHungerScale[zi] : 1f;
            float mvScale = movement >= 4 ? movement4HungerScale : movement == 3 ? movement3HungerScale : 1f;   // 3·4악장은 배고픔이 천천히
            if (!debugMode) z.hunger += z.rate * scale * ramp * slow * mvScale * dt;   // 디버그: 배고픔이 오르지 않음
            if (z.hunger >= 100f) { TriggerProblem(z); problems++; }
        }

        UpdateBlackout(dt);
        UpdateAnomaly(dt);
        UpdateBookSlots(dt);
        UpdateFruits(dt);
        MaybeStartMinigame();

        if (problems > 0)
        {
            anger += angerPerProblemPerSec * problems * dt;
            calmTimer = 0f; calmTick = 0f;
        }
        else
        {
            // help 없이 잠잠한 시간이 이어지면 주기적으로 분노가 가라앉는다
            calmTimer += dt;
            if (calmTimer >= calmDelay && anger > 0f)
            {
                calmTick += dt;
                if (calmTick >= calmInterval)
                {
                    calmTick = 0f;
                    anger -= calmAmount;
                    calmText.text = $"오나이프가 조금 진정했다  분노 -{calmAmount:0}";
                    calmShowT = 2f;
                    OnaipPop.Play(calmText.transform, 0.25f, 0.7f);
                }
            }
        }
        anger = Mathf.Clamp(anger, 0f, debugMode ? 90f : 100f);   // 디버그: 분노로 게임 오버되지 않음

        RefreshUI(prog, problems);
        if (anger >= 100f) EndGame(false);
    }

    // ======================= 살아 있는 연출 =======================
    void UpdateAmbient()
    {
        if (onaip == null) return;
        float t = Time.time;
        // 후광이 은은하게 맥동
        if (halo) halo.color = new Color(Gold.r, Gold.g, Gold.b, 0.75f + 0.25f * Mathf.Sin(t * 2.2f));
        // 구역 마스코트: 둥실둥실, 배고프면 덜덜 떨고 입을 벌림
        if (zones == null) return;
        foreach (var z in zones)
        {
            if (z.mascot == null) continue;
            float bob = Mathf.Sin(t * 2.4f + (int)z.id) * 12f;
            float shiver = z.problem ? Mathf.Sin(t * 45f) * 9f : 0f;
            z.mascot.anchoredPosition = new Vector2(shiver, 80 + bob);
            float squash = 1f + Mathf.Sin(t * 2.4f + (int)z.id) * 0.025f;
            z.mascot.localScale = new Vector3(2f - squash, squash, 1f);
            bool hungry = z.problem || z.hunger > 70f;
            z.mouth.sizeDelta = hungry ? new Vector2(40, 40) : new Vector2(46, 12);
            if (z.torn && z.scrap)
            {
                z.scrap.anchoredPosition = new Vector2(560f, 110f + Mathf.Sin(t * 2.2f + (int)z.id) * 14f);
                z.scrap.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 1.7f + (int)z.id) * 10f);
            }
            z.mascotBody.color = z.problem ? Color.Lerp(z.color, new Color(0.55f, 0.55f, 0.6f), 0.35f + 0.15f * Mathf.Sin(t * 8f)) : z.color;
        }
    }

    // 예약된 멜로디가 실제로 울리는 순간: 건반에 불이 들어오고 음표가 떠오른다
    void UpdateNotes()
    {
        double now = AudioSettings.dspTime;
        for (int i = pendingNotes.Count - 1; i >= 0; i--)
        {
            var n = pendingNotes[i];
            if (n.t > now) continue;
            pendingNotes.RemoveAt(i);
            onaipBeat = 1f;
            if (onaipIsArt)
            {
                if (centerWall && centerWall.activeInHierarchy && !bookOpen)
                    SpawnFloatingNote(new Vector2(Random.Range(-260f, 260f), Random.Range(60f, 200f)));
                continue;
            }
            if (pianoSprite || whiteKey[0] == null) continue;
            int m = n.midi;
            while (m < 60) m += 12;
            while (m > 88) m -= 12;
            int oct = (m - 60) / 12, pc = (m - 60) % 12;
            int[] whiteOf = { 0, 0, 1, 1, 2, 3, 3, 4, 4, 5, 5, 6 };
            bool black = pc == 1 || pc == 3 || pc == 6 || pc == 8 || pc == 10;
            int w = Mathf.Clamp(oct * 7 + whiteOf[pc], 0, WhiteKeys - 1);
            if (black && blackKey[w] != null) blackFlash[w] = 1f; else whiteFlash[w] = 1f;
            if (centerWall && centerWall.activeInHierarchy && !bookOpen) SpawnFloatingNote(new Vector2(-448 + w * 56, -60));
        }
        for (int k = 0; k < WhiteKeys; k++)
        {
            if (whiteKey[k] == null) continue;
            whiteFlash[k] = Mathf.Max(0f, whiteFlash[k] - Time.deltaTime * 3.5f);
            whiteKey[k].color = Color.Lerp(Cream, Gold, whiteFlash[k]);
            if (blackKey[k] != null)
            {
                blackFlash[k] = Mathf.Max(0f, blackFlash[k] - Time.deltaTime * 3.5f);
                blackKey[k].color = Color.Lerp(new Color(0.08f, 0.07f, 0.08f), Gold, blackFlash[k]);
            }
        }
        onaipBeat = Mathf.Max(0f, onaipBeat - Time.deltaTime * 6f);
    }

    void SpawnFloatingNote(Vector2 pos)
    {
        var col = NoteColors[Random.Range(0, NoteColors.Length)];
        var img = OnaipUI.Img(notesLayer, "FloatNote", OnaipUI.Symbol(Random.value < 0.5f ? OnaipUI.Sym.Quarter : OnaipUI.Sym.Half), col, pos, new Vector2(44, 66));
        var glowImg = OnaipUI.Img(img.transform, "Glow", OnaipUI.Glow, new Color(col.r, col.g, col.b, 0.5f), new Vector2(0, -10), new Vector2(90, 90));
        glowImg.transform.SetAsFirstSibling();
        var p = img.gameObject.AddComponent<OnaipParticle>();
        p.velocity = new Vector2(Random.Range(-60f, 60f), Random.Range(170f, 240f));
        p.life = 1.8f;
        p.sway = 30f;
        p.shrink = false;
        p.spin = Random.Range(-30f, 30f);
    }

    // ======================= 입력·카메라 =======================
    void HandleInput()
    {
        var kb = Keyboard.current;
        if (kb == null || moving || minigameZone >= 0) return;

        bool left = kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
        bool right = kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
        bool up = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
        bool down = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
        bool space = kb.spaceKey.wasPressedThisFrame;

        if (bookOpen)
        {
            if (space || kb.escapeKey.wasPressedThisFrame) SetBook(false);
            return;
        }
        if (viewIndex < 0)
        {
            if (space) { SetBook(true); return; }
            if (left) MoveTo(0);
            else if (right) MoveTo(1);
            else if (up) MoveTo(2);
            else if (down) MoveTo(3);
        }
        else
        {
            bool back = (viewIndex == 0 && right) || (viewIndex == 1 && left) || (viewIndex == 2 && down) || (viewIndex == 3 && up);
            if (back) MoveTo(-1);
        }
    }

    void MoveTo(int index)
    {
        moving = true;
        moveT = 0f;
        moveTarget = index;
        rotFrom = ViewRotation(viewIndex);
        rotTo = ViewRotation(index);
        ShowWalls(viewIndex, index);
    }

    // 제자리에서 고개를 90도 돌린다 (살짝 고개가 숙여졌다 돌아오는 느낌 포함)
    void UpdateCamera(float dt)
    {
        var roll = Quaternion.Euler(0, 0, anomalyRoll);   // 4악장 이상현상: 기울어짐
        if (!moving) { cam.transform.rotation = ViewRotation(viewIndex) * roll; return; }
        moveT += dt / moveSeconds;
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(moveT));
        float nod = Mathf.Sin(Mathf.Clamp01(moveT) * Mathf.PI) * 2.5f;
        cam.transform.rotation = Quaternion.Slerp(rotFrom, rotTo, k) * Quaternion.Euler(nod, 0, 0) * roll;
        if (moveT >= 1f)
        {
            moving = false;
            viewIndex = moveTarget;
            cam.transform.rotation = rotTo * roll;
            ShowWalls(viewIndex);
        }
    }

    void SetBook(bool open)
    {
        bookOpen = open;
        bookView.gameObject.SetActive(open);
        if (open) OnaipPop.Play(bookView.Find("Cover"), 0.25f, 0.92f);
        if (!open) foreach (var z in zones) { z.holding = false; z.lockUntilRelease = false; }
    }

    // ======================= 시스템 =======================
    bool AnyProblem()
    {
        foreach (var z in zones) if (z.problem) return true;
        return false;
    }

    void TriggerProblem(Zone z)
    {
        z.problem = true;
        z.hunger = 100f;
        z.fruitProgress = 0f;
        if (z.id == OnaipZone.KeySignature) KeyShift = Random.value < 0.5f ? 1 : -1;
        synth.PlayNow(synth.Alert, 0.9f);
    }

    void UpdateFruits(float dt)
    {
        if (!bookOpen) return;
        // 오나이프가 완전히 돌아본 순간 기록장이 펼쳐져 있으면 칠하고 있지 않아도 발각
        if (gaze == Gaze.Watch) { Caught(null); return; }
        if (dark) return;   // 3악장 정전: 사람은 어둠 속에서 그림을 그릴 수 없다
        foreach (var z in zones)
        {
            if (!z.holding || z.lockUntilRelease || z.problem || z.torn) continue;
            if (gaze == Gaze.Watch) { Caught(z); continue; }
            z.fruitProgress += dt / fruitHoldSeconds;
            if (z.fruitProgress >= 1f)
            {
                z.fruitProgress = 0f;
                z.hunger = Mathf.Max(0f, z.hunger - fruitFeed);
                synth.PlayNow(synth.Pop, 0.9f);
                OnaipUI.Burst(z.fruitBack.transform.parent, z.fruitBack.rectTransform.anchoredPosition, z.color, 18, 600f, 30f);
                OnaipPop.Play(z.fruitBack.transform, 0.3f, 0.8f);
                Flash($"{z.title} 구역: {z.fruitName} 냠냠!", z.color);
            }
        }
    }

    void Caught(Zone z)
    {
        // 2악장: 칠하던 과일(없으면 아무 과일)을 찢어 버린다
        Zone painting = z;
        if (painting == null)
            foreach (var zz in zones) if (zz.holding && !zz.lockUntilRelease && !zz.torn && !zz.problem) { painting = zz; break; }
        string tearMsg = null;
        if (TearOn)
        {
            var target = painting != null && !painting.torn ? painting : RandomUntorn();
            if (target != null) { Tear(target, false); tearMsg = $"기록장이 찢겼다!  {target.fruitName} 조각 → {target.edgeArrow} {target.title}"; }
        }
        bool help = AnyProblem();
        float add = help ? caughtAngerDuringHelp : caughtAnger;
        anger = Mathf.Min(100f, anger + add);
        foreach (var zz in zones) if (zz.holding || zz == z) { zz.fruitProgress = 0f; zz.lockUntilRelease = true; }
        SetBook(false); // 기록장이 덮이고 오나이프와 눈이 마주친다
        StartCutscene(add, tearMsg);
    }

    // ======================= 발각 컷씬 (3초) =======================
    // Onaip_angry 그림 + piano_E2_fermata_pedal 소리. 그동안 음악·게이지·시선 타이머 전부 멈춤.
    void StartCutscene(float addedAnger, string extra = null)
    {
        phase = Phase.Cutscene;
        cutsceneT = 0f;
        conductor.Pause();
        pendingNotes.Clear();
        foreach (var z in zones) z.holding = false;

        if (cutscene) Destroy(cutscene.gameObject);
        cutscene = OnaipUI.Stretch("CaughtCutscene", root);
        OnaipUI.Img(cutscene, "White", OnaipUI.White, Color.white, Vector2.zero, new Vector2(8000, 8000), true);
        var tex = Resources.Load<Texture2D>("Onaip/Onaip_angry");
        if (tex)
        {
            var rawRt = OnaipUI.Node("Angry", cutscene, Vector2.zero, new Vector2(ScreenW, ScreenW * tex.height / tex.width));
            var raw = rawRt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            OnaipPop.Play(rawRt, 0.35f, 1.6f);   // 쾅! 하고 눈이 들이닥친다
        }
        var msg = OnaipUI.Shadowed(OnaipUI.Label(cutscene, $"들켰다!   분노 +{addedAnger:0}", 64, OnaipUI.Danger, new Vector2(0, -400), new Vector2(1400, 90)), 3f, 0.25f);
        OnaipPop.Play(msg.transform, 0.4f, 0.4f);
        if (extra != null)
        {
            var ex = OnaipUI.Label(cutscene, extra, 44, new Color(0.55f, 0.3f, 0.15f), new Vector2(0, -480), new Vector2(1600, 60));
            OnaipPop.Play(ex.transform, 0.4f, 0.4f);
        }

        var clip = Resources.Load<AudioClip>("Audio/piano_E2_fermata_pedal");
        if (clip)
        {
            if (sfxSource == null) { sfxSource = gameObject.AddComponent<AudioSource>(); sfxSource.playOnAwake = false; sfxSource.spatialBlend = 0f; }
            sfxSource.PlayOneShot(clip);
        }
        else synth.PlayNow(synth.Caught, 1f);
        Shake(0.5f, 26f);
    }

    void UpdateCutscene()
    {
        cutsceneT += Time.deltaTime;
        if (cutsceneT < CutsceneSeconds) return;
        if (cutscene) { Destroy(cutscene.gameObject); cutscene = null; }
        if (sfxSource) sfxSource.Stop();
        phase = Phase.Playing;
        // 다시 시작할 때 바로 또 들키지 않도록 오나이프는 등을 돌린 상태로
        gaze = Gaze.Away;
        gazeTimer = Random.Range(gazeAwayRange.x, gazeAwayRange.y);
        ApplyGazeVisual();
        conductor.Resume();
    }

    void UpdateGaze(float dt)
    {
        if (debugMode && gaze == Gaze.Away) return;   // 디버그: 오나이프는 키를 눌렀을 때만 돌아본다
        gazeTimer -= dt;
        if (gazeTimer > 0f) return;
        switch (gaze)
        {
            case Gaze.Away:
                gaze = Gaze.Warn; gazeTimer = gazeWarnSeconds;
                break;
            case Gaze.Warn:
                gaze = Gaze.Watch; gazeTimer = gazeWatchSeconds;
                // 4악장: 가끔 기록장의 과일 자리가 뒤섞인다
                bool doShuffle = debugMode ? debugShuffleOnTurn : Random.value < bookShuffleChance;
                bool doTear = debugMode ? debugTearOnTurn : Random.value < randomTearChance;
                debugShuffleOnTurn = debugTearOnTurn = false;
                if (StormOn && phase == Phase.Playing && doShuffle) ShuffleBook();
                // 2악장: 들키지 않았어도 가끔 기록장을 찢는다 (기록장이 펼쳐져 있으면 어차피 들킴 → 그쪽에서 찢김)
                if (TearOn && !bookOpen && phase == Phase.Playing && doTear)
                {
                    var target = RandomUntorn();
                    if (target != null) Tear(target, true);
                }
                break;
            default:
                gaze = Gaze.Away; gazeTimer = Random.Range(gazeAwayRange.x, gazeAwayRange.y);
                break;
        }
        ApplyGazeVisual();
    }

    void ApplyGazeVisual()
    {
        bool watching = gaze == Gaze.Watch;
        onaipSay.text = watching ? "!!" : "";
        if (watching) OnaipPop.Play(onaipSay.transform, 0.3f, 0.3f);
        pupilL.color = pupilR.color = watching ? new Color(0.85f, 0.1f, 0.12f) : OnaipUI.Ink;
        browL.rectTransform.localRotation = Quaternion.Euler(0, 0, watching ? -20 : 0);
        browR.rectTransform.localRotation = Quaternion.Euler(0, 0, watching ? 20 : 0);
        var c = watchTint.color; c.a = watching ? 0.4f : 0f; watchTint.color = c;
        UpdateGazeVisual();
    }

    // 오나이프가 뒤돌아 피아노를 치다가(뒤통수) 돌아서며 빨간 부채꼴 빛이 플레이어 쪽으로 휩쓸려 온다
    void UpdateGazeVisual()
    {
        if (onaipHair == null) return;
        float turn; // 0 = 완전히 등 돌림, 1 = 플레이어를 정면으로 봄
        switch (gaze)
        {
            case Gaze.Away: turn = 0f; break;
            case Gaze.Warn: turn = 1f - Mathf.Clamp01(gazeTimer / gazeWarnSeconds); break;
            default: turn = 1f; break;
        }

        var hair = onaipHair.rectTransform;
        if (gaze == Gaze.Watch)
        {
            hair.anchoredPosition = new Vector2(0, 165);
            hair.sizeDelta = new Vector2(360, 120);
        }
        else
        {
            hair.anchoredPosition = new Vector2(Mathf.Lerp(0f, 230f, turn), 0);
            hair.sizeDelta = new Vector2(374, 374);
        }
        if (bowTie) bowTie.gameObject.SetActive(turn > 0.5f);
        if (onaipArt)
        {
            onaipArt.sprite = turn < 0.34f ? onaipBackSprite : (turn < 0.8f && onaipSideSprite ? onaipSideSprite : onaipFrontSprite);
            float eg = gaze == Gaze.Watch ? 0.85f + 0.15f * Mathf.Sin(Time.time * 12f) : 0f;
            eyeGlowL.color = eyeGlowR.color = new Color(1f, 0.1f, 0.1f, eg);
        }

        // 숨쉬기 + 피아노 치며 들썩임 + 돌아설 때 옆으로 찌그러짐
        float t = Time.time;
        float breathe = Mathf.Sin(t * 2f) * 0.015f;
        float squashX = Mathf.Lerp(1f, onaipIsArt ? 0.94f : 0.82f, Mathf.Sin(turn * Mathf.PI));
        onaip.localScale = new Vector3(squashX * (1f + breathe * 0.5f), 1f + breathe + (gaze == Gaze.Watch ? 0.04f : 0f), 1f);
        onaip.anchoredPosition = new Vector2(gaze == Gaze.Away ? Mathf.Sin(t * 1.3f) * 6f : 0f, onaipBaseY + onaipBeat * 8f);
        onaip.localRotation = Quaternion.Euler(0, 0, gaze == Gaze.Away ? Mathf.Sin(t * 1.1f) * 1.5f : 0f);

        // 빛: 옆(95도)에서 플레이어 쪽(0도)으로 휩쓸려 오며 밝아진다
        // 옆모습은 화면 왼쪽을 보고 있으므로 빛도 왼쪽(음수 각도)에서 플레이어 쪽으로 돌아온다
        float angle = gaze == Gaze.Watch ? Mathf.Sin(t * 3f) * 3f : Mathf.Lerp(-95f, -18f, turn);
        float alpha = gaze == Gaze.Away ? 0f : gaze == Gaze.Warn ? Mathf.Lerp(0.12f, 0.4f, turn) : 0.55f;
        gazeFan.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
        // 빛이 나오는 위치도 옆모습의 눈(왼쪽) → 앞모습의 눈(가운데)으로 이동
        if (onaipIsArt) gazeFan.rectTransform.anchoredPosition = new Vector2(gaze == Gaze.Watch ? 0f : Mathf.Lerp(-220f, 0f, turn), 70f);
        gazeFan.color = new Color(1f, 0.1f, 0.1f, alpha);

        // 기록장 화면: 위쪽에서 같은 빛이 새어 든다
        bookFan.rectTransform.localRotation = Quaternion.Euler(0, 0, angle * 0.8f);
        bookFan.color = new Color(1f, 0.1f, 0.1f, gaze == Gaze.Watch ? 0.45f : alpha * 0.8f);
    }

    void RefreshUI(float prog, int problems)
    {
        progressFill.fillAmount = prog;
        progressLabel.text = $"{movement}악장  {Mathf.FloorToInt(prog * 100)}%";
        angerFill.fillAmount = anger / 100f;
        float blink = (Mathf.Sin(Time.time * 10f) + 1f) * 0.5f;
        foreach (var z in zones)
        {
            z.hungerFill.fillAmount = z.hunger / 100f;
            z.frame.color = z.problem ? Color.Lerp(new Color(z.color.r, z.color.g, z.color.b, 0.6f), new Color(1f, 0.15f, 0.15f, 0.9f), blink)
                                      : new Color(z.color.r, z.color.g, z.color.b, 0.6f);
            var glowImg = z.edgeHelp.transform.parent.gameObject;
            glowImg.SetActive(z.problem);
            if (z.problem) z.edgeHelp.transform.parent.localScale = Vector3.one * (1f + 0.1f * blink);
            z.status.text = z.problem ? "꼬르륵...  HELP!" : z.hunger > 70f ? "배고파..." : "♪";
            z.status.color = z.problem ? new Color(1f, 0.45f, 0.45f) : Cream;
            z.fruitFill.fillAmount = z.torn ? 0f : z.fruitProgress;
            z.fruitBack.color = z.torn ? Color.clear : z.problem ? new Color(0.88f, 0.88f, 0.88f, 0.35f) : new Color(0.88f, 0.88f, 0.88f, 1f);
            if (z.tornHole) z.tornHole.SetActive(z.torn);
            if (z.edgeScrap)
            {
                z.edgeScrap.SetActive(z.torn);
                if (z.torn) z.edgeScrap.transform.localScale = Vector3.one * (1f + 0.08f * blink);
            }
        }
        if (hintLabel) { var hc = hintLabel.color; hc.a = Mathf.Clamp01(1f - (playTime - 12f) / 3f) * 0.55f; hintLabel.color = hc; }
        if (bookOpen)
        {
            bookHelpText.text = problems > 0 ? $"어딘가에서 HELP!  ({problems}곳)" : "";
            var c = bookHelpText.color; c.a = 0.5f + 0.5f * blink; bookHelpText.color = c;
        }
    }

    // ======================= 미니게임 =======================
    void MaybeStartMinigame()
    {
        if (moving || viewIndex < 0 || minigameZone >= 0) return;
        if (!zones[viewIndex].problem) return;
        minigameZone = viewIndex;
        LoadMinigame(zones[viewIndex].scene);
    }

    void LoadMinigame(string scene)
    {
        loadedScene = scene;
        SceneManager.LoadSceneAsync(scene, LoadSceneMode.Additive);
    }

    void UnloadMinigame()
    {
        if (string.IsNullOrEmpty(loadedScene)) return;
        var s = SceneManager.GetSceneByName(loadedScene);
        if (s.isLoaded) SceneManager.UnloadSceneAsync(s);
        loadedScene = null;
    }

    void OnMinigameResult(bool ok)
    {
        if (phase != Phase.Playing || minigameZone < 0) { UnloadMinigame(); return; }
        if (ok)
        {
            UnloadMinigame();
            var z = zones[minigameZone];
            z.problem = false;
            z.hunger = 0f;   // help 해결 시 배고픔 0%로 초기화 (인스펙터 값과 무관)
            z.rate = Random.Range(hungerRateRange.x, hungerRateRange.y);
            minigameZone = -1;
            OnaipUI.Burst(z.mascot.parent, z.mascot.anchoredPosition, z.color, 26, 800f, 40f);
            Flash($"{z.title} 구역 해결!", OnaipUI.Good);
        }
        else
        {
            StartCoroutine(ReloadMinigame(loadedScene));
        }
    }

    IEnumerator ReloadMinigame(string scene)
    {
        var s = SceneManager.GetSceneByName(scene);
        if (s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
        if (phase == Phase.Playing && minigameZone >= 0) LoadMinigame(scene);
    }

    // ======================= 끝 =======================
    void EndGame(bool clear)
    {
        if (phase != Phase.Playing) return;
        phase = clear ? Phase.Clear : Phase.Dead;
        conductor.Stop();
        UnloadMinigame();
        minigameZone = -1;
        SetBook(false);
        RefreshUI(clear ? 1f : conductor.Progress, 0);
        if (BlackoutOn) { dark = false; darkness.color = Color.clear; lightButton.gameObject.SetActive(false); darkHint.text = ""; }
        if (StormOn) { anomaly = 0; anomalyBlend = 0f; glitchT = 0f; anomalyText.text = ""; ApplyAnomalyView(); cam.transform.rotation = ViewRotation(viewIndex); }
        if (clear)
        {
            synth.PlaySuccess();
            OnaipProgress.Unlock(movement + 1);
            ShowOverlay($"{movement}악장 완주!",
                movement >= 4 ? "폭풍 같은 4악장을 끝까지 연주해 냈다!"
                : movement == 3 ? "3악장까지 끝까지 연주해 냈다!\n\n<color=#FFD36B>이제 모든 악장이… 끝났다?</color>"
                              : $"끝까지 연주해 냈다!\n\n<color=#FFD36B>{movement + 1}악장이 열렸습니다</color>",
                "클릭해서 계속", () => StartCoroutine(movement >= 4 ? Finale() : GoToStory(movement)));
        }
        else
        {
            synth.StopAll();
            synth.PlayNow(synth.Caught, 1f);
            Shake(0.6f, 30f);
            ShowOverlay("오나이프가 폭발했다!",
                "\"내 곡을 이렇게 망치다니!!\"\n\n분노 게이지가 가득 찼습니다.\n" +
                $"연주 진행도 {Mathf.FloorToInt(conductor.Progress * 100)}%",
                "클릭해서 다시 도전", Restart);
        }
    }

    void Restart() => SceneManager.LoadScene(gameObject.scene.name);

    // 악장을 마친 뒤의 컷씬으로 (1 = 1악장 후, 2 = 2악장 후)
    IEnumerator GoToStory(int part)
    {
        if (overlay) { Destroy(overlay.gameObject); overlay = null; }
        OnaipProgress.StoryPart = part;
        synth.FadeOut(0.8f);
        var fc = OnaipUI.MakeCanvas("Fade", 200, transform);
        var black = OnaipUI.Img(fc.transform, "Fade", OnaipUI.White, new Color(0, 0, 0, 0), Vector2.zero, new Vector2(8000, 8000));
        float t = 0;
        while (t < 0.9f) { t += Time.unscaledDeltaTime; black.color = new Color(0, 0, 0, Mathf.Clamp01(t / 0.8f)); yield return null; }
        SceneManager.LoadScene("Story");
    }

    // 4악장을 마친 뒤: 지금 화면이 유리창처럼 깨지고 → 엔딩 컷씬
    IEnumerator Finale()
    {
        if (overlay) { Destroy(overlay.gameObject); overlay = null; }
        synth.FadeOut(1.2f);
        yield return new WaitForSeconds(1.4f);
        synth.StopAll();
        synth.FadeTo(1f, 0.05f);
        yield return OnaipGlass.Shatter(this, 300);
        yield return new WaitForSeconds(1.2f);   // 유리 소리가 끝까지 울리도록
        OnaipProgress.StoryPart = 4;
        SceneManager.LoadScene("Story");
    }

    // 2악장을 마친 뒤: (컷씬은 아직 없음) 악장 선택으로
    IEnumerator GoToSelect()
    {
        if (overlay) { Destroy(overlay.gameObject); overlay = null; }
        synth.FadeOut(0.8f);
        var fc = OnaipUI.MakeCanvas("Fade", 200, transform);
        var black = OnaipUI.Img(fc.transform, "Fade", OnaipUI.White, new Color(0, 0, 0, 0), Vector2.zero, new Vector2(8000, 8000));
        float t = 0;
        while (t < 0.9f) { t += Time.unscaledDeltaTime; black.color = new Color(0, 0, 0, Mathf.Clamp01(t / 0.8f)); yield return null; }
        SceneManager.LoadScene("Select");
    }

    // ======================= 2악장: 기록장 찢기 =======================
    Zone RandomUntorn()
    {
        var list = new List<Zone>();
        foreach (var z in zones) if (!z.torn) list.Add(z);
        return list.Count == 0 ? null : list[Random.Range(0, list.Count)];
    }

    void Tear(Zone z, bool randomTear)
    {
        z.torn = true;
        z.fruitProgress = 0f;
        z.holding = false;
        synth.PlayNow(synth.Rip, 1f);
        z.scrap.gameObject.SetActive(true);
        z.scrap.localScale = Vector3.one;
        // 벽이 보일 때만 튀어나오는 연출 (숨은 벽에서 시작하면 작은 채로 멈춘다)
        if (z.scrap.gameObject.activeInHierarchy) OnaipPop.Play(z.scrap, 0.45f, 0.3f);
        if (randomTear)
        {
            Flash($"오나이프가 기록장을 찢었다!  {z.fruitName} 조각 → {z.edgeArrow} {z.title}", new Color(1f, 0.6f, 0.3f));
            Shake(0.3f, 12f);
            // 오나이프 쪽에서 종잇조각이 흩날린다
            OnaipUI.Burst(onaip.parent, onaip.anchoredPosition + new Vector2(0, 120), Cream, 22, 700f, 34f);
        }
    }

    void Retrieve(Zone z)
    {
        z.torn = false;
        z.fruitProgress = 0f;
        OnaipUI.Burst(z.scrap.parent, z.scrap.anchoredPosition, Cream, 18, 600f, 30f);
        z.scrap.gameObject.SetActive(false);
        synth.PlayNow(synth.Pop, 0.9f);
        synth.PlayNow(synth.Piano(79, 0.3f), 0.6f);
        Flash($"{z.fruitName} 조각을 되찾았다!  다시 칠할 수 있어요", z.color);
    }

    // 가장자리가 들쭉날쭉한 종잇조각 / 찢긴 자리
    static Sprite tornPaper;
    static Sprite TornPaper
    {
        get
        {
            if (tornPaper != null) return tornPaper;
            tornPaper = OnaipUI.MakeSprite(OnaipUI.Tex(128, 128, (x, y) =>
            {
                float dx = x - 64f, dy = y - 64f;
                float a = Mathf.Atan2(dy, dx);
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float sq = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                float d = Mathf.Lerp(r, sq, 0.65f);
                float edge = 50f + 3.5f * Mathf.Sin(a * 9f) + 2.5f * Mathf.Sin(a * 23f + 1f) + 3f * Mathf.Abs(Mathf.Sin(a * 31f));
                return Mathf.Clamp01(0.5f + (edge - d));
            }), 0);
            return tornPaper;
        }
    }

    // 테스트용: Ctrl+R = 이 악장을 바로 클리어 처리
    void SkipMovement()
    {
        if (phase == Phase.Clear || phase == Phase.Dead) return;
        if (overlay) { Destroy(overlay.gameObject); overlay = null; }
        if (cutscene) { Destroy(cutscene.gameObject); cutscene = null; }
        phase = Phase.Playing;
        Flash("악장 스킵 (테스트)", Gold);
        EndGame(true);
    }

    // ======================= 디버그 모드 (시연 영상용) =======================
    void BuildDebugHelp()
    {
        debugHelp = OnaipUI.Shadowed(OnaipUI.Label(root,
            "DEBUG   1 찢기   2 정전   3 이상현상   4 과일 뒤섞기   0 이상현상 끝   F1 숨기기",
            22, new Color(1f, 1f, 1f, 0.75f), new Vector2(0, -515), new Vector2(1800, 36)), 2f, 0.8f);
    }

    void HandleDebugKeys()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        // 1: 연습장 찢기 (오나이프가 돌아보면서 찢는다)
        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)
        {
            if (RandomUntorn() == null) Flash("[디버그] 찢을 과일이 없어요. 조각을 먼저 되찾아 주세요", Gold);
            else { debugTearOnTurn = true; DebugTurn(); }
        }
        // 2: 정전 (전등 스위치를 연타해 점등)
        if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
        {
            if (dark || goingDark) Flash("[디버그] 이미 정전 중이에요", Gold);
            else StartCoroutine(GoDark());
        }
        // 3: 이상현상 (상하 → 좌우 → 기울어짐 순서)
        if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame)
        {
            int type = anomaly != 0 ? anomaly % 3 + 1 : debugAnomalyNext;
            StartAnomaly(type);
            debugAnomalyNext = type % 3 + 1;
        }
        // 4: 과일 배치 변경 (오나이프가 돌아보면서 뒤섞는다)
        if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame)
        {
            debugShuffleOnTurn = true;
            DebugTurn();
        }
        // 0: 이상현상 바로 끝내기
        if (kb.digit0Key.wasPressedThisFrame || kb.numpad0Key.wasPressedThisFrame) EndAnomaly();
    }

    // 오나이프를 돌아보게 한다. 이미 노려보는 중이면 예약한 기믹을 바로 실행.
    void DebugTurn()
    {
        if (gaze == Gaze.Watch)
        {
            if (debugShuffleOnTurn) ShuffleBook();
            if (debugTearOnTurn && !bookOpen) { var t = RandomUntorn(); if (t != null) Tear(t, true); }
            debugShuffleOnTurn = debugTearOnTurn = false;
            return;
        }
        if (gaze == Gaze.Away)
        {
            gaze = Gaze.Warn;
            gazeTimer = gazeWarnSeconds;
            ApplyGazeVisual();
        }
    }

    // ======================= 연출 =======================
    void Shake(float seconds, float amp) { shakeT = seconds; shakeAmp = amp; }

    void UpdateShake()
    {
        if (root == null) return;
        if (shakeT > 0f)
        {
            shakeT -= Time.deltaTime;
            float k = shakeAmp * Mathf.Clamp01(shakeT * 3f);
            root.anchoredPosition = Random.insideUnitCircle * k;
            if (cam) cam.transform.position = (Vector3)(Random.insideUnitCircle * k * WallScale * 0.5f);
        }
        else
        {
            root.anchoredPosition = Vector2.zero;
            if (cam && Application.isPlaying) cam.transform.position = Vector3.zero;
        }
    }

    void Flash(string msg, Color c)
    {
        flashText.text = msg;
        flashText.color = c;
        flashT = 1.4f;
        OnaipPop.Play(flashText.transform, 0.3f, 0.6f);
    }

    void UpdateFlash()
    {
        if (flashText == null) return;
        if (flashT > 0f)
        {
            flashT -= Time.deltaTime;
            var c = flashText.color; c.a = Mathf.Clamp01(flashT * 2f); flashText.color = c;
        }
    }
}
