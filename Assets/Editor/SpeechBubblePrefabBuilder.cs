using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the separate SpeechBubble_Left and SpeechBubble_Right prefabs with the project's handwritten font
/// and centered NumberText layout, nests both into MonsterGroup_Pink and MonsterGroup_Blue, links them in
/// LevelDatabase, and cleanly migrates MonsterGroup instances in LevelEditor.unity.
/// </summary>
public static class SpeechBubblePrefabBuilder
{
    private const string LeftBubblePrefabPath = "Assets/Prefabs/SpeechBubble_Left.prefab";
    private const string RightBubblePrefabPath = "Assets/Prefabs/SpeechBubble_Right.prefab";
    private const string PinkMonsterPrefabPath = "Assets/Prefabs/MonsterGroup_Pink.prefab";
    private const string BlueMonsterPrefabPath = "Assets/Prefabs/MonsterGroup_Blue.prefab";
    private const string LevelEditorScenePath = "Assets/Scenes/LevelEditor.unity";

    private const string BubbleTailRightSpritePath = "Assets/Image/inGame/pic_eat_text_right.png";
    private const string BubbleTailLeftSpritePath = "Assets/Image/inGame/pic_eat_text_left.png";
    private const string PinkCandyIconPath = "Assets/Image/pic_candy_pink.png";
    private const string BlueCandyIconPath = "Assets/Image/pic_candy_blue.png";
    private const string HandwrittenFontPath = "Assets/Font/FeedMeFont-Regular SDF.asset";
    private const string UrpSpriteMaterialGuid = "a97c105638bdf8b4a8650670310a4cd3";

    private struct CapturedSceneMonster
    {
        public string groupName;
        public MonsterSpawnData spawnData;
    }

    [MenuItem("Tools/Level Editor/Rebuild SpeechBubble & MonsterGroup Prefabs")]
    public static void BuildAllAndMigrateScene()
    {
        EnsurePrefabsFolder();

        Scene initialScene = SceneManager.GetActiveScene();
        string originalScenePath = initialScene.path;
        bool isLevelEditorAlreadyOpen = string.Equals(originalScenePath, LevelEditorScenePath, StringComparison.OrdinalIgnoreCase);
        bool hasLevelEditorScene = System.IO.File.Exists(LevelEditorScenePath);

        if (!isLevelEditorAlreadyOpen && hasLevelEditorScene && !Application.isBatchMode)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
        }

        // 1. Capture existing monsters in LevelEditor.unity before mutating MonsterGroup prefabs
        List<CapturedSceneMonster> capturedMonsters = new List<CapturedSceneMonster>();
        if (hasLevelEditorScene)
        {
            if (!isLevelEditorAlreadyOpen)
            {
                EditorSceneManager.OpenScene(LevelEditorScenePath, OpenSceneMode.Single);
            }
            capturedMonsters = CaptureMonstersInActiveScene();
        }

