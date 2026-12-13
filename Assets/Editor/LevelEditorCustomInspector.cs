using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Custom Inspector for DrawManager providing live dynamic pen UI preview and one-click PenContainer migration.
/// </summary>
[CustomEditor(typeof(DrawManager))]
public class DrawManagerInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawManager drawManager = (DrawManager)target;
        if (drawManager == null)
        {
            DrawDefaultInspector();
            return;
        }

        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();
        bool changed = EditorGUI.EndChangeCheck();

        if (changed && drawManager.penContainer != null)
        {
            drawManager.RebuildPenUI();
            if (!Application.isPlaying)
            {
                EditorSceneManager.MarkSceneDirty(drawManager.gameObject.scene);
            }
        }

        EditorGUILayout.Space(8);
        if (drawManager.penContainer == null)
        {
            EditorGUILayout.HelpBox(
                "PenContainer is not assigned yet. Click below to create a dynamic PenContainer in Canvas and remove legacy Pen1/Pen2 objects.",
                MessageType.Warning);

            GUI.backgroundColor = new Color(0.6f, 0.95f, 0.6f);
            if (GUILayout.Button("Migrate Pen UI to Dynamic PenContainer", GUILayout.Height(28)))
            {
                InGameUILayoutSetup.MigratePenUIToDynamicContainerMenu();
            }
            GUI.backgroundColor = Color.white;
        }
        else
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Pen UI Preview", GUILayout.Height(24)))
            {
                drawManager.RebuildPenUI();
                if (!Application.isPlaying)
                {
                    EditorSceneManager.MarkSceneDirty(drawManager.gameObject.scene);
                }
            }

            GUI.backgroundColor = new Color(0.75f, 0.92f, 1f);
            if (GUILayout.Button("Capture Positions from Scene", GUILayout.Height(24)))
            {
                Undo.RecordObject(drawManager, "Capture Custom Pen Positions");
                if (drawManager.CaptureCurrentPenPositionsFromScene())
                {
                    EditorUtility.SetDirty(drawManager);
                    if (!Application.isPlaying)
                    {
                        EditorSceneManager.MarkSceneDirty(drawManager.gameObject.scene);
                    }
                    Debug.Log($"[DrawManager] Captured custom pen position(s) for {drawManager.MaxPens}-pen layout.");
                }
                else
                {
                    Debug.LogWarning("[DrawManager] Capture only applies when 1 or 2 active pen slots are present in PenContainer.");
                }
            }
            GUI.backgroundColor = Color.white;
            EditorGUILayout.EndHorizontal();
        }
    }
}

/// <summary>
/// Custom Inspector for LevelDatabase allowing one-click switching between level pack folders
/// under Assets/Resources/Levels/ with automatic "Lv%d" numeric sorting and prerequisite chaining.
/// </summary>
[CustomEditor(typeof(LevelDatabase))]
public class LevelDatabaseInspector : Editor
{
    public override void OnInspectorGUI()
    {
        LevelDatabase db = (LevelDatabase)target;
        if (db == null)
        {
            DrawDefaultInspector();
            return;
        }

        EditorGUILayout.LabelField("Quick Level Pack Switcher (Assets/Resources/Levels)", EditorStyles.boldLabel);

        List<string> availableFolders = LevelDatabase.GetAvailableLevelFolders();
        string[] displayNames = new string[availableFolders.Count];
        int currentIndex = -1;
        string normalizedActive = string.IsNullOrWhiteSpace(db.activeLevelFolder)
            ? string.Empty
            : db.activeLevelFolder.Trim().Replace('\\', '/').Trim('/');

        for (int i = 0; i < availableFolders.Count; i++)
        {
            displayNames[i] = string.IsNullOrEmpty(availableFolders[i])
                ? "(Root: Assets/Resources/Levels)"
                : availableFolders[i];

            if (string.Equals(availableFolders[i], normalizedActive, System.StringComparison.OrdinalIgnoreCase))
            {
                currentIndex = i;
            }
        }

        EditorGUI.BeginChangeCheck();
        int nextIndex = EditorGUILayout.Popup("Select Level Folder", currentIndex, displayNames);
        if (EditorGUI.EndChangeCheck() && nextIndex >= 0 && nextIndex < availableFolders.Count)
        {
            Undo.RecordObject(db, "Switch LevelDatabase Active Folder");
            db.activeLevelFolder = availableFolders[nextIndex];
            db.SyncLevelsFromActiveFolder(saveAssets: true);
        }

        GUI.backgroundColor = new Color(0.6f, 0.95f, 0.6f);
        if (GUILayout.Button("Sync Levels & Prerequisites from Active Folder", GUILayout.Height(30)))
        {
            db.SyncLevelsFromActiveFolder(saveAssets: true);
        }
        GUI.backgroundColor = Color.white;

        if (!string.IsNullOrEmpty(normalizedActive))
        {
            string suggestedPrefix = normalizedActive.Replace('/', '.');
            if (GUILayout.Button($"Batch Rename Active Folder Assets to '{suggestedPrefix}.LvN'", GUILayout.Height(24)))
            {
                if (EditorUtility.DisplayDialog(
                    "Batch Rename Level Assets",
                    $"Rename matching 'Lv<number>' assets in '{db.GetActiveLevelFolderPath()}' to '{suggestedPrefix}.Lv<number>'?\n\n" +
                    "Unity GUID references and each level's LevelName field will be preserved.",
                    "Rename",
                    "Cancel"))
                {
                    int renamed = LevelEditorMenuTools.BatchPrefixLevelsInFolder(db.GetActiveLevelFolderPath(), suggestedPrefix);
                    if (renamed > 0)
                    {
                        db.SyncLevelsFromActiveFolder(saveAssets: true);
                    }
                }
            }
        }

        int count = db.levels != null ? db.levels.Count : 0;
        string activePath = db.GetActiveLevelFolderPath();
        string prereqMode = db.autoAssignPrerequisites ? "Auto-chained (previous level)" : "Manual";
        EditorGUILayout.HelpBox(
            $"Active Folder: {activePath}\n" +
            $"Filter: 'Lv<number>' or '<prefix>.Lv<number>' (sorted numerically) | Bound: {count} level(s)\n" +
            $"Prerequisites: {prereqMode}",
            MessageType.Info);

        EditorGUILayout.Space(8);
        DrawDefaultInspector();
    }
}

