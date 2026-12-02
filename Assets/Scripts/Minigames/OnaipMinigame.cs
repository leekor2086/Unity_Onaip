using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

// 메인 씬과 미니게임 씬을 잇는 통로. 메인 씬 없이 미니게임 씬만 실행해도 테스트할 수 있다.
public static class OnaipMinigameBridge
{
    public static System.Action<bool> OnResult;
    public static bool Hosted => OnResult != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { OnResult = null; }
}

// 미니게임 공통: 창 UI, 제한 시간, 성공/실패 처리
public abstract class OnaipMinigame : MonoBehaviour
{
    protected RectTransform area;
    protected OnaipSynth synth;
    protected bool done;

    float timeLeft;
    Image timerFill;
    Text banner;

    protected abstract string Title { get; }
    protected abstract string Instruction { get; }
    protected virtual float TimeLimit => 5f;
    protected virtual Color Accent => new Color(0.3f, 0.5f, 0.9f);
    protected abstract void Build();
    protected virtual void Tick(float dt) { }
    protected virtual void OnTimeout() => Fail("시간 초과!");

    void Awake()
    {
        // 메인 씬 위에 겹쳐 불렸을 때는 이 씬의 카메라·리스너·조명을 끈다
        if (!OnaipMinigameBridge.Hosted) return;
        foreach (var go in gameObject.scene.GetRootGameObjects())
        {
            foreach (var cam in go.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
            foreach (var al in go.GetComponentsInChildren<AudioListener>(true)) al.enabled = false;
            foreach (var b in go.GetComponentsInChildren<Behaviour>(true))
                if (b.GetType().Name == "Light2D") b.enabled = false;
        }
    }

    void Start()
    {
        OnaipUI.EnsureEventSystem();
        synth = OnaipSynth.I;
        var canvas = OnaipUI.MakeCanvas("MinigameCanvas", 100, transform);
        OnaipUI.Img(canvas.transform, "Dim", OnaipUI.White, new Color(0.03f, 0.02f, 0.05f, 0.72f), Vector2.zero, new Vector2(4000, 4000), true);
        OnaipUI.Img(canvas.transform, "AccentGlow", OnaipUI.Glow, new Color(Accent.r, Accent.g, Accent.b, 0.45f), Vector2.zero, new Vector2(1900, 1300));
        OnaipUI.Img(canvas.transform, "Shadow", OnaipUI.Rounded, new Color(0, 0, 0, 0.5f), new Vector2(14, -18), new Vector2(1184, 784));
        var frame = OnaipUI.Img(canvas.transform, "Frame", OnaipUI.Rounded, Accent, Vector2.zero, new Vector2(1184, 784));
        OnaipPop.Play(frame.transform, 0.35f, 0.7f);
        var win = OnaipUI.Img(frame.transform, "Window", OnaipUI.Rounded, OnaipUI.Paper, Vector2.zero, new Vector2(1164, 764));
        OnaipUI.Img(win.transform, "TitleBand", OnaipUI.Rounded, Accent, new Vector2(0, 322), new Vector2(520, 84));
        OnaipUI.Shadowed(OnaipUI.Label(win.transform, Title, 56, Color.white, new Vector2(0, 322), new Vector2(1100, 80)), 3f, 0.35f);
        OnaipUI.Label(win.transform, Instruction, 27, OnaipUI.Soft, new Vector2(0, 262), new Vector2(1120, 50));
        OnaipUI.Bar(win.transform, new Vector2(0, -345), new Vector2(1000, 24), new Color(0, 0, 0, 0.1f), Accent, out timerFill);
        timerFill.fillAmount = 1f;
        area = OnaipUI.Node("Area", win.transform, new Vector2(0, -30), new Vector2(1060, 520));
        timeLeft = TimeLimit;
        Build();
        banner = OnaipUI.Shadowed(OnaipUI.Label(win.transform, "", 100, OnaipUI.Good, new Vector2(0, -30), new Vector2(1100, 180)), 5f, 0.5f);
        var outline = banner.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.white;
        outline.effectDistance = new Vector2(4, -4);
    }

    void Update()
    {
        if (done || area == null) return;
        float dt = Time.deltaTime;
        timeLeft -= dt;
        timerFill.fillAmount = Mathf.Clamp01(timeLeft / TimeLimit);
        Tick(dt);
        if (!done && timeLeft <= 0f) OnTimeout();
    }

    protected void Succeed()
    {
        if (done) return;
        done = true;
        banner.color = OnaipUI.Good;
        banner.text = "해결!";
        OnaipPop.Play(banner.transform, 0.4f, 0.3f);
        OnaipUI.Burst(banner.transform.parent, banner.rectTransform.anchoredPosition, new Color(1f, 0.85f, 0.3f), 30, 900f, 40f);
        synth.PlaySuccess();
        StartCoroutine(Finish(true));
    }

    protected void Fail(string why)
    {
        if (done) return;
        done = true;
        banner.color = OnaipUI.Danger;
        banner.text = why + "\n<size=40>한 번 더!</size>";
        OnaipPop.Play(banner.transform, 0.35f, 0.5f);
        synth.PlayNow(synth.FailSfx, 0.9f);
        StartCoroutine(Finish(false));
    }

    IEnumerator Finish(bool ok)
    {
        yield return new WaitForSeconds(0.9f);
        if (OnaipMinigameBridge.Hosted) OnaipMinigameBridge.OnResult(ok);
        else SceneManager.LoadScene(gameObject.scene.name);
    }

    // 미니게임 영역 좌표에서 반짝임 튀기기
    protected void Burst(Vector2 areaPos, Color c, int count = 12) => OnaipUI.Burst(area, areaPos, c, count, 520f, 26f);

    protected static bool SpacePressed() => Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;

    // 영역 전체를 덮는 투명 클릭 판
    protected OnaipClickable FullAreaClick()
    {
        var pad = OnaipUI.Img(area, "TapPad", OnaipUI.White, new Color(0, 0, 0, 0f), Vector2.zero, area.sizeDelta, true);
        pad.transform.SetAsFirstSibling();
        return OnaipUI.Click(pad);
    }
}
