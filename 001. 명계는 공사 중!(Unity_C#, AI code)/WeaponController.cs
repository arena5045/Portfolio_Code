using UnityEngine;

public class WeaponController : MonoBehaviour
{
    [SerializeField] private WeaponInventory inventory;
    [SerializeField] private UpgradeManager upgradeManager;

    // 슬롯별 장착 권능 정보
    private readonly WeaponInstance[] equippedWeapons =
        new WeaponInstance[WeaponInventory.SlotCount];

    // 슬롯별 실제 공격 오브젝트
    private readonly WeaponAttack[] attacks =
        new WeaponAttack[WeaponInventory.SlotCount];

    private bool combatActive;

    private void Start()
    {
        inventory.Changed += RefreshEquipment;

        // 최초 장착 권능 생성
        RefreshEquipment();
    }

    private void RefreshEquipment()
    {
        for (int i = 0; i < attacks.Length; i++)
        {
            WeaponInstance weapon = inventory.GetEquipped(i);

            // 변경되지 않은 슬롯은 유지
            if (equippedWeapons[i] == weapon)
                continue;

            // 기존 공격 오브젝트 제거
            if (attacks[i] != null)
            {
                attacks[i].gameObject.SetActive(false);
                attacks[i].ClearEffects();

                Destroy(attacks[i].gameObject);
                attacks[i] = null;
            }

            equippedWeapons[i] = weapon;

            if (weapon == null)
                continue;

            // 새 권능의 공격 프리팹 생성
            WeaponAttack attack = Instantiate(
                weapon.Data.AttackPrefab,
                transform,
                false);

            attack.Initialize(
                weapon.Data,
                upgradeManager);

            attacks[i] = attack;

            // 현재 전투 상태에 맞게 활성화
            attack.gameObject.SetActive(combatActive);
        }
    }

    public void SetCombatActive(bool active)
    {
        combatActive = active;

        // 장착된 모든 권능의 공격 시작 또는 중지
        foreach (WeaponAttack attack in attacks)
        {
            if (attack != null)
                attack.gameObject.SetActive(active);
        }
    }

    public void ClearEffects()
    {
        ClearEffectsForTransition(false);
    }

    internal float ClearEffectsForTransition(bool finishMagicEffects)
    {
        float remainingTime = 0f;
        foreach (WeaponAttack attack in attacks)
        {
            if (attack == null)
                continue;

            if (finishMagicEffects && attack is MagicAttack magic)
                remainingTime = Mathf.Max(remainingTime, magic.RemainingEffectTime);
            else
                attack.ClearEffects();
        }
        return remainingTime;
    }

    private void OnDestroy()
    {
        if (inventory != null)
            inventory.Changed -= RefreshEquipment;
    }
}