        // 2. Load shared art & font assets
        Sprite leftBubbleSprite = LoadFirstSpriteAtPath(BubbleTailRightSpritePath);
        Sprite rightBubbleSprite = LoadFirstSpriteAtPath(BubbleTailLeftSpritePath);
        Sprite pinkCandySprite = LoadFirstSpriteAtPath(PinkCandyIconPath);
        Sprite blueCandySprite = LoadFirstSpriteAtPath(BlueCandyIconPath);
        TMP_FontAsset handwrittenFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HandwrittenFontPath);
        Material spriteMaterial = LoadMaterialByGuid(UrpSpriteMaterialGuid);

        if (leftBubbleSprite == null || rightBubbleSprite == null)
        {
            Debug.LogError("[SpeechBubblePrefabBuilder] Missing speech bubble sprites! Check Assets/Image/inGame/pic_eat_text_*.png");
            return;
        }
        if (handwrittenFont == null)
        {
            Debug.LogError($"[SpeechBubblePrefabBuilder] Missing handwritten TMP font at {HandwrittenFontPath}");
            return;
        }

        // 3. Build separate Left & Right SpeechBubble prefabs
        GameObject leftBubblePrefab = BuildSpeechBubblePrefab(
            LeftBubblePrefabPath,
            "SpeechBubble_Left",
            leftBubbleSprite,
            pinkCandySprite,
            blueCandySprite,
            defaultIconIsBlue: true,
            handwrittenFont,
            spriteMaterial,
            defaultOffsetFromMonster: new Vector2(-2.06f, 1.18f),
            numberAnchoredPos: new Vector2(-1.7f, -1.15f),
            numberSizeDelta: new Vector2(3.0f, 2.4f),
            candyIconLocalPos: new Vector3(0.13f, -1.1f, 0f));

        GameObject rightBubblePrefab = BuildSpeechBubblePrefab(
            RightBubblePrefabPath,
            "SpeechBubble_Right",
            rightBubbleSprite,
            pinkCandySprite,
            blueCandySprite,
            defaultIconIsBlue: false,
            handwrittenFont,
            spriteMaterial,
            defaultOffsetFromMonster: new Vector2(2.08f, 0.74f),
            numberAnchoredPos: new Vector2(-1.2f, -1.05f),
            numberSizeDelta: new Vector2(3.0f, 2.4f),
            candyIconLocalPos: new Vector3(0.7f, -1.0f, 0f));

        // 4. Register prefabs in LevelDatabase
        LevelDatabase db = LevelDatabase.Instance;
        if (db != null)
        {
            Undo.RecordObject(db, "Assign SpeechBubble Prefabs");
            db.speechBubbleLeftPrefab = leftBubblePrefab;
            db.speechBubbleRightPrefab = rightBubblePrefab;
            EditorUtility.SetDirty(db);
        }

        // 5. Update MonsterGroup_Pink & MonsterGroup_Blue prefabs with nested Left/Right SpeechBubbles
        UpdateMonsterGroupPrefab(
            PinkMonsterPrefabPath,
            leftBubblePrefab,
            rightBubblePrefab,
            defaultSide: SpeechBubbleDirection.RightOfMonster,
            db);

        UpdateMonsterGroupPrefab(
            BlueMonsterPrefabPath,
            leftBubblePrefab,
            rightBubblePrefab,
            defaultSide: SpeechBubbleDirection.LeftOfMonster,
            db);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // 6. Cleanly migrate existing MonsterGroup instances in LevelEditor.unity so there are zero stale overrides
        if (hasLevelEditorScene)
        {
            RestoreMonstersInActiveScene(capturedMonsters, db, useUndo: isLevelEditorAlreadyOpen && !Application.isBatchMode);
            Scene activeScene = SceneManager.GetActiveScene();
            if (isLevelEditorAlreadyOpen && !Application.isBatchMode)
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }
            else
            {
                EditorSceneManager.SaveScene(activeScene);
                if (!string.IsNullOrEmpty(originalScenePath) && System.IO.File.Exists(originalScenePath))
                {
                    EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
                }
            }
        }

        Debug.Log("[SpeechBubblePrefabBuilder] Built SpeechBubble_Left & SpeechBubble_Right prefabs, updated MonsterGroup_Pink & MonsterGroup_Blue, linked LevelDatabase, and migrated LevelEditor scene!");
    }

    private static void EnsurePrefabsFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
        {
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        }
    }

    private static GameObject BuildSpeechBubblePrefab(
        string prefabPath,
        string rootName,
        Sprite bubbleSprite,
        Sprite pinkCandySprite,
        Sprite blueCandySprite,
        bool defaultIconIsBlue,
        TMP_FontAsset fontAsset,
        Material spriteMaterial,
        Vector2 defaultOffsetFromMonster,
        Vector2 numberAnchoredPos,
        Vector2 numberSizeDelta,
        Vector3 candyIconLocalPos)
    {
        GameObject root = new GameObject(rootName);
        try
        {
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);

            SpriteRenderer bubbleSr = root.AddComponent<SpriteRenderer>();
            bubbleSr.sprite = bubbleSprite;
            bubbleSr.sortingOrder = 0;
            if (spriteMaterial != null)
            {
                bubbleSr.sharedMaterial = spriteMaterial;
            }

            // NumberText child with centered (Middle + Center) alignment and tight RectTransform box
            GameObject numObj = new GameObject("NumberText");
            numObj.transform.SetParent(root.transform, false);

            TextMeshPro tmp = numObj.AddComponent<TextMeshPro>();
            tmp.font = fontAsset;
            tmp.text = "3";
            tmp.fontSize = 30f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.black;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.sortingOrder = 2;

            MeshRenderer numMr = numObj.GetComponent<MeshRenderer>();
            if (numMr != null)
            {
                numMr.sortingOrder = 2;
            }

            RectTransform numRt = numObj.GetComponent<RectTransform>();
            numRt.anchorMin = new Vector2(0.5f, 0.5f);
            numRt.anchorMax = new Vector2(0.5f, 0.5f);
            numRt.pivot = new Vector2(0.5f, 0.5f);
            numRt.sizeDelta = numberSizeDelta;
            numRt.anchoredPosition = numberAnchoredPos;
            numRt.localScale = Vector3.one;

            // CandyIcon child
            GameObject iconObj = new GameObject("CandyIcon");
            iconObj.transform.SetParent(root.transform, false);
            iconObj.transform.localPosition = candyIconLocalPos;
            iconObj.transform.localRotation = Quaternion.identity;
            iconObj.transform.localScale = Vector3.one;

            SpriteRenderer iconSr = iconObj.AddComponent<SpriteRenderer>();
            iconSr.sprite = defaultIconIsBlue ? blueCandySprite : pinkCandySprite;
            iconSr.sortingOrder = 1;
            if (spriteMaterial != null)
            {
                iconSr.sharedMaterial = spriteMaterial;
            }

            MonsterSpeechBubble bubbleComponent = root.AddComponent<MonsterSpeechBubble>();
            bubbleComponent.numberText = tmp;
            bubbleComponent.candyIconRenderer = iconSr;
            bubbleComponent.pinkCandyIcon = pinkCandySprite;
            bubbleComponent.blueCandyIcon = blueCandySprite;
            bubbleComponent.defaultOffsetFromMonster = defaultOffsetFromMonster;

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            if (savedPrefab == null)
            {
                Debug.LogError($"[SpeechBubblePrefabBuilder] Failed to save prefab at {prefabPath}.");
            }
            return savedPrefab;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void UpdateMonsterGroupPrefab(
        string monsterGroupPrefabPath,
        GameObject leftBubblePrefab,
        GameObject rightBubblePrefab,
        SpeechBubbleDirection defaultSide,
        LevelDatabase db)
    {
        using (var editScope = new PrefabUtility.EditPrefabContentsScope(monsterGroupPrefabPath))
        {
            GameObject root = editScope.prefabContentsRoot;
            Monster monster = root.GetComponentInChildren<Monster>(true);
            if (monster == null)
            {
                Debug.LogError($"[SpeechBubblePrefabBuilder] Monster component not found in {monsterGroupPrefabPath}");
                return;
            }

            // 1. Normalize child offsets so Monster sits cleanly at (0, 0, 0) inside MonsterGroup
            Vector3 monsterLocalOffset = monster.transform.localPosition;
            if (monsterLocalOffset.sqrMagnitude > 0.000001f)
            {
                for (int i = 0; i < root.transform.childCount; i++)
                {
                    Transform child = root.transform.GetChild(i);
                    child.localPosition -= monsterLocalOffset;
                }
            }
            monster.transform.localPosition = Vector3.zero;

            if (monster.noCandyAlert != null)
            {
                monster.noCandyAlert.name = "NoCandyAlert";
            }

            // 2. Remove legacy SpeechBubble or previously nested speech bubble children
            List<GameObject> oldBubbles = new List<GameObject>();
            for (int i = 0; i < root.transform.childCount; i++)
            {
                Transform child = root.transform.GetChild(i);
                if (child.name.Trim().StartsWith("SpeechBubble", StringComparison.OrdinalIgnoreCase) ||
                    child.GetComponent<MonsterSpeechBubble>() != null)
                {
                    oldBubbles.Add(child.gameObject);
                }
            }
            foreach (GameObject oldBubble in oldBubbles)
            {
                UnityEngine.Object.DestroyImmediate(oldBubble);
            }

            // 3. Nest both SpeechBubble_Left and SpeechBubble_Right prefabs under MonsterGroup root
            GameObject leftInstance = (GameObject)PrefabUtility.InstantiatePrefab(leftBubblePrefab, root.transform);
            leftInstance.name = "SpeechBubble_Left";
            MonsterSpeechBubble leftComp = leftInstance.GetComponent<MonsterSpeechBubble>();

            GameObject rightInstance = (GameObject)PrefabUtility.InstantiatePrefab(rightBubblePrefab, root.transform);
            rightInstance.name = "SpeechBubble_Right";
            MonsterSpeechBubble rightComp = rightInstance.GetComponent<MonsterSpeechBubble>();

            bool isBlue = monster.targetColorTag == "BlueCandy";
            if (leftComp != null)
            {
                leftComp.transform.localPosition = new Vector3(
                    leftComp.defaultOffsetFromMonster.x,
                    leftComp.defaultOffsetFromMonster.y,
                    0f);
                leftComp.SetCandyType(isBlue, db);
                leftComp.SetNumber(monster.targetAmount);
            }
            if (rightComp != null)
            {
                rightComp.transform.localPosition = new Vector3(
                    rightComp.defaultOffsetFromMonster.x,
                    rightComp.defaultOffsetFromMonster.y,
                    0f);
                rightComp.SetCandyType(isBlue, db);
                rightComp.SetNumber(monster.targetAmount);
            }

            monster.speechBubbleLeft = leftComp;
            monster.speechBubbleRight = rightComp;
            monster.speechBubbleSide = defaultSide;
            monster.speechBubbleVerticalOffset = 0f;
            monster.RefreshSpeechBubble(db);
        }
    }

    private static List<CapturedSceneMonster> CaptureMonstersInActiveScene()
    {
        List<CapturedSceneMonster> captured = new List<CapturedSceneMonster>();
        Monster[] monsters = UnityEngine.Object.FindObjectsByType<Monster>(FindObjectsInactive.Include);
        Array.Sort(monsters, (a, b) =>
        {
            Transform rootA = a.transform.parent != null ? a.transform.parent : a.transform;
            Transform rootB = b.transform.parent != null ? b.transform.parent : b.transform;
            return rootA.GetSiblingIndex().CompareTo(rootB.GetSiblingIndex());
        });

        foreach (Monster m in monsters)
        {
            if (m == null) continue;
            Transform groupRoot = m.transform.parent != null ? m.transform.parent : m.transform;

            // Detect side cleanly from either new fields or legacy SpeechBubble child
            SpeechBubbleDirection detectedSide = m.speechBubbleSide;
            if (m.speechBubbleLeft == null && m.speechBubbleRight == null && m.speechBubble != null)
            {
                SpriteRenderer sr = m.speechBubble.GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null && sr.sprite.name.IndexOf("right", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // pic_eat_text_right has tail on right -> sits to LEFT of monster
                    detectedSide = SpeechBubbleDirection.LeftOfMonster;
                }
                else if (sr != null && sr.sprite != null && sr.sprite.name.IndexOf("left", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    detectedSide = SpeechBubbleDirection.RightOfMonster;
                }
                else
                {
                    detectedSide = (m.speechBubble.transform.position.x < m.transform.position.x)
                        ? SpeechBubbleDirection.LeftOfMonster
                        : SpeechBubbleDirection.RightOfMonster;
                }
            }

            captured.Add(new CapturedSceneMonster
            {
                groupName = groupRoot.name,
                spawnData = new MonsterSpawnData
                {
                    monsterType = m.targetColorTag == "BlueCandy" ? MonsterType.Blue : MonsterType.Pink,
                    targetColorTag = m.targetColorTag,
                    targetAmount = m.targetAmount,
                    groupPosition = groupRoot.position,
                    monsterWorldPosition = m.transform.position,
                    speechBubbleDirection = detectedSide,
                    speechBubbleVerticalOffset = m.speechBubbleVerticalOffset
                }
            });
        }

        return captured;
    }

    private static void RestoreMonstersInActiveScene(List<CapturedSceneMonster> capturedMonsters, LevelDatabase db, bool useUndo)
    {
        if (db == null) return;

        // Remove old monster group instances
        Monster[] existing = UnityEngine.Object.FindObjectsByType<Monster>(FindObjectsInactive.Include);
        HashSet<GameObject> rootsToDestroy = new HashSet<GameObject>();
        foreach (Monster m in existing)
        {
            if (m == null) continue;
            rootsToDestroy.Add(m.transform.parent != null ? m.transform.parent.gameObject : m.gameObject);
        }
        foreach (GameObject root in rootsToDestroy)
        {
            if (useUndo)
            {
                Undo.DestroyObjectImmediate(root);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // Respawn clean prefab instances with preserved positions, amounts, and sides
        List<Monster> spawnedMonsters = new List<Monster>();
        foreach (CapturedSceneMonster entry in capturedMonsters)
        {
            GameObject prefab = db.GetMonsterGroupPrefab(entry.spawnData.monsterType);
            if (prefab == null) continue;

            GameObject groupObj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (useUndo)
            {
                Undo.RegisterCreatedObjectUndo(groupObj, "Migrate MonsterGroup Instance");
            }
            groupObj.name = entry.groupName;

            Monster monster = groupObj.GetComponentInChildren<Monster>(true);
            if (monster != null)
            {
                monster.ApplySpawnData(entry.spawnData, db);
                spawnedMonsters.Add(monster);
            }
        }

        GameFlowManager gfm = UnityEngine.Object.FindAnyObjectByType<GameFlowManager>();
        if (gfm != null)
        {
            if (useUndo) Undo.RecordObject(gfm, "Sync Migrated Monsters");
            gfm.allMonstersInLevel = spawnedMonsters.ToArray();
            EditorUtility.SetDirty(gfm);
        }
    }

    private static Sprite LoadFirstSpriteAtPath(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (UnityEngine.Object obj in all)
        {
            if (obj is Sprite sprite) return sprite;
        }
        return null;
    }

    private static Material LoadMaterialByGuid(string guid)
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Material>(path);
    }
}
