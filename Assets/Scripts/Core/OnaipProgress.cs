using UnityEngine;

// 악장 진행 상황. 열린 악장은 PlayerPrefs에 저장된다.
public static class OnaipProgress
{
    const string UnlockedKey = "onaip_unlocked";

    // 열린 악장 수 (1 = 1악장만)
    public static int Unlocked => PlayerPrefs.GetInt(UnlockedKey, 1);

    // 이번에 새로 열린 악장 (악장 선택 화면에서 한 번 알려 주고 0으로)
    public static int JustUnlocked;

    // 본 게임(Main)에서 연주할 악장 (악장 선택 화면에서 정함)
    public static int CurrentMovement = 1;

    // Story 씬이 어떤 컷씬을 틀지: 0 = 오프닝, 1·2·3 = 그 악장을 마친 뒤, 4 = 엔딩
    public static int StoryPart;

    // 시연 영상용 디버그 모드 (악장 선택에서 Ctrl+R). 기믹이 저절로 일어나지 않고 숫자 키로만 일어난다.
    public static bool DebugMode;

    public static void Unlock(int movement)
    {
        if (movement <= Unlocked) return;
        PlayerPrefs.SetInt(UnlockedKey, movement);
        PlayerPrefs.Save();
        JustUnlocked = movement;
    }

    // 테스트용: 진행 상황 초기화
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(UnlockedKey);
        PlayerPrefs.Save();
        JustUnlocked = 0;
        CurrentMovement = 1;
        StoryPart = 0;
    }
}
