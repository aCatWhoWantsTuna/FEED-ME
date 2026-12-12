using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Custom Inspector for EndingCutsceneController with quick slide previewing,
/// AudioDatabase access, and Build Settings validation.
/// </summary>
[CustomEditor(typeof(EndingCutsceneController))]
public class EndingCutsceneControllerInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EndingCutsceneController controller = (EndingCutsceneController)target;
        if (controller == null) return;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Ending Whiteboard Tools", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Show All Slides (Edit)", GUILayout.Height(24)))
        {
            SetAllSlidesVisible(controller, true);
        }
        if (GUILayout.Button("Show Only Final Slide", GUILayout.Height(24)))
        {
            ShowOnlyFinalSlide(controller);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Open AudioDatabase (Ending BGM)", GUILayout.Height(24)))
        {
            AudioDatabaseMenuTools.OpenAudioDatabase();
        }
        if (GUILayout.Button("Ensure Ending in Build Settings", GUILayout.Height(24)))
        {
            EndingSceneBuilder.EnsureSceneInBuildSettings(EndingSceneBuilder.EndingScenePath);
        }
        EditorGUILayout.EndHorizontal();
    }

    private static void SetAllSlidesVisible(EndingCutsceneController controller, bool visible)
    {
        if (controller.storyboardSteps == null) return;
        foreach (EndingStoryboardStep step in controller.storyboardSteps)
        {
            if (step == null || step.targetObject == null) continue;
            Undo.RecordObject(step.targetObject, "Toggle Ending Slide Visibility");
            step.targetObject.SetActive(visible);
            CanvasGroup cg = step.targetObject.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                Undo.RecordObject(cg, "Reset Slide Alpha");
                cg.alpha = visible ? 1f : 0f;
            }
        }
        EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
    }

    private static void ShowOnlyFinalSlide(EndingCutsceneController controller)
    {
        if (controller.storyboardSteps == null || controller.storyboardSteps.Count == 0) return;
        int lastIdx = controller.storyboardSteps.Count - 1;
        for (int i = 0; i < controller.storyboardSteps.Count; i++)
        {
            EndingStoryboardStep step = controller.storyboardSteps[i];
            if (step == null || step.targetObject == null) continue;
            bool isLast = (i == lastIdx);
            Undo.RecordObject(step.targetObject, "Preview Final Slide");
            step.targetObject.SetActive(isLast);
            CanvasGroup cg = step.targetObject.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                Undo.RecordObject(cg, "Set Final Slide Alpha");
                cg.alpha = isLast ? 1f : 0f;
            }
        }
        EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
    }
}

/// <summary>
/// Editor utilities to build the Ending cutscene whiteboard scene (Assets/Scenes/Ending.unity),
/// register it in Build Settings, and add the Replay Ending button into Menu.unity.
/// </summary>
public static class EndingSceneBuilder
{
    public const string EndingScenePath = "Assets/Scenes/Ending.unity";
    public const string MenuScenePath = "Assets/Scenes/Menu.unity";

    [MenuItem("Tools/Ending Scene/1. Create or Rebuild Ending Whiteboard Scene")]
    public static void CreateOrRebuildEndingScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (File.Exists(EndingScenePath))
        {
            bool overwrite = EditorUtility.DisplayDialog(
                "Rebuild Ending Scene",
                $"'{EndingScenePath}' already exists. Overwrite it with a fresh Canvas whiteboard template?",
                "Overwrite",
                "Cancel");
            if (!overwrite) return;
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // Configure Main Camera for clean 2D whiteboard background
        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            mainCam.orthographic = true;
            mainCam.orthographicSize = 5f;
            mainCam.backgroundColor = new Color(0.97f, 0.96f, 0.92f, 1f);
            mainCam.clearFlags = CameraClearFlags.SolidColor;
        }

