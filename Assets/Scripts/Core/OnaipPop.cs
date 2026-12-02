using UnityEngine;

// 튀어나오듯 등장하는 효과 (작게 시작 → 살짝 커졌다가 → 제자리)
public class OnaipPop : MonoBehaviour
{
    public float duration = 0.35f;
    public float from = 0.6f;
    float t;
    Vector3 target;

    public static void Play(Transform tr, float duration = 0.35f, float from = 0.6f)
    {
        var p = tr.GetComponent<OnaipPop>();
        if (p == null) { p = tr.gameObject.AddComponent<OnaipPop>(); p.target = tr.localScale; }
        p.duration = duration;
        p.from = from;
        p.t = 0f;
        p.enabled = true;
        tr.localScale = p.target * from;
    }

    void Awake() { target = transform.localScale; }

    void Update()
    {
        t += Time.deltaTime / duration;
        float k = Mathf.Clamp01(t);
        // EaseOutBack
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float e = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
        transform.localScale = target * Mathf.LerpUnclamped(from, 1f, e);
        if (k >= 1f) { transform.localScale = target; enabled = false; }
    }
}
