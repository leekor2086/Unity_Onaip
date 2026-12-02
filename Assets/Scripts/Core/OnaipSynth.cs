using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 피아노 소리와 효과음을 코드로 합성해서 샘플 단위로 정확한 시각에 재생한다.
// 음원 파일이 필요 없고, 템포·음높이·세기 변조를 자유롭게 할 수 있다.
[RequireComponent(typeof(AudioSource))]
public class OnaipSynth : MonoBehaviour
{
    static OnaipSynth inst;
    public static OnaipSynth I
    {
        get
        {
            if (inst == null)
            {
                var go = new GameObject("OnaipSynth");
                go.AddComponent<AudioSource>();
                inst = go.AddComponent<OnaipSynth>();
            }
            return inst;
        }
    }

    class Voice { public float[] buf; public long start; public float gain; public bool dying; public int killPos, killLen; }

    readonly List<Voice> voices = new List<Voice>();
    readonly List<Voice> incoming = new List<Voice>();
    readonly object gate = new object();
    readonly Dictionary<int, float[]> cache = new Dictionary<int, float[]>();
    int sr = 48000;
    volatile bool killAll;
    // 전체 음량 페이드 (씬 전환 시 지직거림 방지)
    volatile float fadeTarget = 1f, fadeStep = 0.0001f;
    float fadeCur = 0f, volCur = -1f;

    [Range(0f, 1.5f)] public float master = 0.5f;

    void Awake()
    {
        if (inst != null && inst != this) { Destroy(gameObject); return; }
        inst = this;
        DontDestroyOnLoad(gameObject);   // 씬이 바뀌어도 소리가 뚝 끊기지 않도록 유지
        SceneManager.sceneLoaded += OnSceneLoaded;
        sr = AudioSettings.outputSampleRate;
        FadeTo(1f, 0.3f);
        var src = GetComponent<AudioSource>();
        src.clip = AudioClip.Create("silence", sr, 1, sr, false);
        src.loop = true;
        src.spatialBlend = 0f;
        src.playOnAwake = false;
        src.volume = 1f;
        src.Play();
    }

    public int SampleRate => sr;

    public void Play(float[] buf, double atDsp, float gain)
    {
        if (buf == null) return;
        var v = new Voice { buf = buf, start = (long)Math.Round(atDsp * sr), gain = gain };
        lock (gate) incoming.Add(v);
    }

    public void PlayNow(float[] buf, float gain = 1f) => Play(buf, AudioSettings.dspTime + 0.03, gain);

    // 울리는 소리를 아주 짧게(약 0.06초) 줄이며 멈춘다. 뚝 끊으면 "틱" 소리가 난다.
    public void StopAll()
    {
        lock (gate) { incoming.Clear(); killAll = true; }
    }

    // 전체 음량을 seconds 동안 target(0~1)으로 바꾼다.
    public void FadeTo(float target, float seconds)
    {
        fadeStep = 1f / Mathf.Max(1f, seconds * sr);
        fadeTarget = Mathf.Clamp01(target);
    }
    public void FadeOut(float seconds) => FadeTo(0f, seconds);

    void OnDestroy() { if (inst == this) SceneManager.sceneLoaded -= OnSceneLoaded; }