/// <summary>
/// Custom Inspector for CoverUIManager providing panel preview buttons and progress reset.
/// </summary>
[CustomEditor(typeof(CoverUIManager))]
public class CoverUIManagerInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        CoverUIManager manager = (CoverUIManager)target;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Main Menu Panel Preview", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Switch Active Panel in Scene View:", EditorStyles.miniBoldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("1. Main Title", GUILayout.Height(26)))
        {
            manager.ShowMainMenuPanel();
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        }
        if (GUILayout.Button("2. Level Select", GUILayout.Height(26)))
        {
            manager.ShowLevelSelectPanel();
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        }
        if (GUILayout.Button("3. Dress-Up", GUILayout.Height(26)))
        {
            manager.ShowDressUpPanel();
            EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(6);
        GUI.backgroundColor = new Color(1f, 0.8f, 0.75f);
        if (GUILayout.Button("Reset Saved Player Currency & Level Progress", GUILayout.Height(24)))
        {
            PlayerProgressManager.ResetAllProgress();
        }
        GUI.backgroundColor = Color.white;
    }
}

/// <summary>
/// Custom Inspector for LevelEditorManager providing one-click level export, load, and monster spawning tools.
/// </summary>
[CustomEditor(typeof(LevelEditorManager))]
public class LevelEditorManagerInspector : Editor
{
    private const string ActiveFolderOnlyPrefKey = "FeedMe_LevelEditor_ActiveFolderOnly";

