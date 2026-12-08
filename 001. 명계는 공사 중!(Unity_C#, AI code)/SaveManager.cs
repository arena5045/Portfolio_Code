using System;
using System.IO;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class SaveManager : MonoBehaviour
{
    [SerializeField] private CurrencyManager currencyManager;
    [SerializeField] private UpgradeManager upgradeManager;
    [SerializeField] private WeaponInventory inventory;
    [SerializeField] private StageManager stageManager;
    [SerializeField] private DialogueManager dialogueManager;
    private string[] loadedDialogueIds;

    private const int SaveVersion = 1;
    private const float SaveInterval = 5f;

    private string savePath;
    private string backupPath;

    private bool ready;
    private bool dirty;
    private bool validMainSave;

    // 즉시 저장이 필요한지 확인
    private bool immediateSaveRequested;

    private float nextSaveTime;

    private void Start()
    {
        savePath = Path.Combine(
            Application.persistentDataPath,
            "save.json");

        backupPath = savePath + ".bak";

        Debug.Log($"저장 경로: {savePath}");

        // 기존 저장 데이터 불러오기
        bool hasSave =
            File.Exists(savePath) ||
            File.Exists(backupPath);

        if (TryLoad(savePath))
        {
            validMainSave = true;
        }
        else if (TryLoad(backupPath))
        {
            Debug.Log("백업 저장 데이터 복원 완료");
        }
        else if (hasSave)
        {
            // 손상된 저장 파일을 덮어쓰지 않음
            Debug.LogError("저장 데이터 복원 실패. 자동 저장 중단");
            return;
        }

        // 데이터 변경 이벤트 연결
        // 재화 변경은 주기적으로 저장
        currencyManager.SoulChanged += MarkSoulDirty;
        currencyManager.SoulStonesChanged += MarkStonesDirty;
        currencyManager.RebirthStonesChanged += MarkStonesDirty;

        // 일반 강화는 주기적으로 저장
        upgradeManager.UpgradeChanged += MarkDirty;

        // 윤회 강화는 즉시 저장
        upgradeManager.RebirthUpgradeChanged += RequestImmediateSave;

        // 인벤토리 일반 변경은 주기적으로 저장
        inventory.Changed += MarkDirty;

        // 새로운 권능 획득은 즉시 저장
        inventory.WeaponAcquired += RequestImmediateSave;

        // 스테이지 클리어 및 윤회는 즉시 저장
        stageManager.ClearedStageChanged += RequestImmediateSave;
        if (dialogueManager != null)
            dialogueManager.ReadDialoguesChanged += RequestImmediateSave;

        ready = true;
        dirty = true;

        nextSaveTime = Time.unscaledTime + SaveInterval;
    }

    private void MarkDirty()
    {
        dirty = true;
    }

    private void MarkSoulDirty(double amount)
    {
        MarkDirty();
    }

    private void MarkStonesDirty(int amount)
    {
        MarkDirty();
    }

    private void LateUpdate()
    {
        if (!ready || !dirty)
            return;

        // 즉시 저장 요청 또는 자동 저장 시간 도달
        if (immediateSaveRequested ||
            Time.unscaledTime >= nextSaveTime)
        {
            Save();
        }
    }

    private void RequestImmediateSave()
    {
        dirty = true;
        immediateSaveRequested = true;
    }

    internal void Save()
    {
        if (!ready || !dirty)
            return;

        // 즉시 저장 요청 초기화
        immediateSaveRequested = false;

        nextSaveTime = Time.unscaledTime + SaveInterval;

        SaveData data = new SaveData
        {
            version = SaveVersion,

            soul = currencyManager.Soul,
            soulStones = currencyManager.SoulStones,
            rebirthStones = currencyManager.RebirthStones,

            clearedStages = stageManager.ClearedStageCount,
            readDialogueIds = dialogueManager != null ? dialogueManager.CaptureReadIds() : loadedDialogueIds
        };

        upgradeManager.CaptureLevels(
            out data.upgradeLevels,
            out data.rebirthLevels);

        inventory.CaptureSlots(
            out data.weaponIds,
            out data.equippedIndices);

        try
        {
            string json = JsonUtility.ToJson(data, true);
            string tempPath = savePath + ".tmp";

            // 임시 파일에 먼저 저장
            File.WriteAllText(tempPath, json);

            // 기존 정상 저장 파일 백업
            if (File.Exists(savePath))
            {
                if (validMainSave)
                    File.Copy(savePath, backupPath, true);

                File.Delete(savePath);
            }

            // 저장 파일 교체
            File.Move(tempPath, savePath);

            validMainSave = true;
            dirty = false;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"저장 실패: {e.Message}");
        }
    }

    private bool TryLoad(string path)
    {
        if (!File.Exists(path))
            return false;

        SaveData data;

        try
        {
            string json = File.ReadAllText(path);

            data = JsonUtility.FromJson<SaveData>(json);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"불러오기 실패: {e.Message}");
            return false;
        }

        // 저장 데이터 검증
        if (!IsValid(data))
            return false;

        // 권능 데이터 검증 및 복원
        if (!inventory.TryRestoreSlots(
                data.weaponIds,
                data.equippedIndices))
        {
            return false;
        }

        // 재화 복원
        currencyManager.RestoreBalances(
            data.soul,
            data.soulStones,
            data.rebirthStones);

        // 강화 복원
        upgradeManager.RestoreLevels(
            data.upgradeLevels,
            data.rebirthLevels);

        // 스테이지 복원
        stageManager.RestoreProgress(data.clearedStages);
        loadedDialogueIds = data.readDialogueIds;
        if (dialogueManager != null)
            dialogueManager.RestoreReadIds(loadedDialogueIds);

        Debug.Log("저장 데이터 불러오기 완료");

        return true;
    }

    private bool IsValid(SaveData data)
    {
        if (data == null || data.version != SaveVersion)
            return false;

        if (double.IsNaN(data.soul) ||
            double.IsInfinity(data.soul) ||
            data.soul < 0 ||
            data.soulStones < 0 ||
            data.rebirthStones < 0 ||
            data.clearedStages < 0 ||
            data.clearedStages == int.MaxValue)
        {
            return false;
        }

        return ValidLevels(data.upgradeLevels, 1) &&
               ValidLevels(data.rebirthLevels, 0);
    }

    private bool ValidLevels(int[] levels, int minimum)
    {
        if (levels == null || levels.Length != 3)
            return false;

        foreach (int level in levels)
        {
            if (level < minimum)
                return false;
        }

        return true;
    }

    private void OnApplicationPause(bool paused)
    {
        // 모바일 앱이 백그라운드로 이동할 때 저장
        if (paused)
            Save();
    }

    private void OnApplicationQuit()
    {
        Save();
    }

    private void OnDestroy()
    {
        if (!ready)
            return;

        if (currencyManager != null)
        {
            currencyManager.SoulChanged -= MarkSoulDirty;
            currencyManager.SoulStonesChanged -= MarkStonesDirty;
            currencyManager.RebirthStonesChanged -= MarkStonesDirty;
        }

        if (upgradeManager != null)
        {
            upgradeManager.UpgradeChanged -= MarkDirty;
            upgradeManager.RebirthUpgradeChanged -= RequestImmediateSave;
        }

        if (inventory != null)
        {
            inventory.Changed -= MarkDirty;
            inventory.WeaponAcquired -= RequestImmediateSave;
        }

        if (stageManager != null)
            stageManager.ClearedStageChanged -= RequestImmediateSave;
        if (dialogueManager != null)
            dialogueManager.ReadDialoguesChanged -= RequestImmediateSave;
    }
}
