using System.Collections.Generic;
using UnityEngine;

public class OrbitAttack : WeaponAttack
{
    [Header("공전 설정")]
    [SerializeField] private Transform rotationPivot;

    // 공전하는 회전체 목록
    [SerializeField] private Transform[] orbs;

    [Header("피해 판정")]
    [SerializeField] private LayerMask enemyLayer;
    [SerializeField, Min(0.01f)] private float hitRadius = 0.35f;

    // 동일 적에게 다시 피해를 줄 수 있는 최소 간격
    [SerializeField, Min(0.01f)]
    private float minHitInterval = 0.2f;

    private ContactFilter2D hitFilter;
    private Quaternion initialRotation;

    // 모든 회전체가 검사 결과 리스트를 재사용
    private readonly List<Collider2D> hits = new(16);

    // 회전체마다 독립적인 피격 시간 기록
    private Dictionary<Enemy, float>[] lastHitTimes;

    private void Awake()
    {
        initialRotation = rotationPivot.localRotation;

        // 적 레이어 검사 및 Trigger 포함
        hitFilter.SetLayerMask(enemyLayer);
        hitFilter.useTriggers = true;

        // 회전체 개수만큼 피격 기록 생성
        lastHitTimes = new Dictionary<Enemy, float>[orbs.Length];

        for (int i = 0; i < orbs.Length; i++)
        {
            // 귀화의 머리는 그림 아래쪽, 꼬리는 위쪽이다. 머리를 반시계 공전의 접선에 맞춘다.
            Vector3 offset = orbs[i].localPosition;
            float radialAngle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            orbs[i].localRotation = Quaternion.Euler(0f, 0f, radialAngle + 180f);
            lastHitTimes[i] = new Dictionary<Enemy, float>();
        }
    }

    private void FixedUpdate()
    {
        // 모든 회전체를 함께 회전
        float rotationSpeed = 360f / AttackInterval;

        rotationPivot.Rotate(
            0f, 0f,
            rotationSpeed * Time.fixedDeltaTime);

        // 각 회전체의 피해 판정 실행
        for (int i = 0; i < orbs.Length; i++)
        {
            if (!isActiveAndEnabled)
                break;

            CheckHit(i);
        }
    }

    private void CheckHit(int orbIndex)
    {
        // 해당 회전체의 위치에서 적 탐색
        Physics2D.OverlapCircle(
            orbs[orbIndex].position,
            hitRadius,
            hitFilter,
            hits);

        float currentTime = Time.fixedTime;

        // 해당 회전체의 피격 기록 가져오기
        Dictionary<Enemy, float> hitTimes =
            lastHitTimes[orbIndex];

        for (int i = 0; i < hits.Count; i++)
        {
            // 스테이지가 종료되면 공격 중단
            if (!isActiveAndEnabled)
                break;

            Enemy enemy = hits[i].GetComponent<Enemy>();

            if (enemy == null || enemy.CurrentHealth <= 0)
                continue;

            // 동일 회전체의 중복 피해 방지
            if (hitTimes.TryGetValue(enemy, out float lastHit))
            {
                if (currentTime - lastHit < minHitInterval)
                    continue;
            }

            // 피격 시간 기록 및 피해 적용
            hitTimes[enemy] = currentTime;

            enemy.TakeDamage(Damage);
        }
    }

    private void OnDisable()
    {
        // 회전 상태 초기화
        rotationPivot.localRotation = initialRotation;

        ClearEffects();
    }

    public override void ClearEffects()
    {
        // 모든 회전체의 피격 기록 초기화
        if (lastHitTimes != null)
        {
            foreach (var hitTimes in lastHitTimes)
                hitTimes.Clear();
        }

        hits.Clear();
    }

    private void OnDrawGizmosSelected()
    {
        if (orbs == null)
            return;

        // 각 회전체의 피해 범위 표시
        Gizmos.color = Color.green;

        foreach (Transform orb in orbs)
        {
            if (orb != null)
                Gizmos.DrawWireSphere(orb.position, hitRadius);
        }
    }
}
