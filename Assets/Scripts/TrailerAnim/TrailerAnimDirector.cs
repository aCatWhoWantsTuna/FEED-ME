using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Selects which actor a TrailerCue operates on.
/// </summary>
public enum TrailerActorTarget
{
    PinkMonster = 0,
    BlueMonster = 1,
    CustomTransform = 2
}

/// <summary>
/// Supported director actions for physics-preserving trailer animations in IngameAnim.
/// </summary>
public enum TrailerCueType
{
    Wait = 0,
    Dialogue = 1,
    HideDialogue = 2,
    DrawPath = 3,
    ClearDrawnLines = 4,
    SpawnCandy = 5,
    WaitUntilAllCandiesGone = 6,
    ShowNoCandyAlert = 7,
    HideNoCandyAlert = 8,
    MonsterReact = 9,
    MoveTransform = 10,
    SetObjectActive = 11,
    PlaySFX = 12,
    TriggerUnityEvent = 13
}

/// <summary>
/// Candy prefab selector for SpawnCandy cues.
/// </summary>
public enum TrailerCandyType
{
    BlueCandy = 0,
    PinkCandy = 1,
    CustomPrefab = 2
}

/// <summary>
/// Expressive monster animations/state toggles for MonsterReact cues.
/// </summary>
public enum TrailerMonsterReaction
{
    HappyBounce = 0,
    AngryShake = 1,
    SetNormalPose = 2,
    SetRestPose = 3,
    HideOrderBubble = 4,
    ShowOrderBubble = 5
}

/// <summary>
/// A single director cue in a trailer animation sequence.
/// Cues run in order (or concurrently when waitForCompletion is false) while standard 2D physics
/// and Monster behaviors continue running live.
/// </summary>
[Serializable]
public class TrailerCue
{
    [Tooltip("Readable label describing this beat in the storyboard.")]
    public string label = "New Cue";

    [Tooltip("Uncheck to temporarily skip this cue without deleting it.")]
    public bool enabled = true;

    [Tooltip("Action performed by this cue.")]
    public TrailerCueType actionType = TrailerCueType.Wait;

    [Tooltip("If true, the director waits for this cue to finish before starting the next cue. Uncheck to run in parallel with the next cue.")]
    public bool waitForCompletion = true;

    [Min(0f)]
    [Tooltip("Optional pause (seconds) before executing this cue.")]
    public float delayBefore = 0f;

    [Min(0f)]
    [Tooltip("Optional pause (seconds) after this cue completes.")]
    public float delayAfter = 0f;

    // --- Actor Target ---
    public TrailerActorTarget actorTarget = TrailerActorTarget.PinkMonster;
    public Transform customTarget;

    // --- Timing / Wait ---
    [Min(0f)]
    public float duration = 1.0f;

    [Min(0.1f)]
    public float timeout = 12.0f;

    // --- Dialogue ---
    [Tooltip("Optional manually-placed TrailerDialogueBubble in the scene. When assigned, uses its exact scene position, scale, and TextMeshPro font size instead of auto-generating a bubble.")]
    public TrailerDialogueBubble customBubble;
    [TextArea(1, 3)]
    public string dialogueText = "I'm hungry :(";
    public SpeechBubbleDirection bubbleSide = SpeechBubbleDirection.RightOfMonster;
    public Vector2 bubbleOffset = new Vector2(1.9f, 2.25f);
    [Min(0.1f)]
    public float bubbleScale = 1.0f;
    [Min(0f)]
    public float typewriterCharsPerSec = 28f;
    [Tooltip("If true, bubble stays visible after finishing until replaced or hidden by HideDialogue.")]
    public bool keepBubbleVisible = true;
    [Min(0f)]
    public float holdDuration = 1.4f;
    [Tooltip("Used by HideDialogue: hide all active dialogue bubbles instead of only the targeted actor.")]
    public bool hideAllBubbles = true;

    // --- Audio ---
    public string sfxName = "notification";

    // --- DrawPath ---
    [Tooltip("Scene TrailerPath object whose spline will be drawn automatically.")]
    public TrailerPath pathReference;
    [Tooltip("Fallback world-space waypoints used only if pathReference is null.")]
    public List<Vector2> inlineWaypoints = new List<Vector2>();
    [Min(0.05f)]
    public float drawDuration = 1.1f;
    public bool animatePenIcon = true;
    [Tooltip("Offset from the path's start point where the pen glides in from.")]
    public Vector2 penApproachOffset = new Vector2(1.3f, 0.9f);
    [Min(0f)]
    public float penEnterDuration = 0.25f;
    [Min(0f)]
    public float penExitDuration = 0.22f;
    public bool hidePenAfterDraw = true;
    [Tooltip("Updates EdgeCollider2D continuously as the line is drawn, matching in-game physics.")]
    public bool enablePhysicsWhileDrawing = true;

    // --- SpawnCandy ---
    public TrailerCandyType candyType = TrailerCandyType.BlueCandy;
    public GameObject customCandyPrefab;
    [Tooltip("Optional Transform marking the spawn point. If null, uses spawnPosition.")]
    public Transform spawnMarker;
    public Vector3 spawnPosition = new Vector3(4.8f, 5.8f, 0f);
    [Min(1)]
    public int spawnCount = 1;
    [Min(0f)]
    public float spawnInterval = 0.6f;
    public Vector2 initialVelocity = Vector2.zero;
    public float initialAngularVelocity = 0f;

    // --- NoCandyAlert ---
    [Tooltip("If false and NoCandyAlert is already visible (e.g. triggered automatically by physics eating), avoids double-popping.")]
    public bool forceReplayAlertIfVisible = false;

