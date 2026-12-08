using System.Collections.Generic;
using UnityEngine;

public class MagicAttack : WeaponAttack
{
    [Header("공격 설정")]
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField] private float attackRange = 4f;
    [SerializeField] private float explosionRadius = 1.5f;

    [Header("마법 연출")]
    [SerializeField] private GameObject effectPrefab;
    [SerializeField] private float effectLifetime = 0.5f;

    private float attackTimer;
    private float lastEffectEndTime;

    internal float RemainingEffectTime => Mathf.Max(0f, lastEffectEndTime - Time.time);

    // 현재 생성된 마법 이펙트
    private readonly List<GameObject> activeEffects = new();

    private void Update()
    {
        if (Time.timeScale == 0f) return;
        attackTimer -= Time.deltaTime;

        if (attackTimer > 0f)
            return;

        // 공격할 대상 탐색
        Enemy target = FindNearestEnemy();

        if (target == null)
            return;

        attackTimer = AttackInterval;

        CastMagic(target.AimPoint);
    }

    private void CastMagic(Vector2 position)
    {
        // 대상 위치에 마법 이펙트 생성
        SpawnEffect(position);
        AudioManager.Instance?.PlayMagic();

        // 폭발 범위에 있는 적 탐색
        Collider2D[] hits = Physics2D.OverlapCircleAll(
            position,
            explosionRadius,
            enemyLayer);

        double damage = Damage;

        foreach (Collider2D hit in hits)
        {
            // 스테이지가 종료되면 공격 중단
            if (!isActiveAndEnabled)
                break;

            Enemy enemy = hit.GetComponent<Enemy>();

            if (enemy == null || enemy.CurrentHealth <= 0)
                continue;

            enemy.TakeDamage(damage);
        }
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

    private void SpawnEffect(Vector2 position)
    {
        // 이미 제거된 이펙트 참조 정리
        activeEffects.RemoveAll(effect => effect == null);

        if (effectPrefab == null)
            return;

        // 플레이어와 독립된 월드 위치에 생성
        GameObject effect = Instantiate(
            effectPrefab,
            position,
            Quaternion.identity);

        activeEffects.Add(effect);
        lastEffectEndTime = Time.time + effectLifetime;
        Destroy(effect, effectLifetime);
    }

    private void OnDisable()
    {
        // 공격 주기 초기화
        attackTimer = 0f;
    }

    public override void ClearEffects()
    {
        // 스테이지 종료 및 장착 해제 시 이펙트 제거
        foreach (GameObject effect in activeEffects)
        {
            if (effect != null)
            {
                effect.SetActive(false);
                Destroy(effect);
            }
        }

        activeEffects.Clear();
        lastEffectEndTime = 0f;
    }

    private void OnDestroy()
    {
        ClearEffects();
    }

    private void OnDrawGizmosSelected()
    {
        // 마법의 적 탐색 범위 표시
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(
            transform.position, attackRange);
    }
}
