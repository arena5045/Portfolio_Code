using System;
using System.Collections.Generic;
using UnityEngine;

internal enum WeaponActionResult
{
    Success, InventoryFull, NotEnoughSoulStones, NoCandidate, InvalidPair, EquippedMaterial, MaxGrade
}

public class WeaponInventory : MonoBehaviour
{
    public const int SlotCount = 3;

    [SerializeField] private WeaponData startingWeapon;
    [SerializeField, Min(1)] private int capacity = 24;

    // 보유 권능을 저장하는 고정 슬롯
    private WeaponInstance[] weapons;

    // 현재 장착한 권능
    private readonly WeaponInstance[] equipped =
        new WeaponInstance[SlotCount];

    public IReadOnlyList<WeaponInstance> Weapons => weapons;
    public int Capacity => capacity;

    // 실제 보유 권능 수
    public int OwnedCount
    {
        get
        {
            int count = 0;

            foreach (WeaponInstance weapon in weapons)
            {
                if (weapon != null)
                    count++;
            }

            return count;
        }
    }

    [Header("권능 소환")]
    [SerializeField] private CurrencyManager currencyManager;

    [SerializeField] private WeaponData[] weaponPool;

    [SerializeField, Min(1)] private int summonCost = 100;

    public int SummonCost => summonCost;

    public event Action Changed;

    // 새로운 권능 획득 이벤트
    public event Action WeaponAcquired;

    private void Awake()
    {
        // 인벤토리 슬롯 생성
        weapons = new WeaponInstance[capacity];

        // 최초 권능 지급 및 장착
        WeaponInstance weapon =
            new WeaponInstance(startingWeapon);

        weapons[0] = weapon;
        equipped[0] = weapon;
    }

    public WeaponInstance GetEquipped(int slot)
    {
        return equipped[slot];
    }

    public bool IsEquipped(WeaponInstance weapon)
    {
        return weapon != null &&
            Array.IndexOf(equipped, weapon) >= 0;
    }

    public bool TryAdd(
        WeaponData data,
        out WeaponInstance weapon)
    {
        weapon = null;

        // 첫 번째 빈 슬롯 탐색
        int emptyIndex = Array.IndexOf(weapons, null);

        if (data == null || emptyIndex < 0)
            return false;

        weapon = new WeaponInstance(data);
        weapons[emptyIndex] = weapon;

        Changed?.Invoke();
        WeaponAcquired?.Invoke();

        return true;
    }

    public bool TryMove(int from, int to)
    {
        // 유효한 슬롯인지 확인
        if (from < 0 || from >= weapons.Length ||
            to < 0 || to >= weapons.Length ||
            from == to || weapons[from] == null)
            return false;

        // 두 슬롯의 권능 교환
        WeaponInstance temp = weapons[from];

        weapons[from] = weapons[to];
        weapons[to] = temp;

        Changed?.Invoke();
        return true;
    }

    public bool TryEquip(WeaponInstance weapon, int slot)
    {
        // 보유하지 않은 권능이나 잘못된 슬롯은 장착 불가
        if (slot < 0 || slot >= SlotCount ||
            weapon == null ||
            Array.IndexOf(weapons, weapon) < 0)
            return false;

        if (equipped[slot] == weapon)
            return true;

        // 동일 개체의 중복 장착 방지
        if (IsEquipped(weapon))
            return false;

        equipped[slot] = weapon;

        Changed?.Invoke();
        return true;
    }

    public bool TryUnequip(int slot)
    {
        if (slot < 0 || slot >= SlotCount ||
            equipped[slot] == null)
            return false;

        int equippedCount = 0;

        foreach (WeaponInstance weapon in equipped)
        {
            if (weapon != null)
                equippedCount++;
        }

        // 최소 한 개의 권능은 장착해야 함
        if (equippedCount <= 1)
            return false;

        equipped[slot] = null;

        Changed?.Invoke();
        return true;
    }

    private WeaponGrade RollGrade()
    {
        int roll = UnityEngine.Random.Range(0, 100);

        if (roll < 85)
            return WeaponGrade.D;

        if (roll < 97)
            return WeaponGrade.C;

        return WeaponGrade.B;
    }

