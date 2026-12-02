using System;
using System.Collections.Generic;
using UnityEngine;

// 곡을 한 마디씩 예약 재생한다.
// 문제가 있는 구역이 있으면 그 마디를 망가진 채로 반복하고, 진행도는 오르지 않는다.
public class OnaipConductor : MonoBehaviour
{
    public OnaipGame game;
    public event Action SongFinished;

    List<List<OnaipNote>> bars;
    int nextIndex, curIndex = -1;
    double nextStart, curStart, curEnd;
    bool curClean, running, finished;

    public int TotalBars => bars == null ? 1 : bars.Count;

    public void Warm()
    {
        bars = OnaipSong.Build();
        float beat = 60f / OnaipSong.Bpm;
        foreach (var bar in bars)
            foreach (var n in bar)
                OnaipSynth.I.Piano(n.midi, n.len * beat);
    }

    public void Begin(double dsp)
    {
        if (bars == null) Warm();
        nextIndex = 0;
        curIndex = -1;
        nextStart = dsp;
        running = true;
        finished = false;
    }

    public void Stop() => running = false;

    // 컷씬 동안 음악 멈춤: 울리던 소리를 끊고, 재개할 때 멈춘 마디를 처음부터 다시 연주
    int pausedIndex = -1;
    public bool Paused { get; private set; }
    public void Pause()
    {
        if (!running || Paused) return;
        Paused = true;
        running = false;
        pausedIndex = curIndex >= 0 ? curIndex : nextIndex;
        curClean = false;   // 멈춘 동안 진행도가 오르지 않도록
        OnaipSynth.I.StopAll();
    }
    public void Resume()
    {
        if (!Paused) return;
        Paused = false;
        nextIndex = Mathf.Clamp(pausedIndex, 0, bars.Count - 1);
        nextStart = AudioSettings.dspTime + 0.25;
        curIndex = nextIndex;
        curStart = curEnd = nextStart;
        curClean = false;
        running = true;
    }

    public float Progress
    {
        get
        {
            if (bars == null || curIndex < 0) return 0f;
            if (finished) return 1f;
            double now = AudioSettings.dspTime;
            float frac = curClean ? Mathf.Clamp01((float)((now - curStart) / (curEnd - curStart))) : 0f;
            return Mathf.Clamp01((curIndex + frac) / bars.Count);
        }
    }

    void Update()
    {
        if (!running) return;
        double now = AudioSettings.dspTime;
        if (nextIndex >= bars.Count)
        {
            if (now >= curEnd)
            {
                running = false;
                finished = true;
                SongFinished?.Invoke();
            }
            return;
        }
        if (now + 0.3 >= nextStart) ScheduleBar();
    }

    void ScheduleBar()
    {
        var synth = OnaipSynth.I;
        bool key = game.IsProblem(OnaipZone.KeySignature);
        bool note = game.IsProblem(OnaipZone.NoteRest);
        bool tempo = game.IsProblem(OnaipZone.Tempo);
        bool dyn = game.IsProblem(OnaipZone.Dynamics);
        bool clean = !(key || note || tempo || dyn);
        int idx = nextIndex;

        // 박마다 길이 (빠르기말 문제면 뒤죽박죽)
        float beat = 60f / OnaipSong.Bpm;
        var T = new double[OnaipSong.BeatsPerBar + 1];
        for (int b = 0; b < OnaipSong.BeatsPerBar; b++)
            T[b + 1] = T[b] + beat * (tempo ? UnityEngine.Random.Range(0.5f, 1.7f) : 1f);
        Func<float, double> at = x =>
        {
            int b = Mathf.Clamp(Mathf.FloorToInt(x), 0, OnaipSong.BeatsPerBar - 1);
            return T[b] + (x - b) * (T[b + 1] - T[b]);
        };

        int[] wrong = { -6, -5, -1, 1, 6 };
        float[] loud = { 0.08f, 0.3f, 1f, 2f };
        foreach (var n in bars[idx])
        {
            double t0 = nextStart + at(n.beat), t1 = nextStart + at(n.beat + n.len);
            int midi = n.midi;
            float vel = n.vel;
            if (key) midi += game.KeyShift;                                                   // 샾/플랫: 반음 이동
            if (note && n.melody && UnityEngine.Random.value < 0.45f)                          // 음표/쉼표: 엉뚱한 음
                midi += wrong[UnityEngine.Random.Range(0, wrong.Length)];
            if (dyn) vel *= loud[UnityEngine.Random.Range(0, loud.Length)];                    // 셈여림: 음량 뒤죽박죽
            synth.Play(synth.Piano(midi, (float)(t1 - t0)), t0, vel);
            if (n.melody) game.OnMelodyNote(midi, t0, (float)(t1 - t0));   // 건반 불빛·떠오르는 음표 연출
            if (n.thunder) game.OnThunder(t0);                              // 4악장: 번개
        }
        if (note)
        {
            for (int k = 0; k < 2; k++)
            {
                float bt = UnityEngine.Random.Range(0, 8) * 0.5f;
                synth.Play(synth.Piano(UnityEngine.Random.Range(61, 90), 0.2f), nextStart + at(bt), 0.7f);
            }
        }

        curIndex = idx;
        curStart = nextStart;
        curEnd = nextStart + T[OnaipSong.BeatsPerBar];
        curClean = clean;
        nextStart = curEnd;
        if (clean) nextIndex = idx + 1;
    }
}
