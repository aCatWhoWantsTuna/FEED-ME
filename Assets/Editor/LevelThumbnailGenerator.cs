using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Editor utility that batch-captures clean 16:9 level thumbnails from LevelEditor.unity
/// for every LevelData in LevelDatabase, imports them as Sprites into Assets/Image/LvSelect/Thumbnails,
/// and assigns each Sprite to LevelData.levelThumbnail.
/// </summary>
public static class LevelThumbnailGenerator
{
    private const string LevelEditorScenePath = "Assets/Scenes/LevelEditor.unity";
    private const string LevelDatabaseAssetPath = "Assets/Resources/LevelDatabase.asset";
    private const string OutputFolderAssetPath = "Assets/Image/LvSelect/Thumbnails";

    private const int ThumbWidth = 960;
    private const int ThumbHeight = 540;
    private const float PaddingFactor = 1.04f;

    private static readonly Color CaptureBgColor = new Color(0.969f, 0.933f, 0.914f, 1f); // #F7EEE9

    [MenuItem("Tools/Level Select/Step 3 - Capture Thumbnails for All Levels in LevelDatabase")]
    public static void CaptureAllLevelThumbnails()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[LevelThumbnailGenerator] Please exit Play Mode before capturing level thumbnails.");
            return;
        }

        LevelDatabase db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(LevelDatabaseAssetPath);
        if (db == null || db.levels == null || db.levels.Count == 0)
        {
            Debug.LogError($"[LevelThumbnailGenerator] LevelDatabase not found or empty at '{LevelDatabaseAssetPath}'.");
            return;
        }

        if (!File.Exists(LevelEditorScenePath))
        {
            Debug.LogError($"[LevelThumbnailGenerator] LevelEditor scene not found at '{LevelEditorScenePath}'.");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string previousScenePath = SceneManager.GetActiveScene().path;
        EnsureFolderExists(OutputFolderAssetPath);

        List<(LevelData levelData, string assetPath)> capturedEntries = new List<(LevelData, string)>();

        try
        {
            EditorSceneManager.OpenScene(LevelEditorScenePath, OpenSceneMode.Single);

            LevelEditorManager editorMgr = Object.FindAnyObjectByType<LevelEditorManager>();
            Camera mainCam = Camera.main;
            if (editorMgr == null || mainCam == null)
            {
                Debug.LogError("[LevelThumbnailGenerator] LevelEditorManager or Main Camera missing in LevelEditor.unity!");
                return;
            }

            // Compute world-space play area before adjusting camera for clean 16:9 capture
            Rect playArea = editorMgr.GetPlayAreaWorldRect();

            // Hide legacy helper objects that shouldn't appear in clean thumbnails
            HideIfFound("CustomPenCursor");
            HideIfFound("Square");

            ConfigureCaptureCamera(mainCam, playArea);

            int total = db.levels.Count;
            for (int i = 0; i < total; i++)
            {
                LevelData levelData = db.levels[i];
                if (levelData == null) continue;

                string displayName = string.IsNullOrEmpty(levelData.levelName) ? levelData.name : levelData.levelName;
                EditorUtility.DisplayProgressBar(
                    "Capturing Level Thumbnails",
                    $"Rendering {displayName} ({i + 1}/{total})...",
                    (float)(i + 1) / total);

                editorMgr.ApplyLevelDataToScene(levelData);
                HideMonsterOverlayObjects();
                ForceRefreshSceneVisuals();

                string fileName = $"thumb_{SanitizeFileName(displayName)}.png";
                string outputAssetPath = $"{OutputFolderAssetPath}/{fileName}";

                CaptureCameraToPng(mainCam, outputAssetPath);
                capturedEntries.Add((levelData, outputAssetPath));
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();

            // Re-open the scene the user originally had open (discarding temporary LevelEditor scene changes)
            if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
            else if (File.Exists(LevelEditorScenePath))
            {
                EditorSceneManager.OpenScene(LevelEditorScenePath, OpenSceneMode.Single);
            }
        }

        if (capturedEntries.Count == 0)
        {
            Debug.LogWarning("[LevelThumbnailGenerator] No thumbnails were captured.");
            return;
        }

        AssignCapturedThumbnails(capturedEntries);
    }

    [MenuItem("Tools/Level Select/Capture Thumbnail for Current LevelEditor Scene Only")]
    public static void CaptureSingleCurrentLevelThumbnail()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[LevelThumbnailGenerator] Please exit Play Mode before capturing a level thumbnail.");
            return;
        }

        LevelEditorManager editorMgr = Object.FindAnyObjectByType<LevelEditorManager>();
        Camera mainCam = Camera.main;
        if (editorMgr == null || mainCam == null)
        {
            Debug.LogError("[LevelThumbnailGenerator] Please open Assets/Scenes/LevelEditor.unity with a LevelEditorManager and Main Camera.");
            return;
        }

        LevelData targetData = editorMgr.targetLevelData;
        if (targetData == null)
        {
            Debug.LogError("[LevelThumbnailGenerator] Assign 'targetLevelData' on LevelEditorManager first so the captured thumbnail can be linked to it.");
            return;
        }

        EnsureFolderExists(OutputFolderAssetPath);

        // Snapshot camera state so we leave the user's LevelEditor scene untouched
        Vector3 savedPos = mainCam.transform.position;
        float savedOrthoSize = mainCam.orthographicSize;
        int savedCullingMask = mainCam.cullingMask;
        Color savedBgColor = mainCam.backgroundColor;
        CameraClearFlags savedClearFlags = mainCam.clearFlags;
        RenderTexture savedTargetTex = mainCam.targetTexture;

        string displayName = string.IsNullOrEmpty(targetData.levelName) ? targetData.name : targetData.levelName;
        string outputAssetPath = $"{OutputFolderAssetPath}/thumb_{SanitizeFileName(displayName)}.png";
        List<GameObject> temporarilyHidden = null;

        try
        {
            Rect playArea = editorMgr.GetPlayAreaWorldRect();
            ConfigureCaptureCamera(mainCam, playArea);
            temporarilyHidden = HideMonsterOverlayObjects();
            ForceRefreshSceneVisuals();
            CaptureCameraToPng(mainCam, outputAssetPath);
        }
        finally
        {
            if (temporarilyHidden != null)
            {
                foreach (GameObject hidden in temporarilyHidden)
                {
                    if (hidden != null) hidden.SetActive(true);
                }
            }
            mainCam.transform.position = savedPos;
            mainCam.orthographicSize = savedOrthoSize;
            mainCam.cullingMask = savedCullingMask;
            mainCam.backgroundColor = savedBgColor;
            mainCam.clearFlags = savedClearFlags;
            mainCam.targetTexture = savedTargetTex;
        }

        AssignCapturedThumbnails(new List<(LevelData, string)> { (targetData, outputAssetPath) });
    }

    private static void ConfigureCaptureCamera(Camera cam, Rect playArea)
    {
        float targetAspect = (float)ThumbWidth / ThumbHeight;
        float halfHeightFromH = playArea.height * 0.5f * PaddingFactor;
        float halfHeightFromW = (playArea.width * 0.5f * PaddingFactor) / targetAspect;
        float captureOrthoSize = Mathf.Max(halfHeightFromH, halfHeightFromW);

        cam.orthographic = true;
        cam.orthographicSize = captureOrthoSize;
        cam.transform.position = new Vector3(playArea.center.x, playArea.center.y, cam.transform.position.z);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = CaptureBgColor;

        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0)
        {
            cam.cullingMask &= ~(1 << uiLayer);
        }
    }

    /// <summary>
    /// Hides NoCandyAlert and SpeechBubble objects on all monsters in the scene before thumbnail capture.
    /// Returns the list of GameObjects that were active and hidden, so single-level capture can restore them.
    /// </summary>
    private static List<GameObject> HideMonsterOverlayObjects()
    {
        List<GameObject> hiddenObjects = new List<GameObject>();
        HashSet<GameObject> seen = new HashSet<GameObject>();

        void TryHide(GameObject go)
        {
            if (go == null || !go.activeSelf || !seen.Add(go)) return;
            go.SetActive(false);
            hiddenObjects.Add(go);
        }

        Monster[] monsters = Object.FindObjectsByType<Monster>(FindObjectsInactive.Include);
        foreach (Monster m in monsters)
        {
            if (m == null) continue;
            TryHide(m.noCandyAlert);
            TryHide(m.speechBubble);
            if (m.speechBubbleLeft != null) TryHide(m.speechBubbleLeft.gameObject);
            if (m.speechBubbleRight != null) TryHide(m.speechBubbleRight.gameObject);

            Transform groupRoot = m.transform.parent != null ? m.transform.parent : m.transform;
            Transform[] descendants = groupRoot.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in descendants)
            {
                if (t == null) continue;
                string trimmed = t.name.Trim();
                if (trimmed.Equals("NoCandyAlert", System.StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("SpeechBubble", System.StringComparison.OrdinalIgnoreCase))
                {
                    TryHide(t.gameObject);
                }
            }
        }

        return hiddenObjects;
    }

    private static void ForceRefreshSceneVisuals()
    {
        Canvas.ForceUpdateCanvases();
        TMP_Text[] allTexts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude);
        foreach (TMP_Text tmp in allTexts)
        {
            if (tmp != null)
            {
                tmp.ForceMeshUpdate(true, true);
            }
        }
    }

    private static void CaptureCameraToPng(Camera cam, string outputAssetPath)
    {
        RenderTextureDescriptor desc = new RenderTextureDescriptor(ThumbWidth, ThumbHeight, RenderTextureFormat.ARGB32, 24)
        {
            sRGB = (QualitySettings.activeColorSpace == ColorSpace.Linear),
            msaaSamples = 4
        };

        RenderTexture rt = new RenderTexture(desc);
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture prevTarget = cam.targetTexture;
        Texture2D tex = new Texture2D(ThumbWidth, ThumbHeight, TextureFormat.RGB24, false, false);

        try
        {
            cam.targetTexture = rt;
            cam.ResetAspect();
            cam.Render();

            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, ThumbWidth, ThumbHeight), 0, 0);
            tex.Apply();

            byte[] pngBytes = tex.EncodeToPNG();
            File.WriteAllBytes(outputAssetPath, pngBytes);
        }
        finally
        {
            cam.targetTexture = prevTarget;
            cam.ResetAspect();
            RenderTexture.active = prevActive;
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }

    private static void AssignCapturedThumbnails(List<(LevelData levelData, string assetPath)> entries)
    {
        AssetDatabase.Refresh();

        int assignedCount = 0;
        foreach (var (levelData, assetPath) in entries)
        {
            if (levelData == null || string.IsNullOrEmpty(assetPath)) continue;

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool needsReimport = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    needsReimport = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    needsReimport = true;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    needsReimport = true;
                }
                if (importer.maxTextureSize < 1024)
                {
                    importer.maxTextureSize = 1024;
                    needsReimport = true;
                }

                if (needsReimport)
                {
                    importer.SaveAndReimport();
                }
            }

            Sprite thumbSprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (thumbSprite != null)
            {
                Undo.RecordObject(levelData, "Assign Captured Level Thumbnail");
                levelData.levelThumbnail = thumbSprite;
                EditorUtility.SetDirty(levelData);
                assignedCount++;
            }
            else
            {
                Debug.LogWarning($"[LevelThumbnailGenerator] Failed to load Sprite at '{assetPath}'.");
            }
        }

        AssetDatabase.SaveAssets();

        // Refresh LevelSelectUI immediately if the Menu scene is open
        LevelSelectUI levelSelectUI = Object.FindAnyObjectByType<LevelSelectUI>(FindObjectsInactive.Include);
        if (levelSelectUI != null)
        {
            levelSelectUI.RefreshUI();
            EditorUtility.SetDirty(levelSelectUI);
        }

        Debug.Log($"[LevelThumbnailGenerator] Successfully captured & assigned {assignedCount}/{entries.Count} level thumbnail(s) to '{OutputFolderAssetPath}'.");
    }

    private static void HideIfFound(string objName)
    {
        GameObject go = GameObject.Find(objName);
        if (go != null)
        {
            go.SetActive(false);
        }
    }

    private static void EnsureFolderExists(string assetFolderPath)
    {
        if (AssetDatabase.IsValidFolder(assetFolderPath)) return;

        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static string SanitizeFileName(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return "Level";
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            rawName = rawName.Replace(c, '_');
        }
        return rawName.Trim();
    }
}