        // EventSystem using the project's New Input System UI module
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        // 1920x1080 Canvas matching Menu and VictoryPanel scaling
        GameObject canvasObj = new GameObject(
            "Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // Whiteboard Background
        GameObject bgObj = CreateStretchUI("Background", canvasObj.transform);
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(0.97f, 0.96f, 0.92f, 1f);
        bgImg.raycastTarget = false;

        // AnimationStage container (designer adds sprites/layers or attaches an Animator Controller here)
        GameObject stageObj = CreateStretchUI("AnimationStage", canvasObj.transform);
        Animator stageAnimator = stageObj.AddComponent<Animator>();
        stageAnimator.enabled = false;

        Sprite monsterCoverSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/Cover/pic_cover_monster.png");
        Sprite pinkCandySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/pic_candy_pink.png");
        Sprite blueCandySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/pic_candy_blue.png");
        Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/pic_preview_frame.png");

        // Sample Slide 1: Opening
        GameObject slide1 = CreateSlideContainer("Slide_1_Opening", stageObj.transform);
        CreateText(
            "Heading",
            slide1.transform,
            new Vector2(0f, 240f),
            new Vector2(1400f, 110f),
            "ALL MONSTERS ARE HAPPY!",
            72f,
            new Color(0.24f, 0.19f, 0.16f, 1f));
        CreateImage("MonsterArtwork", slide1.transform, new Vector2(0f, -40f), new Vector2(760f, 440f), monsterCoverSprite);

        // Sample Slide 2: Celebration
        GameObject slide2 = CreateSlideContainer("Slide_2_Celebration", stageObj.transform);
        CreateText(
            "Message",
            slide2.transform,
            new Vector2(0f, 160f),
            new Vector2(1400f, 120f),
            "THANK YOU FOR FEEDING US!",
            68f,
            new Color(0.24f, 0.19f, 0.16f, 1f));
        CreateImage("PinkCandyIcon", slide2.transform, new Vector2(-140f, -60f), new Vector2(180f, 180f), pinkCandySprite);
        CreateImage("BlueCandyIcon", slide2.transform, new Vector2(140f, -60f), new Vector2(180f, 180f), blueCandySprite);

        // Sample Slide 3: Persistent Final Frame ("THE END")
        GameObject slide3 = CreateSlideContainer("Slide_3_TheEnd", stageObj.transform);
        CreateText(
            "TheEndTitle",
            slide3.transform,
            new Vector2(0f, 160f),
            new Vector2(1400f, 140f),
            "THE END",
            108f,
            new Color(0.24f, 0.19f, 0.16f, 1f));
        CreateText(
            "CreditsPlaceholder",
            slide3.transform,
            new Vector2(0f, 10f),
            new Vector2(1200f, 90f),
            "Thanks for playing FEED ME!",
            42f,
            new Color(0.40f, 0.34f, 0.28f, 1f));

        // Back to Menu Button (revealed after cutscene finishes)
        GameObject backBtnObj = CreateButton(
            "BackToMenuButton",
            canvasObj.transform,
            new Vector2(0f, -320f),
            new Vector2(460f, 120f),
            frameSprite,
            "BACK TO MENU",
            40f);
        Button backBtn = backBtnObj.GetComponent<Button>();

        // EndingController GameObject
        GameObject controllerObj = new GameObject("EndingController");
        EndingCutsceneController controller = controllerObj.AddComponent<EndingCutsceneController>();
        controller.animationMode = EndingAnimationMode.SimpleCanvasSlides;
        controller.stageAnimator = stageAnimator;
        controller.backToMenuButton = backBtn;
        controller.storyboardSteps = new List<EndingStoryboardStep>
        {
            new EndingStoryboardStep
            {
                stepName = "1. Opening",
                targetObject = slide1,
                startDelay = 0.4f,
                fadeInDuration = 0.8f,
                holdDuration = 2.0f,
                fadeOutDuration = 0.6f,
                slideFromOffset = new Vector2(0f, -50f),
                popScale = true,
                optionalSfxName = "notification"
            },
            new EndingStoryboardStep
            {
                stepName = "2. Celebration",
                targetObject = slide2,
                startDelay = 0.2f,
                fadeInDuration = 0.8f,
                holdDuration = 2.0f,
                fadeOutDuration = 0.6f,
                slideFromOffset = new Vector2(0f, -50f),
                popScale = true,
                optionalSfxName = "victory"
            },
            new EndingStoryboardStep
            {
                stepName = "3. The End (Stays Visible)",
                targetObject = slide3,
                startDelay = 0.2f,
                fadeInDuration = 1.0f,
                holdDuration = 1.0f,
                fadeOutDuration = 0f,
                slideFromOffset = new Vector2(0f, -40f),
                popScale = false,
                optionalSfxName = ""
            }
        };

        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
        {
            AssetDatabase.CreateFolder("Assets", "Scenes");
        }

        EditorSceneManager.SaveScene(scene, EndingScenePath);
        EnsureSceneInBuildSettings(EndingScenePath);
        AssetDatabase.Refresh();

        Selection.activeGameObject = controllerObj;
        Debug.Log($"[EndingSceneBuilder] Created Ending whiteboard scene at '{EndingScenePath}' and enabled it in Build Settings!");
    }

