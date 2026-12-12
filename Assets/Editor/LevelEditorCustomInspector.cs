using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Custom Inspector for CoverUIManager providing one-click UI hierarchy generation and panel preview buttons.
/// </summary>
[CustomEditor(typeof(CoverUIManager))]
public class CoverUIManagerInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        CoverUIManager manager = (CoverUIManager)target;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Main Menu UI Builder & Preview", EditorStyles.boldLabel);

        GUI.backgroundColor = new Color(0.6f, 0.95f, 0.6f);
        if (GUILayout.Button("Build / Rebuild Main Menu UI in Scene", GUILayout.Height(32)))
        {
            LevelEditorMenuTools.BuildMainMenuUIOnManager(manager);
        }

        GUI.backgroundColor = Color.white;
        EditorGUILayout.Space(4);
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
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        LevelEditorManager manager = (LevelEditorManager)target;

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

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("In-Game UI Migration", EditorStyles.boldLabel);
        GUI.backgroundColor = new Color(1f, 0.92f, 0.65f);
        if (GUILayout.Button("Step 1: Apply New In-Game Frame & HUD Layout", GUILayout.Height(28)))
        {
            InGameUILayoutSetup.ApplyStep1LayoutInActiveScene();
        }
        GUI.backgroundColor = Color.white;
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
/// Editor menu utilities for setting up the Main Menu in Level_0 and batch-exporting existing scenes.
/// </summary>
public static class LevelEditorMenuTools
{
    [MenuItem("Tools/Level Editor/Setup Level_0 as Main Menu (Build UI)")]
    public static void SetupMainMenu()
    {
        string scenePath = "Assets/Scenes/Level_0.unity";
        if (SceneManager.GetActiveScene().path != scenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            EditorSceneManager.OpenScene(scenePath);
        }

        CoverUIManager manager = Object.FindAnyObjectByType<CoverUIManager>();
        if (manager == null)
        {
            Debug.LogError("[LevelEditorMenuTools] CoverUIManager not found in Level_0!");
            return;
        }

        BuildMainMenuUIOnManager(manager);
    }

    public static void BuildMainMenuUIOnManager(CoverUIManager manager)
    {
        if (manager == null) return;

        Undo.RecordObject(manager, "Build Main Menu UI");

        Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/pic_preview_frame.png");
        Sprite boardSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/pic_board_d.png");
        Sprite startBtnSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/Cover/pic_cover_start.png");
        Sprite monsterCoverSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/Cover/pic_cover_monster.png");
        Sprite arrowSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/pic_arrow.png");
        Sprite resetSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/pic_reset.png");
        Sprite rewardIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/pic_candy_pink.png");

        if (manager.coverUIRoot != null)
        {
            manager.coverUIRoot.SetActive(true);
        }

        manager.DisableGameplayObjectsInMainMenuScene();
        manager.BuildOrBindMainMenuUI(
            frameSprite,
            boardSprite,
            startBtnSprite,
            monsterCoverSprite,
            arrowSprite,
            resetSprite,
            rewardIconSprite);

        EditorUtility.SetDirty(manager);
        if (manager.coverUIRoot != null)
        {
            EditorUtility.SetDirty(manager.coverUIRoot);
        }
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        Debug.Log("[LevelEditorMenuTools] Main Menu UI (MainMenuPanel, LevelSelectPanel, DressUpPanel) built in Level_0!");
    }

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

        // Link sourcePrefab on the saved prefab asset so all instances inherit it cleanly
        LevelObstacle prefabMarker = prefabAsset.GetComponent<LevelObstacle>();
        if (prefabMarker != null)
        {
            prefabMarker.sourcePrefab = prefabAsset;
            if (string.IsNullOrEmpty(prefabMarker.obstacleId))
            {
                prefabMarker.obstacleId = prefabAsset.name;
            }
            PrefabUtility.SavePrefabAsset(prefabAsset);
        }

        if (marker.sourcePrefab != prefabAsset)
        {
            marker.sourcePrefab = prefabAsset;
            EditorUtility.SetDirty(marker);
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
}
