using UnityEngine;

public class RebirthManager : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private StageManager stageManager;
    [SerializeField] private CurrencyManager currencyManager;
    [SerializeField] private UpgradeManager upgradeManager;

    [Header("윤회 설정")]

    // 윤회에 필요한 최소 클리어 진행도
    [SerializeField, Min(1)]
    private int requiredClearedStages = 20;

    // 윤회석 1개당 필요한 스테이지 수
    [SerializeField, Min(1)]
    private int stagesPerStone = 5;

    public int RequiredClearedStages =>
        requiredClearedStages;

    public int ClearedStageCount =>
        stageManager.ClearedStageCount;

    // 현재 윤회 가능 여부
    public bool CanRebirth =>
        ClearedStageCount >= requiredClearedStages;

    // 현재 윤회 시 획득할 보상
    public int Reward =>
        CanRebirth
            ? Mathf.Max(1, ClearedStageCount / stagesPerStone)
            : 0;

    public bool TryRebirth()
    {
        // 윤회 조건 확인
        if (!CanRebirth)
            return false;

        // 진행도 초기화 전에 보상 계산
        int reward = Reward;

        // 기존 전투 종료 및 스테이지 초기화
        stageManager.RestartFromFirstStage();

        // 일반 재화 및 강화 초기화
        currencyManager.ResetSoul();
        upgradeManager.ResetUpgrades();

        // 윤회 보상 지급
        currencyManager.AddRebirthStones(reward);
        AudioManager.Instance?.PlayRebirth();

        Debug.Log($"윤회 완료! 윤회석 {reward}개 획득");

        return true;
    }

    [ContextMenu("Test Rebirth")]
    public void Rebirth()
    {
        if (!Application.isPlaying)
            return;

        if (!TryRebirth())
        {
            Debug.Log("윤회 조건을 충족하지 않았습니다.");
        }
    }
}
