using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Central ScriptableObject registry holding all levels and shared level prefabs/sprites.
/// Stored at Assets/Resources/LevelDatabase.asset for runtime access across scenes.
/// Supports auto-binding level packs from subfolders under Assets/Resources/Levels/.
/// </summary>
[CreateAssetMenu(fileName = "LevelDatabase", menuName = "FeedMe/Level Database", order = 0)]
public class LevelDatabase : ScriptableObject
{
    public const string LevelsRootFolder = "Assets/Resources/Levels";

    private static LevelDatabase _instance;

    /// <summary>
    /// Loads the default LevelDatabase from Resources/LevelDatabase.
    /// </summary>
    public static LevelDatabase Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = Resources.Load<LevelDatabase>("LevelDatabase");
            }
            return _instance;
        }
    }

    [Header("-- Level Pack Folder Auto-Bind --")]
    [Tooltip("Subfolder path under Assets/Resources/Levels/ (e.g., 'PreviewPresentation' or 'Q'). Leave empty to scan the root Levels folder directly.")]
    public string activeLevelFolder = "PreviewPresentation";

    [Tooltip("If true, syncing from folder automatically sets each level's prerequisiteLevel to the previous level in numeric order (first level = None).")]
    public bool autoAssignPrerequisites = true;

    [Header("-- Ordered Level List --")]
    [Tooltip("All playable levels in progression order (auto-populated from activeLevelFolder when synced).")]
    public List<LevelData> levels = new List<LevelData>();

    [Header("-- Monster Group Prefabs --")]
    [Tooltip("Prefab for MonsterGroup_Pink.")]
    public GameObject pinkMonsterGroupPrefab;

    [Tooltip("Prefab for MonsterGroup_Blue.")]
    public GameObject blueMonsterGroupPrefab;

    [Header("-- Candy Prefabs & Icons --")]
    [Tooltip("Prefab for Pink Candy (Tag: RedCandy).")]
    public GameObject pinkCandyPrefab;

    [Tooltip("UI preview icon for Pink Candy.")]
    public Sprite pinkCandyIcon;

    [Tooltip("Prefab for Blue Candy (Tag: BlueCandy).")]
    public GameObject blueCandyPrefab;

    [Tooltip("UI preview icon for Blue Candy.")]
    public Sprite blueCandyIcon;

    [Header("-- Speech Bubble Prefabs --")]
    [Tooltip("Prefab for the speech bubble placed on the LEFT side of a monster (tail points right).")]
    public GameObject speechBubbleLeftPrefab;

    [Tooltip("Prefab for the speech bubble placed on the RIGHT side of a monster (tail points left).")]
    public GameObject speechBubbleRightPrefab;

    [Header("-- Shared UI Prefabs --")]
    [Tooltip("Optional custom PauseMenuPanel prefab to instantiate if a scene does not already have one under Canvas.")]
    public GameObject pauseMenuPrefab;

    [Header("-- Obstacle Prefab Palette --")]
    [Tooltip("Reusable obstacle/gimmick prefabs that level designers can spawn directly in LevelEditor.")]
    public List<GameObject> obstaclePrefabs = new List<GameObject>();

    /// <summary>
    /// Returns the LevelData at the specified index, or null if out of bounds.
    /// </summary>
    public LevelData GetLevelByIndex(int index)
    {
        if (levels == null || index < 0 || index >= levels.Count)
        {
            return null;
        }
        return levels[index];
    }

    /// <summary>
    /// Finds the index of a level matching the given levelName (case-insensitive), or -1 if not found.
    /// </summary>
    public int GetLevelIndexByName(string levelName)
    {
        if (levels == null || string.IsNullOrEmpty(levelName))
        {
            return -1;
        }

        for (int i = 0; i < levels.Count; i++)
        {
            if (levels[i] != null &&
                (string.Equals(levels[i].levelName, levelName, System.StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(levels[i].name, levelName, System.StringComparison.OrdinalIgnoreCase)))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Returns the appropriate MonsterGroup prefab for the given MonsterType.
    /// </summary>
    public GameObject GetMonsterGroupPrefab(MonsterType type)
    {
        return type == MonsterType.Blue ? blueMonsterGroupPrefab : pinkMonsterGroupPrefab;
    }

    /// <summary>
    /// Returns the speech bubble prefab corresponding to the given SpeechBubbleDirection.
    /// </summary>
    public GameObject GetSpeechBubblePrefab(SpeechBubbleDirection direction)
    {
        return direction == SpeechBubbleDirection.LeftOfMonster
            ? speechBubbleLeftPrefab
            : speechBubbleRightPrefab;
    }

    /// <summary>
    /// Finds a registered obstacle prefab by its prefab name or LevelObstacle.obstacleId (case-insensitive).
    /// </summary>
    public GameObject GetObstaclePrefabById(string obstacleId)
    {
        if (obstaclePrefabs == null || string.IsNullOrEmpty(obstacleId))
        {
            return null;
        }

        for (int i = 0; i < obstaclePrefabs.Count; i++)
        {
            GameObject prefab = obstaclePrefabs[i];
            if (prefab == null) continue;

            if (string.Equals(prefab.name, obstacleId, System.StringComparison.OrdinalIgnoreCase))
            {
                return prefab;
            }

            LevelObstacle marker = prefab.GetComponent<LevelObstacle>();
            if (marker != null &&
                !string.IsNullOrEmpty(marker.obstacleId) &&
                string.Equals(marker.obstacleId, obstacleId, System.StringComparison.OrdinalIgnoreCase))
            {
                return prefab;
            }
        }
        return null;
    }

    /// <summary>
    /// Returns the Unity project asset path for the currently configured level pack folder.
    /// </summary>
    public string GetActiveLevelFolderPath()
    {
        if (string.IsNullOrWhiteSpace(activeLevelFolder))
        {
            return LevelsRootFolder;
        }

        string cleaned = activeLevelFolder.Trim().Replace('\\', '/').Trim('/');
        if (string.IsNullOrEmpty(cleaned))
        {
            return LevelsRootFolder;
        }
        return $"{LevelsRootFolder}/{cleaned}";
    }

    /// <summary>
    /// Validates whether an asset name matches "Lv%d" or "&lt;prefix&gt;.Lv%d"
    /// (exact "Lv" token followed only by ASCII digits, with an optional dot-separated prefix)
    /// and outputs the parsed integer level number.
    /// </summary>
    public static bool TryParseStrictLevelNumber(string assetName, out int levelNumber)
    {
        levelNumber = -1;
        if (string.IsNullOrEmpty(assetName))
        {
            return false;
        }

        string token = assetName;
        int lastDot = assetName.LastIndexOf('.');
        if (lastDot >= 0)
        {
            // Require a non-empty prefix before the dot (reject ".Lv1")
            if (lastDot == 0)
            {
                return false;
            }
            token = assetName.Substring(lastDot + 1);
        }

        if (token.Length < 3 || token[0] != 'L' || token[1] != 'v')
        {
            return false;
        }

        for (int i = 2; i < token.Length; i++)
        {
            char c = token[i];
            if (c < '0' || c > '9')
            {
                return false;
            }
        }

        return int.TryParse(
            token.Substring(2),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out levelNumber);
    }

#if UNITY_EDITOR
    /// <summary>
    /// Lists all available subfolder relative paths under Assets/Resources/Levels/ (plus "" for the root folder).
    /// </summary>
    public static List<string> GetAvailableLevelFolders()
    {
        List<string> folders = new List<string> { string.Empty };

        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        string levelsFullPath = Path.Combine(projectRoot, LevelsRootFolder.Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(levelsFullPath))
        {
            return folders;
        }

        string[] subDirs = Directory.GetDirectories(levelsFullPath, "*", SearchOption.AllDirectories);
        Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);

        foreach (string dir in subDirs)
        {
            string relative = dir.Substring(levelsFullPath.Length)
                .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Replace('\\', '/');
            if (!string.IsNullOrEmpty(relative))
            {
                folders.Add(relative);
            }
        }

        return folders;
    }

    /// <summary>
    /// Scans the activeLevelFolder (non-recursively) for LevelData assets named "Lv%d" or "&lt;prefix&gt;.Lv%d",
    /// sorts them numerically, binds them to the levels list, and optionally chains prerequisiteLevel sequentially.
    /// </summary>
    public int SyncLevelsFromActiveFolder(bool saveAssets = true)
    {
        string targetFolder = GetActiveLevelFolderPath();
        if (!AssetDatabase.IsValidFolder(targetFolder))
        {
            Debug.LogWarning($"[LevelDatabase] Level folder does not exist: '{targetFolder}'.");
            return 0;
        }

        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        string fullDiskPath = Path.Combine(projectRoot, targetFolder.Replace('/', Path.DirectorySeparatorChar));
        if (!Directory.Exists(fullDiskPath))
        {
            Debug.LogWarning($"[LevelDatabase] Disk directory not found: '{fullDiskPath}'.");
            return 0;
        }

        List<(int num, LevelData data)> matched = new List<(int, LevelData)>();
        string[] assetFiles = Directory.GetFiles(fullDiskPath, "*.asset", SearchOption.TopDirectoryOnly);

        foreach (string filePath in assetFiles)
        {
            string fileNameNoExt = Path.GetFileNameWithoutExtension(filePath);
            if (!TryParseStrictLevelNumber(fileNameNoExt, out int levelNum))
            {
                continue;
            }

            string unityAssetPath = $"{targetFolder}/{Path.GetFileName(filePath)}";
            LevelData levelData = AssetDatabase.LoadAssetAtPath<LevelData>(unityAssetPath);
            if (levelData != null)
            {
                matched.Add((levelNum, levelData));
            }
        }

        matched.Sort((a, b) =>
        {
            int cmp = a.num.CompareTo(b.num);
            return cmp != 0 ? cmp : string.Compare(a.data.name, b.data.name, StringComparison.OrdinalIgnoreCase);
        });

        Undo.RecordObject(this, "Sync Levels From Folder");
        if (levels == null)
        {
            levels = new List<LevelData>();
        }
        levels.Clear();

        for (int i = 0; i < matched.Count; i++)
        {
            LevelData current = matched[i].data;
            levels.Add(current);

            if (autoAssignPrerequisites)
            {
                LevelData expectedPrereq = (i == 0) ? null : matched[i - 1].data;
                if (current.prerequisiteLevel != expectedPrereq)
                {
                    Undo.RecordObject(current, "Auto-Assign Level Prerequisite");
                    current.prerequisiteLevel = expectedPrereq;
                    EditorUtility.SetDirty(current);
                }
            }
        }

        EditorUtility.SetDirty(this);
        if (saveAssets)
        {
            AssetDatabase.SaveAssets();
        }

        string rangeSummary = matched.Count > 0
            ? $"Lv{matched[0].num} ~ Lv{matched[matched.Count - 1].num}"
            : "none";
        Debug.Log($"[LevelDatabase] Synced {matched.Count} level(s) ({rangeSummary}) from '{targetFolder}' (autoAssignPrerequisites={autoAssignPrerequisites}).");
        return matched.Count;
    }
#endif
}
