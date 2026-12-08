using UnityEngine;

public class AutoBattle : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private EnemySpawner enemySpawner;
    [SerializeField] private StageManager stageManager;
    [SerializeField] private SpriteRenderer targetMarker;

    [Header("자동전투 설정")]
    [SerializeField] private float stopDistance = 1f;
    [SerializeField] private float distanceTolerance = 0.1f;

    [Header("타겟 우선순위")]
    [SerializeField, Min(0f)]
    private float priorityWidth = 2f;

    [Header("위험 구역")]
    [SerializeField] private BoxCollider2D dangerZone;

    // 긴급 타겟 강제 고정 여부
    private bool isDangerLocked;

    // 락온 마크 연출
    private const float MarkerSettleSeconds = 0.14f;
    private float targetAcquiredAt;
    private Vector2 markerRestSize;

    private Enemy target;
    private PlayerMovement movement;
    private int lastManualSearchFrame = -1;

    private bool HasManualInput => movement != null && movement.HasManualInput;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        targetMarker.enabled = false;
    }

    // 현재 락온 대상 반환
    public Enemy GetTarget()
    {
        if (!isActiveAndEnabled ||
            !stageManager.IsStageRunning)
        {
            ClearTarget();
            return null;
        }

        if (Time.timeScale == 0f)
            return null;

        if (HasManualInput)
        {
            isDangerLocked = false;
            // 빈 결과도 한 프레임 동안 유지한다. 이미 골랐던 적이 죽으면 즉시 다시 찾는다.
            if (lastManualSearchFrame != Time.frameCount ||
                (!ReferenceEquals(target, null) && !IsValidTarget(target)))
            {
                SetTarget(FindClosestEnemy());
                lastManualSearchFrame = Time.frameCount;
            }
            return target;
        }

        bool releasedJoystick = lastManualSearchFrame >= 0;
        lastManualSearchFrame = -1;

        // 강제 락온된 적이 아직 유효하면 그대로 유지
        if (isDangerLocked && IsInDangerZone(target))
            return target;

        // 강제 락온 대상이 사라졌거나
        // 기존 타겟이 유효하지 않은 경우
        if (releasedJoystick || isDangerLocked || !IsValidTarget(target))
        {
            // 위험 구역부터 탐색
            Enemy dangerEnemy = FindDangerEnemy();

            if (dangerEnemy != null)
            {
                SetTarget(dangerEnemy);
                isDangerLocked = true;
            }
            else
            {
                // 위험 구역에 적이 없다면 일반 탐색
                SetTarget(FindNearestEnemy());
                isDangerLocked = false;
            }
        }

        return target;
    }

    private void SetTarget(Enemy enemy)
    {
        if (ReferenceEquals(target, enemy))
            return;

        target = enemy;

        if (target == null ||
            targetMarker == null ||
            targetMarker.sprite == null)
            return;

        float pixel =
            1f / targetMarker.sprite.pixelsPerUnit;

        markerRestSize =
            (Vector2)target.AimBounds.size +
            Vector2.one * (8f * pixel);

        targetAcquiredAt = Time.time;
    }

    // 자동 이동량 계산
    public Vector2 GetMoveDelta(float maxStep)
    {
        Enemy enemy = GetTarget();

        if (enemy == null)
            return Vector2.zero;

        Vector2 offset =
            enemy.AimPoint - (Vector2)transform.position;

        float distance = offset.magnitude;

        if (Mathf.Abs(distance - stopDistance)
            <= distanceTolerance)
            return Vector2.zero;

        Vector2 direction = distance > 0.0001f
            ? offset / distance
            : Vector2.left;

        // 멀면 접근하고 가까우면 후퇴
        float step = Mathf.Clamp(
            distance - stopDistance,
            -maxStep,
            maxStep);

        return direction * step;
    }

    private Enemy FindNearestEnemy()
    {
        float leftmostX = float.MaxValue;

        // 가장 왼쪽에 있는 망자의 X좌표 탐색
        foreach (Transform child in enemySpawner.transform)
        {
            if (!child.TryGetComponent(out Enemy enemy) ||
                !IsValidTarget(enemy))
                continue;

            leftmostX = Mathf.Min(
                leftmostX, enemy.AimPoint.x);
        }

        return FindClosestEnemy(leftmostX + priorityWidth);
    }

    private Enemy FindClosestEnemy(float maxX = float.PositiveInfinity)
    {
        Transform enemies = enemySpawner.transform;
        Vector2 position = transform.position;
        Enemy nearest = null;
        float nearestDistance = float.MaxValue;

        for (int i = 0; i < enemies.childCount; i++)
        {
            if (!enemies.GetChild(i).TryGetComponent(out Enemy enemy) ||
                !IsValidTarget(enemy))
                continue;

            Vector2 aim = enemy.AimPoint;
            if (aim.x > maxX)
                continue;

            float distance = (aim - position).sqrMagnitude;

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = enemy;
            }
        }

        return nearest;
    }

    private bool IsValidTarget(Enemy enemy)
    {
        return enemy != null &&
               enemy.isActiveAndEnabled &&
               enemy.CurrentHealth > 0;
    }
    private bool IsInDangerZone(Enemy enemy)
    {
        return IsValidTarget(enemy) &&
               dangerZone != null &&
               dangerZone.bounds.Intersects(enemy.AimBounds);
    }

    public void TryDangerLock(Enemy enemy)
    {
        // 손을 뗀 직후에는 다음 GetTarget에서 위험존 전체를 비교한다.
        if (HasManualInput || lastManualSearchFrame >= 0 || !isActiveAndEnabled ||
            !stageManager.IsStageRunning ||
            !IsInDangerZone(enemy))
            return;

        // 이미 유효한 긴급 타겟이 있다면 유지
        if (isDangerLocked && IsInDangerZone(target))
            return;

        SetTarget(enemy);
        isDangerLocked = true;
    }

    private Enemy FindDangerEnemy()
    {
        Enemy nearest = null;
        float leftmostX = float.MaxValue;

        foreach (Transform child in enemySpawner.transform)
        {
            if (!child.TryGetComponent(out Enemy enemy) ||
                !IsInDangerZone(enemy))
                continue;

            float x = enemy.AimBounds.min.x;

            if (x < leftmostX)
            {
                leftmostX = x;
                nearest = enemy;
            }
        }

        return nearest;
    }


    private void LateUpdate()
    {
        Enemy enemy = GetTarget();

        if (targetMarker == null)
            return;

        targetMarker.enabled =
            enemy != null && targetMarker.sprite != null;

        if (!targetMarker.enabled)
            return;

        // 타겟 중앙에 마크 표시
        targetMarker.transform.position = enemy.AimPoint;

        // 락온 직후 마크가 좁아지는 연출
        float progress =
            (Time.time - targetAcquiredAt) / MarkerSettleSeconds;

        int extraPixels = Mathf.RoundToInt(
            Mathf.SmoothStep(3f, 0f, progress));

        targetMarker.size =
            markerRestSize +
            Vector2.one *
            (2f * extraPixels / targetMarker.sprite.pixelsPerUnit);
    }

    public void ClearTarget()
    {
        target = null;
        lastManualSearchFrame = -1;
        isDangerLocked = false;

        if (targetMarker != null)
            targetMarker.enabled = false;
    }

    private void OnDisable()
    {
        ClearTarget();
    }

}