    // --- MonsterReact ---
    public TrailerMonsterReaction monsterReaction = TrailerMonsterReaction.AngryShake;
    [Min(0.1f)]
    public float reactionIntensity = 1.0f;

    // --- MoveTransform ---
    public Vector3 targetPosition = Vector3.zero;
    public bool animatePosition = true;
    [Tooltip("If true, targetPosition is added as a delta offset from the Transform's starting position.")]
    public bool positionIsOffset = true;
    public Vector3 targetScale = Vector3.one;
    public bool animateScale = false;
    public float targetZRotation = 0f;
    public bool animateRotation = false;

    // --- SetObjectActive ---
    public GameObject targetObject;
    public bool setActiveState = true;

    // --- UnityEvent ---
    public UnityEvent onCueExecuted;
}

/// <summary>
/// Director controller for the IngameAnim scene.
/// Runs a timeline of trailer animation cues (dialogue, automated pen path drawing, candy spawning,
/// alerts, monster reactions, camera/object moves) while preserving authentic in-level 2D physics
/// and Monster behaviors.
/// </summary>
[DefaultExecutionOrder(-200)]
public class TrailerAnimDirector : MonoBehaviour
{
    [Header("-- Playback Controls --")]
    [Tooltip("Automatically begin playing the cue sequence when Play Mode starts.")]
    public bool autoPlayOnStart = true;

    [Tooltip("Delay (seconds) after scene start before the first cue runs.")]
    [Min(0f)]
    public float initialStartDelay = 0.35f;

    [Tooltip("Press this key in Play Mode to reload the scene and replay the animation cleanly from frame 0.")]
    public Key replayKey = Key.R;

    [Tooltip("Press this key in Play Mode to start (if idle) or toggle pause/resume.")]
    public Key playPauseKey = Key.Space;

    [Header("-- IngameAnim Stage & Physics Mode --")]
    [Tooltip("Disables manual player drawing, GameFlowManager win/fail popups, PauseMenu, and LevelData auto-load while keeping full 2D physics active.")]
    public bool disableGameplayInput = true;

    [Tooltip("Hides in-game HUD chrome (FrameOverlay, Pipe, CandyQueue, Pens, Buttons) for a clean trailer frame. Uncheck to keep full gameplay UI.")]
    public bool hideGameplayHUD = true;

    [Tooltip("Centers Main Camera to cleanCameraPosition when hideGameplayHUD is enabled (removes the LevelEditor left-sidebar offset).")]
    public bool overrideCameraInCleanMode = true;

    public Vector3 cleanCameraPosition = new Vector3(0f, 0f, -10f);
    public float cleanCameraOrthoSize = 5.2f;

    [Tooltip("Hides each monster's default 'I need N [candy]' order bubble on start so custom dialogue bubbles stand out cleanly.")]
    public bool hideMonsterOrderBubbles = true;

    [Tooltip("Keep Monster.Update() mouth-opening, breathing, eating, and NoCandyAlert triggers fully active.")]
    public bool preserveMonsterPhysicsBehavior = true;

    [Header("-- Audio Settings --")]
    [Tooltip("Toggle background music (BGM) on or off in this trailer scene. Sound effects (SFX) remain active either way.")]
    public bool playBGM = true;

    [Header("-- Scene Actors --")]
    public Monster pinkMonster;
    public Monster blueMonster;

    [Header("-- Shared Prefabs & Visual Assets --")]
    public GameObject linePrefab;
    public GameObject penCursorObject;
    public Vector2 penCursorOffset = new Vector2(0.14f, 0.3f);
    public GameObject blueCandyPrefab;
    public GameObject pinkCandyPrefab;
    public Sprite dialogueBubbleLeftTailSprite;
    public Sprite dialogueBubbleRightTailSprite;
    public TMP_FontAsset dialogueFont;

    [Header("-- Director Cue Sequence --")]
    public List<TrailerCue> cues = new List<TrailerCue>();

    // Runtime state
    private readonly List<GameObject> spawnedLines = new List<GameObject>();
    private readonly List<GameObject> trackedCandies = new List<GameObject>();
    private readonly Dictionary<Transform, TrailerDialogueBubble> actorBubbles = new Dictionary<Transform, TrailerDialogueBubble>();
    private readonly HashSet<TrailerDialogueBubble> manualBubbles = new HashSet<TrailerDialogueBubble>();
    private readonly Dictionary<GameObject, Vector3> cachedAlertScales = new Dictionary<GameObject, Vector3>();
    private readonly List<Coroutine> parallelCoroutines = new List<Coroutine>();

    private Coroutine sequenceCoroutine;
    private Transform dialogueContainer;
    private Material cachedSpriteMaterial;
    private SpriteRenderer penCursorRenderer;
    private bool isPlayingSequence = false;
    private bool isPaused = false;
    private int currentCueIndex = -1;

    /// <summary>True while the cue sequence is actively running.</summary>
    public bool IsPlaying => isPlayingSequence;

    /// <summary>Zero-based index of the currently executing cue (-1 when idle).</summary>
    public int CurrentCueIndex => currentCueIndex;

    private static readonly string[] GameplayHudObjectNames =
    {
        "FrameOverlay",
        "PreviewPanel",
        "CandyQueueTitle",
        "PenContainer",
        "Play_Pause",
        "Reset",
        "MenuButton",
        "LevelTitleText",
        "VictoryPanel",
        "GameOverPanel",
        "StuckRetryHint",
        "PauseMenuPanel",
        "Arrow",
        "Pipe"
    };

    void Awake()
    {
        Time.timeScale = 1f;
        ResolveSceneReferences();

        if (disableGameplayInput)
        {
            NeutralizeGameplayManagers();
        }
    }

