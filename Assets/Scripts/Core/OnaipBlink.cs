using UnityEngine;
using UnityEngine.UI;

// 글자를 천천히 깜빡이게 한다 ("클릭해서 시작" 등)
public class OnaipBlink : MonoBehaviour
{
    public float speed = 3f;
    Graphic g;
    float baseAlpha;

    void Start() { g = GetComponent<Graphic>(); baseAlpha = g ? g.color.a : 1f; }

    void Update()
    {
        if (!g) return;
        var c = g.color;
        c.a = baseAlpha * (0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed)));
        g.color = c;
    }
}
