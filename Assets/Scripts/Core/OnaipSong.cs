using System;
using UnityEngine;
using System.Collections.Generic;
using System.Globalization;

public struct OnaipNote
{
    public int midi;
    public float beat, len, vel;
    public bool melody;
    public bool thunder;   // 4악장: 천둥 (화면에 번개가 번쩍)
}

// 「오나이프 소나타 제1번」
//  1악장 — 다장조, Andante 100 BPM, 4/4, 36마디 (약 86초)  A → A' → B → A → 코다
//  2악장 — 사장조, Moderato 112 BPM, 4/4, 36마디 (약 77초) A → B → A → B' → 코다
//  3악장 — 가단조, Allegro 138 BPM, 4/4, 44마디 (약 77초) A → B → A → C → A → 코다 (어둡고 빠르게)
//  4악장 — 라단조 ↔ 바장조·라장조, Presto 176 BPM, 132마디 (3분), 3중주(멜로디·대선율·워킹 베이스). 비 → 폭풍으로 고조
public static class OnaipSong
{
    public const int BeatsPerBar = 4;

    // 지금 연주하는 악장 (본 게임이 시작할 때 정함)
    public static int Movement { get; private set; } = 1;
    public static float Bpm => BpmOf(Movement);
    public static float BpmOf(int movement) => movement == 4 ? 176f : movement == 3 ? 138f : movement == 2 ? 112f : 100f;
    public static void Use(int movement) => Movement = Mathf.Clamp(movement, 1, 4);

    public static string TempoName(int movement)
    {
        switch (movement)
        {
            case 1: return "Andante";
            case 2: return "Moderato";
            case 3: return "Allegro";
            default: return "Presto";
        }
    }

    // "음이름:박" (R = 쉼표)
    static readonly string[] melody =
    {
        // A
        "C5:1 E5:.5 G5:.5 C6:1 G5:1", "A5:1 G5:.5 E5:.5 C5:2", "A4:1 C5:.5 F5:.5 A5:1 F5:1", "G5:1 F5:.5 D5:.5 B4:2",
        "C5:1 E5:.5 G5:.5 C6:1 G5:1", "A5:1 G5:.5 E5:.5 C5:2", "A5:1 F5:1 D5:1 B4:1", "C5:3 R:1",
        // A'
        "C5:.5 D5:.5 E5:.5 G5:.5 C6:1 G5:1", "A5:.5 B5:.5 C6:.5 A5:.5 E5:2", "F5:.5 G5:.5 A5:.5 C6:.5 A5:1 F5:1", "G5:.5 A5:.5 G5:.5 F5:.5 D5:2",
        "E5:1 G5:.5 B5:.5 E6:1 B5:1", "C6:1 B5:.5 A5:.5 E5:2", "F5:1 A5:1 G5:1 B4:1", "C5:2 G4:1 R:1",
        // B
        "E5:1 E5:1 A5:1 E5:1", "F5:1 F5:1 A5:1 F5:1", "E5:1 G#5:1 B5:1 G#5:1", "A5:2 E5:1 C5:1",
        "F5:1 A5:1 C6:1 A5:1", "G5:1 E5:1 C5:1 E5:1", "D5:1 F5:1 A5:1 F5:1", "G5:1 F5:1 D5:1 B4:1",
        // A
        "C5:1 E5:.5 G5:.5 C6:1 G5:1", "A5:1 G5:.5 E5:.5 C5:2", "A4:1 C5:.5 F5:.5 A5:1 F5:1", "G5:1 F5:.5 D5:.5 B4:2",
        "C5:1 E5:.5 G5:.5 C6:1 G5:1", "A5:1 G5:.5 E5:.5 C5:2", "A5:1 F5:1 D5:1 B4:1", "C5:3 R:1",
        // 코다
        "A5:1 C6:1 A5:1 F5:1", "G5:1 E5:1 C5:1 E5:1", "D5:1 F5:1 B4:1 D5:1", "C5:1 G4:1 C4:2",
    };

