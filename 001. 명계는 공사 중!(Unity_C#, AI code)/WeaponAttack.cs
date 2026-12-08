using UnityEngine;

public abstract class WeaponAttack : MonoBehaviour
{
    protected WeaponData Data { get; private set; }
    protected UpgradeManager Upgrades { get; private set; }

    protected AutoBattle LockOn { get; private set; }

    // 일반 강화가 적용된 공격력
    protected double Damage =>
        Data.Damage * Upgrades.DamageMultiplier;

    // 일반 강화가 적용된 공격 주기
    protected float AttackInterval =>
        Data.AttackInterval / Upgrades.AttackSpeedMultiplier;

    public void Initialize(
     WeaponData data,
     UpgradeManager upgrades)
    {
        Data = data;
        Upgrades = upgrades;

        // 플레이어의 공통 락온 참조
        LockOn = GetComponentInParent<AutoBattle>();
    }

    // 스테이지 종료 및 장착 해제 시 남은 공격 효과 정리
    public abstract void ClearEffects();
}