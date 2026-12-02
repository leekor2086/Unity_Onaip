using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 음표/쉼표 구역
// 동그란 음표·쉼표 아이콘의 테두리 링이 한 박에 한 바퀴씩 차오른다(로딩).
// 링이 꽉 차는 순간(정박)에 클릭하면 한 박. 4분음표 1번 · 2분음표 2번 · 온음표 4번.
// 쉼표는 누르면 안 된다. 음표 합계는 최대 8박.
public class OnaipNoteRestGame : OnaipMinigame
{
    protected override string Title => "음표 · 쉼표";
    protected override string Instruction => "링이 꽉 차는 박자에 맞춰 클릭!  4분음표 1번 · 2분음표 2번 · 온음표 4번   쉼표는 누르지 마세요";
    protected override Color Accent => new Color(0.62f, 0.42f, 0.9f);
    protected override float TimeLimit { get { EnsurePlan(); return (totalBeats + 7) * Beat; } }

    const float Bpm = 96f;
    const float Window = 0.16f;       // 정박 ±0.16초 안이면 인정
    const int MaxBeats = 8;
    static float Beat => 60f / Bpm;

    class Item
    {
        public int need, hits;
        public bool rest;
        public RectTransform rt;
        public Image face, sym, spinner, track;
        public Text dots;
    }

    readonly List<Item> items = new List<Item>();
    readonly List<OnaipUI.Sym> plan = new List<OnaipUI.Sym>();
    bool planned;
    int totalBeats, lastTickBeat = -1, lastUsedBeat = -99;
    double start;
    Text status;

    // 음표 합계 8박 이내 무작위 조합 (온음표는 최대 1개) + 쉼표 1~2개
    void EnsurePlan()
    {
        if (planned) return;
        planned = true;
        int sum = 0, notes = 0;
        bool whole = false;
        for (int guard = 0; guard < 20; guard++)
        {
            var opts = new List<int>();
            if (sum + 1 <= MaxBeats) opts.Add(1);
            if (sum + 2 <= MaxBeats) opts.Add(2);
            if (!whole && sum + 4 <= MaxBeats) opts.Add(4);
            if (opts.Count == 0) break;
            int b = opts[Random.Range(0, opts.Count)];
            if (b == 4) whole = true;
            plan.Add(b == 1 ? OnaipUI.Sym.Quarter : b == 2 ? OnaipUI.Sym.Half : OnaipUI.Sym.Whole);
            sum += b; notes++;
            if (notes >= 4) break;
            if (notes >= 2 && sum >= 5 && Random.value < 0.5f) break;
        }
        totalBeats = sum;
        int rests = Random.value < 0.5f ? 1 : 2;
        for (int i = 0; i < rests; i++) plan.Add(OnaipUI.Sym.Rest);
        for (int i = plan.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (plan[i], plan[j]) = (plan[j], plan[i]); }
    }

