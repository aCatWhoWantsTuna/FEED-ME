using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor utility to build or rebuild Assets/Prefabs/Obstacles/NotGate.prefab
/// using Assets/Image/NOTgate sprites and register it in LevelDatabase.
/// </summary>
public static class NotGatePrefabBuilder
{
    private const string PrefabFolder = "Assets/Prefabs/Obstacles";
    private const string PrefabPath = "Assets/Prefabs/Obstacles/NotGate.prefab";
    private const string NotGateSpritesFolder = "Assets/Image/NOTgate";

    [MenuItem("Tools/Level Editor/Build or Rebuild NotGate Prefab")]
    public static void BuildOrRebuildNotGatePrefab()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
        {
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        }
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            AssetDatabase.CreateFolder("Assets/Prefabs", "Obstacles");
        }

        Sprite leftSprite = LoadFirstSprite($"{NotGateSpritesFolder}/not-gate-left.png");
        Sprite rightSprite = LoadFirstSprite($"{NotGateSpritesFolder}/not-gate-right.png");
        Sprite normalSprite = LoadFirstSprite($"{NotGateSpritesFolder}/not-gate-light-normal.png");
        Sprite trigger1Sprite = LoadFirstSprite($"{NotGateSpritesFolder}/not-gate-light-trigger1.png");
        Sprite trigger2Sprite = LoadFirstSprite($"{NotGateSpritesFolder}/not-gate-light-trigger2.png");

        Sprite pinkCandySprite = LoadFirstSprite("Assets/Image/pic_candy_pink.png");
        Sprite blueCandySprite = LoadFirstSprite("Assets/Image/pic_candy_blue.png");

        if (leftSprite == null || rightSprite == null || normalSprite == null || trigger1Sprite == null || trigger2Sprite == null)
        {
            Debug.LogError($"[NotGatePrefabBuilder] Missing one or more sprites under {NotGateSpritesFolder}!");
            return;
        }

        GameObject root = new GameObject("NotGate");
        try
        {
            BoxCollider2D triggerCol = root.AddComponent<BoxCollider2D>();
            triggerCol.isTrigger = true;

            NotGate gate = root.AddComponent<NotGate>();
            gate.gateWidth = 2.5f;
            gate.visualScale = 0.35f;
            gate.postEdgeOffset = 0.24f;
            gate.beamOverlap = 0.2f;
            gate.triggerThickness = 0.4f;
            gate.triggerCollider = triggerCol;
            gate.lightNormalSprite = normalSprite;
            gate.lightTrigger1Sprite = trigger1Sprite;
            gate.lightTrigger2Sprite = trigger2Sprite;
            gate.animationFrameDuration = 0.06f;
            gate.pinkCandySprite = pinkCandySprite;
            gate.blueCandySprite = blueCandySprite;
            gate.syncPhysicsWithTargetColor = true;
            gate.retriggerCooldown = 0.2f;

            LevelObstacle obstacle = root.AddComponent<LevelObstacle>();
            obstacle.obstacleId = "NotGate";

            // LightBeam child
            GameObject beamObj = new GameObject("LightBeam");
            beamObj.transform.SetParent(root.transform, false);
            SpriteRenderer beamSr = beamObj.AddComponent<SpriteRenderer>();
            beamSr.sprite = normalSprite;
            beamSr.sortingOrder = 10;
            gate.lightBeam = beamObj.transform;
            gate.lightRenderer = beamSr;

            // LeftPost child (solid housing)
            GameObject leftObj = new GameObject("LeftPost");
            leftObj.transform.SetParent(root.transform, false);
            SpriteRenderer leftSr = leftObj.AddComponent<SpriteRenderer>();
            leftSr.sprite = leftSprite;
            leftSr.sortingOrder = 12;
            BoxCollider2D leftCol = leftObj.AddComponent<BoxCollider2D>();
            leftCol.isTrigger = false;
            leftCol.offset = new Vector2(-0.1f, 0f);
            leftCol.size = new Vector2(1.4f, 2.45f);
            gate.leftPost = leftObj.transform;

            // RightPost child (solid housing)
            GameObject rightObj = new GameObject("RightPost");
            rightObj.transform.SetParent(root.transform, false);
            SpriteRenderer rightSr = rightObj.AddComponent<SpriteRenderer>();
            rightSr.sprite = rightSprite;
            rightSr.sortingOrder = 12;
            BoxCollider2D rightCol = rightObj.AddComponent<BoxCollider2D>();
            rightCol.isTrigger = false;
            rightCol.offset = new Vector2(0.1f, 0f);
            rightCol.size = new Vector2(1.4f, 2.45f);
            gate.rightPost = rightObj.transform;

            gate.ApplyGateLayout();

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (savedPrefab == null)
            {
                Debug.LogError($"[NotGatePrefabBuilder] Failed to save prefab at {PrefabPath}.");
                return;
            }

            // Keep sourcePrefab null on the prefab asset to avoid Unity remapping self-references to scene instances
            LevelObstacle prefabObstacle = savedPrefab.GetComponent<LevelObstacle>();
            if (prefabObstacle != null)
            {
                prefabObstacle.sourcePrefab = null;
                prefabObstacle.obstacleId = "NotGate";
                PrefabUtility.SavePrefabAsset(savedPrefab);
            }

            RegisterInLevelDatabase(savedPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = savedPrefab;
            EditorGUIUtility.PingObject(savedPrefab);
            Debug.Log($"[NotGatePrefabBuilder] Built '{savedPrefab.name}' at {PrefabPath} and registered it in LevelDatabase.");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static Sprite LoadFirstSprite(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        for (int i = 0; i < allAssets.Length; i++)
        {
            if (allAssets[i] is Sprite s)
            {
                return s;
            }
        }
        return null;
    }

    private static void RegisterInLevelDatabase(GameObject prefabAsset)
    {
        LevelDatabase db = LevelDatabase.Instance;
        if (db == null || prefabAsset == null) return;

        if (db.obstaclePrefabs == null)
        {
            db.obstaclePrefabs = new List<GameObject>();
        }

        if (!db.obstaclePrefabs.Contains(prefabAsset))
        {
            Undo.RecordObject(db, "Register NotGate Prefab");
            db.obstaclePrefabs.Add(prefabAsset);
            EditorUtility.SetDirty(db);
        }
    }
}
