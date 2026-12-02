using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

// 타이틀 화면: 흰 오선지 + 가운데 「오나이프 소나타」 첫 줄 + 시작 / 설정 / 종료.
// 배경에서 첫 4마디가 조용히 반복 재생되고, 지금 울리는 음표가 붉게 빛난다.
public class OnaipTitle : MonoBehaviour
{
    [Tooltip("시작을 누르면 넘어갈 씬")] public string startScene = "Story";

    const string Opening = "C5:1 E5:.5 G5:.5 C6:1 G5:1 | A5:1 G5:.5 E5:.5 C5:2 | A4:1 C5:.5 F5:.5 A5:1 F5:1 | G5:1 F5:.5 D5:.5 B4:2";
    static readonly Color FaintLine = new Color(0.5f, 0.58f, 0.74f, 0.2f);
    static readonly Color Accent = new Color(0.88f, 0.3f, 0.28f);
    static readonly Color Gray = new Color(0.68f, 0.66f, 0.66f);

    OnaipSynth synth;
    OnaipStaff.Score score;
    float[] glow;
    List<List<OnaipNote>> songBars;
    readonly List<(double t, int idx)> marks = new List<(double, int)>();
    double loopStart, loopLen;
    bool musicOn;

    readonly List<Text> items = new List<Text>();
    int sel;
    RectTransform cursor;
    RectTransform settings, card;
    Slider slider;
    Text volText;
    Image fade;
    bool leaving;