    [MenuItem("Tools/Ending Scene/2. Add Replay Ending Button to Menu Scene")]
    public static void AddReplayEndingButtonToMenuScene()
    {
        if (SceneManager.GetActiveScene().path != MenuScenePath)
        {
            if (!File.Exists(MenuScenePath))
            {
                Debug.LogError($"[EndingSceneBuilder] Menu scene not found at {MenuScenePath}");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }
            EditorSceneManager.OpenScene(MenuScenePath);
        }

        CoverUIManager cover = Object.FindAnyObjectByType<CoverUIManager>();
        if (cover == null)
        {
            Debug.LogError("[EndingSceneBuilder] CoverUIManager not found in Menu scene.");
            return;
        }

        Transform parentPanel = cover.mainMenuPanel != null
            ? cover.mainMenuPanel.transform
            : (cover.coverUIRoot != null ? cover.coverUIRoot.transform : null);
        if (parentPanel == null)
        {
            Debug.LogError("[EndingSceneBuilder] MainMenuPanel not found on CoverUIManager.");
            return;
        }

        Transform existing = parentPanel.Find("ReplayEndingButton");
        GameObject btnObj;
        if (existing != null)
        {
            btnObj = existing.gameObject;
        }
        else
        {
            Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Image/pic_preview_frame.png");
            btnObj = CreateButton(
                "ReplayEndingButton",
                parentPanel,
                new Vector2(730f, -430f),
                new Vector2(340f, 100f),
                frameSprite,
                "REPLAY ENDING",
                30f);
            Undo.RegisterCreatedObjectUndo(btnObj, "Create ReplayEndingButton");
        }

        Undo.RecordObject(cover, "Assign ReplayEndingButton");
        cover.replayEndingButton = btnObj.GetComponent<Button>();
        EditorUtility.SetDirty(cover);
        EditorSceneManager.MarkSceneDirty(cover.gameObject.scene);

        Selection.activeGameObject = btnObj;
        Debug.Log("[EndingSceneBuilder] ReplayEndingButton added and bound to CoverUIManager in Menu scene. Move/style it as desired and save the scene!");
    }

    /// <summary>
    /// Ensures the specified scene path is present and enabled in EditorBuildSettings.
    /// </summary>
    public static void EnsureSceneInBuildSettings(string scenePath)
    {
        if (string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath))
        {
            Debug.LogWarning($"[EndingSceneBuilder] Scene file does not exist yet: {scenePath}");
            return;
        }

        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool found = false;
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath)
            {
                scenes[i].enabled = true;
                found = true;
                break;
            }
        }

        if (!found)
        {
            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log($"[EndingSceneBuilder] Enabled '{scenePath}' in Build Settings.");
    }

    private static GameObject CreateStretchUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        return go;
    }

    private static GameObject CreateSlideContainer(string name, Transform parent)
    {
        GameObject slide = CreateStretchUI(name, parent);
        CanvasGroup cg = slide.AddComponent<CanvasGroup>();
        cg.alpha = 1f;
        return slide;
    }

    private static Image CreateImage(string name, Transform parent, Vector2 anchoredPos, Vector2 size, Sprite sprite)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        Vector2 anchoredPos,
        Vector2 size,
        string content,
        float fontSize,
        Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static GameObject CreateButton(
        string name,
        Transform parent,
        Vector2 anchoredPos,
        Vector2 size,
        Sprite bgSprite,
        string labelText,
        float fontSize)
    {
        GameObject btnObj = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button),
            typeof(UIButtonSound));
        btnObj.transform.SetParent(parent, false);

        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = btnObj.GetComponent<Image>();
        if (bgSprite != null)
        {
            img.sprite = bgSprite;
            img.type = Image.Type.Simple;
        }
        img.color = Color.white;

        CreateText(
            "Label",
            btnObj.transform,
            Vector2.zero,
            size - new Vector2(24f, 12f),
            labelText,
            fontSize,
            new Color(0.24f, 0.19f, 0.16f, 1f));

        return btnObj;
    }
}