    private WeaponData GetRandomWeapon(
        WeaponGrade grade,
        WeaponType? type = null)
    {
        if (weaponPool == null)
            return null;

        List<WeaponData> candidates = new();

        foreach (WeaponData data in weaponPool)
        {
            if (data == null || data.AttackPrefab == null)
                continue;

            if (data.Grade != grade)
                continue;

            if (type.HasValue && data.Type != type.Value)
                continue;

            candidates.Add(data);
        }

        if (candidates.Count == 0)
            return null;

        int index = UnityEngine.Random.Range(
            0, candidates.Count);

        return candidates[index];
    }

    public bool TrySummon(out WeaponInstance weapon) =>
        Summon(out weapon) == WeaponActionResult.Success;

    internal WeaponActionResult Summon(out WeaponInstance weapon)
    {
        weapon = null;

        // 빈 슬롯 및 재화 확인
        if (OwnedCount >= capacity)
            return WeaponActionResult.InventoryFull;
        if (currencyManager.SoulStones < summonCost)
            return WeaponActionResult.NotEnoughSoulStones;

        WeaponGrade grade = RollGrade();
        WeaponData data = GetRandomWeapon(grade);

        // 획득 가능한 권능이 없으면 재화를 소비하지 않음
        if (data == null)
        {
            Debug.LogWarning($"{grade}등급 권능이 없습니다.");
            return WeaponActionResult.NoCandidate;
        }

        if (!currencyManager.TrySpendSoulStones(summonCost))
            return WeaponActionResult.NotEnoughSoulStones;

        if (TryAdd(data, out weapon))
        {
            AudioManager.Instance?.PlaySummon();
            return WeaponActionResult.Success;
        }

        // 추가 실패 시 재화 반환
        currencyManager.AddSoulStones(summonCost);
        return WeaponActionResult.InventoryFull;
    }

    public bool TryMerge(
        WeaponInstance first,
        WeaponInstance second,
        out WeaponInstance result) =>
        Merge(first, second, out result) == WeaponActionResult.Success;

    internal WeaponActionResult Merge(
        WeaponInstance first,
        WeaponInstance second,
        out WeaponInstance result)
    {
        result = null;

        if (first == null || second == null || first == second)
            return WeaponActionResult.InvalidPair;

        // 두 권능의 실제 슬롯 위치 확인
        int firstIndex = Array.IndexOf(weapons, first);
        int secondIndex = Array.IndexOf(weapons, second);

        if (firstIndex < 0 || secondIndex < 0)
            return WeaponActionResult.InvalidPair;

        // 장착 중인 권능은 합성 불가
        if (IsEquipped(first) || IsEquipped(second))
            return WeaponActionResult.EquippedMaterial;

        if (first.Data.Grade != second.Data.Grade)
            return WeaponActionResult.InvalidPair;

        if (first.Data.Grade == WeaponGrade.S)
            return WeaponActionResult.MaxGrade;

        WeaponGrade nextGrade =
            (WeaponGrade)((int)first.Data.Grade + 1);

        // 동일 타입이면 타입 유지
        WeaponType? type = null;

        if (first.Data.Type == second.Data.Type)
            type = first.Data.Type;

        WeaponData data = GetRandomWeapon(nextGrade, type);

        // 합성 가능한 결과가 없으면 재료 유지
        if (data == null)
        {
            Debug.LogWarning("합성 가능한 권능이 없습니다.");
            return WeaponActionResult.NoCandidate;
        }

        // 드래그한 슬롯은 비우고 대상 슬롯에 결과 생성
        result = new WeaponInstance(data);

        weapons[firstIndex] = null;
        weapons[secondIndex] = result;

        Changed?.Invoke();
        WeaponAcquired?.Invoke();
        AudioManager.Instance?.PlayMerge();
        return WeaponActionResult.Success;
    }

