using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 유리창 깨지는 연출: 지금 화면을 찍어서, 금이 두 번 간 뒤 조각조각 깨져 떨어진다.
// 오프닝(꿈에서 깨어날 때)과 4악장을 마칠 때 함께 쓴다. 끝나면 검은 화면이 남는다.
public static class OnaipGlass
{
    public static IEnumerator Shatter(MonoBehaviour host, int sortingOrder, Action onCaptured = null)
    {
        var synth = OnaipSynth.I;
        yield return new WaitForEndOfFrame();
        // 화면을 찍어서 sRGB 텍스처로 옮긴다 (Linear 색 공간에서 색이 바래 보이지 않도록)
        var shot = ScreenCapture.CaptureScreenshotAsTexture();
        var tex = new Texture2D(shot.width, shot.height, TextureFormat.RGBA32, false, false) { wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(shot.GetPixels32());
        tex.Apply();
        UnityEngine.Object.Destroy(shot);

        var lc = OnaipUI.MakeCanvas("Shatter", sortingOrder, host.transform);
        var layer = OnaipUI.Stretch("Layer", lc.transform);
        OnaipUI.Img(layer, "Black", OnaipUI.White, Color.black, Vector2.zero, new Vector2(8000, 8000), true);
        var glassRoot = OnaipUI.Stretch("Glass", layer);
        var stillRt = OnaipUI.Stretch("Still", glassRoot);
        var still = stillRt.gameObject.AddComponent<RawImage>();
        still.texture = tex;
        still.raycastTarget = false;
        onCaptured?.Invoke();
        Canvas.ForceUpdateCanvases();
        Vector2 size = layer.rect.size;

        // 금 그물: 충격점에서 뻗는 선 + 동심원
        var rnd = new System.Random(11);
        Func<float> R = () => (float)rnd.NextDouble();
        Vector2 impact = new Vector2(size.x * 0.07f, size.y * 0.04f);
        const int N = 14;
        float[] radii = { 0, 70, 210, 420, 780, 2600 };
        var P = new Vector2[radii.Length, N];
        var baseAng = new float[N];
        for (int i = 0; i < N; i++) baseAng[i] = (i + R() * 0.6f - 0.3f) * Mathf.PI * 2f / N;
        for (int k = 0; k < radii.Length; k++)
            for (int i = 0; i < N; i++)
            {
                if (k == 0) { P[k, i] = impact; continue; }
                float a = baseAng[i] + (R() - 0.5f) * 0.2f;
                float r = radii[k] * (0.82f + 0.36f * R());
                P[k, i] = impact + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
            }

        // 첫 번째 금
        var cracks = OnaipUI.Stretch("Cracks", glassRoot);
        synth.PlayNow(synth.CrackSfx(0.8f), 1f);
        OnaipUI.Img(cracks, "ImpactGlow", OnaipUI.Glow, new Color(1, 1, 1, 0.7f), impact, new Vector2(200, 200));
        for (int i = 0; i < N; i++)
        {
            Crack(cracks, P[0, i], P[1, i], 3f);
            Crack(cracks, P[1, i], P[2, i], 2.5f);
            Crack(cracks, P[1, i], P[1, (i + 1) % N], 2f);
        }
        yield return ShakeFor(glassRoot, 0.8f, 14f, 0.25f);

        // 두 번째 금
        synth.PlayNow(synth.CrackSfx(1f), 1f);
        for (int i = 0; i < N; i++)
        {
            for (int k = 2; k < radii.Length - 1; k++) Crack(cracks, P[k, i], P[k + 1, i], 2.5f);
            for (int k = 2; k < radii.Length - 2; k++) Crack(cracks, P[k, i], P[k, (i + 1) % N], 2f);
        }
        yield return ShakeFor(glassRoot, 0.55f, 22f, 0.3f);

        // 와장창
        synth.PlayNow(synth.GlassSfx(), 1f);
        UnityEngine.Object.Destroy(stillRt.gameObject);
        UnityEngine.Object.Destroy(cracks.gameObject);
        var shards = new List<OnaipShard>();
        for (int k = 0; k < radii.Length - 1; k++)
            for (int i = 0; i < N; i++)
            {
                int i1 = (i + 1) % N;
                Vector2[] pts = k == 0
                    ? new[] { P[0, i], P[1, i], P[1, i1] }
                    : new[] { P[k, i], P[k, i1], P[k + 1, i1], P[k + 1, i] };
                Vector2 c = Vector2.zero;
                foreach (var p in pts) c += p;
                c /= pts.Length;
                var go = new GameObject("Shard", typeof(RectTransform), typeof(CanvasRenderer), typeof(OnaipShard));
                var rt = (RectTransform)go.transform;
                rt.SetParent(glassRoot, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = Vector2.one * 10;
                rt.anchoredPosition = c;
                var sh = go.GetComponent<OnaipShard>();
                sh.raycastTarget = false;
                sh.tex = tex;
                sh.pts = new Vector2[pts.Length];
                sh.uvs = new Vector2[pts.Length];
                for (int j = 0; j < pts.Length; j++)
                {
                    sh.pts[j] = pts[j] - c;
                    sh.uvs[j] = new Vector2((pts[j].x + size.x * 0.5f) / size.x, (pts[j].y + size.y * 0.5f) / size.y);
                }
                var dir = (c - impact).sqrMagnitude > 1f ? (c - impact).normalized : Vector2.up;
                float inner = 1f - k / (float)radii.Length;
                sh.velocity = dir * (200f + 900f * R() * inner + 150f) + Vector2.up * (250f + 350f * R());
                sh.spin = (R() - 0.5f) * 500f;
                sh.zoom = 0.1f + 0.7f * R() * inner;
                sh.SetVerticesDirty();
                shards.Add(sh);
            }
        var flash = OnaipUI.Img(layer, "Flash", OnaipUI.White, Color.white, Vector2.zero, new Vector2(8000, 8000));

        float t = 0;
        const float Dur = 2f;
        while (t < Dur)
        {
            float dt = Time.deltaTime;
            t += dt;
            flash.color = new Color(1, 1, 1, Mathf.Clamp01(0.85f - t * 3f));
            glassRoot.anchoredPosition = t < 0.4f ? UnityEngine.Random.insideUnitCircle * 30f * (1f - t / 0.4f) : Vector2.zero;
            foreach (var sh in shards)
            {
                sh.velocity.y -= 2300f * dt;
                var rt = sh.rectTransform;
                rt.anchoredPosition += sh.velocity * dt;
                rt.localRotation = Quaternion.Euler(0, 0, rt.localEulerAngles.z + sh.spin * dt);
                rt.localScale = Vector3.one * (1f + sh.zoom * t);
                sh.color = new Color(1, 1, 1, Mathf.Clamp01((Dur - t) / 0.8f));
            }
            yield return null;
        }
        UnityEngine.Object.Destroy(glassRoot.gameObject);
        UnityEngine.Object.Destroy(flash.gameObject);
        UnityEngine.Object.Destroy(tex);
    }

    static IEnumerator ShakeFor(RectTransform rt, float seconds, float amp, float shakeSeconds)
    {
        float t = 0;
        while (t < seconds)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01((shakeSeconds - t) * 3f);
            rt.anchoredPosition = t < shakeSeconds ? UnityEngine.Random.insideUnitCircle * amp * k : Vector2.zero;
            yield return null;
        }
        rt.anchoredPosition = Vector2.zero;
    }

    // 금 한 줄: 어두운 테두리 + 밝은 심 (흰 종이 위에서도 보이도록)
    static void Crack(Transform parent, Vector2 a, Vector2 b, float th)
    {
        OnaipStaff.Line(parent, a, b, th + 3f, new Color(0.1f, 0.08f, 0.12f, 0.55f));
        OnaipStaff.Line(parent, a, b, th, new Color(1f, 1f, 1f, 0.95f));
    }
}
