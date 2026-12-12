using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>
/// Manages player progression, per-level earned candy/star rewards, outfit ownership, and total currency.
/// Uses dual-layer persistence: Unity PlayerPrefs plus synchronous WebGL localStorage mirroring
/// so player saves remain reliable on itch.io even across WebGL build URL updates.
/// </summary>
public static class PlayerProgressManager
{
    private const string TotalCurrencyKey = "FeedMe_TotalCurrency";
    private const string LevelRewardPrefix = "FeedMe_LevelReward_";
    private const string LevelClearedPrefix = "FeedMe_LevelCleared_";
    private const string AllLevelsUnlockedKey = "FeedMe_AllLevelsUnlocked";
    private const string EndingUnlockedKey = "FeedMe_EndingUnlocked";
    private const string EquippedOutfitKey = "FeedMe_EquippedOutfit";
    private const string EquippedPinkOutfitKey = "FeedMe_EquippedOutfit_Pink";
    private const string EquippedBlueOutfitKey = "FeedMe_EquippedOutfit_Blue";
    private const string LastSelectedDressUpMonsterKey = "FeedMe_DressUp_SelectedMonster";
    private const string OwnedOutfitPrefix = "FeedMe_OwnedOutfit_";
    private const string SnapshotPrefsKey = "FeedMe_SaveSnapshot_v1";
    private const string WebGLStorageKey = "FeedMe_OneMoreTime_SaveData_v1";

    [Serializable]
    private class LevelRewardEntry
    {
        public string levelName;
        public int earnedAmount;
    }

    [Serializable]
    private class SaveSnapshot
    {
        public int version = 1;
        public int totalCurrency = 0;
        public bool allLevelsUnlocked = false;
        public bool endingUnlocked = false;
        public string equippedOutfitId = OutfitDatabase.DefaultOutfitId;
        public string equippedPinkOutfitId = "";
        public string equippedBlueOutfitId = "";
        public int lastSelectedDressUpMonster = 0; // 0 = Red/Pink, 1 = Blue
        public List<string> ownedOutfits = new List<string>();
        public List<string> clearedLevels = new List<string>();
        public List<LevelRewardEntry> levelRewards = new List<LevelRewardEntry>();
    }

    private static bool isInitialized = false;
    private static SaveSnapshot cachedSnapshot;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern int FeedMeStorage_IsAvailable();

    [DllImport("__Internal")]
    private static extern int FeedMeStorage_Save(string key, string value);

    [DllImport("__Internal")]
    private static extern string FeedMeStorage_Load(string key);

    [DllImport("__Internal")]
    private static extern void FeedMeStorage_Delete(string key);
#endif

    /// <summary>
    /// Ensures player save data is hydrated from WebGL localStorage (if available) or migrated from legacy PlayerPrefs.
    /// </summary>
    public static void EnsureInitialized()
    {
        if (isInitialized && cachedSnapshot != null) return;
        isInitialized = true;

        // 1. On WebGL, prefer origin-scoped localStorage so saves survive itch.io build folder URL changes
        string webJson = LoadFromWebStorage();
        if (!string.IsNullOrEmpty(webJson))
        {
            SaveSnapshot parsed = TryParseSnapshot(webJson);
            if (parsed != null)
            {
                cachedSnapshot = parsed;
                HydratePlayerPrefsFromSnapshot(cachedSnapshot);
                return;
            }
        }

        // 2. Fallback to JSON snapshot stored inside PlayerPrefs
        string prefsJson = PlayerPrefs.GetString(SnapshotPrefsKey, string.Empty);
        if (!string.IsNullOrEmpty(prefsJson))
        {
            SaveSnapshot parsed = TryParseSnapshot(prefsJson);
            if (parsed != null)
            {
                cachedSnapshot = parsed;
                HydratePlayerPrefsFromSnapshot(cachedSnapshot);
                SaveToWebStorage(prefsJson);
                return;
            }
        }

        // 3. Migrate any pre-existing individual PlayerPrefs keys (e.g., from earlier demo builds)
        cachedSnapshot = BuildSnapshotFromLegacyPlayerPrefs();
        if (HasAnyProgress(cachedSnapshot))
        {
            PersistSnapshot(savePlayerPrefs: true);
        }
    }