    // ---------- 2악장: 사장조, Moderato ----------
    static readonly string[] A2 =
    {
        "D5:1 G5:1 B5:1.5 A5:.5", "A5:1 F#5:1 D5:2", "E5:1 G5:1 B5:1 E6:1", "E6:1.5 D6:.5 C6:1 G5:1",
        "B5:1 G5:.5 A5:.5 B5:1 D6:1", "C6:1 A5:1 F#5:1 A5:1", "G5:1 B5:.5 G5:.5 E5:1 G5:1", "A5:2 D5:1 R:1",
    };
    static readonly string[] A2Chords = { "G", "D", "Em", "C", "G", "Am D7", "G Em", "D7" };
    static readonly string[] B2 =
    {
        "B5:.5 A5:.5 G5:.5 F#5:.5 E5:2", "C6:.5 B5:.5 A5:.5 G5:.5 E5:2", "D5:1 F#5:1 A5:1 D6:1", "B5:3 R:1",
        "E6:1 C6:1 G5:1 E5:1", "G5:1 B5:1 E6:1 B5:1", "A5:1 C6:1 F#5:1 A5:1", "D6:2 C6:1 A5:1",
    };
    static readonly string[] B2Chords = { "Em", "Am", "D", "G", "C", "Em", "Am D7", "D7" };
    static readonly string[] Coda2 = { "E6:1 D6:1 C6:1 E5:1", "D5:1 G5:1 B5:1 G5:1", "F#5:1 A5:1 C6:1 F#5:1", "G5:1 D5:1 G4:2" };
    static readonly string[] Coda2Chords = { "C", "G", "D7", "G!" };

    // ---------- 3악장: 가단조, Allegro ----------
    static readonly string[] A3 =
    {
        "A5:.5 E5:.5 A5:.5 C6:.5 B5:.5 A5:.5 G#5:.5 A5:.5", "B5:1 E5:1 G#5:1 B5:1",
        "C6:.5 B5:.5 A5:.5 E5:.5 C5:1 E5:1", "D5:.5 F5:.5 A5:.5 D6:.5 B5:1 G#5:1",
        "A5:.5 E5:.5 A5:.5 C6:.5 B5:.5 A5:.5 G#5:.5 A5:.5", "F5:1 A5:1 C6:1 A5:1",
        "D6:.5 C6:.5 B5:.5 A5:.5 G#5:1 B5:1", "A5:2 E5:1 R:1",
    };
    static readonly string[] A3Chords = { "Am", "E", "Am", "Dm E", "Am", "F", "Dm E", "Am" };
    static readonly string[] B3 =
    {
        "E5:.5 G5:.5 C6:.5 E6:.5 D6:1 C6:1", "B5:.5 D6:.5 G5:.5 B5:.5 A5:1 G5:1",
        "A5:.5 C6:.5 E6:.5 C6:.5 A5:1 E5:1", "G#5:1 B5:1 E6:2",
        "F5:.5 A5:.5 C6:.5 F6:.5 E6:1 C6:1", "E6:.5 D6:.5 C6:.5 B5:.5 C6:1 G5:1",
        "F5:1 D5:1 G#5:1 B5:1", "E6:2 B5:1 G#5:1",
    };
    static readonly string[] B3Chords = { "C", "G", "Am", "E", "F", "C", "Dm E", "E7" };
    static readonly string[] C3 =
    {
        "E6:.5 D6:.5 C6:.5 B5:.5 C6:.5 B5:.5 A5:.5 G#5:.5", "A5:.5 F5:.5 D5:.5 F5:.5 A5:1 D6:1",
        "D6:.5 B5:.5 G5:.5 B5:.5 D6:1 F6:1", "E6:2 C6:1 R:1",
        "C6:.5 A5:.5 F5:.5 A5:.5 C6:1 F6:1", "F6:.5 E6:.5 D6:.5 C6:.5 B5:1 A5:1",
        "G#5:.5 B5:.5 E6:.5 B5:.5 G#5:.5 B5:.5 E6:.5 B5:.5", "E6:3 R:1",
    };
    static readonly string[] C3Chords = { "Am", "Dm", "G7", "C", "F", "Dm", "E", "E!" };
    static readonly string[] Coda3 = { "A5:.5 C6:.5 E6:.5 C6:.5 A5:1 E5:1", "F5:1 D6:1 B5:1 G#5:1", "A5:1 E5:1 C5:1 E5:1", "G#5:1 B5:1 E5:1 G#5:1", "A5:1 E5:1 A4:2" };
    static readonly string[] Coda3Chords = { "Am", "Dm E", "Am", "E7", "Am!" };

