using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Step 1 setup utility for migrating the in-game Canvas and Main Camera
/// to the new framed layout (left UI sidebar + right framed play area).
/// </summary>
public static class InGameUILayoutSetup
{
    private const string FrameSpritePath = "Assets/Image/inGame/frame.png";
    private const string MenuButtonSpritePath = "Assets/Image/inGame/pic_cover_menu.png";
    private const string CandyQueueSpritePath = "Assets/Image/pic_candy_queue.png";
    private const string EscWindowSpritePath = "Assets/Image/inGame/esc_window.png";
    private const string EscDenySpritePath = "Assets/Image/inGame/esc_deny.png";
    private const string EscConfirmSpritePath = "Assets/Image/inGame/esc_confirm.png";
    private const string UnusedPenSpritePath = "Assets/Image/pic_pencel_k.png";
    private const string UsedPenSpritePath = "Assets/Image/pic_pencel_nothing.png";

    // Frame interior normalized bounds measured from Assets/Image/inGame/frame.png (2560x1440):
    // Left border: 378/2560 = 0.1477, Right border: 2491/2560 = 0.9730
    // Top border:   21/1440 = 0.0146, Bottom border: 1413/1440 = 0.9812
    public const float TargetCameraOrthoSize = 5.2f;
    public const float TargetCameraOffsetX = -1.12f;

    [MenuItem("Tools/Level Editor/Migrate Pen UI to Dynamic PenContainer")]
    public static void MigratePenUIToDynamicContainerMenu()
    {
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        DrawManager drawManager = Object.FindAnyObjectByType<DrawManager>();
        if (canvas == null || drawManager == null)
        {
            Debug.LogError("[InGameUILayoutSetup] Active scene must contain both a Canvas and a DrawManager.");
            return;
        }

        Undo.SetCurrentGroupName("Migrate Pen UI to Dynamic PenContainer");
        int undoGroup = Undo.GetCurrentGroup();

        SetupDynamicPenContainer(canvas, drawManager);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = drawManager.penContainer != null ? drawManager.penContainer.gameObject : drawManager.gameObject;
        Debug.Log("[InGameUILayoutSetup] Migrated legacy Pen1/Pen2 to dynamic PenContainer on DrawManager.");
    }

    public static void SetupDynamicPenContainer(Canvas canvas, DrawManager drawManager)
    {
        if (canvas == null) return;

        GameObject containerObj = FindOrCreateUIObject(canvas.transform, "PenContainer");
        RectTransform rt = containerObj.GetComponent<RectTransform>();
        Undo.RecordObject(rt, "Configure PenContainer");
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(-808f, 430f);
        rt.sizeDelta = new Vector2(260f, 250f);
        rt.localScale = Vector3.one;

        HorizontalLayoutGroup hlg = GetOrAddComponent<HorizontalLayoutGroup>(containerObj);
        Undo.RecordObject(hlg, "Configure PenContainer Layout");
        hlg.spacing = -16f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        // Remove legacy static Pen1 and Pen2 GameObjects
        string[] legacyPenNames = { "Pen1", "Pen2" };
        foreach (string legacyName in legacyPenNames)
        {
            Transform legacyTf = canvas.transform.Find(legacyName);
            if (legacyTf != null)
            {
                Undo.DestroyObjectImmediate(legacyTf.gameObject);
            }
        }

        if (drawManager != null)
        {
            Undo.RecordObject(drawManager, "Bind Dynamic PenContainer");
            drawManager.penContainer = containerObj.transform;
            if (drawManager.unusedPenSprite == null)
            {
                drawManager.unusedPenSprite = LoadFirstSpriteAtPath(UnusedPenSpritePath);
            }
            if (drawManager.usedPenSprite == null)
            {
                drawManager.usedPenSprite = LoadFirstSpriteAtPath(UsedPenSpritePath);
            }
            drawManager.RebuildPenUI();
            EditorUtility.SetDirty(drawManager);
        }
    }

    private static Sprite LoadFirstSpriteAtPath(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (Object obj in subAssets)
        {
            if (obj is Sprite sprite)
            {
                return sprite;
            }
        }
        return null;
    }

    private static GameObject FindOrCreateUIObject(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            return existing.gameObject;
        }

        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        obj.layer = parent.gameObject.layer;
        obj.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(obj, "Create " + name);
        return obj;
    }

    private static T GetOrAddComponent<T>(GameObject obj) where T : Component
    {
        T comp = obj.GetComponent<T>();
        if (comp == null)
        {
            comp = Undo.AddComponent<T>(obj);
        }
        return comp;
    }

    private static void RepositionCenteredUI(Transform tf, Vector2 anchoredPos, Vector3? scale)
    {
        if (tf == null) return;
        RectTransform rt = tf.GetComponent<RectTransform>();
        if (rt == null) return;

        Undo.RecordObject(rt, "Reposition " + tf.name);
        rt.anchoredPosition = anchoredPos;
        if (scale.HasValue)
        {
            rt.localScale = scale.Value;
        }
    }
}