    /// <summary>
    /// Returns the persistent storage key used for a given LevelData asset.
    /// </summary>
    public static string GetLevelKey(LevelData levelData)
    {
        if (levelData == null) return string.Empty;
        return string.IsNullOrEmpty(levelData.levelName) ? levelData.name : levelData.levelName;
    }

    /// <summary>
    /// Returns the total currency currently owned by the player.
    /// </summary>
    public static int GetTotalCurrency()
    {
        EnsureInitialized();
        return PlayerPrefs.GetInt(TotalCurrencyKey, cachedSnapshot.totalCurrency);
    }

    /// <summary>
    /// Adds or deducts currency and persists to storage.
    /// </summary>
    public static void AddCurrency(int amount)
    {
        EnsureInitialized();
        int next = Mathf.Max(0, GetTotalCurrency() + amount);
        cachedSnapshot.totalCurrency = next;
        PlayerPrefs.SetInt(TotalCurrencyKey, next);
        PersistSnapshot(savePlayerPrefs: true);
    }

    /// <summary>
    /// Attempts to spend the specified amount of currency. Returns true if successful.
    /// </summary>
    public static bool SpendCurrency(int amount)
    {
        EnsureInitialized();
        if (amount <= 0) return true;
        int current = GetTotalCurrency();
        if (current < amount) return false;

        int next = current - amount;
        cachedSnapshot.totalCurrency = next;
        PlayerPrefs.SetInt(TotalCurrencyKey, next);
        PersistSnapshot(savePlayerPrefs: true);
        return true;
    }

    /// <summary>
    /// Returns the ID of the currently equipped outfit for the Pink/Red monster (legacy overload).
    /// </summary>
    public static string GetEquippedOutfitId()
    {
        return GetEquippedOutfitId(isBlue: false);
    }

    /// <summary>
    /// Returns the ID of the currently equipped outfit for the specified monster color (Pink/Red or Blue).
    /// </summary>
    public static string GetEquippedOutfitId(bool isBlue)
    {
        EnsureInitialized();
        string prefsKey = isBlue ? EquippedBlueOutfitKey : EquippedPinkOutfitKey;
        string snapshotId = isBlue ? cachedSnapshot.equippedBlueOutfitId : cachedSnapshot.equippedPinkOutfitId;

        if (string.IsNullOrEmpty(snapshotId))
        {
            snapshotId = !string.IsNullOrEmpty(cachedSnapshot.equippedOutfitId)
                ? cachedSnapshot.equippedOutfitId
                : OutfitDatabase.DefaultOutfitId;
        }

        string id = PlayerPrefs.GetString(prefsKey, snapshotId);
        return string.IsNullOrEmpty(id) ? OutfitDatabase.DefaultOutfitId : id;
    }

    /// <summary>
    /// Sets the currently equipped outfit ID for both monsters (legacy overload).
    /// </summary>
    public static void SetEquippedOutfitId(string outfitId)
    {
        SetEquippedOutfitId(isBlue: false, outfitId);
        SetEquippedOutfitId(isBlue: true, outfitId);
    }