    static string[] melody3, chords3;
    static void BuildMovement3()
    {
        var m = new List<string>(); var c = new List<string>();
        m.AddRange(A3); c.AddRange(A3Chords);                       // A
        m.AddRange(B3); c.AddRange(B3Chords);                       // B (다장조로 잠깐 밝게)
        m.AddRange(A3); c.AddRange(A3Chords);                       // A
        m.AddRange(C3); c.AddRange(C3Chords);                       // C (몰아치는 부분)
        for (int i = 0; i < 7; i++) { m.Add(A3[i]); c.Add(A3Chords[i]); }   // A (짧게)
        m.AddRange(Coda3); c.AddRange(Coda3Chords);                 // 코다
        melody3 = m.ToArray(); chords3 = c.ToArray();
    }

    static string[] melody2, chords2;
    static void BuildMovement2()
    {
        var m = new List<string>(); var c = new List<string>();
        m.AddRange(A2); c.AddRange(A2Chords);                       // A
        m.AddRange(B2); c.AddRange(B2Chords);                       // B
        m.AddRange(A2); c.AddRange(A2Chords);                       // A
        for (int i = 0; i < 7; i++) { m.Add(B2[i]); c.Add(B2Chords[i]); }   // B' (으뜸화음으로 끝맺음)
        m.Add("G5:3 R:1"); c.Add("G!");
        m.AddRange(Coda2); c.AddRange(Coda2Chords);                 // 코다
        melody2 = m.ToArray(); chords2 = c.ToArray();
    }

    // 마디별 화음 (공백 = 반 마디씩, ! = 길게 누르는 화음)
    static readonly string[] chords =
    {
        "C", "Am", "F", "G", "C", "Am", "F G7", "C!",
        "C", "Am", "F", "G", "Em", "Am", "Dm G7", "C",
        "Am", "Dm", "E", "Am", "F", "C", "Dm", "G7",
        "C", "Am", "F", "G", "C", "Am", "F G7", "C!",
        "F", "C", "G7", "C!",
    };

    // 베이스(근음), 베이스(5음), 위 화음들
    static readonly Dictionary<string, int[]> voicing = new Dictionary<string, int[]>
    {
        { "C",  new[] { 48, 43, 52, 55, 60 } },
        { "Am", new[] { 45, 40, 52, 57, 60 } },
        { "F",  new[] { 41, 48, 53, 57, 60 } },
        { "G",  new[] { 43, 50, 55, 59, 62 } },
        { "G7", new[] { 43, 50, 53, 59, 62 } },
        { "Em", new[] { 40, 47, 52, 55, 59 } },
        { "Dm", new[] { 50, 45, 53, 57, 62 } },
        { "E",  new[] { 40, 47, 52, 56, 59 } },
        { "D",  new[] { 50, 45, 54, 57, 62 } },
        { "D7", new[] { 50, 45, 54, 57, 60 } },
        { "E7", new[] { 40, 47, 50, 56, 59 } },
    };

    public static List<List<OnaipNote>> Build() => Build(Movement);

    public static List<List<OnaipNote>> Build(int movement)
    {
        if (movement == 4) return BuildMovement4();
        if (melody2 == null) BuildMovement2();
        if (melody3 == null) BuildMovement3();
        var melody = movement == 3 ? melody3 : movement == 2 ? melody2 : OnaipSong.melody;
        var chords = movement == 3 ? chords3 : movement == 2 ? chords2 : OnaipSong.chords;
        var bars = new List<List<OnaipNote>>();
        for (int b = 0; b < chords.Length; b++)
        {
            var list = new List<OnaipNote>();
            float beat = 0;
            foreach (var tok in melody[b].Split(' '))
            {
                if (tok.Length == 0) continue;
                var p = tok.Split(':');
                float len = float.Parse(p[1], CultureInfo.InvariantCulture);
                if (p[0] != "R") list.Add(new OnaipNote { midi = Midi(p[0]), beat = beat, len = len, vel = 0.85f, melody = true });
                beat += len;
            }
            var ch = chords[b];
            if (ch.EndsWith("!"))
            {
                foreach (var m in voicing[ch.TrimEnd('!')]) list.Add(new OnaipNote { midi = m, beat = 0, len = 3.5f, vel = 0.35f });
            }
            else
            {
                var parts = ch.Split(' ');
                float span = (float)BeatsPerBar / parts.Length;
                for (int i = 0; i < parts.Length; i++) OomPah(list, voicing[parts[i]], i * span, span);
            }
            bars.Add(list);
        }
        return bars;
    }