    public override void OnInspectorGUI()
    {
        LevelEditorManager manager = (LevelEditorManager)target;
        DrawTargetLevelSelector(manager);

        EditorGUILayout.Space(6);
        DrawDefaultInspector();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Level Editor Actions", EditorStyles.boldLabel);

        GUI.backgroundColor = new Color(0.6f, 0.95f, 0.6f);
        if (GUILayout.Button("Export Current Scene to LevelData", GUILayout.Height(32)))
        {
            manager.ExportCurrentSceneToAsset();
        }

        GUI.backgroundColor = new Color(0.65f, 0.85f, 1f);
        EditorGUI.BeginDisabledGroup(manager.targetLevelData == null);
        if (GUILayout.Button("Load Target LevelData into Scene", GUILayout.Height(28)))
        {
            if (EditorUtility.DisplayDialog(
                "Load LevelData into Scene",
                $"Replace current scene monsters and candy waves with '{manager.targetLevelData.levelName}'?",
                "Load",
                "Cancel"))
            {
                manager.ApplyLevelDataToScene(manager.targetLevelData);
            }
        }
        EditorGUI.EndDisabledGroup();

        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Monster Spawning & Scene Sync", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = new Color(1f, 0.75f, 0.85f);
        if (GUILayout.Button("+ Spawn Pink Monster", GUILayout.Height(26)))
        {
            manager.SpawnNewMonsterInEditor(MonsterType.Pink);
        }

        GUI.backgroundColor = new Color(0.7f, 0.85f, 1f);
        if (GUILayout.Button("+ Spawn Blue Monster", GUILayout.Height(26)))
        {
            manager.SpawnNewMonsterInEditor(MonsterType.Blue);
        }
        EditorGUILayout.EndHorizontal();

        GUI.backgroundColor = Color.white;
        if (GUILayout.Button("Sync Scene Monsters to GameFlowManager", GUILayout.Height(24)))
        {
            manager.SyncSceneMonstersToGameFlowManager();
            EditorUtility.SetDirty(manager.gameFlowManager);
        }

        LevelDatabase dbForBubbleCheck = manager.Database;
        bool needsSpeechBubbleSetup = dbForBubbleCheck == null ||
            dbForBubbleCheck.speechBubbleLeftPrefab == null ||
            dbForBubbleCheck.speechBubbleRightPrefab == null;
        GUI.backgroundColor = needsSpeechBubbleSetup ? new Color(1f, 0.9f, 0.55f) : Color.white;
        if (GUILayout.Button("Rebuild SpeechBubble (Left/Right) & MonsterGroup Prefabs", GUILayout.Height(24)))
        {
            SpeechBubblePrefabBuilder.BuildAllAndMigrateScene();
            GUIUtility.ExitGUI();
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Obstacle Palette (Spawn in Scene)", EditorStyles.boldLabel);
        LevelDatabase db = manager.Database;
        if (db != null && db.obstaclePrefabs != null && db.obstaclePrefabs.Count > 0)
        {
            int colCount = 0;
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < db.obstaclePrefabs.Count; i++)
            {
                GameObject obsPrefab = db.obstaclePrefabs[i];
                if (obsPrefab == null) continue;

                GUI.backgroundColor = new Color(0.85f, 0.93f, 1f);
                if (GUILayout.Button($"+ {obsPrefab.name}", GUILayout.Height(26)))
                {
                    manager.SpawnNewObstacleInEditor(obsPrefab);
                }
                colCount++;

                if (colCount % 2 == 0)
                {
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                }
            }
            EditorGUILayout.EndHorizontal();
            GUI.backgroundColor = Color.white;
        }
        else
        {
            EditorGUILayout.HelpBox(
                "No obstacle prefabs registered yet. Create an obstacle in the scene, attach LevelObstacle, " +
                "and click 'Save as Obstacle Prefab & Register in Palette'.",
                MessageType.Info);
        }

        EditorGUILayout.BeginHorizontal();
        if (db != null && GUILayout.Button("Select LevelDatabase (Palette)", GUILayout.Height(22)))
        {
            Selection.activeObject = db;
            EditorGUIUtility.PingObject(db);
        }
        if (GUILayout.Button("Open AudioDatabase (SFX / BGM)", GUILayout.Height(22)))
        {
            AudioDatabaseMenuTools.OpenAudioDatabase();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Framed Play Area Tools", EditorStyles.boldLabel);
        Rect playArea = manager.GetPlayAreaWorldRect();
        EditorGUILayout.HelpBox(
            $"Framed Play Area World Bounds:\nX: [{playArea.xMin:F2}, {playArea.xMax:F2}] (Center: {playArea.center.x:F2})\nY: [{playArea.yMin:F2}, {playArea.yMax:F2}]",
            MessageType.Info);

        List<GameObject> outOfBounds = manager.GetOutOfBoundsSceneObjects();
        if (outOfBounds.Count > 0)
        {
            string names = string.Join(", ", outOfBounds.ConvertAll(o => o.name));
            EditorGUILayout.HelpBox(
                $"{outOfBounds.Count} object(s) outside the framed play area: {names}",
                MessageType.Warning);
        }

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Center Pipe & SpawnPoint", GUILayout.Height(26)))
        {
            manager.CenterPipeInPlayArea();
        }
        GUI.backgroundColor = outOfBounds.Count > 0 ? new Color(1f, 0.85f, 0.55f) : Color.white;
        if (GUILayout.Button("Clamp Out-of-Bounds Objects", GUILayout.Height(26)))
        {
            int count = manager.ClampOutOfBoundsObjectsToPlayArea();
            Debug.Log($"[LevelEditorManager] Clamped {count} object(s) inside the framed play area.");
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();
    }

    private static void DrawTargetLevelSelector(LevelEditorManager manager)
    {
        if (manager == null) return;

        LevelDatabase db = manager.Database;
        bool activeFolderOnly = EditorPrefs.GetBool(ActiveFolderOnlyPrefKey, false);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Target Level Selector", EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();
        bool nextActiveOnly = EditorGUILayout.ToggleLeft("Active Folder Only", activeFolderOnly, GUILayout.Width(130));
        if (EditorGUI.EndChangeCheck())
        {
            activeFolderOnly = nextActiveOnly;
            EditorPrefs.SetBool(ActiveFolderOnlyPrefKey, activeFolderOnly);
        }
        EditorGUILayout.EndHorizontal();

        string searchFolder = (activeFolderOnly && db != null)
            ? db.GetActiveLevelFolderPath()
            : LevelDatabase.LevelsRootFolder;

        List<(LevelData asset, string relFolder, string displayLabel)> entries = CollectLevelEntries(searchFolder, activeFolderOnly);

        string[] popupOptions = new string[entries.Count + 1];
        popupOptions[0] = "(None)";
        int selectedIndex = 0;

        for (int i = 0; i < entries.Count; i++)
        {
            popupOptions[i + 1] = entries[i].displayLabel;
            if (manager.targetLevelData == entries[i].asset)
            {
                selectedIndex = i + 1;
            }
        }

        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        int nextSelection = EditorGUILayout.Popup("Target Level", selectedIndex, popupOptions);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(manager, "Select Target LevelData");
            manager.targetLevelData = nextSelection > 0 ? entries[nextSelection - 1].asset : null;
            EditorUtility.SetDirty(manager);
            if (!Application.isPlaying)
            {
                EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
            }
        }

        EditorGUI.BeginDisabledGroup(manager.targetLevelData == null);
        if (GUILayout.Button("Ping", GUILayout.Width(44)))
        {
            EditorGUIUtility.PingObject(manager.targetLevelData);
        }
        EditorGUI.EndDisabledGroup();
        EditorGUILayout.EndHorizontal();

        if (manager.targetLevelData != null)
        {
            string currentPath = AssetDatabase.GetAssetPath(manager.targetLevelData);
            EditorGUILayout.LabelField($"Path: {currentPath}", EditorStyles.miniLabel);
        }
        else if (activeFolderOnly && db != null)
        {
            EditorGUILayout.LabelField($"Filter Folder: {searchFolder}", EditorStyles.miniLabel);
        }

        EditorGUILayout.EndVertical();
    }

    private static List<(LevelData asset, string relFolder, string displayLabel)> CollectLevelEntries(
        string rootSearchFolder,
        bool flatLabels)
    {
        List<(LevelData asset, string relFolder, string displayLabel)> results =
            new List<(LevelData, string, string)>();

        if (!AssetDatabase.IsValidFolder(rootSearchFolder))
        {
            return results;
        }

        string[] guids = AssetDatabase.FindAssets("t:LevelData", new[] { rootSearchFolder });
        string levelsRootPrefix = LevelDatabase.LevelsRootFolder + "/";

        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(assetPath)) continue;

            // When filtering Active Folder Only, stay non-recursive (exclude nested test subfolders)
            if (flatLabels)
            {
                string dirPath = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
                if (!string.Equals(dirPath, rootSearchFolder, System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
            }

            LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(assetPath);
            if (data == null) continue;

            string dir = Path.GetDirectoryName(assetPath)?.Replace('\\', '/') ?? string.Empty;
            string relFolder = string.Empty;
            if (dir.StartsWith(levelsRootPrefix, System.StringComparison.OrdinalIgnoreCase))
            {
                relFolder = dir.Substring(levelsRootPrefix.Length);
            }
            else if (!string.Equals(dir, LevelDatabase.LevelsRootFolder, System.StringComparison.OrdinalIgnoreCase))
            {
                relFolder = dir;
            }

            string folderGroup = string.IsNullOrEmpty(relFolder) ? "(Root)" : relFolder;
            string label = flatLabels ? data.name : $"{folderGroup}/{data.name}";
            results.Add((data, relFolder, label));
        }

        results.Sort((a, b) =>
        {
            int folderCmp = string.Compare(a.relFolder, b.relFolder, System.StringComparison.OrdinalIgnoreCase);
            if (folderCmp != 0) return folderCmp;

            bool aHasNum = LevelDatabase.TryParseStrictLevelNumber(a.asset.name, out int aNum);
            bool bHasNum = LevelDatabase.TryParseStrictLevelNumber(b.asset.name, out int bNum);
            if (aHasNum && bHasNum)
            {
                int numCmp = aNum.CompareTo(bNum);
                if (numCmp != 0) return numCmp;
            }
            else if (aHasNum != bHasNum)
            {
                return aHasNum ? -1 : 1;
            }

            return string.Compare(a.asset.name, b.asset.name, System.StringComparison.OrdinalIgnoreCase);
        });

        return results;
    }
}

/// <summary>
/// Custom Inspector for Monster providing Left/Right SpeechBubble switching, vertical offset adjustment,
/// and quick access to the separate Left and Right SpeechBubble prefabs.
/// </summary>
[CustomEditor(typeof(Monster))]
public class MonsterInspector : Editor
{
    public override void OnInspectorGUI()
    {
        Monster monster = (Monster)target;

        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();
        bool changed = EditorGUI.EndChangeCheck();

        if (changed && !PrefabUtility.IsPartOfPrefabAsset(monster.gameObject))
        {
            ApplySpeechBubbleChangeWithUndo(monster, "Update Monster Speech Bubble");
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Speech Bubble Quick Controls", EditorStyles.boldLabel);

        bool isPrefabAsset = PrefabUtility.IsPartOfPrefabAsset(monster.gameObject);
        if (monster.speechBubbleLeft == null || monster.speechBubbleRight == null)
        {
            EditorGUILayout.HelpBox(
                "This monster is not linked to the new Left/Right SpeechBubble nested prefabs yet. " +
                "Click below to build SpeechBubble_Left & SpeechBubble_Right prefabs and migrate MonsterGroup prefabs.",
                MessageType.Warning);
            GUI.backgroundColor = new Color(1f, 0.9f, 0.55f);
            if (GUILayout.Button("Build & Link Left/Right SpeechBubble Prefabs", GUILayout.Height(28)))
            {
                SpeechBubblePrefabBuilder.BuildAllAndMigrateScene();
                GUIUtility.ExitGUI();
            }
            GUI.backgroundColor = Color.white;
        }

        if (isPrefabAsset)
        {
            EditorGUILayout.HelpBox("Open this prefab in Prefab Mode to interactively preview Speech Bubble side and vertical offset.", MessageType.Info);
        }

        EditorGUI.BeginDisabledGroup(isPrefabAsset);
        bool isLeft = monster.speechBubbleSide == SpeechBubbleDirection.LeftOfMonster;

        EditorGUILayout.BeginHorizontal();
        GUI.backgroundColor = isLeft ? new Color(0.65f, 0.95f, 0.7f) : Color.white;
        if (GUILayout.Button("<- Bubble Left", GUILayout.Height(26)))
        {
            RecordSpeechBubbleUndo(monster, "Move Speech Bubble Left");
            monster.SetSpeechBubbleSide(SpeechBubbleDirection.LeftOfMonster, LevelDatabase.Instance);
            MarkMonsterAndBubblesDirty(monster);
        }

        GUI.backgroundColor = !isLeft ? new Color(0.65f, 0.95f, 0.7f) : Color.white;
        if (GUILayout.Button("Bubble Right ->", GUILayout.Height(26)))
        {
            RecordSpeechBubbleUndo(monster, "Move Speech Bubble Right");
            monster.SetSpeechBubbleSide(SpeechBubbleDirection.RightOfMonster, LevelDatabase.Instance);
            MarkMonsterAndBubblesDirty(monster);
        }
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        EditorGUI.BeginChangeCheck();
        float newVerticalOffset = EditorGUILayout.Slider("Vertical Offset", monster.speechBubbleVerticalOffset, -2.5f, 2.5f);
        if (EditorGUI.EndChangeCheck())
        {
            RecordSpeechBubbleUndo(monster, "Adjust Speech Bubble Vertical Offset");
            monster.SetSpeechBubbleVerticalOffset(newVerticalOffset, LevelDatabase.Instance);
            MarkMonsterAndBubblesDirty(monster);
        }

        if (GUILayout.Button("Reset", GUILayout.Width(52)))
        {
            RecordSpeechBubbleUndo(monster, "Reset Speech Bubble Vertical Offset");
            monster.SetSpeechBubbleVerticalOffset(0f, LevelDatabase.Instance);
            MarkMonsterAndBubblesDirty(monster);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Refresh Bubble Layout", GUILayout.Height(22)))
        {
            ApplySpeechBubbleChangeWithUndo(monster, "Refresh Speech Bubble Layout");
        }
        EditorGUI.EndDisabledGroup();

        LevelDatabase db = LevelDatabase.Instance;
        if (db != null && db.speechBubbleLeftPrefab != null && GUILayout.Button("Ping Left Prefab", GUILayout.Height(22)))
        {
            EditorGUIUtility.PingObject(db.speechBubbleLeftPrefab);
        }
        if (db != null && db.speechBubbleRightPrefab != null && GUILayout.Button("Ping Right Prefab", GUILayout.Height(22)))
        {
            EditorGUIUtility.PingObject(db.speechBubbleRightPrefab);
        }
        EditorGUILayout.EndHorizontal();
    }

    private static void ApplySpeechBubbleChangeWithUndo(Monster monster, string undoName)
    {
        RecordSpeechBubbleUndo(monster, undoName);
        monster.RefreshSpeechBubble(LevelDatabase.Instance);
        MarkMonsterAndBubblesDirty(monster);
    }

    private static void RecordSpeechBubbleUndo(Monster monster, string undoName)
    {
        Undo.RecordObject(monster, undoName);
        if (monster.speechBubbleLeft != null)
        {
            Undo.RecordObject(monster.speechBubbleLeft.gameObject, undoName);
            Undo.RecordObject(monster.speechBubbleLeft.transform, undoName);
        }
        if (monster.speechBubbleRight != null)
        {
            Undo.RecordObject(monster.speechBubbleRight.gameObject, undoName);
            Undo.RecordObject(monster.speechBubbleRight.transform, undoName);
        }
    }

    private static void MarkMonsterAndBubblesDirty(Monster monster)
    {
        EditorUtility.SetDirty(monster);
        if (monster.speechBubbleLeft != null) EditorUtility.SetDirty(monster.speechBubbleLeft.gameObject);
        if (monster.speechBubbleRight != null) EditorUtility.SetDirty(monster.speechBubbleRight.gameObject);
        if (!Application.isPlaying && monster.gameObject.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(monster.gameObject.scene);
        }
    }
}

/// <summary>
/// Custom Inspector for LevelObstacle providing one-click prefab creation, palette registration,
/// and live visibility of per-level custom script parameter overrides.
/// </summary>
[CustomEditor(typeof(LevelObstacle))]
public class LevelObstacleInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        LevelObstacle obstacle = (LevelObstacle)target;
        if (obstacle == null) return;

        bool isPrefabAsset = PrefabUtility.IsPartOfPrefabAsset(obstacle.gameObject);
        GameObject resolvedPrefab = isPrefabAsset ? obstacle.gameObject : obstacle.ResolveSourcePrefab();

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Obstacle Prefab & Override Status", EditorStyles.boldLabel);

        if (isPrefabAsset)
        {
            EditorGUILayout.HelpBox(
                "Editing Obstacle Prefab Asset. Changes here apply as defaults to all levels using this prefab.",
                MessageType.Info);

            DrawPaletteRegistrationButton(obstacle.gameObject);
            return;
        }

        if (obstacle.IsNestedObstacle())
        {
            LevelObstacle rootObstacle = obstacle.GetRootObstacle();
            string parentName = rootObstacle != null ? rootObstacle.gameObject.name : "Parent";
            EditorGUILayout.HelpBox(
                $"This LevelObstacle is nested inside parent obstacle '{parentName}'. " +
                "It belongs to the parent prefab and is automatically skipped during standalone level export, clear, and bounds clamping.",
                MessageType.Info);

            if (rootObstacle != null && GUILayout.Button($"Select Parent Obstacle ({parentName})", GUILayout.Height(24)))
            {
                Selection.activeGameObject = rootObstacle.gameObject;
                EditorGUIUtility.PingObject(rootObstacle.gameObject);
            }
            return;
        }

        if (resolvedPrefab != null)
        {
            if (obstacle.sourcePrefab == null)
            {
                EditorGUILayout.HelpBox(
                    $"Auto-linked to Prefab '{resolvedPrefab.name}'. Custom scripts, child objects, and per-level Inspector overrides will be saved on Export.",
                    MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    $"Linked to Prefab '{resolvedPrefab.name}'. Any modified fields on custom scripts will be saved per-level on Export.",
                    MessageType.Info);
            }

            // Preview detected per-level script overrides
            List<ObstacleParamOverride> overrides = obstacle.CaptureParamOverrides(resolvedPrefab);
            if (overrides.Count > 0)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine($"Detected {overrides.Count} per-level script override(s):");
                for (int i = 0; i < overrides.Count; i++)
                {
                    ObstacleParamOverride ov = overrides[i];
                    string shortType = ov.componentType;
                    int dotIdx = shortType.LastIndexOf('.');
                    if (dotIdx >= 0) shortType = shortType.Substring(dotIdx + 1);
                    sb.AppendLine($"  - {shortType}.{ov.fieldName} = {FormatOverrideValue(ov)}");
                }
                EditorGUILayout.HelpBox(sb.ToString().TrimEnd(), MessageType.None);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Ping Prefab Asset", GUILayout.Height(24)))
            {
                EditorGUIUtility.PingObject(resolvedPrefab);
            }
            if (PrefabUtility.IsPartOfPrefabInstance(obstacle.gameObject))
            {
                if (GUILayout.Button("Apply Changes to Prefab", GUILayout.Height(24)))
                {
                    if (EditorUtility.DisplayDialog(
                        "Apply Obstacle Changes to Prefab",
                        $"Apply this instance's changes back to '{resolvedPrefab.name}'? This updates default values for all levels using this prefab.",
                        "Apply",
                        "Cancel"))
                    {
                        PrefabUtility.ApplyPrefabInstance(obstacle.gameObject, InteractionMode.UserAction);
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            DrawPaletteRegistrationButton(resolvedPrefab);
        }
        else
        {
            if (obstacle.HasCustomLogicOrChildren())
            {
                EditorGUILayout.HelpBox(
                    "This obstacle has custom scripts, child objects, or extra components, but is NOT saved as a Prefab yet! " +
                    "Click the button below to save it as a Prefab so all scripts and child objects are preserved when exporting levels.",
                    MessageType.Warning);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Simple Sprite + BoxCollider2D obstacle (not yet a Prefab). You can export it as-is, or save it as a reusable Obstacle Prefab below.",
                    MessageType.Info);
            }

            GUI.backgroundColor = new Color(0.6f, 0.95f, 0.6f);
            if (GUILayout.Button("Save as Obstacle Prefab & Register in Palette", GUILayout.Height(30)))
            {
                LevelEditorMenuTools.SaveGameObjectAsObstaclePrefab(obstacle.gameObject);
            }
            GUI.backgroundColor = Color.white;
        }
    }

    private static void DrawPaletteRegistrationButton(GameObject prefabAsset)
    {
        LevelDatabase db = LevelDatabase.Instance;
        if (db == null || prefabAsset == null) return;

        bool isRegistered = db.obstaclePrefabs != null && db.obstaclePrefabs.Contains(prefabAsset);
        if (!isRegistered)
        {
            GUI.backgroundColor = new Color(0.75f, 0.9f, 1f);
            if (GUILayout.Button("Register in LevelDatabase Obstacle Palette", GUILayout.Height(24)))
            {
                Undo.RecordObject(db, "Register Obstacle Prefab");
                if (db.obstaclePrefabs == null) db.obstaclePrefabs = new List<GameObject>();
                db.obstaclePrefabs.Add(prefabAsset);
                EditorUtility.SetDirty(db);
                AssetDatabase.SaveAssets();
                Debug.Log($"[LevelObstacle] Registered '{prefabAsset.name}' in LevelDatabase Obstacle Palette.");
            }
            GUI.backgroundColor = Color.white;
        }
    }

    private static string FormatOverrideValue(ObstacleParamOverride ov)
    {
        switch (ov.valueType)
        {
            case ObstacleParamValueType.Int:
            case ObstacleParamValueType.Enum:
                return ov.intValue.ToString();
            case ObstacleParamValueType.Float:
                return ov.floatValue.ToString("0.###");
            case ObstacleParamValueType.Bool:
                return ov.boolValue.ToString();
            case ObstacleParamValueType.String:
                return $"\"{ov.stringValue}\"";
            case ObstacleParamValueType.Vector2:
                return $"({ov.vectorValue.x:0.##}, {ov.vectorValue.y:0.##})";
            case ObstacleParamValueType.Vector3:
                return $"({ov.vectorValue.x:0.##}, {ov.vectorValue.y:0.##}, {ov.vectorValue.z:0.##})";
            case ObstacleParamValueType.Color:
                return ov.colorValue.ToString();
            case ObstacleParamValueType.ObjectRef:
                return ov.objectValue != null ? ov.objectValue.name : "None";
            default:
                return "?";
        }
    }
}

/// <summary>
/// Editor menu utilities for opening the LevelEditor scene and batch-exporting existing scenes.
/// </summary>
public static class LevelEditorMenuTools
{
    [MenuItem("Tools/Level Editor/Open LevelEditor Scene")]
    public static void OpenLevelEditorScene()
    {
        string scenePath = "Assets/Scenes/LevelEditor.unity";
        if (File.Exists(scenePath))
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(scenePath);
            }
        }
        else
        {
            Debug.LogWarning($"Scene not found at {scenePath}");
        }
    }

