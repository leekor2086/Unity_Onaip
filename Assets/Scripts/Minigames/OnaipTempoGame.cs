using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 빠르기말 구역: 태고의 달인처럼 오선지 위로 음표가 흘러오고,
// 판정선(겹세로줄)에 닿는 순간 클릭(또는 Space)해서 전부 맞히면 해결.
public class OnaipTempoGame : OnaipMinigame
{
    protected override string Title => "빠르기말";
    protected override string Instruction => "음표가 판정선(겹세로줄)에 닿는 순간 클릭!  (또는 Space)   하나라도 놓치면 실패";
    protected override Color Accent => new Color(0.9f, 0.66f, 0.08f);
    protected override float TimeLimit { get { EnsurePlan(); return planLength + 1.5f; } }

    // 판정
    const float HitWindow = 0.13f;     // ±0.13초 안이면 성공
    const float EarlyFail = 0.4f;      // 0.4초 이내로 너무 일찍 치면 실패 (그보다 이르면 무시)
    const float PixelsPerSecond = 460f;
    const float LineX = -380f;
    const float StaffW = 1000f;

    static readonly string[] names = { "Andante", "Moderato", "Allegro" };
    static readonly float[] bpms = { 80f, 100f, 126f };
    static readonly float[][] patterns =
    {
        new[] { 1f, 1f, 1f, 1f, 1f },
        new[] { 1f, 0.5f, 0.5f, 1f, 1f },
        new[] { 0.5f, 0.5f, 1f, 1f, 0.5f },
        new[] { 1f, 1f, 0.5f, 0.5f, 0.5f },
    };

    class Note { public double time; public RectTransform rt; public Image img, ring; public bool hit; }

    static readonly Color RingColor = new Color(0.93f, 0.42f, 0.15f);

    bool planned;
    int tempoIndex;
    float beat, planLength;
    float[] gaps;
    double start;
    readonly List<Note> notes = new List<Note>();
    RectTransform staff;
    Image lineGlow;
    Text status;
    float glow;

    void EnsurePlan()
    {
        if (planned) return;
        planned = true;
        tempoIndex = Random.Range(0, names.Length);
        beat = 60f / bpms[tempoIndex];
        gaps = patterns[Random.Range(0, patterns.Length)];
        float beats = 4f; // 카운트인 4박 뒤 첫 음표
        foreach (var g in gaps) beats += g;
        planLength = 0.4f + beats * beat;
    }

