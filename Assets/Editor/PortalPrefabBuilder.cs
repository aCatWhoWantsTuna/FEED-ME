using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor utility to build or rebuild Assets/Prefabs/Obstacles/PortalPair.prefab
/// using Assets/Image/Portal/portal-0.png ~ portal-4.png and register it in LevelDatabase.
/// </summary>
public static class PortalPrefabBuilder
{
    private const string PrefabFolder = "Assets/Prefabs/Obstacles";
    private const string PrefabPath = "Assets/Prefabs/Obstacles/PortalPair.prefab";
    private const string PortalSpritesFolder = "Assets/Image/Portal";

    [MenuItem("Tools/Level Editor/Build or Rebuild PortalPair Prefab")]
    public static void BuildOrRebuildPortalPairPrefab()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
        {
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        }
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            AssetDatabase.CreateFolder("Assets/Prefabs", "Obstacles");
        }

        Sprite[] frames = LoadPortalFrames();
        if (frames.Length == 0)
        {
            Debug.LogError($"[PortalPrefabBuilder] Could not find portal-0 ~ portal-4 sprites under {PortalSpritesFolder}!");
            return;
        }

        GameObject root = new GameObject("PortalPair");
        try
        {
            PortalPair pair = root.AddComponent<PortalPair>();
            pair.isBidirectional = true;
            pair.candyTags = new[] { "RedCandy", "BlueCandy", "Candy" };
            pair.teleportCooldown = 0.25f;
            pair.exitOffsetAlongVelocity = 0f;
            pair.portalFrames = frames;
            pair.frameInterval = 0.1f;

            LevelObstacle obstacle = root.AddComponent<LevelObstacle>();
            obstacle.obstacleId = "PortalPair";

            pair.portalA = CreatePortalNodeChild(root.transform, "PortalA", new Vector3(-2f, 0f, 0f), pair, frames);
            pair.portalB = CreatePortalNodeChild(root.transform, "PortalB", new Vector3(2f, 0f, 0f), pair, frames);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            if (savedPrefab == null)
            {
                Debug.LogError($"[PortalPrefabBuilder] Failed to save prefab at {PrefabPath}.");
                return;
            }

            // Keep sourcePrefab null on the prefab asset to avoid Unity remapping self-references to scene instances
            LevelObstacle prefabObstacle = savedPrefab.GetComponent<LevelObstacle>();
            if (prefabObstacle != null)
            {
                prefabObstacle.sourcePrefab = null;
                prefabObstacle.obstacleId = "PortalPair";
                PrefabUtility.SavePrefabAsset(savedPrefab);
            }

            RegisterInLevelDatabase(savedPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = savedPrefab;
            EditorGUIUtility.PingObject(savedPrefab);
            Debug.Log($"[PortalPrefabBuilder] Built '{savedPrefab.name}' at {PrefabPath} with {frames.Length} animation frames and registered it in LevelDatabase.");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static PortalNode CreatePortalNodeChild(
        Transform parent,
        string nodeName,
        Vector3 localPos,
        PortalPair ownerPair,
        Sprite[] frames)
    {
        GameObject child = new GameObject(nodeName);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = localPos;
        child.transform.localScale = new Vector3(0.45f, 0.45f, 1f);

        SpriteRenderer sr = child.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.sortingOrder = 10;

        CircleCollider2D col = child.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 1.1f;

        PortalNode node = child.AddComponent<PortalNode>();
        node.ownerPair = ownerPair;
        node.frames = frames;
        node.frameInterval = 0.1f;
        node.pulseScaleMultiplier = 1.18f;
        node.pulseDuration = 0.15f;

        return node;
    }

    private static Sprite[] LoadPortalFrames()
    {
        List<Sprite> loaded = new List<Sprite>();
        for (int i = 0; i <= 4; i++)
        {
            string path = $"{PortalSpritesFolder}/portal-{i}.png";
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null)
            {
                loaded.Add(s);
            }
            else
            {
                Debug.LogWarning($"[PortalPrefabBuilder] Missing sprite at {path}");
            }
        }
        return loaded.ToArray();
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
            Undo.RecordObject(db, "Register PortalPair Prefab");
            db.obstaclePrefabs.Add(prefabAsset);
            EditorUtility.SetDirty(db);
        }
    }
}
