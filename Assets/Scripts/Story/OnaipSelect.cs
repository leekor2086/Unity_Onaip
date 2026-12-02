using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

// 악장 선택: 1악장 / 2악장 / 3악장 / ?
// 지금은 1악장만 열려 있고, 누르면 본 게임(Main)으로 들어간다.
public class OnaipSelect : MonoBehaviour
{
    [Tooltip("타이틀 씬")] public string titleScene = "Title";

    class Movement
    {
        public string name, tempo, scene, preview;
        public int number;
        public bool open, mystery;
        public RectTransform rt;
        public Image rim, face;
        public float shake;
    }

    static readonly Color FaintLine = new Color(0.5f, 0.58f, 0.74f, 0.2f);
    static readonly Color Accent = new Color(0.88f, 0.3f, 0.28f);
    static readonly Color Gray = new Color(0.68f, 0.66f, 0.66f);

    readonly Movement[] moves =
    {
        new Movement { number = 1, name = "1악장", tempo = "Andante", scene = "Main", open = true, preview = "C5:1 E5:.5 G5:.5 C6:1 G5:1" },
        new Movement { number = 2, name = "2악장", tempo = "Moderato", scene = "Main", preview = "D5:1 G5:1 B5:1.5 A5:.5" },
        new Movement { number = 3, name = "3악장", tempo = "Allegro", scene = "Main", preview = "A5:.5 E5:.5 A5:.5 C6:.5 B5:1 G#5:1" },
        new Movement { number = 4, name = "?", tempo = "Presto", mystery = true, scene = "Main" },
    };

    OnaipSynth synth;
    int sel;
    RectTransform cursor;
    Text toast;
    float toastT;
    Image fade;
    bool leaving;
    List<List<OnaipNote>> songBars;
    double loopStart, loopLen;
    bool musicOn;