    protected override void Build()
    {
        EnsurePlan();
        OnaipUI.Label(area, $"{names[tempoIndex]}   <size=36>♩ = {bpms[tempoIndex]:0}</size>", 64, OnaipUI.Ink,
            new Vector2(0, 175), new Vector2(900, 90), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);

        // 오선지 (밖으로 나간 음표는 잘라서 안 보이게)
        staff = OnaipUI.Node("Staff", area, new Vector2(0, -20), new Vector2(StaffW, 260));
        staff.gameObject.AddComponent<RectMask2D>();
        OnaipUI.Img(staff, "Paper", OnaipUI.White, new Color(1, 1, 1, 0.6f), Vector2.zero, new Vector2(StaffW, 260));
        for (int i = 0; i < 5; i++)
            OnaipUI.Img(staff, "Line", OnaipUI.White, OnaipUI.Ink, new Vector2(0, (i - 2) * 30), new Vector2(StaffW, 3));

        // 판정선 = 겹세로줄
        lineGlow = OnaipUI.Img(staff, "Glow", OnaipUI.Circle, new Color(1f, 0.75f, 0.1f, 0f), new Vector2(LineX - 6, 0), new Vector2(150, 150));
        // 판정 원 (음표 원이 여기에 겹칠 때 치기)
        OnaipUI.Img(staff, "TargetRing", OnaipUI.Circle, new Color(0, 0, 0, 0.25f), new Vector2(LineX - 6, 0), new Vector2(128, 128));
        OnaipUI.Img(staff, "TargetHole", OnaipUI.Circle, new Color(1f, 0.99f, 0.95f), new Vector2(LineX - 6, 0), new Vector2(112, 112));
        OnaipUI.Img(staff, "BarA", OnaipUI.White, OnaipUI.Ink, new Vector2(LineX - 12, 0), new Vector2(4, 124));
        OnaipUI.Img(staff, "BarB", OnaipUI.White, OnaipUI.Ink, new Vector2(LineX, 0), new Vector2(4, 124));

        // 음표 예약
        start = AudioSettings.dspTime + 0.4;
        double t = start + 4 * beat;
        foreach (var g in gaps)
        {
            // 음표 노드: 동그란 원 안에 4분음표
            var node = OnaipUI.Node("NoteNode", staff, new Vector2(2000, 0), new Vector2(124, 124));
            var ring = OnaipUI.Img(node, "Ring", OnaipUI.Circle, RingColor, Vector2.zero, new Vector2(124, 124));
            OnaipUI.Img(node, "Face", OnaipUI.Circle, Color.white, Vector2.zero, new Vector2(104, 104));
            var img = OnaipUI.Img(node, "Note", OnaipUI.Symbol(OnaipUI.Sym.Quarter), OnaipUI.Ink, Vector2.zero, new Vector2(56, 84));
            img.rectTransform.pivot = new Vector2(0.41f, 0.54f); // 기호 전체의 시각적 중심
            img.rectTransform.anchoredPosition = Vector2.zero;
            notes.Add(new Note { time = t, rt = node, img = img, ring = ring });
            t += g * beat;
        }
        // 카운트인: 4박 메트로놈
        for (int i = 0; i < 4; i++) synth.Play(i == 0 ? synth.HiTick : synth.Tick, start + i * beat, 0.8f);

        status = OnaipUI.Label(area, "준비... 4박 뒤에 시작!", 38, OnaipUI.Soft, new Vector2(0, -205), new Vector2(900, 60), TextAnchor.MiddleCenter, FontStyle.Bold);
        FullAreaClick().onDown = Tap;
    }

    protected override void Tick(float dt)
    {
        double now = AudioSettings.dspTime;
        foreach (var n in notes)
        {
            if (n.hit) continue;
            float x = LineX - 6 + (float)(n.time - now) * PixelsPerSecond;
            n.rt.anchoredPosition = new Vector2(x, 0);
            if (now - n.time > HitWindow) { n.img.color = OnaipUI.Danger; n.ring.color = OnaipUI.Danger; Fail("놓쳤어요!"); return; }
        }
        if (now >= start + 4 * beat - 0.05 && status.text.StartsWith("준비")) status.text = "지금부터!";

        glow = Mathf.Max(0f, glow - dt * 5f);
        lineGlow.color = new Color(1f, 0.75f, 0.1f, glow);

        if (SpacePressed()) Tap();
    }

    void Tap()
    {
        if (done) return;
        double now = AudioSettings.dspTime;
        Note next = null;
        foreach (var n in notes) if (!n.hit) { next = n; break; }
        if (next == null) return;

        double diff = now - next.time; // 음수 = 이르게 침
        if (System.Math.Abs(diff) <= HitWindow)
        {
            next.hit = true;
            next.img.color = OnaipUI.Good;
            next.ring.color = OnaipUI.Good;
            next.rt.anchoredPosition = new Vector2(LineX - 6, 0);
            glow = 0.8f;
            OnaipUI.Burst(staff, new Vector2(LineX - 6, 0), new Color(1f, 0.8f, 0.3f), 14, 520f, 26f);
            int idx = notes.IndexOf(next);
            synth.PlayNow(synth.Piano(72 + idx * 2, 0.15f), 0.8f);
            int left = 0;
            foreach (var n in notes) if (!n.hit) left++;
            status.text = left == 0 ? "" : $"좋아요!  남은 음표 {left}";
            if (left == 0) Succeed();
            else Destroy(next.rt.gameObject, 0.15f);
        }
        else if (diff < 0 && -diff <= EarlyFail)
        {
            next.img.color = OnaipUI.Danger;
            next.ring.color = OnaipUI.Danger;
            Fail("너무 빨라요!");
        }
        // 그보다 훨씬 이른 클릭은 무시
    }
}