    /// <summary>
    /// Sets the currently equipped outfit ID for the specified monster color and persists it.
    /// </summary>
    public static void SetEquippedOutfitId(bool isBlue, string outfitId)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(outfitId))
        {
            outfitId = OutfitDatabase.DefaultOutfitId;
        }

        if (isBlue)
        {
            cachedSnapshot.equippedBlueOutfitId = outfitId;
            PlayerPrefs.SetString(EquippedBlueOutfitKey, outfitId);
        }
        else
        {
            cachedSnapshot.equippedPinkOutfitId = outfitId;
            cachedSnapshot.equippedOutfitId = outfitId;
            PlayerPrefs.SetString(EquippedPinkOutfitKey, outfitId);
            PlayerPrefs.SetString(EquippedOutfitKey, outfitId);
        }

        PersistSnapshot(savePlayerPrefs: true);
    }

    /// <summary>
    /// Returns whether the Dress-Up screen was last editing the Blue monster (false = Red/Pink default).
    /// </summary>
    public static bool GetLastSelectedDressUpMonsterIsBlue()
    {
        EnsureInitialized();
        int val = PlayerPrefs.GetInt(LastSelectedDressUpMonsterKey, cachedSnapshot.lastSelectedDressUpMonster);
        return val == 1;
    }

    /// <summary>
    /// Persists which monster (Red/Pink or Blue) the player was last editing in the Dress-Up screen.
    /// </summary>
    public static void SetLastSelectedDressUpMonsterIsBlue(bool isBlue)
    {
        EnsureInitialized();
        int val = isBlue ? 1 : 0;
        cachedSnapshot.lastSelectedDressUpMonster = val;
        PlayerPrefs.SetInt(LastSelectedDressUpMonsterKey, val);
        PersistSnapshot(savePlayerPrefs: true);
    }

    /// <summary>
    /// Returns true if the player owns the specified outfit (the default outfit is always owned).
    /// </summary>
    public static bool IsOutfitOwned(string outfitId)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(outfitId)) return false;
        if (string.Equals(outfitId, OutfitDatabase.DefaultOutfitId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        string normalized = outfitId.ToLowerInvariant();
        if (PlayerPrefs.GetInt(OwnedOutfitPrefix + normalized, 0) == 1)
        {
            return true;
        }
        return ContainsIgnoreCase(cachedSnapshot.ownedOutfits, normalized);
    }

    /// <summary>
    /// Marks the specified outfit as owned and persists it.
    /// </summary>
    public static void UnlockOutfit(string outfitId)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(outfitId)) return;

        string normalized = outfitId.ToLowerInvariant();
        if (!ContainsIgnoreCase(cachedSnapshot.ownedOutfits, normalized))
        {
            cachedSnapshot.ownedOutfits.Add(normalized);
        }
        PlayerPrefs.SetInt(OwnedOutfitPrefix + normalized, 1);
        PersistSnapshot(savePlayerPrefs: true);
    }

    /// <summary>
    /// Attempts to purchase the given outfit using the player's currency.
    /// Returns true if the outfit was purchased (or was already owned).
    /// </summary>
    public static bool TryPurchaseOutfit(string outfitId, int price)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(outfitId)) return false;
        if (IsOutfitOwned(outfitId)) return true;

        int safePrice = Mathf.Max(0, price);
        if (!SpendCurrency(safePrice))
        {
            return false;
        }

        UnlockOutfit(outfitId);
        Debug.Log($"[PlayerProgressManager] Purchased outfit '{outfitId}' for {safePrice} candy (Remaining: {GetTotalCurrency()}).");
        return true;
    }

    /// <summary>
    /// Resets all Dress-Up purchase records and reverts the equipped outfit to default,
    /// without clearing level progress or candy currency.
    /// </summary>
    public static void ResetDressUpPurchases()
    {
        EnsureInitialized();

        // Delete PlayerPrefs keys for all tracked owned outfits
        if (cachedSnapshot.ownedOutfits != null)
        {
            for (int i = 0; i < cachedSnapshot.ownedOutfits.Count; i++)
            {
                string id = cachedSnapshot.ownedOutfits[i];
                if (!string.IsNullOrEmpty(id))
                {
                    PlayerPrefs.DeleteKey(OwnedOutfitPrefix + id.ToLowerInvariant());
                }
            }
            cachedSnapshot.ownedOutfits.Clear();
        }

        // Also delete PlayerPrefs keys for every outfit defined in OutfitDatabase
        OutfitDatabase outfitDb = OutfitDatabase.Instance;
        if (outfitDb != null && outfitDb.outfits != null)
        {
            for (int i = 0; i < outfitDb.outfits.Count; i++)
            {
                OutfitData outfit = outfitDb.outfits[i];
                if (outfit != null && !string.IsNullOrEmpty(outfit.id))
                {
                    PlayerPrefs.DeleteKey(OwnedOutfitPrefix + outfit.id.ToLowerInvariant());
                }
            }
        }

        cachedSnapshot.equippedOutfitId = OutfitDatabase.DefaultOutfitId;
        cachedSnapshot.equippedPinkOutfitId = OutfitDatabase.DefaultOutfitId;
        cachedSnapshot.equippedBlueOutfitId = OutfitDatabase.DefaultOutfitId;
        PlayerPrefs.SetString(EquippedOutfitKey, OutfitDatabase.DefaultOutfitId);
        PlayerPrefs.SetString(EquippedPinkOutfitKey, OutfitDatabase.DefaultOutfitId);
        PlayerPrefs.SetString(EquippedBlueOutfitKey, OutfitDatabase.DefaultOutfitId);
        PersistSnapshot(savePlayerPrefs: true);

        Debug.Log("[PlayerProgressManager] Dress-Up purchase history has been reset.");
    }

    /// <summary>
    /// Calculates the available reward for a given level based on its total candy count.
    /// </summary>
    public static int GetAvailableReward(LevelData levelData)
    {
        if (levelData == null || levelData.candyWaves == null)
        {
            return 0;
        }

        int totalCandies = 0;
        foreach (CandyWave wave in levelData.candyWaves)
        {
            if (wave != null && wave.amount > 0)
            {
                totalCandies += wave.amount;
            }
        }
        return totalCandies;
    }

    /// <summary>
    /// Returns the reward amount already earned by the player on the specified level.
    /// </summary>
    public static int GetEarnedReward(LevelData levelData)
    {
        if (levelData == null) return 0;
        return GetEarnedReward(GetLevelKey(levelData));
    }

    /// <summary>
    /// Returns the reward amount already earned by the player for the given level name.
    /// </summary>
    public static int GetEarnedReward(string levelName)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(levelName)) return 0;
        return PlayerPrefs.GetInt(LevelRewardPrefix + levelName, 0);
    }

    /// <summary>
    /// Returns true if the specified level has been cleared at least once by the player.
    /// </summary>
    public static bool IsLevelCleared(LevelData levelData)
    {
        if (levelData == null) return false;
        return IsLevelCleared(GetLevelKey(levelData));
    }

    /// <summary>
    /// Returns true if the level with the given name has been cleared at least once by the player.
    /// </summary>
    public static bool IsLevelCleared(string levelName)
    {
        EnsureInitialized();
        if (string.IsNullOrEmpty(levelName)) return false;
        if (PlayerPrefs.GetInt(LevelClearedPrefix + levelName, 0) == 1)
        {
            return true;
        }
        return GetEarnedReward(levelName) > 0;
    }

    /// <summary>
    /// Returns true if the developer "Unlock All Levels" override is active.
    /// </summary>
    public static bool AreAllLevelsUnlocked()
    {
        EnsureInitialized();
        return cachedSnapshot.allLevelsUnlocked || PlayerPrefs.GetInt(AllLevelsUnlockedKey, 0) == 1;
    }

    /// <summary>
    /// Unlocks all levels immediately without altering earned candy counts or currency.
    /// </summary>
    public static void UnlockAllLevels()
    {
        EnsureInitialized();
        cachedSnapshot.allLevelsUnlocked = true;
        PlayerPrefs.SetInt(AllLevelsUnlockedKey, 1);
        PersistSnapshot(savePlayerPrefs: true);
        Debug.Log("[PlayerProgressManager] All levels have been unlocked.");
    }

    /// <summary>
    /// Returns true if all levels are unlocked, the level has no prerequisite, or its prerequisite has been cleared.
    /// </summary>
    public static bool IsLevelUnlocked(LevelData levelData)
    {
        EnsureInitialized();
        if (levelData == null) return false;
        if (AreAllLevelsUnlocked()) return true;
        if (levelData.prerequisiteLevel == null)
        {
            return true;
        }
        return IsLevelCleared(levelData.prerequisiteLevel);
    }

    /// <summary>
    /// Returns true if the ending cutscene has been unlocked (by clearing the final level, watching the ending, or dev unlock-all).
    /// </summary>
    public static bool IsEndingUnlocked()
    {
        EnsureInitialized();
        if (cachedSnapshot.endingUnlocked || PlayerPrefs.GetInt(EndingUnlockedKey, 0) == 1)
        {
            return true;
        }
        if (AreAllLevelsUnlocked())
        {
            return true;
        }
        return LevelController.IsFinalLevelCleared();
    }

    /// <summary>
    /// Marks the ending cutscene as unlocked so the Replay Ending button appears on the Main Menu.
    /// </summary>
    public static void MarkEndingUnlocked()
    {
        EnsureInitialized();
        if (cachedSnapshot.endingUnlocked && PlayerPrefs.GetInt(EndingUnlockedKey, 0) == 1)
        {
            return;
        }

        cachedSnapshot.endingUnlocked = true;
        PlayerPrefs.SetInt(EndingUnlockedKey, 1);
        PersistSnapshot(savePlayerPrefs: true);
    }

    /// <summary>
    /// Records level completion, marks the level as cleared, and awards any newly earned candy currency.
    /// </summary>
    public static void RecordLevelCompleted(LevelData levelData)
    {
        EnsureInitialized();
        if (levelData == null) return;

        string key = GetLevelKey(levelData);
        if (!string.IsNullOrEmpty(key))
        {
            PlayerPrefs.SetInt(LevelClearedPrefix + key, 1);
            if (!ContainsIgnoreCase(cachedSnapshot.clearedLevels, key))
            {
                cachedSnapshot.clearedLevels.Add(key);
            }
        }

        // Automatically unlock the ending replay button when the final level in LevelDatabase is cleared
        LevelDatabase db = LevelDatabase.Instance;
        if (db != null && db.levels != null && db.levels.Count > 0 && db.levels[db.levels.Count - 1] == levelData)
        {
            cachedSnapshot.endingUnlocked = true;
            PlayerPrefs.SetInt(EndingUnlockedKey, 1);
        }

        int available = GetAvailableReward(levelData);
        int previousEarned = GetEarnedReward(key);

        if (available > previousEarned)
        {
            int newlyEarned = available - previousEarned;
            PlayerPrefs.SetInt(LevelRewardPrefix + key, available);
            UpsertLevelReward(cachedSnapshot, key, available);

            int nextCurrency = Mathf.Max(0, GetTotalCurrency() + newlyEarned);
            cachedSnapshot.totalCurrency = nextCurrency;
            PlayerPrefs.SetInt(TotalCurrencyKey, nextCurrency);
            PersistSnapshot(savePlayerPrefs: true);

            Debug.Log($"[PlayerProgressManager] Cleared '{key}'! Awarded +{newlyEarned} currency (Total: {GetTotalCurrency()}).");
        }
        else
        {
            PersistSnapshot(savePlayerPrefs: true);
        }
    }

    /// <summary>
    /// Clears all saved level progress, rewards, unlock overrides, outfits, and currency.
    /// </summary>
    public static void ResetAllProgress()
    {
        isInitialized = true;
        cachedSnapshot = new SaveSnapshot();

        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        DeleteFromWebStorage();

        Debug.Log("[PlayerProgressManager] All player progress, outfits, and currency have been reset.");
    }

    /// <summary>
    /// Returns a human-readable summary of the active persistence backend for diagnostics.
    /// </summary>
    public static string GetStorageStatusSummary()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        bool lsOk = FeedMeStorage_IsAvailable() == 1;
        return lsOk
            ? "WebGL localStorage (OK) + PlayerPrefs/IndexedDB"
            : "PlayerPrefs/IndexedDB only (localStorage blocked by browser)";