    void Awake()
    {
        OnaipUI.EnsureEventSystem();
        OnaipProgress.DebugMode = false;   // 악장 선택으로 돌아오면 디버그 모드 해제
        var cam = Camera.main;
        if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.white; }
        synth = OnaipSynth.I;
        // 열린 악장 반영 (2악장부터는 아직 게임 씬이 없어 "준비 중")
        for (int i = 1; i < moves.Length; i++) moves[i].open = OnaipProgress.Unlocked >= i + 1;
        Build();
        if (OnaipProgress.JustUnlocked >= 2 && OnaipProgress.JustUnlocked <= moves.Length)
        {
            int k = OnaipProgress.JustUnlocked - 1;
            OnaipProgress.JustUnlocked = 0;
            Select(k);
            newlyOpened = k;
        }
    }

    int newlyOpened = -1;

    IEnumerator Start()
    {
        songBars = OnaipSong.Build(1);
        float spb = 60f / OnaipSong.BpmOf(1);
        loopLen = 16 * spb;
        float t = 0;
        while (t < 0.8f) { t += Time.deltaTime; fade.color = new Color(0, 0, 0, 1f - t / 0.8f); yield return null; }
        fade.color = Color.clear;
        if (newlyOpened >= 0)
        {
            var m = moves[newlyOpened];
            OnaipPop.Play(m.rt, 0.5f, 0.5f);
            OnaipUI.Burst(m.rt.parent, m.rt.anchoredPosition, Accent, 20, 700f, 28f);
            synth.PlayChord(new[] { 72, 76, 79, 84 }, 1f, 0.5f);
            toast.text = m.mystery ? "…있을 리 없는 4악장이 나타났다" : $"{m.name}이 열렸어요!";
            toastT = 3f;
        }
        loopStart = AudioSettings.dspTime + 0.3;
        ScheduleLoop(loopStart);
        musicOn = true;
    }

    void Build()
    {
        var canvas = OnaipUI.MakeCanvas("SelectCanvas", 0, transform);
        var root = OnaipUI.Stretch("Root", canvas.transform);
        OnaipUI.Img(root, "Paper", OnaipUI.White, Color.white, Vector2.zero, new Vector2(4000, 4000));
        foreach (float y in new[] { 470f, -470f })
            for (int i = 0; i < 5; i++)
                OnaipUI.Img(root, "FaintLine", OnaipUI.White, FaintLine, new Vector2(0, y + (i - 2) * 13), new Vector2(1700, 2));

        OnaipUI.Label(root, "오나이프 소나타 제1번", 84, OnaipUI.Ink, new Vector2(0, 360), new Vector2(1600, 110));
        OnaipUI.Label(root, "연주할 악장을 고르세요", 32, OnaipUI.Soft, new Vector2(0, 280), new Vector2(1000, 50));

        float[] xs = { -630f, -210f, 210f, 630f };
        for (int i = 0; i < moves.Length; i++) BuildCard(root, moves[i], new Vector2(xs[i], -30), i);

        cursor = OnaipUI.Img(root, "Cursor", OnaipUI.Symbol(OnaipUI.Sym.Quarter), Accent, Vector2.zero, new Vector2(50, 75)).rectTransform;
        toast = OnaipUI.Label(root, "", 32, OnaipUI.Soft, new Vector2(0, -330), new Vector2(1200, 50));

        var back = OnaipUI.Label(root, "← 타이틀로   Esc", 28, Gray, new Vector2(-740, -500), new Vector2(400, 44), TextAnchor.MiddleLeft);
        OnaipUI.Click(back).onDown = () => { if (!leaving) StartCoroutine(Leave(titleScene)); };
        OnaipUI.Label(root, "← →  선택     Enter  결정", 26, Gray, new Vector2(0, -410), new Vector2(800, 40));

        var fc = OnaipUI.MakeCanvas("Fade", 100, transform);
        fade = OnaipUI.Img(fc.transform, "Fade", OnaipUI.White, Color.black, Vector2.zero, new Vector2(8000, 8000));
        Select(0);
    }

    void BuildCard(Transform root, Movement m, Vector2 pos, int index)
    {
        m.rt = OnaipUI.Node("Card", root, pos, new Vector2(384, 464));
        OnaipUI.Img(m.rt, "Shadow", OnaipUI.Rounded, new Color(0, 0, 0, 0.12f), new Vector2(8, -10), new Vector2(384, 464));
        m.rim = OnaipUI.Img(m.rt, "Rim", OnaipUI.Rounded, OnaipUI.Ink, Vector2.zero, new Vector2(384, 464));
        m.face = OnaipUI.Img(m.rt, "Face", OnaipUI.Rounded, m.mystery ? OnaipUI.Ink : Color.white, Vector2.zero, new Vector2(370, 450), true);
        var f = m.face.transform;
        var c = OnaipUI.Click(m.face);
        c.onEnter = () => { if (!leaving) Select(index); };
        c.onDown = () => { if (leaving) return; Select(index); Activate(index); };

        if (m.mystery)
        {
            OnaipUI.Shadowed(OnaipUI.Label(f, "?", 220, Color.white, new Vector2(0, 30), new Vector2(300, 280)), 5f, 0.4f);
            if (m.open)
            {
                // 열린 뒤: 있을 리 없는 4악장
                OnaipUI.Label(f, "4악장", 40, new Color(1, 1, 1, 0.85f), new Vector2(0, 175), new Vector2(300, 56));
                OnaipUI.Label(f, m.tempo, 32, new Color(1, 1, 1, 0.6f), new Vector2(0, -115), new Vector2(330, 46), TextAnchor.MiddleCenter, FontStyle.Italic);
                OnaipUI.Label(f, "▶  연주하기", 32, new Color(1f, 0.45f, 0.42f), new Vector2(0, -170), new Vector2(330, 46));
            }
            else OnaipUI.Label(f, "???", 30, new Color(1, 1, 1, 0.5f), new Vector2(0, -175), new Vector2(300, 44));
            return;
        }

        OnaipUI.Label(f, m.name, 64, m.open ? OnaipUI.Ink : Gray, new Vector2(0, 160), new Vector2(330, 84));
        if (m.open && m.scene == null)
        {
            for (int i = 0; i < 5; i++)
                OnaipUI.Img(f, "Line", OnaipUI.White, new Color(0, 0, 0, 0.18f), new Vector2(0, 10 + (i - 2) * 13), new Vector2(310, 2));
            OnaipUI.Img(f, "Note", OnaipUI.Symbol(OnaipUI.Sym.Half), OnaipUI.Ink, new Vector2(-40, 25), new Vector2(46, 69));
            OnaipUI.Img(f, "Note", OnaipUI.Symbol(OnaipUI.Sym.Quarter), OnaipUI.Ink, new Vector2(40, 18), new Vector2(46, 69));
            OnaipUI.Label(f, m.tempo, 32, OnaipUI.Soft, new Vector2(0, -105), new Vector2(330, 46), TextAnchor.MiddleCenter, FontStyle.Italic);
            OnaipUI.Label(f, "준비 중", 32, OnaipUI.Soft, new Vector2(0, -170), new Vector2(330, 46));
        }
        else if (m.open)
        {
            OnaipStaff.Draw(f, new Vector2(0, 10), 310, 13, m.preview, OnaipUI.Ink, true, false);
            OnaipUI.Label(f, m.tempo, 32, OnaipUI.Soft, new Vector2(0, -105), new Vector2(330, 46), TextAnchor.MiddleCenter, FontStyle.Italic);
            OnaipUI.Label(f, "▶  연주하기", 32, Accent, new Vector2(0, -170), new Vector2(330, 46));
        }
        else
        {
            for (int i = 0; i < 5; i++)
                OnaipUI.Img(f, "Line", OnaipUI.White, new Color(0, 0, 0, 0.1f), new Vector2(0, 10 + (i - 2) * 13), new Vector2(310, 2));
            // 자물쇠
            var lockCol = new Color(0.6f, 0.58f, 0.58f);
            OnaipUI.Img(f, "Shackle", OnaipUI.Ring, lockCol, new Vector2(0, 42), new Vector2(92, 92));
            OnaipUI.Img(f, "LockBody", OnaipUI.Rounded, lockCol, new Vector2(0, -2), new Vector2(118, 92));
            OnaipUI.Img(f, "KeyHole", OnaipUI.Circle, Color.white, new Vector2(0, 2), new Vector2(20, 20));
            OnaipUI.Label(f, "잠겨 있어요", 30, Gray, new Vector2(0, -170), new Vector2(330, 46));
        }
    }

    void Select(int k)
    {
        sel = k;
        for (int i = 0; i < moves.Length; i++)
        {
            var m = moves[i];
            bool on = i == sel;
            m.rim.color = on ? (m.open && m.scene != null ? Accent : OnaipUI.Ink) : new Color(0.85f, 0.84f, 0.83f);
            if (m.mystery && !m.open) m.rim.color = on ? OnaipUI.Ink : new Color(0.85f, 0.84f, 0.83f);
        }
    }

    void Activate(int k)
    {
        var m = moves[k];
        if (m.open && m.scene != null)
        {
            OnaipProgress.CurrentMovement = m.number;
            StartCoroutine(Leave(m.scene));
            return;
        }
        if (m.open)
        {
            m.shake = 0.35f;
            toast.text = m.mystery ? "4악장은 아직 준비 중이에요!" : $"{m.name}은 아직 준비 중이에요!";
            toastT = 2f;
            return;
        }
        m.shake = 0.35f;
        toast.text = m.mystery ? "…무엇이 숨어 있을까?" : $"{m.name}은 아직 열리지 않았어요.";
        toastT = 2f;
    }

    IEnumerator Leave(string scene)
    {
        leaving = true;
        synth.FadeOut(1f);
        float t = 0;
        while (t < 1.1f) { t += Time.deltaTime; fade.color = new Color(0, 0, 0, Mathf.Clamp01(t / 1f)); yield return null; }
        SceneManager.LoadScene(scene);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        UpdateMusic();
        for (int i = 0; i < moves.Length; i++)
        {
            var m = moves[i];
            float target = i == sel ? 1.06f : 1f;
            float s = Mathf.Lerp(m.rt.localScale.x, target, 1f - Mathf.Exp(-dt * 12f));
            m.rt.localScale = Vector3.one * s;
            float sx = 0f;
            if (m.shake > 0f) { m.shake -= dt; sx = Mathf.Sin(m.shake * 60f) * 14f * (m.shake / 0.35f); }
            m.rt.anchoredPosition = new Vector2(new[] { -630f, -210f, 210f, 630f }[i] + sx, -30);
        }
        cursor.anchoredPosition = moves[sel].rt.anchoredPosition + new Vector2(0, 285 + Mathf.Sin(Time.time * 4f) * 8f);
        if (toastT > 0f) { toastT -= dt; toast.color = new Color(OnaipUI.Soft.r, OnaipUI.Soft.g, OnaipUI.Soft.b, Mathf.Clamp01(toastT * 2f)); }

        var kb = Keyboard.current;
        if (leaving || kb == null) return;
        // 디버그 모드: Ctrl+R → 4악장 (기믹은 숫자 키로만 발생)
        if (kb.rKey.wasPressedThisFrame && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed))
        {
            OnaipProgress.DebugMode = true;
            OnaipProgress.CurrentMovement = 4;
            toast.text = "디버그 모드 · 4악장";
            toastT = 2f;
            StartCoroutine(Leave("Main"));
            return;
        }
        if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Select((sel + moves.Length - 1) % moves.Length);
        if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Select((sel + 1) % moves.Length);
        if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Activate(sel);
        if (kb.escapeKey.wasPressedThisFrame) StartCoroutine(Leave(titleScene));
    }

    // 배경음악: 소나타 첫 4마디를 조용히 반복
    void ScheduleLoop(double start)
    {
        float spb = 60f / OnaipSong.BpmOf(1);
        for (int b = 0; b < 4; b++)
            foreach (var n in songBars[b])
                synth.Play(synth.Piano(n.midi, n.len * spb), start + (b * 4 + n.beat) * spb, n.vel * (n.melody ? 0.4f : 0.3f));
    }

    void UpdateMusic()
    {
        if (!musicOn || leaving) return;
        if (AudioSettings.dspTime > loopStart + loopLen - 1.0) { loopStart += loopLen; ScheduleLoop(loopStart); }
    }
}
