using UnityEngine;

// 게임 설정 (지금은 음량만). PlayerPrefs에 저장되고, 게임이 켜질 때 자동으로 적용된다.
public static class OnaipSettings
{
    const string VolumeKey = "onaip_volume";

    // 오디오 스레드(OnaipSynth)가 읽는 현재 음량. PlayerPrefs는 메인 스레드에서만 읽을 수 있어 따로 둔다.
    public static volatile float Current = 0.8f;

    public static float Volume
    {
        get => PlayerPrefs.GetFloat(VolumeKey, 0.8f);
        set
        {
            float v = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(VolumeKey, v);
            PlayerPrefs.Save();
            Current = v;                 // 코드로 합성하는 피아노·배경음악
            AudioListener.volume = v;    // 효과음 파일 (대사 소리 등)
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
        Current = Volume;
        AudioListener.volume = Current;
    }
}