#else
        return "Unity PlayerPrefs (Editor / Standalone)";
#endif
    }

    /// <summary>
    /// Performs a non-destructive write/read/delete round-trip test to verify local save reliability.
    /// </summary>
    public static bool VerifyStorageRoundTrip(out string report)
    {
        const string testKey = "FeedMe_StorageSelfTest";
        string token = "OK_" + DateTime.UtcNow.Ticks;

        bool prefsPassed = false;
        try
        {
            PlayerPrefs.SetString(testKey, token);
            PlayerPrefs.Save();
            string readBack = PlayerPrefs.GetString(testKey, string.Empty);
            PlayerPrefs.DeleteKey(testKey);
            PlayerPrefs.Save();
            prefsPassed = (readBack == token);
        }
        catch (Exception ex)
        {
            report = $"PlayerPrefs test error: {ex.Message}";
            return false;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        bool webPassed = false;
        if (FeedMeStorage_IsAvailable() == 1)
        {
            int saved = FeedMeStorage_Save(testKey, token);
            string webRead = FeedMeStorage_Load(testKey);
            FeedMeStorage_Delete(testKey);
            webPassed = (saved == 1 && webRead == token);
        }

        report = $"PlayerPrefs: {(prefsPassed ? "PASS" : "FAIL")} | WebGL localStorage: {(webPassed ? "PASS" : "BLOCKED/FAIL")}";
        return prefsPassed || webPassed;
#else
        report = $"PlayerPrefs: {(prefsPassed ? "PASS" : "FAIL")} (WebGL localStorage activates in WebGL builds)";
        return prefsPassed;
#endif
    }

    // =====================================================================
    // Snapshot Serialization & WebGL Storage Bridge Helpers
    // =====================================================================

    private static void PersistSnapshot(bool savePlayerPrefs)
    {
        if (cachedSnapshot == null)
        {
            cachedSnapshot = new SaveSnapshot();
        }

        string json = JsonUtility.ToJson(cachedSnapshot);
        PlayerPrefs.SetString(SnapshotPrefsKey, json);

        if (savePlayerPrefs)
        {
            PlayerPrefs.Save();
        }

        SaveToWebStorage(json);
    }

    private static SaveSnapshot TryParseSnapshot(string json)
    {
        try
        {
            SaveSnapshot parsed = JsonUtility.FromJson<SaveSnapshot>(json);
            if (parsed == null) return null;

            if (parsed.ownedOutfits == null) parsed.ownedOutfits = new List<string>();
            if (parsed.clearedLevels == null) parsed.clearedLevels = new List<string>();
            if (parsed.levelRewards == null) parsed.levelRewards = new List<LevelRewardEntry>();
            if (string.IsNullOrEmpty(parsed.equippedOutfitId))
            {
                parsed.equippedOutfitId = OutfitDatabase.DefaultOutfitId;
            }
            if (string.IsNullOrEmpty(parsed.equippedPinkOutfitId))
            {
                parsed.equippedPinkOutfitId = parsed.equippedOutfitId;
            }
            if (string.IsNullOrEmpty(parsed.equippedBlueOutfitId))
            {
                parsed.equippedBlueOutfitId = parsed.equippedOutfitId;
            }
            return parsed;
        }
        catch
        {
            return null;
        }
    }

    private static void HydratePlayerPrefsFromSnapshot(SaveSnapshot snapshot)
    {
        if (snapshot == null) return;

        PlayerPrefs.SetInt(TotalCurrencyKey, Mathf.Max(0, snapshot.totalCurrency));
        PlayerPrefs.SetInt(AllLevelsUnlockedKey, snapshot.allLevelsUnlocked ? 1 : 0);
        PlayerPrefs.SetInt(EndingUnlockedKey, snapshot.endingUnlocked ? 1 : 0);
        string legacyId = string.IsNullOrEmpty(snapshot.equippedOutfitId) ? OutfitDatabase.DefaultOutfitId : snapshot.equippedOutfitId;
        string pinkId = string.IsNullOrEmpty(snapshot.equippedPinkOutfitId) ? legacyId : snapshot.equippedPinkOutfitId;
        string blueId = string.IsNullOrEmpty(snapshot.equippedBlueOutfitId) ? legacyId : snapshot.equippedBlueOutfitId;

        PlayerPrefs.SetString(EquippedOutfitKey, legacyId);
        PlayerPrefs.SetString(EquippedPinkOutfitKey, pinkId);
        PlayerPrefs.SetString(EquippedBlueOutfitKey, blueId);
        PlayerPrefs.SetInt(LastSelectedDressUpMonsterKey, snapshot.lastSelectedDressUpMonster == 1 ? 1 : 0);

        if (snapshot.ownedOutfits != null)
        {
            for (int i = 0; i < snapshot.ownedOutfits.Count; i++)
            {
                string id = snapshot.ownedOutfits[i];
                if (!string.IsNullOrEmpty(id))
                {
                    PlayerPrefs.SetInt(OwnedOutfitPrefix + id.ToLowerInvariant(), 1);
                }
            }
        }

        if (snapshot.clearedLevels != null)
        {
            for (int i = 0; i < snapshot.clearedLevels.Count; i++)
            {
                string lvl = snapshot.clearedLevels[i];
                if (!string.IsNullOrEmpty(lvl))
                {
                    PlayerPrefs.SetInt(LevelClearedPrefix + lvl, 1);
                }
            }
        }

        if (snapshot.levelRewards != null)
        {
            for (int i = 0; i < snapshot.levelRewards.Count; i++)
            {
                LevelRewardEntry entry = snapshot.levelRewards[i];
                if (entry != null && !string.IsNullOrEmpty(entry.levelName) && entry.earnedAmount > 0)
                {
                    PlayerPrefs.SetInt(LevelRewardPrefix + entry.levelName, entry.earnedAmount);
                }
            }
        }

        PlayerPrefs.SetString(SnapshotPrefsKey, JsonUtility.ToJson(snapshot));
        PlayerPrefs.Save();
    }

    private static SaveSnapshot BuildSnapshotFromLegacyPlayerPrefs()
    {
        string legacyEquipped = PlayerPrefs.GetString(EquippedOutfitKey, OutfitDatabase.DefaultOutfitId);
        if (string.IsNullOrEmpty(legacyEquipped))
        {
            legacyEquipped = OutfitDatabase.DefaultOutfitId;
        }

        string pinkEquipped = PlayerPrefs.GetString(EquippedPinkOutfitKey, legacyEquipped);
        if (string.IsNullOrEmpty(pinkEquipped)) pinkEquipped = legacyEquipped;

        string blueEquipped = PlayerPrefs.GetString(EquippedBlueOutfitKey, legacyEquipped);
        if (string.IsNullOrEmpty(blueEquipped)) blueEquipped = legacyEquipped;

        SaveSnapshot snapshot = new SaveSnapshot
        {
            totalCurrency = PlayerPrefs.GetInt(TotalCurrencyKey, 0),
            allLevelsUnlocked = PlayerPrefs.GetInt(AllLevelsUnlockedKey, 0) == 1,
            endingUnlocked = PlayerPrefs.GetInt(EndingUnlockedKey, 0) == 1,
            equippedOutfitId = legacyEquipped,
            equippedPinkOutfitId = pinkEquipped,
            equippedBlueOutfitId = blueEquipped,
            lastSelectedDressUpMonster = PlayerPrefs.GetInt(LastSelectedDressUpMonsterKey, 0)
        };

        LevelDatabase levelDb = LevelDatabase.Instance;
        if (levelDb != null && levelDb.levels != null)
        {
            for (int i = 0; i < levelDb.levels.Count; i++)
            {
                LevelData lvl = levelDb.levels[i];
                if (lvl == null) continue;
                string key = GetLevelKey(lvl);
                if (string.IsNullOrEmpty(key)) continue;

                int earned = PlayerPrefs.GetInt(LevelRewardPrefix + key, 0);
                if (earned > 0)
                {
                    UpsertLevelReward(snapshot, key, earned);
                }

                if (PlayerPrefs.GetInt(LevelClearedPrefix + key, 0) == 1 || earned > 0)
                {
                    if (!ContainsIgnoreCase(snapshot.clearedLevels, key))
                    {
                        snapshot.clearedLevels.Add(key);
                    }
                }
            }
        }

        OutfitDatabase outfitDb = OutfitDatabase.Instance;
        if (outfitDb != null && outfitDb.outfits != null)
        {
            for (int i = 0; i < outfitDb.outfits.Count; i++)
            {
                OutfitData outfit = outfitDb.outfits[i];
                if (outfit == null || string.IsNullOrEmpty(outfit.id) || outfit.isDefault) continue;

                string normalized = outfit.id.ToLowerInvariant();
                if (PlayerPrefs.GetInt(OwnedOutfitPrefix + normalized, 0) == 1)
                {
                    if (!ContainsIgnoreCase(snapshot.ownedOutfits, normalized))
                    {
                        snapshot.ownedOutfits.Add(normalized);
                    }
                }
            }
        }

        return snapshot;
    }

    private static bool HasAnyProgress(SaveSnapshot snapshot)
    {
        if (snapshot == null) return false;
        return snapshot.totalCurrency > 0 ||
               snapshot.allLevelsUnlocked ||
               snapshot.endingUnlocked ||
               !string.Equals(snapshot.equippedOutfitId, OutfitDatabase.DefaultOutfitId, StringComparison.OrdinalIgnoreCase) ||
               (snapshot.ownedOutfits != null && snapshot.ownedOutfits.Count > 0) ||
               (snapshot.clearedLevels != null && snapshot.clearedLevels.Count > 0) ||
               (snapshot.levelRewards != null && snapshot.levelRewards.Count > 0);
    }

    private static void UpsertLevelReward(SaveSnapshot snapshot, string levelName, int amount)
    {
        if (snapshot == null || string.IsNullOrEmpty(levelName)) return;
        for (int i = 0; i < snapshot.levelRewards.Count; i++)
        {
            if (snapshot.levelRewards[i] != null &&
                string.Equals(snapshot.levelRewards[i].levelName, levelName, StringComparison.Ordinal))
            {
                snapshot.levelRewards[i].earnedAmount = amount;
                return;
            }
        }
        snapshot.levelRewards.Add(new LevelRewardEntry
        {
            levelName = levelName,
            earnedAmount = amount
        });
    }

    private static bool ContainsIgnoreCase(List<string> list, string target)
    {
        if (list == null || string.IsNullOrEmpty(target)) return false;
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], target, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static void SaveToWebStorage(string json)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (string.IsNullOrEmpty(json)) return;
        FeedMeStorage_Save(WebGLStorageKey, json);
#endif
    }

    private static string LoadFromWebStorage()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return FeedMeStorage_Load(WebGLStorageKey);
#else
        return string.Empty;
#endif
    }

    private static void DeleteFromWebStorage()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        FeedMeStorage_Delete(WebGLStorageKey);
#endif
    }
}
