using UnityEngine;
using UnityEngine.UI;

// 셈여림 구역: 움직이는 바늘을 목표 셈여림 칸에서 멈춘다.
public class OnaipDynamicsGame : OnaipMinigame
{
    protected override string Title => "셈여림";
    protected override string Instruction => "움직이는 바늘이 목표 칸에 왔을 때 클릭!  (또는 스페이스)   2번 성공하면 해결";
    protected override float TimeLimit => 8f;
    protected override Color Accent => new Color(0.95f, 0.4f, 0.55f);

    static readonly string[] marks = { "pp", "p", "mp", "mf", "f", "ff" };
    const float W = 900f;

    int target;
    float speed, t, pos01;
    bool stopped;
    RectTransform needle;
    Text targetText, roundText;
    int round;                 // 성공 횟수
    const int Rounds = 2;
    float resumeAt = -1f;

    protected override void Build()
    {
        target = Random.Range(1, marks.Length - 1);
        speed = Random.Range(0.9f, 1.25f);
        OnaipUI.Label(area, "목표", 32, OnaipUI.Soft, new Vector2(0, 205), new Vector2(300, 44));
        targetText = OnaipUI.Label(area, marks[target], 130, OnaipUI.Ink, new Vector2(0, 110), new Vector2(500, 160), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
        roundText = OnaipUI.Label(area, $"1 / {Rounds}", 34, OnaipUI.Soft, new Vector2(380, 205), new Vector2(200, 44));

        float seg = W / marks.Length;
        for (int i = 0; i < marks.Length; i++)
        {
            float x = -W / 2 + seg * (i + 0.5f);
            var c = Color.Lerp(new Color(0.85f, 0.9f, 1f), new Color(1f, 0.72f, 0.76f), i / (float)(marks.Length - 1));
            OnaipUI.Img(area, "Seg", OnaipUI.White, c, new Vector2(x, -80), new Vector2(seg - 6, 100));
            OnaipUI.Label(area, marks[i], 46, OnaipUI.Ink, new Vector2(x, -80), new Vector2(seg, 100), TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
        }
        needle = OnaipUI.Img(area, "Needle", OnaipUI.White, OnaipUI.Danger, new Vector2(-W / 2, -80), new Vector2(10, 160)).rectTransform;
        FullAreaClick().onDown = StopNeedle;
    }

    protected override void Tick(float dt)
    {
        if (resumeAt > 0f && Time.time >= resumeAt) NextRound();
        if (stopped) return;
        t += dt * speed;
        pos01 = Mathf.PingPong(t, 1f);
        needle.anchoredPosition = new Vector2(-W / 2 + pos01 * W, -80);
        if (SpacePressed()) StopNeedle();
    }

    void StopNeedle()
    {
        if (done || stopped) return;
        stopped = true;
        int seg = Mathf.Clamp(Mathf.FloorToInt(pos01 * marks.Length), 0, marks.Length - 1);
        synth.PlayChord(new[] { 60, 64, 67 }, 0.5f, Mathf.Lerp(0.12f, 1.6f, seg / (float)(marks.Length - 1)));
        if (seg != target) { Fail($"{marks[seg]} 칸이었어요!"); return; }
        round++;
        Burst(needle.anchoredPosition, OnaipUI.Good, 14);
        if (round >= Rounds) { Succeed(); return; }
        roundText.text = $"{round + 1} / {Rounds}";
        resumeAt = Time.time + 0.5f;   // 잠깐 멈췄다가 다음 목표로
    }

    // 두 번째 목표: 다른 칸, 바늘은 조금 더 빠르게
    void NextRound()
    {
        resumeAt = -1f;
        int prev = target;
        while (target == prev) target = Random.Range(1, marks.Length - 1);
        targetText.text = marks[target];
        OnaipPop.Play(targetText.transform, 0.3f, 0.5f);
        speed *= 1.25f;
        t = Random.value;
        stopped = false;
    }
}