    protected override void Build()
    {
        EnsurePlan();
        var placed = new List<Vector2>();
        foreach (var s in plan)
        {
            Vector2 p = Vector2.zero;
            for (int tries = 0; tries < 100; tries++)
            {
                p = new Vector2(Random.Range(-420f, 420f), Random.Range(-110f, 150f));
                bool ok = true;
                foreach (var q in placed) if (Vector2.Distance(p, q) < 215f) { ok = false; break; }
                if (ok) break;
            }
            placed.Add(p);

            var it = new Item { rest = s == OnaipUI.Sym.Rest, need = s == OnaipUI.Sym.Quarter ? 1 : s == OnaipUI.Sym.Half ? 2 : s == OnaipUI.Sym.Whole ? 4 : 0 };
            it.rt = OnaipUI.Node("Icon", area, p, new Vector2(200, 200));
            OnaipUI.Img(it.rt, "Shadow", OnaipUI.Glow, new Color(0, 0, 0, 0.25f), new Vector2(0, -12), new Vector2(220, 220));
            it.track = OnaipUI.Img(it.rt, "Track", OnaipUI.Ring, new Color(0, 0, 0, 0.12f), Vector2.zero, new Vector2(196, 196));
            // 로딩 링: 한 박에 한 바퀴 (12시 방향에서 시계 방향으로 차오름)
            it.spinner = OnaipUI.Img(it.rt, "Spinner", OnaipUI.Ring, Accent, Vector2.zero, new Vector2(196, 196));
            it.spinner.type = Image.Type.Filled;
            it.spinner.fillMethod = Image.FillMethod.Radial360;
            it.spinner.fillOrigin = (int)Image.Origin360.Top;
            it.spinner.fillClockwise = true;
            it.spinner.fillAmount = 0f;
            var mark = OnaipUI.Img(it.rt, "TopMark", OnaipUI.Circle, OnaipUI.Ink, new Vector2(0, 98), new Vector2(16, 16));
            if (it.rest) { it.spinner.gameObject.SetActive(false); mark.gameObject.SetActive(false); }   // 쉼표는 로딩이 돌지 않는다
            it.face = OnaipUI.Img(it.rt, "Face", OnaipUI.Circle, it.rest ? new Color(0.9f, 0.88f, 0.92f) : Color.white, Vector2.zero, new Vector2(150, 150));
            it.sym = OnaipUI.Img(it.rt, "Sym", OnaipUI.Symbol(s), OnaipUI.Ink, Vector2.zero, new Vector2(64, 96));
            it.sym.rectTransform.pivot = s == OnaipUI.Sym.Whole || s == OnaipUI.Sym.Rest ? new Vector2(0.5f, 0.5f) : new Vector2(0.41f, 0.54f);
            it.sym.rectTransform.anchoredPosition = Vector2.zero;
            it.dots = OnaipUI.Label(it.rt, "", 30, OnaipUI.Good, new Vector2(0, -122), new Vector2(200, 36));
            var captured = it;
            OnaipUI.Click(it.face).onDown = () => Hit(captured);
            items.Add(it);
        }

        status = OnaipUI.Label(area, "링이 꽉 차는 순간에 클릭!", 34, OnaipUI.Soft, new Vector2(0, -232), new Vector2(900, 50));
        start = AudioSettings.dspTime + 0.5;
        for (int k = 0; k <= totalBeats + 7; k++) synth.Play(k % 4 == 0 ? synth.HiTick : synth.Tick, start + k * Beat, 0.45f);
    }

    protected override void Tick(float dt)
    {
        double now = AudioSettings.dspTime;
        double ph = (now - start) / Beat;
        float frac = ph < 0 ? 0f : (float)(ph - System.Math.Floor(ph));
        int beatIdx = (int)System.Math.Floor(ph);
        bool newBeat = beatIdx != lastTickBeat && ph >= 0;
        if (newBeat) lastTickBeat = beatIdx;
        foreach (var it in items)
        {
            if (it.rest) continue;
            bool finished = it.hits >= it.need;
            it.spinner.fillAmount = finished ? 1f : frac;
            if (newBeat && !finished) OnaipPop.Play(it.track.transform, 0.15f, 1.08f);
        }
    }

    void Hit(Item it)
    {
        if (done) return;
        if (it.rest) { it.face.color = new Color(1f, 0.75f, 0.75f); Fail("쉼표는 누르면 안 돼요!"); return; }
        if (it.hits >= it.need) { it.face.color = new Color(1f, 0.75f, 0.75f); Fail("너무 많이 눌렀어요!"); return; }

        // 가장 가까운 정박과의 차이
        double ph = (AudioSettings.dspTime - start) / Beat;
        long nearest = (long)System.Math.Round(ph);
        double err = System.Math.Abs(ph - nearest) * Beat;
        if (nearest < 1 || err > Window)
        {
            it.face.color = new Color(1f, 0.75f, 0.75f);
            Fail(ph < nearest ? "박자보다 빨라요!" : "박자보다 늦어요!");
            return;
        }
        if (nearest == lastUsedBeat) return;   // 같은 박에 두 번 누른 건 무시
        lastUsedBeat = (int)nearest;

        it.hits++;
        it.dots.text = new string('●', it.hits);
        OnaipPop.Play(it.rt, 0.2f, 0.85f);
        synth.PlayNow(synth.Piano(67 + it.hits * 3, 0.2f), 0.75f);
        if (it.hits == it.need)
        {
            it.face.color = new Color(0.86f, 1f, 0.88f);
            it.sym.color = OnaipUI.Good;
            it.spinner.color = OnaipUI.Good;
            Burst(it.rt.anchoredPosition, OnaipUI.Good, 16);
        }
        int left = 0;
        foreach (var x in items) if (!x.rest && x.hits < x.need) left++;
        status.text = left > 0 ? $"좋아요!  남은 음표 {left}" : "";
        if (left == 0) Succeed();
    }
}