    void Awake()
    {
        OnaipUI.EnsureEventSystem();
        var cam = Camera.main;
        if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.white; }
        synth = OnaipSynth.I;
        Build();
    }

    IEnumerator Start()
    {
        // 첫 루프에 쓸 피아노 소리를 미리 만들어 둔다
        songBars = OnaipSong.Build(1);
        float spb = 60f / OnaipSong.BpmOf(1);
        for (int b = 0; b < 4; b++) foreach (var n in songBars[b]) synth.Piano(n.midi, n.len * spb);
        loopLen = 16 * spb;
        float t = 0;
        while (t < 0.8f) { t += Time.deltaTime; fade.color = new Color(0, 0, 0, 1f - t / 0.8f); yield return null; }
        fade.color = Color.clear;
        loopStart = AudioSettings.dspTime + 0.3;
        ScheduleLoop(loopStart);
        musicOn = true;
    }

    // ======================= 화면 =======================
    void Build()
    {
        var canvas = OnaipUI.MakeCanvas("TitleCanvas", 0, transform);
        var root = OnaipUI.Stretch("Root", canvas.transform);
        OnaipUI.Img(root, "Paper", OnaipUI.White, Color.white, Vector2.zero, new Vector2(4000, 4000));

        // 빈 오선지 (연하게)
        foreach (float y in new[] { 455f, 305f, -470f })
            for (int i = 0; i < 5; i++)
                OnaipUI.Img(root, "FaintLine", OnaipUI.White, FaintLine, new Vector2(0, y + (i - 2) * 13), new Vector2(1700, 2));

        // 제목 (악보 머리말처럼)
        var title = OnaipUI.Label(root, "오나이프의 악보 세계", 96, OnaipUI.Ink, new Vector2(0, 380), new Vector2(1600, 120));
        OnaipPop.Play(title.transform, 0.7f, 0.7f);
        OnaipUI.Label(root, "Andante", 34, OnaipUI.Soft, new Vector2(-560, 245), new Vector2(500, 50), TextAnchor.MiddleLeft, FontStyle.Italic);
        OnaipUI.Label(root, "작곡  오나이프", 30, OnaipUI.Soft, new Vector2(560, 245), new Vector2(500, 50), TextAnchor.MiddleRight);

        // 가운데: 악보 첫 줄
        score = OnaipStaff.Draw(root, new Vector2(0, 100), 1660, 22, Opening, OnaipUI.Ink);
        glow = new float[score.notes.Count];

        // 메뉴
        string[] names = { "시작", "설정", "종료" };
        for (int i = 0; i < names.Length; i++)
        {
            var tx = OnaipUI.Label(root, names[i], 62, OnaipUI.Ink, new Vector2(0, -150 - i * 92), new Vector2(320, 84));
            int k = i;
            var c = OnaipUI.Click(tx);
            c.onEnter = () => { if (!Busy) Select(k); };
            c.onDown = () => { if (Busy) return; Select(k); Activate(k); };
            items.Add(tx);
        }
        cursor = OnaipUI.Img(root, "Cursor", OnaipUI.Symbol(OnaipUI.Sym.Quarter), Accent, Vector2.zero, new Vector2(44, 66)).rectTransform;
        OnaipUI.Label(root, "↑ ↓  선택     Enter  결정", 26, Gray, new Vector2(0, -410), new Vector2(800, 40));
        Select(0);

        BuildSettings(canvas.transform);

        var fc = OnaipUI.MakeCanvas("Fade", 100, transform);
        fade = OnaipUI.Img(fc.transform, "Fade", OnaipUI.White, Color.black, Vector2.zero, new Vector2(8000, 8000));
    }

    void BuildSettings(Transform parent)
    {
        settings = OnaipUI.Stretch("Settings", parent);
        OnaipUI.Img(settings, "Dim", OnaipUI.White, new Color(0.1f, 0.1f, 0.15f, 0.35f), Vector2.zero, new Vector2(8000, 8000), true);
        OnaipUI.Img(settings, "CardShadow", OnaipUI.Rounded, new Color(0, 0, 0, 0.18f), new Vector2(10, -50), new Vector2(940, 600));
        card = OnaipUI.Img(settings, "Card", OnaipUI.Rounded, Color.white, new Vector2(0, -40), new Vector2(940, 600), true).rectTransform;
        for (int i = 0; i < 5; i++)
            OnaipUI.Img(card, "FaintLine", OnaipUI.White, FaintLine, new Vector2(0, 200 + (i - 2) * 11), new Vector2(820, 2));
        OnaipUI.Label(card, "설정", 64, OnaipUI.Ink, new Vector2(0, 200), new Vector2(600, 90));

        OnaipUI.Label(card, "음량", 44, OnaipUI.Ink, new Vector2(-330, 70), new Vector2(160, 60));
        slider = MakeSlider(card, new Vector2(40, 70), new Vector2(520, 20));
        volText = OnaipUI.Label(card, "", 40, OnaipUI.Ink, new Vector2(370, 70), new Vector2(140, 60));

        // 진행도 초기화 (두 번 눌러야 초기화)
        OnaipUI.Label(card, "진행도", 44, OnaipUI.Ink, new Vector2(-330, -40), new Vector2(160, 60));
        resetBtn = OnaipUI.Img(card, "ResetButton", OnaipUI.Rounded, new Color(0.93f, 0.92f, 0.9f), new Vector2(110, -40), new Vector2(520, 72));
        resetText = OnaipUI.Label(resetBtn.transform, "", 32, OnaipUI.Ink, Vector2.zero, new Vector2(500, 70));
        OnaipUI.Click(resetBtn).onDown = OnResetClick;
        RefreshReset();
        slider.value = OnaipSettings.Volume;
        RefreshVolText();
        slider.onValueChanged.AddListener(v =>
        {
            OnaipSettings.Volume = v;
            RefreshVolText();
        });

        var close = OnaipUI.Img(card, "Close", OnaipUI.Rounded, OnaipUI.Ink, new Vector2(0, -170), new Vector2(260, 84));
        OnaipUI.Label(close.transform, "닫기", 42, Color.white, Vector2.zero, new Vector2(260, 84));
        OnaipUI.Click(close).onDown = CloseSettings;
        OnaipUI.Label(card, "← →  음량 조절     Esc  닫기", 24, Gray, new Vector2(0, -255), new Vector2(700, 36));
        settings.gameObject.SetActive(false);
    }

    static Slider MakeSlider(Transform parent, Vector2 pos, Vector2 size)
    {
        var rt = OnaipUI.Node("VolumeSlider", parent, pos, size);
        var s = rt.gameObject.AddComponent<Slider>();
        var bg = OnaipUI.Img(rt, "Track", OnaipUI.Rounded, new Color(0.88f, 0.87f, 0.86f), Vector2.zero, size);
        bg.rectTransform.anchorMin = Vector2.zero; bg.rectTransform.anchorMax = Vector2.one; bg.rectTransform.sizeDelta = Vector2.zero;
        var fillArea = OnaipUI.Stretch("FillArea", rt);
        var fill = OnaipUI.Img(fillArea, "Fill", OnaipUI.Rounded, Accent, Vector2.zero, Vector2.zero);
        fill.rectTransform.sizeDelta = Vector2.zero;
        var handleArea = OnaipUI.Stretch("HandleArea", rt);
        handleArea.offsetMin = new Vector2(14, 0); handleArea.offsetMax = new Vector2(-14, 0);
        var handle = OnaipUI.Img(handleArea, "Handle", OnaipUI.Circle, OnaipUI.Ink, Vector2.zero, new Vector2(46, 26), true);
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = 0; s.maxValue = 1;
        var nav = s.navigation; nav.mode = Navigation.Mode.None; s.navigation = nav;
        return s;
    }

    Image resetBtn;
    Text resetText;
    bool resetArmed;

    void RefreshReset()
    {
        int u = OnaipProgress.Unlocked;
        string now = u >= 4 ? "4악장까지 열림" : $"{u}악장까지 열림";
        resetText.text = resetArmed ? "정말 초기화할까요?  한 번 더 누르기" : $"초기화하기   <size=24><color=#8A8580>({now})</color></size>";
        resetBtn.color = resetArmed ? new Color(1f, 0.82f, 0.8f) : new Color(0.93f, 0.92f, 0.9f);
    }

    void OnResetClick()
    {
        if (!resetArmed) { resetArmed = true; RefreshReset(); return; }
        OnaipProgress.ResetAll();
        resetArmed = false;
        RefreshReset();
        resetText.text = "초기화했어요!  1악장부터 다시 시작해요";
        OnaipPop.Play(resetBtn.transform, 0.3f, 0.85f);
    }

    void RefreshVolText() => volText.text = Mathf.RoundToInt(slider.value * 100f) + "%";

    // ======================= 메뉴 =======================
    bool Busy => leaving || settings.gameObject.activeSelf;

    void Select(int k)
    {
        sel = k;
        for (int i = 0; i < items.Count; i++)
        {
            items[i].color = i == sel ? OnaipUI.Ink : Gray;
            items[i].transform.localScale = Vector3.one * (i == sel ? 1.08f : 1f);
        }
    }

    void Activate(int k)
    {
        switch (k)
        {
            case 0: StartCoroutine(Leave()); break;
            case 1: OpenSettings(); break;
            default: Quit(); break;
        }
    }

    void OpenSettings()
    {
        settings.gameObject.SetActive(true);
        resetArmed = false;
        RefreshReset();
        slider.value = OnaipSettings.Volume;
        OnaipPop.Play(card, 0.3f, 0.85f);
    }

    void CloseSettings() => settings.gameObject.SetActive(false);

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    IEnumerator Leave()
    {
        leaving = true;
        synth.FadeOut(1f);   // 배경음악과 화면을 함께 천천히 어둡게
        float t = 0;
        while (t < 1.1f) { t += Time.deltaTime; fade.color = new Color(0, 0, 0, Mathf.Clamp01(t / 1f)); yield return null; }
        SceneManager.LoadScene(startScene);
    }

    // ======================= 매 프레임 =======================
    void Update()
    {
        UpdateMusic();
        cursor.anchoredPosition = new Vector2(-150 + Mathf.Sin(Time.time * 4f) * 6f, items[sel].rectTransform.anchoredPosition.y + 10);

        var kb = Keyboard.current;
        if (leaving || kb == null) return;
        if (settings.gameObject.activeSelf)
        {
            if (kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) CloseSettings();
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) slider.value = Mathf.Round((slider.value - 0.05f) * 20f) / 20f;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) slider.value = Mathf.Round((slider.value + 0.05f) * 20f) / 20f;
            return;
        }
        if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Select((sel + items.Count - 1) % items.Count);
        if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Select((sel + 1) % items.Count);
        if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Activate(sel);
    }

    void ScheduleLoop(double start)
    {
        float spb = 60f / OnaipSong.BpmOf(1);
        int k = 0;
        for (int b = 0; b < 4; b++)
            foreach (var n in songBars[b])
            {
                double at = start + (b * 4 + n.beat) * spb;
                synth.Play(synth.Piano(n.midi, n.len * spb), at, n.vel * (n.melody ? 0.6f : 0.45f));
                if (n.melody) marks.Add((at, k++));
            }
    }

    void UpdateMusic()
    {
        if (!musicOn || leaving) return;
        double now = AudioSettings.dspTime;
        if (now > loopStart + loopLen - 1.0) { loopStart += loopLen; ScheduleLoop(loopStart); }
        for (int i = marks.Count - 1; i >= 0; i--)
            if (now >= marks[i].t) { if (marks[i].idx < glow.Length) glow[marks[i].idx] = 1f; marks.RemoveAt(i); }
        for (int i = 0; i < glow.Length; i++)
        {
            glow[i] = Mathf.Max(0f, glow[i] - Time.deltaTime * 2.2f);
            score.notes[i].Tint(Color.Lerp(OnaipUI.Ink, Accent, glow[i]));
        }
    }
}
