using DG.Tweening;
using UnityEngine;

public class SlashAttack : WeaponAttack
{
    [Header("공격 설정")]
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float attackRange = 3f;

    [Header("투사체")]
    [SerializeField] private ProjectilePool poolPrefab;

    private ProjectilePool projectilePool;

    [Header("무기 연출")]
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private float swingAngle = 120f;
    [SerializeField] private float swingDuration = 0.2f;

    private float attackTimer;
    private Vector2 lastAimDirection = Vector2.right;

    private Sequence swingSequence;
    private Quaternion idleRotation;

    private void Awake()
    {
        // 평소 무기의 회전값 저장
        idleRotation = weaponPivot.localRotation;

        weaponPivot.gameObject.SetActive(false);

        // 투사체가 플레이어를 따라 움직이지 않도록
        // 월드에 독립적인 풀 생성
        projectilePool = Instantiate(
            poolPrefab, Vector3.zero, Quaternion.identity);
    }

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        attackTimer -= Time.deltaTime;

        // 쿨타임이 남았거나 공격 중이면 대기
        if (attackTimer > 0f ||
            (swingSequence != null && swingSequence.IsActive()))
            return;

        Enemy target = FindNearestEnemy();

        if (target == null)
            return;

        // 권능별 공격 주기 적용
        attackTimer = AttackInterval;

        Attack(target);
    }

    private void Attack(Enemy target)
    {
        // 공격 시작 시 발사 방향 결정
        Vector2 aim =
            target.AimPoint - (Vector2)firePoint.position;

        if (aim.sqrMagnitude > 0.0001f)
            lastAimDirection = aim.normalized;

        Vector2 fireDirection = lastAimDirection;

        float angle = Mathf.Atan2(
            fireDirection.y,
            fireDirection.x) * Mathf.Rad2Deg;

        float halfAngle = swingAngle * 0.5f;

        // 공격속도에 따라 무기 연출도 빨라짐
        float halfDuration = swingDuration * 0.5f /
            Upgrades.AttackSpeedMultiplier;

        weaponPivot.rotation =
            Quaternion.Euler(0f, 0f, angle + halfAngle);

        weaponPivot.gameObject.SetActive(true);

        swingSequence = DOTween.Sequence();

        // 공격 방향까지 무기 회전
        swingSequence.Append(
            weaponPivot.DORotate(
                new Vector3(0f, 0f, angle),
                halfDuration).SetEase(Ease.Linear));

        // 무기를 휘두르는 도중 참격 발사
        swingSequence.AppendCallback(
            () => FireProjectile(fireDirection));

        // 남은 각도만큼 회전
        swingSequence.Append(
            weaponPivot.DORotate(
                new Vector3(0f, 0f, angle - halfAngle),
                halfDuration).SetEase(Ease.OutQuad));

        // 공격 종료 후 무기 숨김
        swingSequence.OnComplete(() =>
        {
            weaponPivot.gameObject.SetActive(false);
            weaponPivot.localRotation = idleRotation;
        });
    }

    private void FireProjectile(Vector2 direction)
    {
        // 강화가 적용된 권능 공격력 전달
        projectilePool.Fire(
            firePoint.position,
            direction,
            Damage);
        AudioManager.Instance?.PlaySlash();
    }

    private Enemy FindNearestEnemy()
    {
        // 공격 범위 내의 적 탐색
        Collider2D[] hits = Physics2D.OverlapCircleAll(
            transform.position,
            attackRange,
            enemyLayer);

        Enemy lockedTarget =
            LockOn != null ? LockOn.GetTarget() : null;

        Enemy nearestEnemy = null;
        float nearestDistance = float.MaxValue;

        foreach (Collider2D hit in hits)
        {
            Enemy enemy = hit.GetComponent<Enemy>();

            if (enemy == null || enemy.CurrentHealth <= 0)
                continue;

            // 락온 대상이 범위 안에 있다면 우선 공격
            if (enemy == lockedTarget)
                return enemy;

            float distance = ((Vector2)(
                enemy.transform.position - transform.position
                )).sqrMagnitude;

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestEnemy = enemy;
            }
        }

        return nearestEnemy;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(
            transform.position, attackRange);
    }

    private void OnDisable()
    {
        // 진행 중인 공격 및 쿨타임 초기화
        swingSequence?.Kill();
        swingSequence = null;
        attackTimer = 0f;

        if (weaponPivot != null)
        {
            weaponPivot.gameObject.SetActive(false);
            weaponPivot.localRotation = idleRotation;
        }
    }

    public override void ClearEffects()
    {
        // 발사된 참격 일괄 반환
        if (projectilePool != null)
            projectilePool.ReturnAll();
    }

    private void OnDestroy()
    {
        // 권능이 제거되면 전용 풀도 제거
        if (projectilePool != null)
            Destroy(projectilePool.gameObject);
    }
}