    void Start()
    {
        ApplyStageVisualSettings();
        ApplyBgmSetting();
        CacheMonsterAlertScales();
        EnsureDialogueContainer();
        InitializeManualSceneBubbles();

        if (penCursorObject != null)
        {
            penCursorRenderer = penCursorObject.GetComponent<SpriteRenderer>();
            CursorSwitcher switcher = penCursorObject.GetComponent<CursorSwitcher>();
            if (switcher != null)
            {
                switcher.enabled = false;
            }
            penCursorObject.SetActive(false);
        }

        StartCoroutine(PostStartSetupAndAutoPlay());
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        if (replayKey != Key.None && Keyboard.current[replayKey].wasPressedThisFrame)
        {
            RestartScene();
            return;
        }

        if (playPauseKey != Key.None && Keyboard.current[playPauseKey].wasPressedThisFrame)
        {
            if (!isPlayingSequence)
            {
                PlaySequence();
            }
            else
            {
                TogglePause();
            }
        }
    }

    private IEnumerator PostStartSetupAndAutoPlay()
    {
        // Wait 1 frame so Monster.Start() finishes RefreshSpeechBubble() and ApplyEquippedOutfit()
        yield return null;

        ApplyBgmSetting();

        if (hideMonsterOrderBubbles)
        {
            HideAllMonsterOrderBubbles();
        }

        if (autoPlayOnStart)
        {
            PlaySequence();
        }
    }

    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            ApplyBgmSetting();
        }
    }

    /// <summary>
    /// Enables or disables BGM playback on AudioManager without affecting sound effects (SFX).
    /// </summary>
    public void SetBgmEnabled(bool enabled)
    {
        playBGM = enabled;
        ApplyBgmSetting();
    }

    /// <summary>
    /// Applies the current playBGM toggle state to AudioManager.instance.bgmSource.
    /// </summary>
    public void ApplyBgmSetting()
    {
        if (!Application.isPlaying) return;
        AudioManager audio = AudioManager.instance;
        if (audio == null || audio.bgmSource == null) return;

        audio.bgmSource.mute = !playBGM;
        if (playBGM)
        {
            if (!audio.bgmSource.isPlaying && audio.bgmSource.clip != null)
            {
                audio.bgmSource.UnPause();
                if (!audio.bgmSource.isPlaying)
                {
                    audio.bgmSource.Play();
                }
            }
        }
        else
        {
            if (audio.bgmSource.isPlaying)
            {
                audio.bgmSource.Pause();
            }
        }
    }

    // =====================================================================
    // Public Control API
    // =====================================================================

    /// <summary>
    /// Starts playing the director cue sequence from the beginning.
    /// </summary>
    public void PlaySequence()
    {
        StopSequence();
        isPaused = false;
        Time.timeScale = 1f;
        sequenceCoroutine = StartCoroutine(RunSequenceRoutine());
    }

    /// <summary>
    /// Stops any active director cue playback.
    /// </summary>
    public void StopSequence()
    {
        if (sequenceCoroutine != null)
        {
            StopCoroutine(sequenceCoroutine);
            sequenceCoroutine = null;
        }

        for (int i = 0; i < parallelCoroutines.Count; i++)
        {
            if (parallelCoroutines[i] != null)
            {
                StopCoroutine(parallelCoroutines[i]);
            }
        }
        parallelCoroutines.Clear();

        isPlayingSequence = false;
        currentCueIndex = -1;
    }

    /// <summary>
    /// Toggles Time.timeScale pause/resume (pauses both director coroutines and 2D physics together).
    /// </summary>
    public void TogglePause()
    {
        isPaused = !isPaused;
        Time.timeScale = isPaused ? 0f : 1f;
    }

    /// <summary>
    /// Reloads the active scene for a deterministic replay from frame 0.
    /// </summary>
    public void RestartScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>
    /// Toggles visibility of gameplay HUD objects (usable in both Edit Mode and Play Mode).
    /// </summary>
    public void SetGameplayHudVisible(bool visible)
    {
        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas != null)
        {
            foreach (string hudName in GameplayHudObjectNames)
            {
                Transform child = canvas.transform.Find(hudName);
                if (child != null)
                {
                    // Panels that are normally hidden during gameplay should stay hidden even when HUD is enabled
                    if (visible && (hudName == "VictoryPanel" || hudName == "GameOverPanel" || hudName == "StuckRetryHint" || hudName == "PauseMenuPanel"))
                    {
                        child.gameObject.SetActive(false);
                    }
                    else
                    {
                        child.gameObject.SetActive(visible);
                    }
                }
            }
        }

        GameObject pipe = GameObject.Find("Pipe");
        if (pipe != null)
        {
            pipe.SetActive(visible);
        }
        else
        {
            // Find even if currently inactive
            GameFlowManager gfm = FindAnyObjectByType<GameFlowManager>(FindObjectsInactive.Include);
            if (gfm != null && gfm.pipeTransform != null)
            {
                gfm.pipeTransform.gameObject.SetActive(visible);
            }
        }
    }

    // =====================================================================
    // Reference Resolution & Scene Neutralization
    // =====================================================================

    private void ResolveSceneReferences()
    {
        DrawManager drawManager = FindAnyObjectByType<DrawManager>(FindObjectsInactive.Include);
        if (drawManager != null)
        {
            if (linePrefab == null) linePrefab = drawManager.linePrefab;
            if (penCursorObject == null) penCursorObject = drawManager.customPenCursor;
        }

        LevelDatabase db = LevelDatabase.Instance;
        if (db != null)
        {
            if (blueCandyPrefab == null) blueCandyPrefab = db.blueCandyPrefab;
            if (pinkCandyPrefab == null) pinkCandyPrefab = db.pinkCandyPrefab;
        }

        if (pinkMonster == null || blueMonster == null)
        {
            Monster[] monsters = FindObjectsByType<Monster>(FindObjectsInactive.Exclude);
            foreach (Monster m in monsters)
            {
                if (m == null) continue;
                if (blueMonster == null && m.targetColorTag == "BlueCandy")
                {
                    blueMonster = m;
                }
                else if (pinkMonster == null && m.targetColorTag != "BlueCandy")
                {
                    pinkMonster = m;
                }
            }
        }

        // Borrow the URP 2D Sprite material from a monster so runtime bubbles render identically
        Monster sampleMonster = pinkMonster != null ? pinkMonster : blueMonster;
        if (sampleMonster != null)
        {
            SpriteRenderer sr = sampleMonster.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                cachedSpriteMaterial = sr.sharedMaterial;
            }
        }
    }

    private void NeutralizeGameplayManagers()
    {
        LevelEditorManager editorManager = FindAnyObjectByType<LevelEditorManager>(FindObjectsInactive.Include);
        if (editorManager != null)
        {
            editorManager.loadTargetLevelOnPlayInEditor = false;
            editorManager.enabled = false;
        }

        GameFlowManager flowManager = FindAnyObjectByType<GameFlowManager>(FindObjectsInactive.Include);
        if (flowManager != null)
        {
            flowManager.enabled = false;
        }

        DrawManager drawManager = FindAnyObjectByType<DrawManager>(FindObjectsInactive.Include);
        if (drawManager != null)
        {
            drawManager.enabled = false;
        }

        PauseMenuManager pauseManager = FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include);
        if (pauseManager != null)
        {
            pauseManager.enabled = false;
        }
    }

    private void ApplyStageVisualSettings()
    {
        if (hideGameplayHUD)
        {
            SetGameplayHudVisible(false);
            if (overrideCameraInCleanMode && Camera.main != null)
            {
                Camera.main.transform.position = cleanCameraPosition;
                Camera.main.orthographicSize = cleanCameraOrthoSize;
            }
        }

        if (!preserveMonsterPhysicsBehavior)
        {
            Monster[] allMonsters = FindObjectsByType<Monster>(FindObjectsInactive.Exclude);
            foreach (Monster m in allMonsters)
            {
                if (m != null) m.enabled = false;
            }
        }
    }

    private void HideAllMonsterOrderBubbles()
    {
        Monster[] allMonsters = FindObjectsByType<Monster>(FindObjectsInactive.Include);
        foreach (Monster m in allMonsters)
        {
            if (m != null)
            {
                m.HideSpeechBubble();
            }
        }
    }

    private void CacheMonsterAlertScales()
    {
        cachedAlertScales.Clear();
        Monster[] allMonsters = FindObjectsByType<Monster>(FindObjectsInactive.Include);
        foreach (Monster m in allMonsters)
        {
            if (m != null && m.noCandyAlert != null && !cachedAlertScales.ContainsKey(m.noCandyAlert))
            {
                cachedAlertScales[m.noCandyAlert] = m.noCandyAlert.transform.localScale;
            }
        }
    }

    private void EnsureDialogueContainer()
    {
        if (dialogueContainer != null) return;
        GameObject container = new GameObject("TrailerDialogueBubbles");
        container.transform.SetParent(transform, false);
        dialogueContainer = container.transform;
    }

    private void InitializeManualSceneBubbles()
    {
        manualBubbles.Clear();

        // Register all scene-placed TrailerDialogueBubble instances (including those referenced by cues)
        TrailerDialogueBubble[] sceneBubbles = FindObjectsByType<TrailerDialogueBubble>(FindObjectsInactive.Include);
        foreach (TrailerDialogueBubble b in sceneBubbles)
        {
            if (b == null) continue;
            RegisterManualBubble(b);
        }

        if (cues != null)
        {
            foreach (TrailerCue cue in cues)
            {
                if (cue != null && cue.customBubble != null)
                {
                    RegisterManualBubble(cue.customBubble);
                }
            }
        }
    }

    private void RegisterManualBubble(TrailerDialogueBubble bubble)
    {
        if (bubble == null) return;
        bubble.CacheAuthoredScale();
        bubble.ResolveReferences();
        manualBubbles.Add(bubble);

        if (bubble.preserveSceneLayout && bubble.hideOnPlayStart)
        {
            bubble.HideImmediate();
        }
    }

    // =====================================================================
    // Sequence Runner
    // =====================================================================

    private IEnumerator RunSequenceRoutine()
    {
        isPlayingSequence = true;
        currentCueIndex = -1;

        if (initialStartDelay > 0f)
        {
            yield return new WaitForSeconds(initialStartDelay);
        }

        for (int i = 0; i < cues.Count; i++)
        {
            TrailerCue cue = cues[i];
            if (cue == null || !cue.enabled) continue;

            currentCueIndex = i;

            if (cue.delayBefore > 0f)
            {
                yield return new WaitForSeconds(cue.delayBefore);
            }

            if (cue.waitForCompletion)
            {
                yield return StartCoroutine(ExecuteCueRoutine(cue));
            }
            else
            {
                Coroutine co = StartCoroutine(ExecuteCueRoutine(cue));
                parallelCoroutines.Add(co);
            }

            if (cue.delayAfter > 0f)
            {
                yield return new WaitForSeconds(cue.delayAfter);
            }
        }

        currentCueIndex = -1;
        isPlayingSequence = false;
        sequenceCoroutine = null;
        Debug.Log("[TrailerAnimDirector] Sequence completed.");
    }

    private IEnumerator ExecuteCueRoutine(TrailerCue cue)
    {
        switch (cue.actionType)
        {
            case TrailerCueType.Wait:
                if (cue.duration > 0f) yield return new WaitForSeconds(cue.duration);
                break;

            case TrailerCueType.Dialogue:
                yield return StartCoroutine(ExecuteDialogueCue(cue));
                break;

            case TrailerCueType.HideDialogue:
                yield return StartCoroutine(ExecuteHideDialogueCue(cue));
                break;

            case TrailerCueType.DrawPath:
                yield return StartCoroutine(ExecuteDrawPathCue(cue));
                break;

            case TrailerCueType.ClearDrawnLines:
                ClearAllSpawnedLines();
                break;

            case TrailerCueType.SpawnCandy:
                yield return StartCoroutine(ExecuteSpawnCandyCue(cue));
                break;

            case TrailerCueType.WaitUntilAllCandiesGone:
                yield return StartCoroutine(ExecuteWaitCandiesGoneCue(cue));
                break;

            case TrailerCueType.ShowNoCandyAlert:
                ExecuteShowAlertCue(cue);
                break;

            case TrailerCueType.HideNoCandyAlert:
                ExecuteHideAlertCue(cue);
                break;

            case TrailerCueType.MonsterReact:
                yield return StartCoroutine(ExecuteMonsterReactCue(cue));
                break;

            case TrailerCueType.MoveTransform:
                yield return StartCoroutine(ExecuteMoveTransformCue(cue));
                break;

            case TrailerCueType.SetObjectActive:
                if (cue.targetObject != null)
                {
                    cue.targetObject.SetActive(cue.setActiveState);
                }
                break;

            case TrailerCueType.PlaySFX:
                if (!string.IsNullOrEmpty(cue.sfxName) && AudioManager.instance != null)
                {
                    AudioManager.instance.PlaySFX(cue.sfxName);
                }
                break;

            case TrailerCueType.TriggerUnityEvent:
                cue.onCueExecuted?.Invoke();
                break;
        }
    }

    // =====================================================================
    // Individual Cue Implementations
    // =====================================================================

    private Transform ResolveTargetTransform(TrailerCue cue)
    {
        switch (cue.actorTarget)
        {
            case TrailerActorTarget.PinkMonster:
                return pinkMonster != null ? pinkMonster.transform : null;
            case TrailerActorTarget.BlueMonster:
                return blueMonster != null ? blueMonster.transform : null;
            case TrailerActorTarget.CustomTransform:
                return cue.customTarget;
            default:
                return null;
        }
    }

    private Monster ResolveTargetMonster(TrailerCue cue)
    {
        switch (cue.actorTarget)
        {
            case TrailerActorTarget.PinkMonster:
                return pinkMonster;
            case TrailerActorTarget.BlueMonster:
                return blueMonster;
            case TrailerActorTarget.CustomTransform:
                return cue.customTarget != null ? cue.customTarget.GetComponentInChildren<Monster>(true) : null;
            default:
                return null;
        }
    }

    private TrailerDialogueBubble GetOrCreateBubbleForActor(Transform actor)
    {
        EnsureDialogueContainer();
        Transform key = actor != null ? actor : dialogueContainer;

        if (!actorBubbles.TryGetValue(key, out TrailerDialogueBubble bubble) || bubble == null)
        {
            string bubbleName = actor != null ? $"DialogueBubble_{actor.name}" : "DialogueBubble_Global";
            bubble = TrailerDialogueBubble.CreateRuntimeBubble(
                bubbleName,
                dialogueContainer,
                dialogueBubbleLeftTailSprite,
                dialogueBubbleRightTailSprite,
                dialogueFont,
                cachedSpriteMaterial);
            actorBubbles[key] = bubble;
        }

        return bubble;
    }

    private IEnumerator ExecuteDialogueCue(TrailerCue cue)
    {
        // Manual scene-placed bubble: preserve its authored position, scale, sprite, and TextMeshPro font size
        if (cue.customBubble != null)
        {
            cue.customBubble.CacheAuthoredScale();
            cue.customBubble.ResolveReferences();
            manualBubbles.Add(cue.customBubble);

            yield return StartCoroutine(cue.customBubble.ShowManualRoutine(
                cue.dialogueText,
                cue.typewriterCharsPerSec,
                cue.sfxName));

            if (!cue.keepBubbleVisible)
            {
                if (cue.holdDuration > 0f)
                {
                    yield return new WaitForSeconds(cue.holdDuration);
                }
                yield return StartCoroutine(cue.customBubble.HideRoutine());
            }
            yield break;
        }

        Transform actor = ResolveTargetTransform(cue);
        TrailerDialogueBubble bubble = GetOrCreateBubbleForActor(actor);

        Vector3 basePos = actor != null ? actor.position : Vector3.zero;
        Vector3 bubblePos = new Vector3(
            basePos.x + cue.bubbleOffset.x,
            basePos.y + cue.bubbleOffset.y,
            0f);

        yield return StartCoroutine(bubble.ShowRoutine(
            cue.dialogueText,
            cue.bubbleSide,
            bubblePos,
            cue.bubbleScale,
            cue.typewriterCharsPerSec,
            cue.sfxName));

        if (!cue.keepBubbleVisible)
        {
            if (cue.holdDuration > 0f)
            {
                yield return new WaitForSeconds(cue.holdDuration);
            }
            yield return StartCoroutine(bubble.HideRoutine());
        }
    }

    private IEnumerator ExecuteHideDialogueCue(TrailerCue cue)
    {
        if (cue.hideAllBubbles)
        {
            float maxWait = 0f;
            foreach (var kvp in actorBubbles)
            {
                if (kvp.Value != null && kvp.Value.IsVisible)
                {
                    kvp.Value.StartHideAsync();
                    maxWait = Mathf.Max(maxWait, kvp.Value.popOutDuration);
                }
            }
            foreach (TrailerDialogueBubble manual in manualBubbles)
            {
                if (manual != null && manual.IsVisible)
                {
                    manual.StartHideAsync();
                    maxWait = Mathf.Max(maxWait, manual.popOutDuration);
                }
            }
            if (maxWait > 0f)
            {
                yield return new WaitForSeconds(maxWait + 0.02f);
            }
        }
        else if (cue.customBubble != null)
        {
            yield return StartCoroutine(cue.customBubble.HideRoutine());
        }
        else
        {
            Transform actor = ResolveTargetTransform(cue);
            if (actor != null && actorBubbles.TryGetValue(actor, out TrailerDialogueBubble bubble) && bubble != null)
            {
                yield return StartCoroutine(bubble.HideRoutine());
            }
        }
    }

    private IEnumerator ExecuteDrawPathCue(TrailerCue cue)
    {
        if (linePrefab == null)
        {
            Debug.LogWarning("[TrailerAnimDirector] Cannot execute DrawPath: linePrefab is not assigned.");
            yield break;
        }

        List<Vector2> sampledPoints = null;
        if (cue.pathReference != null)
        {
            sampledPoints = cue.pathReference.GetSampledWorldPoints();
        }
        else if (cue.inlineWaypoints != null && cue.inlineWaypoints.Count >= 2)
        {
            sampledPoints = TrailerPath.SamplePoints(cue.inlineWaypoints, true, 14);
        }

        if (sampledPoints == null || sampledPoints.Count < 2)
        {
            Debug.LogWarning($"[TrailerAnimDirector] DrawPath cue '{cue.label}' has fewer than 2 points.");
            yield break;
        }

        float[] cumLengths = TrailerPath.ComputeCumulativeLengths(sampledPoints);
        float totalLength = cumLengths[cumLengths.Length - 1];
        if (totalLength <= 0.001f) yield break;

        Vector2 startPt = sampledPoints[0];
        Vector2 endPt = sampledPoints[sampledPoints.Count - 1];

        // 1. Glide & fade pen cursor into start point
        if (cue.animatePenIcon && penCursorObject != null)
        {
            Vector2 approachStart = startPt + cue.penApproachOffset;
            penCursorObject.SetActive(true);
            SetPenCursorPosition(approachStart);
            SetPenAlpha(0f);

            float enterDur = Mathf.Max(0f, cue.penEnterDuration);
            if (enterDur > 0f)
            {
                float elapsed = 0f;
                while (elapsed < enterDur)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / enterDur);
                    float easeOut = 1f - Mathf.Pow(1f - t, 3f);
                    SetPenCursorPosition(Vector2.Lerp(approachStart, startPt, easeOut));
                    SetPenAlpha(easeOut);
                    yield return null;
                }
            }

            SetPenCursorPosition(startPt);
            SetPenAlpha(1f);
        }

        if (!string.IsNullOrEmpty(cue.sfxName) && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(cue.sfxName);
        }

        // 2. Instantiate exact gameplay LinePrefab at world origin (matching DrawManager.CreateLine)
        GameObject lineObj = Instantiate(linePrefab, Vector3.zero, Quaternion.identity);
        lineObj.name = $"TrailerLine_{spawnedLines.Count + 1}";
        spawnedLines.Add(lineObj);

        LineRenderer lr = lineObj.GetComponent<LineRenderer>();
        EdgeCollider2D edge = lineObj.GetComponent<EdgeCollider2D>();

        List<Vector2> drawnPoints = new List<Vector2>(sampledPoints.Count) { startPt, startPt };
        ApplyLineGeometry(lr, edge, drawnPoints, cue.enablePhysicsWhileDrawing);

        // 3. Draw progressively along arc length with smooth ease-in-out
        float drawDur = Mathf.Max(0.05f, cue.drawDuration);
        float drawElapsed = 0f;
        int nextSampleIdx = 1;

        while (drawElapsed < drawDur)
        {
            drawElapsed += Time.deltaTime;
            float linearT = Mathf.Clamp01(drawElapsed / drawDur);
            float easedT = Mathf.SmoothStep(0f, 1f, linearT);
            float targetDist = easedT * totalLength;

            while (nextSampleIdx < sampledPoints.Count && cumLengths[nextSampleIdx] <= targetDist)
            {
                // Replace the trailing dynamic tip point with the committed sample point
                if (drawnPoints.Count >= 2 && drawnPoints[drawnPoints.Count - 1] == drawnPoints[drawnPoints.Count - 2])
                {
                    drawnPoints[drawnPoints.Count - 1] = sampledPoints[nextSampleIdx];
                }
                else
                {
                    drawnPoints.Add(sampledPoints[nextSampleIdx]);
                }
                nextSampleIdx++;
            }

            // Compute exact interpolated pen tip position on the current segment
            Vector2 tipPos = endPt;
            if (nextSampleIdx < sampledPoints.Count)
            {
                int prevIdx = nextSampleIdx - 1;
                float segLen = Mathf.Max(0.0001f, cumLengths[nextSampleIdx] - cumLengths[prevIdx]);
                float segT = Mathf.Clamp01((targetDist - cumLengths[prevIdx]) / segLen);
                tipPos = Vector2.Lerp(sampledPoints[prevIdx], sampledPoints[nextSampleIdx], segT);
            }

            // Temporarily preview tipPos on the renderer/collider
            List<Vector2> framePoints = new List<Vector2>(drawnPoints);
            if (Vector2.Distance(framePoints[framePoints.Count - 1], tipPos) > 0.005f)
            {
                framePoints.Add(tipPos);
            }

            ApplyLineGeometry(lr, edge, framePoints, cue.enablePhysicsWhileDrawing);

            if (cue.animatePenIcon && penCursorObject != null)
            {
                SetPenCursorPosition(tipPos);
            }

            yield return null;
        }

        // Commit exact final spline to LineRenderer & EdgeCollider2D
        ApplyLineGeometry(lr, edge, sampledPoints, true);

        if (cue.animatePenIcon && penCursorObject != null)
        {
            SetPenCursorPosition(endPt);

            // 4. Lift & fade pen away after stroke finishes
            if (cue.hidePenAfterDraw)
            {
                Vector2 exitTarget = endPt + new Vector2(0.8f, 0.9f);
                float exitDur = Mathf.Max(0f, cue.penExitDuration);
                if (exitDur > 0f)
                {
                    float elapsed = 0f;
                    while (elapsed < exitDur)
                    {
                        elapsed += Time.deltaTime;
                        float t = Mathf.Clamp01(elapsed / exitDur);
                        float ease = Mathf.SmoothStep(0f, 1f, t);
                        SetPenCursorPosition(Vector2.Lerp(endPt, exitTarget, ease));
                        SetPenAlpha(1f - ease);
                        yield return null;
                    }
                }
                SetPenAlpha(1f);
                penCursorObject.SetActive(false);
            }
        }
    }

    private static void ApplyLineGeometry(LineRenderer lr, EdgeCollider2D edge, List<Vector2> points, bool updateCollider)
    {
        if (points == null || points.Count < 2) return;

        if (lr != null)
        {
            lr.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++)
            {
                lr.SetPosition(i, new Vector3(points[i].x, points[i].y, 0f));
            }
        }

        if (edge != null)
        {
            edge.enabled = updateCollider;
            if (updateCollider)
            {
                edge.points = points.ToArray();
            }
        }
    }

    private void SetPenCursorPosition(Vector2 tipWorldPos)
    {
        if (penCursorObject == null) return;
        penCursorObject.transform.position = new Vector3(
            tipWorldPos.x + penCursorOffset.x,
            tipWorldPos.y + penCursorOffset.y,
            penCursorObject.transform.position.z);
    }

    private void SetPenAlpha(float alpha)
    {
        if (penCursorRenderer == null) return;
        Color c = penCursorRenderer.color;
        c.a = Mathf.Clamp01(alpha);
        penCursorRenderer.color = c;
    }

    public void ClearAllSpawnedLines()
    {
        for (int i = spawnedLines.Count - 1; i >= 0; i--)
        {
            if (spawnedLines[i] != null)
            {
                Destroy(spawnedLines[i]);
            }
        }
        spawnedLines.Clear();
    }

    private IEnumerator ExecuteSpawnCandyCue(TrailerCue cue)
    {
        GameObject prefab = ResolveCandyPrefab(cue);
        if (prefab == null)
        {
            Debug.LogWarning($"[TrailerAnimDirector] SpawnCandy cue '{cue.label}' could not resolve candy prefab.");
            yield break;
        }

        int count = Mathf.Max(1, cue.spawnCount);
        for (int i = 0; i < count; i++)
        {
            Vector3 pos = cue.spawnMarker != null ? cue.spawnMarker.position : cue.spawnPosition;
            GameObject candy = Instantiate(prefab, pos, Quaternion.identity);
            trackedCandies.Add(candy);

            Rigidbody2D rb = candy.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                if (cue.initialVelocity.sqrMagnitude > 0.0001f)
                {
                    rb.linearVelocity = cue.initialVelocity;
                }
                if (Mathf.Abs(cue.initialAngularVelocity) > 0.0001f)
                {
                    rb.angularVelocity = cue.initialAngularVelocity;
                }
            }

            if (i < count - 1 && cue.spawnInterval > 0f)
            {
                yield return new WaitForSeconds(cue.spawnInterval);
            }
        }
    }

    private GameObject ResolveCandyPrefab(TrailerCue cue)
    {
        switch (cue.candyType)
        {
            case TrailerCandyType.BlueCandy:
                return blueCandyPrefab;
            case TrailerCandyType.PinkCandy:
                return pinkCandyPrefab;
            case TrailerCandyType.CustomPrefab:
                return cue.customCandyPrefab;
            default:
                return blueCandyPrefab;
        }
    }

    private IEnumerator ExecuteWaitCandiesGoneCue(TrailerCue cue)
    {
        float elapsed = 0f;
        float maxWait = Mathf.Max(0.1f, cue.timeout);

        while (elapsed < maxWait)
        {
            trackedCandies.RemoveAll(c => c == null);
            if (trackedCandies.Count == 0)
            {
                yield break;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private void ExecuteShowAlertCue(TrailerCue cue)
    {
        Monster monster = ResolveTargetMonster(cue);
        if (monster == null || monster.noCandyAlert == null) return;

        bool alreadyVisible = monster.noCandyAlert.activeSelf;
        if (alreadyVisible && !cue.forceReplayAlertIfVisible)
        {
            // Physics eating already triggered NoCandyAlert naturally; keep it visible without double-popping
            return;
        }

        if (cachedAlertScales.TryGetValue(monster.noCandyAlert, out Vector3 originalScale))
        {
            monster.noCandyAlert.transform.localScale = originalScale;
        }

        monster.noCandyAlert.SetActive(false);
        monster.ShowMissedAlert();
    }

    private void ExecuteHideAlertCue(TrailerCue cue)
    {
        Monster monster = ResolveTargetMonster(cue);
        if (monster == null || monster.noCandyAlert == null) return;

        monster.noCandyAlert.SetActive(false);
        if (cachedAlertScales.TryGetValue(monster.noCandyAlert, out Vector3 originalScale))
        {
            monster.noCandyAlert.transform.localScale = originalScale;
        }
    }

    private IEnumerator ExecuteMonsterReactCue(TrailerCue cue)
    {
        Monster monster = ResolveTargetMonster(cue);
        if (monster == null) yield break;

        Transform bodyTf = monster.transform;
        Transform alertTf = monster.noCandyAlert != null ? monster.noCandyAlert.transform : null;

        switch (cue.monsterReaction)
        {
            case TrailerMonsterReaction.AngryShake:
            {
                Vector3 originBodyPos = bodyTf.localPosition;
                Vector3 originAlertPos = alertTf != null ? alertTf.localPosition : Vector3.zero;
                float dur = Mathf.Max(0.1f, cue.duration);
                float amp = 0.12f * Mathf.Max(0.1f, cue.reactionIntensity);
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / dur);
                    float decay = 1f - t;
                    float offsetX = Mathf.Sin(t * Mathf.PI * 8f) * amp * decay;
                    float hopY = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f)) * (0.14f * cue.reactionIntensity) * decay;
                    Vector3 delta = new Vector3(offsetX, hopY, 0f);
                    bodyTf.localPosition = originBodyPos + delta;
                    if (alertTf != null) alertTf.localPosition = originAlertPos + delta * 0.6f;
                    yield return null;
                }
                bodyTf.localPosition = originBodyPos;
                if (alertTf != null) alertTf.localPosition = originAlertPos;
                break;
            }

            case TrailerMonsterReaction.HappyBounce:
            {
                Vector3 originBodyPos = bodyTf.localPosition;
                float dur = Mathf.Max(0.1f, cue.duration);
                float height = 0.25f * Mathf.Max(0.1f, cue.reactionIntensity);
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / dur);
                    float hopY = Mathf.Sin(t * Mathf.PI) * height;
                    bodyTf.localPosition = originBodyPos + new Vector3(0f, hopY, 0f);
                    yield return null;
                }
                bodyTf.localPosition = originBodyPos;
                break;
            }

            case TrailerMonsterReaction.SetRestPose:
            {
                SpriteRenderer sr = monster.GetComponent<SpriteRenderer>();
                if (sr != null && monster.restSprite != null) sr.sprite = monster.restSprite;
                break;
            }

            case TrailerMonsterReaction.SetNormalPose:
            {
                SpriteRenderer sr = monster.GetComponent<SpriteRenderer>();
                if (sr != null && monster.normalSprite != null) sr.sprite = monster.normalSprite;
                break;
            }

            case TrailerMonsterReaction.HideOrderBubble:
                monster.HideSpeechBubble();
                break;

            case TrailerMonsterReaction.ShowOrderBubble:
                monster.RefreshSpeechBubble(LevelDatabase.Instance);
                break;
        }
    }

    private IEnumerator ExecuteMoveTransformCue(TrailerCue cue)
    {
        Transform target = ResolveTargetTransform(cue);
        if (target == null) yield break;

        Vector3 startPos = target.position;
        Vector3 endPos = cue.positionIsOffset ? (startPos + cue.targetPosition) : cue.targetPosition;
        Vector3 startScale = target.localScale;
        float startRot = target.eulerAngles.z;

        float dur = Mathf.Max(0.01f, cue.duration);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / dur));

            if (cue.animatePosition) target.position = Vector3.Lerp(startPos, endPos, t);
            if (cue.animateScale) target.localScale = Vector3.Lerp(startScale, cue.targetScale, t);
            if (cue.animateRotation)
            {
                Vector3 e = target.eulerAngles;
                e.z = Mathf.LerpAngle(startRot, cue.targetZRotation, t);
                target.eulerAngles = e;
            }
            yield return null;
        }

        if (cue.animatePosition) target.position = endPos;
        if (cue.animateScale) target.localScale = cue.targetScale;
        if (cue.animateRotation)
        {
            Vector3 e = target.eulerAngles;
            e.z = cue.targetZRotation;
            target.eulerAngles = e;
        }
    }

    // =====================================================================
    // Scene View Gizmos (Candy Spawn & Drop Guide)
    // =====================================================================

    private void OnDrawGizmos()
    {
        if (cues == null) return;

        for (int i = 0; i < cues.Count; i++)
        {
            TrailerCue cue = cues[i];
            if (cue == null || !cue.enabled || cue.actionType != TrailerCueType.SpawnCandy) continue;

            Vector3 spawnPos = cue.spawnMarker != null ? cue.spawnMarker.position : cue.spawnPosition;
            Color candyColor = cue.candyType == TrailerCandyType.BlueCandy
                ? new Color(0.25f, 0.55f, 1f, 0.95f)
                : new Color(1f, 0.45f, 0.65f, 0.95f);

            Gizmos.color = candyColor;
            Gizmos.DrawWireSphere(spawnPos, 0.30f);

            // Dashed vertical fall guide from candy spawn position
            Gizmos.color = new Color(candyColor.r, candyColor.g, candyColor.b, 0.45f);
            float dashStep = 0.45f;
            for (float y = spawnPos.y; y > spawnPos.y - 7.5f; y -= dashStep)
            {
                Gizmos.DrawLine(new Vector3(spawnPos.x, y, 0f), new Vector3(spawnPos.x, y - dashStep * 0.55f, 0f));
            }
        }
    }
}
