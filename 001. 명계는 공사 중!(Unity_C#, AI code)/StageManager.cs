using System.Collections;
using UnityEngine;

internal enum StageExit { Clear, Retry, Rebirth }

public class StageManager : MonoBehaviour
{
    private const float MaxClearWaitSeconds = 0.5f;

    [Header("참조")]
    [SerializeField] private EnemySpawner enemySpawner;
    [SerializeField] private CurrencyManager currencyManager;
    [SerializeField] private UpgradeManager upgradeManager;
    [SerializeField] private WeaponController weaponController;

    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private StageTransitionUI transitionUI;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private StageDecorations decorations;

    public event System.Action ClearedStageChanged;
    public event System.Action StageFailed;
    public event System.Action StageCleared;
    public event System.Action RebirthStageStarted;
    public event System.Action SavedStageResumed;

    // 이번 윤회에서 클리어한 스테이지 진행도
    public int ClearedStageCount { get; private set; }


    [Header("스테이지 설정")]

    // 반복해서 사용할 스테이지 구성
    [SerializeField] private StageData[] stagePatterns;
    [Tooltip("첫 챕터의 1-1에만 적용할 스테이지 구성")]
    [SerializeField] private StageData firstStageOverride;

    [SerializeField, Min(1)]
    private int currentStage = 1;

    // 적 탈출 시 차감할 시간
    [SerializeField] private float escapePenalty = 10f;

    [Tooltip("막타와 영혼 보상을 볼 수 있도록 화면을 덮기 전에 기다리는 시간")]
    [SerializeField, Min(0f)] private float transitionDelay = 0.32f;

    [Header("스테이지 성장 배율")]
    [SerializeField] private float healthGrowth = 1.1f;
    [SerializeField] private float rewardGrowth = 1.08f;

    private float remainingTime;
    private int remainingEnemyCount;

    // 스테이지 클리어 시 지급할 영혼석
    [SerializeField, Min(0)]
    private int stageClearSoulReward = 100;

    // 현재 스테이지 진행 여부
    private bool isStageRunning;
    private bool resumedFromSave;

    public int CurrentStage => currentStage;
    public int StagePatternCount => stagePatterns.Length;
    public float RemainingTime => remainingTime;
    public int RemainingEnemyCount => remainingEnemyCount;
    public bool IsStageRunning => isStageRunning;

    public float TimeLimit { get; private set; }
    public int TotalEnemyCount { get; private set; }

    private IEnumerator Start()
    {
        decorations?.Apply(currentStage);
        ClearedStageCount = currentStage - 1;
        ClearedStageChanged?.Invoke();

        yield return StartStageWithDialogue();
        if (resumedFromSave)
            SavedStageResumed?.Invoke();
    }

    private IEnumerator StartStageWithDialogue()
    {
        while (Time.timeScale == 0f)
            yield return null;
        if (dialogueManager != null)
            yield return dialogueManager.PlayStageDialogue(currentStage, StagePatternCount);

        while (Time.timeScale == 0f)
            yield return null;
        StartStage();
    }

    private void Update()
    {
        if (!isStageRunning)
            return;

        // 스테이지 제한 시간 감소
        remainingTime = Mathf.Max(
            0f, remainingTime - Time.deltaTime);

        if (remainingTime <= 0f)
            EndStage(false);
    }

    private void StartStage()
    {
        // 현재 스테이지에 맞는 패턴 선택
        int patternIndex =
            (currentStage - 1) % stagePatterns.Length;

        StageData stageData = currentStage == 1 && firstStageOverride != null
            ? firstStageOverride
            : stagePatterns[patternIndex];

        // 스테이지 진행도에 따른 적 성장 배율
        double healthMultiplier =
            System.Math.Pow(healthGrowth, currentStage - 1);

        double rewardMultiplier =
            System.Math.Pow(rewardGrowth, currentStage - 1);

        // 제한 시간 초기화
        TimeLimit = stageData.TimeLimit;
        remainingTime = TimeLimit;

        // 적 생성 및 사망 이벤트 연결
        remainingEnemyCount = enemySpawner.SpawnEnemies(
            stageData.Enemies,
            healthMultiplier,
            rewardMultiplier,
            OnEnemyDied);

        TotalEnemyCount = remainingEnemyCount;

        // 스테이지 시작 및 공격 활성화
        isStageRunning = true;
        if (playerMovement != null)
            playerMovement.SetTransitionLock(false);
        weaponController.SetCombatActive(true);

        Debug.Log($"스테이지 {currentStage} 시작");
    }

    private void OnEnemyDied(Enemy enemy)
    {
        if (!isStageRunning)
            return;

        // 재화 획득 강화가 적용된 처치 보상
        double reward = System.Math.Floor(
            enemy.SoulReward * upgradeManager.SoulMultiplier);

        currencyManager.AddSoul(reward);
        enemy.ShowSoulReward(reward);

        remainingEnemyCount--;

        // 모든 적을 처치하면 스테이지 클리어
        if (remainingEnemyCount == 0)
            EndStage(true);
    }

    public void OnEnemyEscaped(Enemy enemy)
    {
        // 스테이지가 끝났거나 이미 죽은 적은 탈출 처리하지 않음
        if (!isStageRunning || enemy.CurrentHealth <= 0)
            return;

        // 적이 탈출하면 남은 시간 차감
        remainingTime = Mathf.Max(
            0f, remainingTime - escapePenalty);

        Debug.Log($"망자 탈출! -{escapePenalty}초");

        // 남은 시간이 없으면 스테이지 실패
        if (remainingTime <= 0f)
        {
            EndStage(false);
            return;
        }

        // 탈출한 적은 기존 체력을 유지한 채 재배치
        enemySpawner.RepositionEnemy(enemy);
    }

    private void EndStage(bool cleared)
    {
        // 스테이지 종료 중복 방지
        if (!isStageRunning)
            return;

        isStageRunning = false;
        weaponController.SetCombatActive(false);

        // 스테이지 클리어 처리
        if (cleared)
        {
            ClearedStageCount = currentStage;

            currencyManager.AddSoulStones(
                stageClearSoulReward);

            AudioManager.Instance?.PlayStageClear();
            ClearedStageChanged?.Invoke();
        }

        Debug.Log(cleared
            ? $"스테이지 {currentStage} 클리어"
            : $"스테이지 {currentStage} 실패");

        StartCoroutine(TransitionStage(cleared ? StageExit.Clear : StageExit.Retry));
        if (cleared)
            StageCleared?.Invoke();
        else
            StageFailed?.Invoke();
    }

    //스테이지 초기화 하는 함수
    public void RestartFromFirstStage()
    {
        // 기존 스테이지 전환 코루틴 중단
        StopAllCoroutines();
        if (transitionUI != null)
            transitionUI.Hide();
        if (dialogueManager != null)
            dialogueManager.CancelPlayback();

        // 현재 전투 종료
        isStageRunning = false;
        weaponController.SetCombatActive(false);

        // 윤회 보상과 함께 저장될 진행도는 즉시 초기화한다.
        ClearedStageCount = 0;

        ClearedStageChanged?.Invoke();

        // 기존 스테이지 전환 로직 재사용
        StartCoroutine(TransitionStage(StageExit.Rebirth));
    }


    private IEnumerator TransitionStage(StageExit reason)
    {
        if (playerMovement != null)
            playerMovement.SetTransitionLock(true);
        while (Time.timeScale == 0f)
            yield return null;

        if (transitionUI != null)
            transitionUI.Begin(reason);

        // 투사체가 풀로 돌아가는 한 프레임도 클리어 대기 상한에 포함한다.
        double clearFadeDeadline = Time.timeAsDouble + MaxClearWaitSeconds;
        yield return null;
        bool cleared = reason == StageExit.Clear;
        float remainingEffectTime = weaponController.ClearEffectsForTransition(cleared);
        if (cleared)
        {
            double fadeAt = System.Math.Min(clearFadeDeadline,
                Time.timeAsDouble + Mathf.Max(transitionDelay, remainingEffectTime));
            while (Time.timeAsDouble < fadeAt)
                yield return null;
        }
        else if (reason == StageExit.Retry)
        {
            yield return new WaitForSeconds(transitionDelay);
        }

        if (transitionUI != null)
            yield return transitionUI.Cover();

        // 완전히 가려진 시점에 월드 상태를 교체한다.
        if (cleared)
            weaponController.ClearEffects();
        enemySpawner.ClearEnemies();
        remainingEnemyCount = 0;
        remainingTime = TimeLimit = 0f;
        if (playerMovement != null)
            playerMovement.ReturnToStageStart();
        if (cleared)
            currentStage++;
        else if (reason == StageExit.Rebirth)
            currentStage = 1;

        decorations?.Apply(currentStage);
        if (transitionUI != null)
            yield return transitionUI.Reveal();

        yield return StartStageWithDialogue();
        if (reason == StageExit.Rebirth)
            RebirthStageStarted?.Invoke();
    }

    public void RestoreProgress(int clearedStages)
    {
        // 마지막으로 클리어한 스테이지의 다음부터 시작
        ClearedStageCount = clearedStages;
        currentStage = clearedStages + 1;
        resumedFromSave = clearedStages > 0;
    }
}
