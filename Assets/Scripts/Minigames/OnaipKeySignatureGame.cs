using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

// 변화표 구역: ♯ ♭ ♮ 키 입력 QTE
// 가로 띠 위에 변화표 아이콘이 늘어서고, ▼가 가리키는 것부터 순서대로 처리한다.
// ♯ = W / ↑    ♭ = S / ↓    ♮ = Space.   전부 처리하면 해결, 틀리면 실패.
public class OnaipKeySignatureGame : OnaipMinigame
{
    protected override string Title => "변화표";
    protected override string Instruction => "♯ = W / ↑      ♭ = S / ↓      ♮ = Space      ▼ 표시부터 순서대로!";
    protected override Color Accent => new Color(0.88f, 0.3f, 0.32f);
    protected override float TimeLimit { get { EnsurePlan(); return 2f + 0.75f * kinds.Count; } }

    enum Kind { Sharp, Flat, Natural }
    static readonly string[] Glyph = { "♯", "♭", "♮" };
    static readonly string[] KeyName = { "W / ↑", "S / ↓", "Space" };
    static readonly Color[] KindColor = { new Color(0.95f, 0.45f, 0.35f), new Color(0.35f, 0.6f, 0.95f), new Color(0.6f, 0.45f, 0.9f) };

    class Icon { public Kind kind; public RectTransform rt; public Image badge, glow; public Text glyph; }

    readonly List<Kind> kinds = new List<Kind>();
    readonly List<Icon> icons = new List<Icon>();
    bool planned;
    int current;
    RectTransform pointer;
    Text status;

    void EnsurePlan()
    {
        if (planned) return;
        planned = true;
        int n = Random.Range(6, 9);   // 6~8개
        for (int i = 0; i < n; i++) kinds.Add((Kind)Random.Range(0, 3));
    }

    protected override void Build()
    {
        EnsurePlan();
        int n = kinds.Count;
        const float gap = 128f;
        float x0 = -(n - 1) * gap / 2f;

        // 첨부 화면처럼 보라빛 띠
        OnaipUI.Img(area, "BandGlow", OnaipUI.Glow, new Color(0.7f, 0.4f, 1f, 0.45f), new Vector2(0, 40), new Vector2(1200, 360));
        OnaipUI.Img(area, "Band", OnaipUI.Rounded, new Color(0.3f, 0.16f, 0.45f), new Vector2(0, 40), new Vector2(n * gap + 60, 170));
        OnaipUI.Img(area, "BandShine", OnaipUI.GradTop, new Color(1f, 1f, 1f, 0.12f), new Vector2(0, 95), new Vector2(n * gap + 40, 50));
        OnaipUI.Img(area, "BandLine", OnaipUI.Glow, new Color(0.6f, 0.9f, 1f, 0.6f), new Vector2(0, -42), new Vector2(n * gap + 160, 18));

        for (int i = 0; i < n; i++)
        {
            var k = kinds[i];
            var ic = new Icon { kind = k };
            ic.rt = OnaipUI.Node("Icon", area, new Vector2(x0 + i * gap, 40), new Vector2(116, 116));
            ic.glow = OnaipUI.Img(ic.rt, "Glow", OnaipUI.Glow, new Color(KindColor[(int)k].r, KindColor[(int)k].g, KindColor[(int)k].b, 0.6f), Vector2.zero, new Vector2(170, 170));
            ic.badge = OnaipUI.Img(ic.rt, "Badge", OnaipUI.Circle, KindColor[(int)k], Vector2.zero, new Vector2(108, 108));
            OnaipUI.Img(ic.rt, "Shine", OnaipUI.Glow, new Color(1, 1, 1, 0.35f), new Vector2(-18, 22), new Vector2(60, 44));
            ic.glyph = OnaipUI.Shadowed(OnaipUI.Label(ic.rt, Glyph[(int)k], 76, Color.white, new Vector2(0, 2), new Vector2(116, 116)), 3f, 0.4f);
            icons.Add(ic);
        }

        pointer = OnaipUI.Shadowed(OnaipUI.Label(area, "▼", 44, new Color(1f, 0.85f, 0.4f), Vector2.zero, new Vector2(60, 50)), 2f, 0.5f).rectTransform;
        status = OnaipUI.Label(area, "", 36, OnaipUI.Soft, new Vector2(0, -170), new Vector2(1000, 50));
        MovePointer();
    }

    void MovePointer()
    {
        if (current < icons.Count)
        {
            pointer.gameObject.SetActive(true);
            pointer.anchoredPosition = icons[current].rt.anchoredPosition + new Vector2(0, 92);
            OnaipPop.Play(icons[current].rt, 0.2f, 0.8f);
        }
        else pointer.gameObject.SetActive(false);
    }

    protected override void Tick(float dt)
    {
        if (current < icons.Count)
            pointer.anchoredPosition = icons[current].rt.anchoredPosition + new Vector2(0, 92 + Mathf.Sin(Time.time * 10f) * 6f);

        var kb = Keyboard.current;
        if (kb == null) return;
        int pressed = -1;
        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) pressed = (int)Kind.Sharp;
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) pressed = (int)Kind.Flat;
        else if (kb.spaceKey.wasPressedThisFrame) pressed = (int)Kind.Natural;
        if (pressed >= 0) Press(pressed);
    }

    void Press(int k)
    {
        if (done || current >= icons.Count) return;
        var ic = icons[current];
        if ((int)ic.kind != k)
        {
            ic.badge.color = OnaipUI.Danger;
            Fail($"{Glyph[(int)ic.kind]} 는 {KeyName[(int)ic.kind]} !");
            return;
        }
        // 처리됨: 하얗게 빛나며 빠진다
        ic.badge.color = Color.white;
        ic.glyph.color = new Color(0.85f, 0.85f, 0.9f);
        ic.glow.color = new Color(1f, 1f, 1f, 0.8f);
        Burst(ic.rt.anchoredPosition, KindColor[(int)ic.kind], 12);
        synth.PlayNow(synth.Piano(64 + current * 2 + (k == 0 ? 1 : k == 1 ? -1 : 0), 0.2f), 0.75f);
        current++;
        if (current >= icons.Count) { status.text = ""; Succeed(); }
        else { status.text = $"남은 {icons.Count - current}"; MovePointer(); }
    }
}