    [ContextMenu("Test Summon")]
    private void TestSummon()
    {
        if (!Application.isPlaying)
            return;

        if (TrySummon(out WeaponInstance weapon))
        {
            Debug.Log(
                $"소환 성공 : {weapon.Data.Grade}등급 " +
                $"{weapon.Data.DisplayName} / " +
                $"보유 권능 {OwnedCount}/{capacity}");
        }
        else
        {
            Debug.Log("소환 실패");
        }
    }

    [ContextMenu("Test Merge")]
    private void TestMerge()
    {
        if (!Application.isPlaying)
            return;

        for (int i = 0; i < weapons.Length; i++)
        {
            for (int j = i + 1; j < weapons.Length; j++)
            {
                WeaponInstance first = weapons[i];
                WeaponInstance second = weapons[j];

                if (TryMerge(first, second, out WeaponInstance result))
                {
                    Debug.Log(
                        $"합성 성공 : " +
                        $"{first.Data.DisplayName}({first.Data.Grade}) + " +
                        $"{second.Data.DisplayName}({second.Data.Grade}) → " +
                        $"{result.Data.DisplayName}({result.Data.Grade})");

                    return;
                }
            }
        }

        Debug.Log("합성 가능한 권능이 없습니다.");
    }

    public void CaptureSlots(
    out string[] ids,
    out int[] equippedIndices)
    {
        ids = new string[weapons.Length];

        equippedIndices = new int[SlotCount];

        // 각 슬롯의 권능 ID 저장
        for (int i = 0; i < weapons.Length; i++)
        {
            ids[i] = weapons[i] != null
                ? weapons[i].Data.ID
                : "";
        }

        // 장착된 권능의 보유 슬롯 번호 저장
        for (int i = 0; i < SlotCount; i++)
        {
            equippedIndices[i] = equipped[i] != null
                ? Array.IndexOf(weapons, equipped[i])
                : -1;
        }
    }

    private WeaponData FindWeaponData(string id)
    {
        if (startingWeapon != null &&
            startingWeapon.ID == id &&
            startingWeapon.AttackPrefab != null)
        {
            return startingWeapon;
        }

        foreach (WeaponData data in weaponPool)
        {
            if (data != null &&
                data.ID == id &&
                data.AttackPrefab != null)
            {
                return data;
            }
        }

        return null;
    }
    public bool TryRestoreSlots(
    string[] ids,
    int[] equippedIndices)
    {
        // 저장 데이터 크기 확인
        if (ids == null ||
            ids.Length != capacity ||
            equippedIndices == null ||
            equippedIndices.Length != SlotCount)
        {
            return false;
        }

        WeaponInstance[] restoredWeapons =
            new WeaponInstance[capacity];

        WeaponInstance[] restoredEquipped =
            new WeaponInstance[SlotCount];

        // 보유 권능 복원
        for (int i = 0; i < ids.Length; i++)
        {
            if (string.IsNullOrEmpty(ids[i]))
                continue;

            WeaponData data = FindWeaponData(ids[i]);

            if (data == null)
            {
                Debug.LogWarning(
                    $"저장된 권능을 찾을 수 없습니다: {ids[i]}");

                return false;
            }

            restoredWeapons[i] = new WeaponInstance(data);
        }

        int equippedCount = 0;

        // 장착 권능 복원
        for (int i = 0; i < SlotCount; i++)
        {
            int index = equippedIndices[i];

            if (index == -1)
                continue;

            if (index < 0 ||
                index >= capacity ||
                restoredWeapons[index] == null)
            {
                return false;
            }

            WeaponInstance weapon = restoredWeapons[index];

            // 동일 권능 중복 장착 방지
            if (Array.IndexOf(restoredEquipped, weapon) >= 0)
                return false;

            restoredEquipped[i] = weapon;
            equippedCount++;
        }

        // 최소 한 개의 권능은 장착해야 함
        if (equippedCount == 0)
            return false;

        // 모든 데이터가 정상일 때만 실제 적용
        weapons = restoredWeapons;

        Array.Copy(
            restoredEquipped,
            equipped,
            SlotCount);

        Changed?.Invoke();

        return true;
    }
}