    // 쿵-짝-쿵-짝 반주
    static void OomPah(List<OnaipNote> list, int[] v, float start, float span)
    {
        for (int k = 0; k < (int)span; k++)
        {
            float t = start + k;
            if (k % 2 == 0) list.Add(new OnaipNote { midi = k == 0 ? v[0] : v[1], beat = t, len = 0.9f, vel = 0.5f });
            else for (int j = 2; j < v.Length; j++) list.Add(new OnaipNote { midi = v[j], beat = t, len = 0.45f, vel = 0.24f });
        }
    }

    // ======================= 4악장: 비와 번개의 2중주 =======================
    static readonly Dictionary<string, (int root, int[] iv)> Chord4 = new Dictionary<string, (int, int[])>
    {
        { "Dm", (38, new[] { 0, 3, 7 }) },  { "Gm", (43, new[] { 0, 3, 7 }) },  { "Am", (45, new[] { 0, 3, 7 }) },
        { "Bm", (47, new[] { 0, 3, 7 }) },  { "A",  (45, new[] { 0, 4, 7 }) },  { "A7", (45, new[] { 0, 4, 7, 10 }) },
        { "F",  (41, new[] { 0, 4, 7 }) },  { "C",  (36, new[] { 0, 4, 7 }) },  { "C7", (36, new[] { 0, 4, 7, 10 }) },
        { "Bb", (46, new[] { 0, 4, 7 }) },  { "D",  (38, new[] { 0, 4, 7 }) },  { "G",  (43, new[] { 0, 4, 7 }) },
    };

    // 주제 A (라단조, 폭풍)
    static readonly string[] A4 =
    {
        "A5:1 D6:.5 E6:.5 F6:1 E6:.5 D6:.5", "C#6:.5 D6:.5 E6:.5 C#6:.5 A5:2",
        "Bb5:1 D6:.5 G6:.5 F6:.5 E6:.5 D6:1", "C#6:.5 E6:.5 A5:.5 C#6:.5 E6:2",
        "F6:.5 E6:.5 D6:.5 A5:.5 F5:.5 A5:.5 D6:1", "D6:.5 F6:.5 Bb6:1 A6:.5 G6:.5 F6:1",
        "E6:.5 G6:.5 Bb6:.5 G6:.5 E6:.5 C#6:.5 A5:1", "D6:2 A5:1 R:1",
    };
    static readonly string[] A4Ch = { "Dm", "Dm", "Gm", "A", "Dm", "Bb", "Gm A7", "Dm" };
    // 주제 B (바장조, 비 사이로 드는 햇살)
    static readonly string[] B4 =
    {
        "C6:.5 A5:.5 F5:.5 A5:.5 C6:1 F6:1", "E6:.5 G6:.5 E6:.5 C6:.5 Bb5:1 G5:1",
        "A5:.5 C6:.5 F6:.5 A6:.5 G6:1 F6:1", "D6:1 F6:1 Bb5:2",
        "C6:.5 A5:.5 F5:.5 A5:.5 C6:1 F6:1", "G6:.5 F6:.5 E6:.5 D6:.5 E6:1 C6:1",
        "D6:.5 C6:.5 Bb5:.5 A5:.5 G5:1 Bb5:1", "C6:1 E6:1 G6:1 Bb6:1",
    };
    static readonly string[] B4Ch = { "F", "C7", "F", "Bb", "F", "C", "Bb", "C7" };
    // 주제 C (라장조, 격정 속의 희망)
    static readonly string[] C4 =
    {
        "F#6:.5 E6:.5 D6:.5 A5:.5 F#5:.5 A5:.5 D6:1", "E6:.5 C#6:.5 A5:.5 C#6:.5 E6:1 A6:1",
        "F#6:1 A6:.5 F#6:.5 D6:1 A5:1", "B5:.5 D6:.5 G6:.5 B6:.5 A6:1 G6:1",
        "F#6:.5 E6:.5 D6:.5 A5:.5 F#5:.5 A5:.5 D6:1", "D6:.5 F#6:.5 B6:.5 F#6:.5 D6:1 B5:1",
        "G6:.5 F#6:.5 E6:.5 D6:.5 C#6:1 E6:1", "A6:2 G6:1 E6:1",
    };
    static readonly string[] C4Ch = { "D", "A", "D", "G", "D", "Bm", "G A7", "A7" };
    // 몰아치는 반음계
    static readonly string[] Storm4 =
    {
        "A5:.5 Bb5:.5 B5:.5 C6:.5 C#6:.5 D6:.5 D#6:.5 E6:.5", "F6:.5 E6:.5 F6:.5 E6:.5 F6:.5 E6:.5 F6:.5 E6:.5",
        "A6:.5 G6:.5 F6:.5 E6:.5 D6:.5 C#6:.5 Bb5:.5 A5:.5", "A5:2 R:2",
    };
    static readonly string[] Storm4Ch = { "A7", "A7", "Gm A7", "A7" };