    // 새 씬으로 넘어가면: 이전 씬의 소리를 부드럽게 정리하고 음량을 다시 올린다
    void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        StopAll();
        FadeTo(1f, 0.4f);
    }

    void OnAudioFilterRead(float[] data, int ch)
    {
        long s0 = (long)Math.Round(AudioSettings.dspTime * sr);
        lock (gate)
        {
            if (killAll)
            {
                killAll = false;
                for (int i = voices.Count - 1; i >= 0; i--)
                {
                    var v = voices[i];
                    if (v.start >= s0) voices.RemoveAt(i);          // 아직 시작 안 한 소리는 그냥 취소
                    else if (!v.dying) { v.dying = true; v.killPos = 0; v.killLen = Mathf.Max(1, (int)(0.06f * sr)); }
                }
            }
            voices.AddRange(incoming);
            incoming.Clear();
        }
        int n = data.Length / ch;
        for (int vi = voices.Count - 1; vi >= 0; vi--)
        {
            var v = voices[vi];
            long off = v.start - s0;
            if (off >= n) continue;
            int i0 = off > 0 ? (int)off : 0;
            float g = v.gain * master;
            var b = v.buf;
            bool done = false;
            for (int i = i0; i < n; i++)
            {
                long k = s0 + i - v.start;
                if (k >= b.Length) { done = true; break; }
                float gg = g;
                if (v.dying)
                {
                    if (v.killPos >= v.killLen) { done = true; break; }
                    gg *= 1f - v.killPos / (float)v.killLen;
                    v.killPos++;
                }
                float x = b[k] * gg;
                for (int c = 0; c < ch; c++) data[i * ch + c] += x;
            }
            if (done || s0 + n - v.start >= b.Length) voices.RemoveAt(vi);
        }
        float ft = fadeTarget, st = fadeStep, fc = fadeCur;
        float vt = OnaipSettings.Current, vc = volCur < 0 ? vt : volCur;   // 설정의 음량 (실시간 반영)
        float vs = 1f / (0.05f * sr);
        for (int i = 0; i < n; i++)
        {
            if (fc < ft) fc = Math.Min(ft, fc + st);
            else if (fc > ft) fc = Math.Max(ft, fc - st);
            if (vc < vt) vc = Math.Min(vt, vc + vs);
            else if (vc > vt) vc = Math.Max(vt, vc - vs);
            for (int c = 0; c < ch; c++)
            {
                float x = data[i * ch + c] * fc;
                data[i * ch + c] = x / (1f + Math.Abs(x)) * vc;
            }
        }
        fadeCur = fc;
        volCur = vc;
    }

    // ---------- 피아노 ----------
    public float[] Piano(int midi, float dur)
    {
        int durQ = Mathf.Clamp(Mathf.RoundToInt(dur * 20f), 1, 160);
        int key = midi * 1000 + durQ;
        if (cache.TryGetValue(key, out var hit)) return hit;

        float d = durQ / 20f, rel = 0.3f;
        int L = (int)((d + rel) * sr), held = (int)(d * sr), att = Mathf.Max(1, (int)(0.004f * sr));
        var buf = new float[L];
        double f = 440.0 * Math.Pow(2, (midi - 69) / 12.0);
        float[] amps = { 1f, 0.5f, 0.3f, 0.18f, 0.1f, 0.06f };
        double sc = Math.Pow(f / 440.0, 0.3);
        for (int k = 1; k <= amps.Length; k++)
        {
            double fk = f * k * Math.Sqrt(1 + 0.0004 * k * k);
            if (fk > sr * 0.45) break;
            double w = 2 * Math.PI * fk / sr, c2 = 2 * Math.Cos(w);
            double prev = -Math.Sin(w), cur = 0;
            double m = Math.Exp(-(1.2 + 0.9 * k) * sc / sr), e = amps[k - 1];
            for (int i = 0; i < L; i++)
            {
                buf[i] += (float)(cur * e);
                double next = c2 * cur - prev;
                prev = cur; cur = next; e *= m;
            }
        }
        double relK = Math.Exp(-14.0 / sr), env = 1;
        for (int i = 0; i < L; i++)
        {
            float a = i < att ? i / (float)att : 1f;
            if (i > held) env *= relK;
            buf[i] *= (float)(a * env * 0.45);
        }
        cache[key] = buf;
        return buf;
    }

    public void PlayChord(int[] midis, float dur, float gain)
    {
        double t = AudioSettings.dspTime + 0.03;
        foreach (var m in midis) Play(Piano(m, dur), t, gain);
    }

    public void PlaySuccess()
    {
        double t = AudioSettings.dspTime + 0.03;
        int[] arp = { 72, 76, 79, 84 };
        for (int i = 0; i < arp.Length; i++) Play(Piano(arp[i], 0.25f), t + i * 0.07, 0.8f);
    }

    // ---------- 효과음 ----------
    float[] Gen(float seconds, Func<float, float> f)
    {
        int L = (int)(seconds * sr);
        var b = new float[L];
        for (int i = 0; i < L; i++) b[i] = f(i / (float)sr);
        return b;
    }

    float[] tick, hiTick, alert, cough, caught, pop, failSfx;

    public float[] Tick => tick ??= Gen(0.06f, t => Mathf.Sin(2 * Mathf.PI * 1600 * t) * Mathf.Exp(-t * 70) * 0.8f);
    public float[] HiTick => hiTick ??= Gen(0.07f, t => Mathf.Sin(2 * Mathf.PI * 2400 * t) * Mathf.Exp(-t * 60) * 0.9f);
    public float[] Alert => alert ??= Gen(0.32f, t =>
    {
        float fq = t < 0.15f ? 880f : 660f;
        float local = t < 0.15f ? t : t - 0.16f;
        if (local < 0) return 0f;
        return Mathf.Sign(Mathf.Sin(2 * Mathf.PI * fq * t)) * 0.18f * Mathf.Exp(-local * 6);
    });
    public float[] Pop => pop ??= Gen(0.14f, t => Mathf.Sin(2 * Mathf.PI * (600 + 6000 * t) * t) * Mathf.Exp(-t * 18) * 0.6f);
    public float[] Caught => caught ??= Gen(0.55f, t =>
    {
        float fq = Mathf.Lerp(360f, 110f, t / 0.55f);
        float saw = 2f * ((fq * t) % 1f) - 1f;
        return saw * 0.32f * Mathf.Exp(-t * 3);
    });
    public float[] Cough
    {
        get
        {
            if (cough != null) return cough;
            var rnd = new System.Random(7);
            int L = (int)(0.5f * sr);
            cough = new float[L];
            float lp = 0;
            for (int i = 0; i < L; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 22) + (t > 0.2f ? Mathf.Exp(-(t - 0.2f) * 22) : 0f);
                float nse = (float)(rnd.NextDouble() * 2 - 1);
                lp += (nse - lp) * 0.18f;
                cough[i] = lp * env * 1.6f;
            }
            return cough;
        }
    }
    // ---------- 유리창 깨지는 연출 (OnaipGlass) ----------
    public float[] CrackSfx(float amp)
    {
        int L = (int)(0.35f * sr);
        var b = new float[L];
        var rnd = new System.Random(3);
        float prev = 0;
        for (int i = 0; i < L; i++)
        {
            float t = i / (float)sr;
            float n = (float)(rnd.NextDouble() * 2 - 1);
            float hp = n - prev; prev = n;
            b[i] = (hp * 0.6f * Mathf.Exp(-t * 40f) + Mathf.Sin(2 * Mathf.PI * 1900f * t) * 0.25f * Mathf.Exp(-t * 25f)
                    + Mathf.Sin(2 * Mathf.PI * 90f * t) * 0.5f * Mathf.Exp(-t * 30f)) * amp;
        }
        return b;
    }

    public float[] GlassSfx()
    {
        int L = (int)(1.8f * sr);
        var b = new float[L];
        var rnd = new System.Random(9);
        float prev = 0;
        for (int i = 0; i < L; i++)
        {
            float t = i / (float)sr;
            float n = (float)(rnd.NextDouble() * 2 - 1);
            float hp = n - prev; prev = n;
            b[i] = hp * 0.45f * Mathf.Exp(-t * 5f) + Mathf.Sin(2 * Mathf.PI * 65f * t) * 0.7f * Mathf.Exp(-t * 14f);
        }
        // 유리 조각들이 쨍그랑거리는 고음
        for (int p = 0; p < 60; p++)
        {
            int s = (int)(Mathf.Pow((float)rnd.NextDouble(), 1.6f) * 1.2f * sr);
            float f = 2500f + (float)rnd.NextDouble() * 5500f;
            float a = 0.08f + (float)rnd.NextDouble() * 0.18f;
            float decay = 18f + (float)rnd.NextDouble() * 30f;
            int len = (int)(0.3f * sr);
            for (int j = 0; j < len && s + j < L; j++)
            {
                float t = j / (float)sr;
                b[s + j] += Mathf.Sin(2 * Mathf.PI * f * t) * a * Mathf.Exp(-t * decay);
            }
        }
        return b;
    }

    // 치지직 (4악장: 이상현상)
    float[] glitch;
    public float[] Glitch
    {
        get
        {
            if (glitch != null) return glitch;
            var rnd = new System.Random(13);
            int L = (int)(0.35f * sr);
            glitch = new float[L];
            float hold = 0;
            for (int i = 0; i < L; i++)
            {
                float t = i / (float)sr;
                if (i % 180 == 0) hold = (float)(rnd.NextDouble() * 2 - 1);
                float buzz = Mathf.Sign(Mathf.Sin(2 * Mathf.PI * (120f + 400f * hold * hold) * t));
                glitch[i] = (hold * 0.5f + buzz * 0.25f) * Mathf.Clamp01((0.35f - t) * 8f) * 0.8f;
            }
            return glitch;
        }
    }

    // 종이 찢는 소리 (2악장: 기록장 찢기)
    float[] rip;
    public float[] Rip
    {
        get
        {
            if (rip != null) return rip;
            var rnd = new System.Random(21);
            int L = (int)(0.6f * sr);
            rip = new float[L];
            float prev = 0, lp = 0;
            for (int i = 0; i < L; i++)
            {
                float t = i / (float)sr;
                float n = (float)(rnd.NextDouble() * 2 - 1);
                float hp = n - prev; prev = n;
                lp += (hp - lp) * 0.35f;
                float crackle = rnd.NextDouble() < 0.015 ? 2.2f : 1f;
                float env = Mathf.Clamp01(t * 40f) * Mathf.Exp(-t * 3.2f) * (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(2 * Mathf.PI * 23f * t)));
                rip[i] = lp * env * crackle * 1.6f;
            }
            return rip;
        }
    }

    public float[] FailSfx
    {
        get
        {
            if (failSfx != null) return failSfx;
            var a = Piano(43, 0.5f); var b = Piano(49, 0.5f);
            failSfx = new float[a.Length];
            for (int i = 0; i < a.Length; i++) failSfx[i] = (a[i] + (i < b.Length ? b[i] : 0f)) * 0.9f;
            return failSfx;
        }
    }
}