    [MenuItem("Tools/Level Editor/Sync LevelDatabase from Active Folder")]
    public static void SyncLevelDatabaseFromActiveFolderMenu()
    {
        LevelDatabase db = LevelDatabase.Instance;
        if (db == null)
        {
            Debug.LogError("[LevelEditorMenuTools] LevelDatabase not found at Assets/Resources/LevelDatabase.asset.");
            return;
        }

        db.SyncLevelsFromActiveFolder(saveAssets: true);
        Selection.activeObject = db;
        EditorGUIUtility.PingObject(db);
    }

    [MenuItem("Tools/Level Editor/Batch Export Existing Scenes (Level_1 ~ Level_3)")]
    public static void BatchExportExistingLevelScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string originalScenePath = SceneManager.GetActiveScene().path;
        string[] sceneNames = { "Level_1", "Level_2", "Level_3" };

        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Levels"))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "Levels");
        }

        LevelDatabase db = LevelDatabase.Instance;
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<LevelDatabase>();
            AssetDatabase.CreateAsset(db, "Assets/Resources/LevelDatabase.asset");
        }

        foreach (string levelName in sceneNames)
        {
            string scenePath = $"Assets/Scenes/{levelName}.unity";
            if (!File.Exists(scenePath)) continue;

            EditorSceneManager.OpenScene(scenePath);

            string assetPath = $"Assets/Resources/Levels/{levelName}.asset";
            LevelData levelData = AssetDatabase.LoadAssetAtPath<LevelData>(assetPath);
            if (levelData == null)
            {
                levelData = ScriptableObject.CreateInstance<LevelData>();
                AssetDatabase.CreateAsset(levelData, assetPath);
            }

            levelData.levelName = levelName;

            GameObject tempObj = new GameObject("_TempExporter");
            LevelEditorManager exporter = tempObj.AddComponent<LevelEditorManager>();
            exporter.levelDatabase = db;
            exporter.PopulateLevelDataFromScene(levelData);
            Object.DestroyImmediate(tempObj);

            EditorUtility.SetDirty(levelData);
            if (!db.levels.Contains(levelData))
            {
                db.levels.Add(levelData);
            }
        }

        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssets();

        if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
        {
            EditorSceneManager.OpenScene(originalScenePath);
        }

        Debug.Log("[LevelEditorMenuTools] Successfully exported Level_1, Level_2, and Level_3 to Assets/Resources/Levels/!");
    }

    [MenuItem("Tools/Level Editor/Batch Export Tutorial Scenes (1 ~ 7 -> Lv1 ~ Lv7)")]
    public static void BatchExportTutorialScenes1To7()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string originalScenePath = SceneManager.GetActiveScene().path;

        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Levels"))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "Levels");
        }

        LevelDatabase db = LevelDatabase.Instance;
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<LevelDatabase>();
            AssetDatabase.CreateAsset(db, "Assets/Resources/LevelDatabase.asset");
        }

        List<LevelData> exportedLevels = new List<LevelData>();

        for (int i = 1; i <= 7; i++)
        {
            string scenePath = $"Assets/Scenes/{i}.unity";
            if (!File.Exists(scenePath))
            {
                Debug.LogWarning($"[LevelEditorMenuTools] Scene not found: {scenePath}");
                continue;
            }

            EditorSceneManager.OpenScene(scenePath);

            string levelName = $"Lv{i}";
            string assetPath = $"Assets/Resources/Levels/{levelName}.asset";
            LevelData levelData = AssetDatabase.LoadAssetAtPath<LevelData>(assetPath);
            if (levelData == null)
            {
                levelData = ScriptableObject.CreateInstance<LevelData>();
                AssetDatabase.CreateAsset(levelData, assetPath);
            }

            levelData.levelName = levelName;

            GameObject tempObj = new GameObject("_TempExporter");
            LevelEditorManager exporter = tempObj.AddComponent<LevelEditorManager>();
            exporter.levelDatabase = db;
            exporter.PopulateLevelDataFromScene(levelData);
            Object.DestroyImmediate(tempObj);

            exportedLevels.Add(levelData);
        }

        // Configure prerequisite chain: Lv1 is unlocked by default, Lv2~Lv7 require the previous level
        for (int i = 0; i < exportedLevels.Count; i++)
        {
            LevelData current = exportedLevels[i];
            current.prerequisiteLevel = (i == 0) ? null : exportedLevels[i - 1];
            EditorUtility.SetDirty(current);

            if (!db.levels.Contains(current))
            {
                db.levels.Add(current);
            }
        }

        EditorUtility.SetDirty(db);
        AssetDatabase.SaveAssets();

        if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
        {
            EditorSceneManager.OpenScene(originalScenePath);
        }

        Debug.Log("[LevelEditorMenuTools] Successfully exported scenes 1~7 to Assets/Resources/Levels/Lv1~Lv7 with sequential unlock prerequisites!");
    }

    [MenuItem("Tools/Level Editor/Save Selected as Obstacle Prefab")]
    public static void SaveSelectedAsObstaclePrefabMenu()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            EditorUtility.DisplayDialog(
                "No Object Selected",
                "Please select an obstacle GameObject in the Hierarchy first.",
                "OK");
            return;
        }

        if (PrefabUtility.IsPartOfPrefabAsset(selected))
        {
            EditorUtility.DisplayDialog(
                "Already a Prefab Asset",
                "The selected object is already a Prefab asset in the Project window.",
                "OK");
            return;
        }

        SaveGameObjectAsObstaclePrefab(selected);
    }

    /// <summary>
    /// Converts a scene GameObject into a connected Prefab under Assets/Prefabs/Obstacles/,
    /// attaches and links LevelObstacle, and registers it in LevelDatabase.obstaclePrefabs.
    /// </summary>
    public static GameObject SaveGameObjectAsObstaclePrefab(GameObject sceneObj)
    {
        if (sceneObj == null) return null;

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
        {
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        }
        string obstaclesFolder = "Assets/Prefabs/Obstacles";
        if (!AssetDatabase.IsValidFolder(obstaclesFolder))
        {
            AssetDatabase.CreateFolder("Assets/Prefabs", "Obstacles");
        }

        LevelObstacle marker = sceneObj.GetComponent<LevelObstacle>();
        if (marker == null)
        {
            marker = Undo.AddComponent<LevelObstacle>(sceneObj);
        }

        string safeName = string.IsNullOrWhiteSpace(sceneObj.name) ? "Obstacle_New" : sceneObj.name.Trim();
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            safeName = safeName.Replace(invalid, '_');
        }

        if (string.IsNullOrEmpty(marker.obstacleId))
        {
            marker.obstacleId = safeName;
        }

        // Remove redundant LevelObstacle components on non-prefab-instance children so composite prefabs stay clean
        LevelObstacle[] childObstacles = sceneObj.GetComponentsInChildren<LevelObstacle>(true);
        foreach (LevelObstacle childObs in childObstacles)
        {
            if (childObs == null || childObs == marker) continue;
            if (!PrefabUtility.IsPartOfPrefabInstance(childObs.gameObject))
            {
                Undo.DestroyObjectImmediate(childObs);
            }
        }

        // Clear sourcePrefab before saving so Unity does not serialize an intra-prefab self-reference
        marker.sourcePrefab = null;

        string prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{obstaclesFolder}/{safeName}.prefab");
        GameObject prefabAsset = PrefabUtility.SaveAsPrefabAssetAndConnect(
            sceneObj,
            prefabPath,
            InteractionMode.UserAction);

        if (prefabAsset == null)
        {
            Debug.LogError($"[LevelEditorMenuTools] Failed to save obstacle prefab at {prefabPath}.");
            return null;
        }

        // Keep sourcePrefab null on the prefab asset (avoids Unity remapping self-references to scene instances on drag-and-drop)
        LevelObstacle prefabMarker = prefabAsset.GetComponent<LevelObstacle>();
        if (prefabMarker != null)
        {
            prefabMarker.sourcePrefab = null;
            if (string.IsNullOrEmpty(prefabMarker.obstacleId))
            {
                prefabMarker.obstacleId = prefabAsset.name;
            }
            PrefabUtility.SavePrefabAsset(prefabAsset);
        }

        LevelDatabase db = LevelDatabase.Instance;
        if (db != null)
        {
            Undo.RecordObject(db, "Register Obstacle Prefab in Palette");
            if (db.obstaclePrefabs == null)
            {
                db.obstaclePrefabs = new List<GameObject>();
            }
            if (!db.obstaclePrefabs.Contains(prefabAsset))
            {
                db.obstaclePrefabs.Add(prefabAsset);
                EditorUtility.SetDirty(db);
            }
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(sceneObj.scene);
        EditorGUIUtility.PingObject(prefabAsset);
        Debug.Log($"[LevelEditorMenuTools] Saved obstacle prefab '{prefabAsset.name}' to {prefabPath} and registered it in LevelDatabase.");
        return prefabAsset;
    }

    /// <summary>
    /// Batch-renames matching LevelData assets in the given folder to "&lt;prefix&gt;.Lv&lt;number&gt;"
    /// while preserving Unity GUID references and each LevelData's levelName field.
    /// </summary>
    public static int BatchPrefixLevelsInFolder(string folderAssetPath, string prefix)
    {
        if (!AssetDatabase.IsValidFolder(folderAssetPath) || string.IsNullOrWhiteSpace(prefix))
        {
            return 0;
        }

        string cleanPrefix = prefix.Trim().Trim('.');
        if (string.IsNullOrEmpty(cleanPrefix))
        {
            return 0;
        }

        string[] guids = AssetDatabase.FindAssets("t:LevelData", new[] { folderAssetPath });
        int renamedCount = 0;

        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            string dir = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (!string.Equals(dir, folderAssetPath, System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string currentName = Path.GetFileNameWithoutExtension(assetPath);
            if (!LevelDatabase.TryParseStrictLevelNumber(currentName, out int levelNum))
            {
                continue;
            }

            string desiredName = $"{cleanPrefix}.Lv{levelNum}";
            if (string.Equals(currentName, desiredName, System.StringComparison.Ordinal))
            {
                continue;
            }

            string error = AssetDatabase.RenameAsset(assetPath, desiredName);
            if (string.IsNullOrEmpty(error))
            {
                renamedCount++;
            }
            else
            {
                Debug.LogWarning($"[LevelEditorMenuTools] Failed to rename '{assetPath}' to '{desiredName}': {error}");
            }
        }

        if (renamedCount > 0)
        {
            AssetDatabase.SaveAssets();
            Debug.Log($"[LevelEditorMenuTools] Renamed {renamedCount} level asset(s) in '{folderAssetPath}' with prefix '{cleanPrefix}.'.");
        }

        return renamedCount;
    }
}