    static List<List<OnaipNote>> movement4;

    static List<List<OnaipNote>> BuildMovement4()
    {
        if (movement4 != null) return movement4;
        var bars = new List<List<OnaipNote>>();
        var rnd = new System.Random(44);
        int prevLH = 57, prevRH = 74;   // 왼손 선율이 마디를 넘어 매끄럽게 이어지도록
        // 3성부: 베이스 선율은 다음 마디 화음을 알아야 하므로 계획만 적어 두고 마지막에 채운다
        var bassPlan = new List<(int bar, string[] parts, bool storm, float inten)>();

        // rh: 오른손 선율, ch: 화음 (공백 = 반 마디씩), lh: 왼손 반주 모양, inten: 세기(점점 커짐)
        // dbl: 오른손 옥타브 아래 겹치기, thunder: 천둥, drips: 빗방울, tr: 이조(반음)
        void Bar(string rh, string ch, string lh, float inten, bool dbl = false, bool thunder = false, bool drips = false, int tr = 0)
        {
            var list = new List<OnaipNote>();
            var rhNotes = new List<(int midi, float beat, float len)>();
            if (rh != null)
            {
                float beat = 0;
                foreach (var tok in rh.Split(' '))
                {
                    var p = tok.Split(':');
                    float len = float.Parse(p[1], CultureInfo.InvariantCulture);
                    if (p[0] != "R")
                    {
                        int m = Midi(p[0]) + tr;
                        list.Add(new OnaipNote { midi = m, beat = beat, len = len * 0.92f, vel = 0.85f * inten, melody = true });
                        if (dbl) list.Add(new OnaipNote { midi = m - 12, beat = beat, len = len * 0.92f, vel = 0.3f * inten });
                        rhNotes.Add((m, beat, len));
                    }
                    beat += len;
                }
            }
            var parts = ch.Split(' ');

            // ----- 왼손 선율 (2중주) -----
            // 오른손이 바쁘면 길게, 오른손이 쉬거나 길게 끌면 8분음표로 채운다. 되도록 오른손과 반대 방향으로 움직인다.
            if (lh == "duet" || lh == "duetStorm")
            {
                bool storm = lh == "duetStorm";
                var onset = new bool[8];
                foreach (var rn in rhNotes) { int e = Mathf.RoundToInt(rn.beat * 2f); if (e >= 0 && e < 8) onset[e] = true; }
                var rhAt = new int[4];
                for (int b = 0; b < 4; b++)
                {
                    rhAt[b] = b > 0 ? rhAt[b - 1] : prevRH;
                    foreach (var rn in rhNotes) if (rn.beat <= b + 0.01f && b < rn.beat + rn.len) rhAt[b] = rn.midi;
                }
                for (int b = 0; b < 4; b++)
                {
                    var c = Chord4[parts[Mathf.Min(parts.Length - 1, b * parts.Length / 4)]];
                    var tones = new List<int>();
                    for (int o = -12; o <= 36; o += 12)
                        foreach (int iv in c.iv) { int m = c.root + o + iv; if (m >= 50 && m <= 69) tones.Add(m); }
                    int rhDir = Math.Sign(rhAt[b] - (b > 0 ? rhAt[b - 1] : prevRH));
                    int Pick(int from, int dir, int exclude)
                    {
                        int best = from, bestScore = int.MaxValue;
                        foreach (int m in tones)
                        {
                            if (m == exclude) continue;
                            int d = m - from;
                            int score = Math.Abs(d) * 2;
                            if (dir != 0 && Math.Sign(d) == dir) score += 7;      // 오른손과 같은 방향은 피한다
                            if (d == 0) score += 20;                               // 같은 음 반복은 강하게 피한다
                            if (Math.Abs(d) > 7) score += 6;                       // 너무 크게 뛰지 않게
                            if ((m - rhAt[b]) % 12 == 0) score += 3;               // 오른손과 같은 음이름도 피한다
                            if (score < bestScore) { bestScore = score; best = m; }
                        }
                        return best;
                    }
                    float lv = (storm ? 0.74f : 0.7f) * inten;
                    bool busy = onset[b * 2] && onset[b * 2 + 1];
                    int n1 = Pick(prevLH, rhDir, -1);
                    if (busy)
                    {
                        list.Add(new OnaipNote { midi = n1, beat = b, len = 0.92f, vel = lv });
                        prevLH = n1;
                    }
                    else
                    {
                        // 두 번째 8분음표: 오른손과 반대 방향으로 한 걸음 (경과음)
                        int stepDir = rhDir != 0 ? -rhDir : (n1 > 60 ? -1 : 1);
                        if (n1 + stepDir * 2 < 50 || n1 + stepDir * 2 > 69) stepDir = -stepDir;
                        int n2 = n1 + stepDir * ((b + bars.Count) % 2 == 0 ? 2 : 1);
                        list.Add(new OnaipNote { midi = n1, beat = b, len = 0.45f, vel = lv });
                        list.Add(new OnaipNote { midi = n2, beat = b + 0.5f, len = 0.45f, vel = lv * 0.9f });
                        prevLH = n2;
                    }
                }
                bassPlan.Add((bars.Count, parts, storm, inten));
                if (rhNotes.Count > 0) prevRH = rhNotes[rhNotes.Count - 1].midi;
                lh = "none";
            }
            for (int e = 0; e < 8 && lh != "none"; e++)
            {
                var c = Chord4[parts[Mathf.Min(parts.Length - 1, e * parts.Length / 8)]];
                int r = c.root, third = c.iv[1], fifth = c.iv[2];
                float b = e * 0.5f;
                switch (lh)
                {
                    case "rain":   // 빗소리처럼 낮게 일렁이는 음
                    {
                        int[] o = { 0, 7, 12, 7, 0, 7, 12, 7 };
                        list.Add(new OnaipNote { midi = r + o[e], beat = b, len = 0.45f, vel = 0.3f * inten });
                        break;
                    }
                    case "arp":    // 굴러가는 분산화음
                    {
                        int[] o = { 0, fifth, 12, 12 + third, 12 + fifth, 12 + third, 12, fifth };
                        list.Add(new OnaipNote { midi = r + o[e], beat = b, len = 0.45f, vel = 0.42f * inten });
                        break;
                    }
                    case "oct":    // 통통 튀는 옥타브
                        if (e % 2 == 0)
                        {
                            list.Add(new OnaipNote { midi = r, beat = b, len = 0.45f, vel = 0.5f * inten });
                            list.Add(new OnaipNote { midi = r + 12, beat = b, len = 0.45f, vel = 0.38f * inten });
                        }
                        else list.Add(new OnaipNote { midi = r + fifth + (e % 4 == 3 ? 12 : 0), beat = b, len = 0.4f, vel = 0.36f * inten });
                        break;
                    case "storm":  // 몰아치는 트레몰로 옥타브
                        if (e % 2 == 0)
                        {
                            list.Add(new OnaipNote { midi = r - 12, beat = b, len = 0.45f, vel = 0.55f * inten });
                            list.Add(new OnaipNote { midi = r, beat = b, len = 0.45f, vel = 0.5f * inten });
                        }
                        else list.Add(new OnaipNote { midi = r + (e % 4 == 1 ? 12 : fifth), beat = b, len = 0.4f, vel = 0.45f * inten });
                        break;
                    case "hold":   // 길게 울리는 화음 (마지막)
                        if (e == 0)
                            foreach (int o in new[] { -12, 0, fifth, 12 + third })
                                list.Add(new OnaipNote { midi = r + o, beat = 0, len = 4f, vel = 0.5f * inten });
                        break;
                }
            }
            if (thunder)
            {
                // 우르릉: 아주 낮은 음 덩어리
                int[] t = { 26, 33, 38, 39 };
                for (int i = 0; i < t.Length; i++)
                    list.Add(new OnaipNote { midi = t[i], beat = 0, len = 3f, vel = (i == 3 ? 0.35f : 0.9f) * inten, thunder = i == 0 });
            }
            if (drips)
            {
                // 빗방울: 높은 음이 띄엄띄엄
                int[] hi = { 86, 88, 89, 93 };
                for (int k = 0; k < 3; k++)
                    list.Add(new OnaipNote { midi = hi[rnd.Next(hi.Length)], beat = rnd.Next(8) * 0.5f, len = 0.25f, vel = 0.28f * inten, melody = true });
            }
            bars.Add(list);
        }

        void Theme(string[] rh, string[] ch, string lh, float i0, float i1, bool dbl = false, int thunderEvery = 0, bool drips = false)
        {
            for (int k = 0; k < rh.Length; k++)
            {
                float inten = Mathf.Lerp(i0, i1, k / (float)(rh.Length - 1));
                bool th = thunderEvery > 0 && k % thunderEvery == 0;
                Bar(rh[k], ch[k], lh, inten, dbl, th, drips);
            }
        }

        // 1. 도입: 비 (8)
        string[] introCh = { "Dm", "Dm", "Gm", "A", "Dm", "Dm", "Bb", "A" };
        for (int k = 0; k < 8; k++) Bar(null, introCh[k], "rain", 0.5f + k * 0.02f, false, k == 3 || k == 7, true);
        // 2. A (16) 라단조 — 오른손 주제 + 왼손 대선율
        Theme(A4, A4Ch, "duet", 0.62f, 0.68f);
        Theme(A4, A4Ch, "duet", 0.68f, 0.72f, true);
        // 3. B (16) 바장조
        Theme(B4, B4Ch, "duet", 0.68f, 0.72f);
        Theme(B4, B4Ch, "duet", 0.72f, 0.76f, true);
        // 4. A' (16) 라단조, 폭풍이 다가온다
        Theme(A4, A4Ch, "duetStorm", 0.78f, 0.82f, true, 4);
        Theme(A4, A4Ch, "duetStorm", 0.82f, 0.86f, true, 4);
        // 5. B' (8) 폭풍 전의 고요 (다시 비)
        Theme(B4, B4Ch, "duet", 0.62f, 0.66f, false, 0, true);
        // 6. C (16) 라장조
        Theme(C4, C4Ch, "duet", 0.78f, 0.82f);
        Theme(C4, C4Ch, "duet", 0.82f, 0.88f, true, 8);
        // 7. 전개 (16): 주제 A 조각을 옮겨 가며, 번개가 잦아진다
        Bar(A4[0], "Dm", "duetStorm", 0.88f, true, true); Bar(A4[1], "Dm", "duetStorm", 0.88f, true);
        Bar(A4[0], "Gm", "duetStorm", 0.89f, true, true, false, 5); Bar(A4[1], "Gm", "duetStorm", 0.89f, true, false, false, 5);
        Bar(A4[2], "Gm", "duetStorm", 0.9f, true, true); Bar(A4[3], "A", "duetStorm", 0.9f, true);
        Bar(A4[0], "Am", "duetStorm", 0.91f, true, true, false, 7); Bar(A4[1], "Am", "duetStorm", 0.91f, true, false, false, 7);
        Bar(A4[4], "Dm", "duetStorm", 0.92f, true, true); Bar(A4[5], "Bb", "duetStorm", 0.92f, true);
        Bar(A4[6], "Gm A7", "duetStorm", 0.93f, true, true); Bar(A4[7], "Dm", "duetStorm", 0.93f, true);
        for (int k = 0; k < 4; k++) Bar(Storm4[k], Storm4Ch[k], "duetStorm", 0.94f + k * 0.01f, true, k % 2 == 0);
        // 8. A'' (16) 라단조, 최고조
        Theme(A4, A4Ch, "duetStorm", 0.97f, 1f, true, 2);
        Theme(A4, A4Ch, "duetStorm", 1f, 1.03f, true, 2);
        // 9. 코다 (20)
        Theme(A4, A4Ch, "duetStorm", 1.03f, 1.05f, true, 2);
        for (int k = 0; k < 4; k++) Bar(Storm4[k], Storm4Ch[k], "duetStorm", 1.05f, true, true);
        Bar("D6:1 F6:1 A6:1 D6:1", "Dm", "duetStorm", 1.06f, true, true);
        Bar("C#6:1 E6:1 A6:1 C#6:1", "A7", "duetStorm", 1.06f, true);
        Bar("D6:1 F6:1 A6:1 D6:1", "Dm", "duetStorm", 1.07f, true, true);
        Bar("E6:1 G6:1 C#6:1 E6:1", "A7", "duetStorm", 1.07f, true);
        // 마지막: 구름 사이로 라장조
        Bar("F#6:1 A6:1 D6:2", "D", "oct", 1f, true);
        Bar("A5:1 D6:1 F#6:2", "D", "oct", 1f, true);
        Bar("D6:4", "D", "hold", 1.05f, true, true);
        Bar("R:4", "D", "none", 1f);

        // ----- 3성부: 워킹 베이스 선율 (낮은 음역) -----
        // 박마다 걸어 다니며, 마지막 박에서 다음 마디의 근음으로 반음/온음 다가간다.
        int prevBass = 38;
        int Near(int pc, int from)   // from에 가장 가까운, 베이스 음역(33~50)의 같은 음이름
        {
            int best = pc, bd = int.MaxValue;
            for (int m = 33; m <= 50; m++)
                if (((m - pc) % 12 + 12) % 12 == 0 && Math.Abs(m - from) < bd) { bd = Math.Abs(m - from); best = m; }
            return best;
        }
        for (int i = 0; i < bassPlan.Count; i++)
        {
            var (barIdx, parts, storm, inten) = bassPlan[i];
            var nextParts = i + 1 < bassPlan.Count && bassPlan[i + 1].bar == barIdx + 1 ? bassPlan[i + 1].parts : parts;
            var c1 = Chord4[parts[0]];
            var c2 = Chord4[parts[parts.Length - 1]];
            var cn = Chord4[nextParts[0]];
            int r1 = Near(c1.root, prevBass);
            int target = Near(cn.root, r1);
            int b1, b2;
            if (parts.Length > 1)
            {
                b1 = Near(c1.root + c1.iv[2], r1);             // 1박: 첫 화음의 5음
                b2 = Near(c2.root, b1);                         // 2박: 두 번째 화음의 근음
            }
            else
            {
                bool up = target >= r1;
                b1 = Near(c1.root + (up ? c1.iv[1] : c1.iv[2]), r1 + (up ? 3 : -3));
                b2 = Near(c1.root + (up ? c1.iv[2] : c1.iv[1]), b1 + (up ? 3 : -3));
            }
            int b3 = (barIdx % 2 == 0) ? target - 1 : target + 2;   // 다음 근음으로 반음 아래 / 온음 위에서 다가가기
            if (b3 < 33) b3 += 12; if (b3 > 50) b3 -= 12;
            if (b3 == b2) { b3 = (barIdx % 2 == 0) ? target + 2 : target - 1; if (b3 < 33) b3 += 12; if (b3 > 50) b3 -= 12; }   // 같은 음이 겹치면 반대쪽에서 다가가기
            int[] walk = { r1, b1, b2, b3 };
            float bv = (storm ? 0.8f : 0.75f) * inten;   // 낮은 음은 작게 들리므로 다른 성부만큼 또렷하게
            for (int k = 0; k < 4; k++)
            {
                bars[barIdx].Add(new OnaipNote { midi = walk[k], beat = k, len = 0.9f, vel = k == 0 ? bv : bv * 0.9f });
                if (storm && k % 2 == 0)
                    bars[barIdx].Add(new OnaipNote { midi = walk[k] - 12, beat = k, len = 0.9f, vel = bv * 0.45f });   // 폭풍: 옥타브 아래로 무게
            }
            prevBass = b3;
        }

        movement4 = bars;
        return bars;
    }

    static int Midi(string n)
    {
        int[] st = { 9, 11, 0, 2, 4, 5, 7 }; // A B C D E F G
        int semi = st[n[0] - 'A'];
        int i = 1;
        if (n[i] == '#') { semi++; i++; }
        else if (n[i] == 'b') { semi--; i++; }
        int oct = int.Parse(n.Substring(i));
        return 12 * (oct + 1) + semi;
    }
}
