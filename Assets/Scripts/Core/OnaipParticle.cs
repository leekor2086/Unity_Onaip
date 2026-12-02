using UnityEngine;
using UnityEngine.UI;

// UI 위에서 움직이다 서서히 사라지는 조각 (반짝임, 떠오르는 음표)
public class OnaipParticle : MonoBehaviour
{
    public Vector2 velocity;
    public float life = 1f;
    public float drag = 0f;
    public float gravity = 0f;
    public float spin = 0f;
    public float sway = 0f;      // 좌우로 흔들리는 폭
    public bool shrink = true;

    RectTransform rt;
    Graphic g;
    float age, startAlpha, seed;
    Vector3 startScale;

    void Start()
    {
        rt = (RectTransform)transform;
        g = GetComponent<Graphic>();
        startAlpha = g ? g.color.a : 1f;
        startScale = rt.localScale;
        seed = Random.value * 10f;
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / life);
        velocity *= Mathf.Max(0f, 1f - drag * Time.deltaTime);
        velocity.y -= gravity * Time.deltaTime;
        Vector2 swayOff = sway > 0f ? new Vector2(Mathf.Sin((age + seed) * 4f) * sway * Time.deltaTime * 4f, 0) : Vector2.zero;
        rt.anchoredPosition += velocity * Time.deltaTime + swayOff;
        if (spin != 0f) rt.localRotation = Quaternion.Euler(0, 0, rt.localEulerAngles.z + spin * Time.deltaTime);
        if (g) { var c = g.color; c.a = startAlpha * (1f - k * k); g.color = c; }
        if (shrink) rt.localScale = startScale * Mathf.Lerp(1f, 0.4f, k);
        if (age >= life) Destroy(gameObject);
    }
}
