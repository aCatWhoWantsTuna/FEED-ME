using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// Manages the Level Select UI in the Menu scene:
/// - Top-right currency counter (matching DressUpPanel)
/// - Left vertical ScrollView displaying all levels in LevelDatabase in a continuous 3-column grid
///   using LvSlot.png + level number for unlocked levels and LvSlot_locked.png for locked levels
/// - Right-side Level Info Card showing level thumbnail, total candy count, cleared green checkmark overlay, and Start button
/// </summary>
public class LevelSelectUI : MonoBehaviour
{
    private struct LevelSlotEntry
    {
        public GameObject root;
        public Button button;
        public Image background;
        public TextMeshProUGUI label;
    }

    [Header("-- Data & Sprites --")]
    [Tooltip("Optional explicit LevelDatabase reference. Falls back to LevelDatabase.Instance (Resources/LevelDatabase).")]
    public LevelDatabase levelDatabase;
    public Sprite unlockedSlotSprite;
    public Sprite lockedSlotSprite;
    [Tooltip("Candy currency icon (Assets/Image/pic_candy.png).")]
    public Sprite candyIconSprite;
    [Tooltip("Fallback preview sprite shown when a LevelData has no levelThumbnail assigned.")]
    public Sprite defaultThumbnailSprite;

    [Header("-- Currency Display --")]
    public Image currencyIconImage;
    public TextMeshProUGUI currencyAmountText;

    [Header("-- Scrollable Level Grid --")]
    [Tooltip("Optional ScrollRect wrapping the level grid. Auto-created around LevelGridContainer if left unassigned.")]
    public ScrollRect levelScrollRect;
    [Tooltip("GridLayoutGroup container holding the level slots (LevelGridContainer).")]
    public Transform levelGridContent;
    [Tooltip("Optional slot prefab/template to clone for additional levels. Falls back to the first slot in LevelGridContainer.")]
    public GameObject slotTemplate;
    [Tooltip("Viewport center position inside LevelSelectPanel (1920x1080) when auto-creating the ScrollView.")]
    public Vector2 scrollViewportPosition = new Vector2(-367f, -30f);
    [Tooltip("Viewport size fitting inside the left white frame (1920x1080) when auto-creating the ScrollView.")]
    public Vector2 scrollViewportSize = new Vector2(804f, 948f);
    public int gridTopPadding = 90;
    public int gridBottomPadding = 70;
    public float scrollSensitivity = 45f;
    public bool showVerticalScrollbar = true;

    [Header("-- Legacy Scene Slot References (Auto-Adopted Into ScrollView) --")]
    public Button[] levelSlotButtons = new Button[0];
    public Image[] levelSlotBackgrounds = new Image[0];
    public TextMeshProUGUI[] levelSlotLabels = new TextMeshProUGUI[0];

    [Header("-- Right Info Card --")]
    public TextMeshProUGUI selectedLevelTitleText;
    public Image levelThumbnailImage;
    public Image totalCandyIcon;
    public TextMeshProUGUI totalCandyText;
    public Button confirmPlayButton;

    [Header("-- Cleared Checkmark Overlay (Over TOTAL x N) --")]
    [Tooltip("Optional Image displayed over TotalCandyRow when the selected level is cleared. If left empty, a 'ClearedCheckmark' overlay child is auto-created on TotalCandyRow at runtime.")]
    public Image clearedCheckmarkImage;
    [Tooltip("Optional custom green checkmark sprite. If left empty, a procedural green checkmark sprite is generated automatically.")]
    public Sprite clearedCheckmarkSprite;
    public Vector2 clearedCheckmarkOffset = Vector2.zero;
    public Vector2 clearedCheckmarkSize = new Vector2(120f, 120f);
    public Color clearedCheckmarkColor = Color.white;

    [Header("-- Slot & Card Visual Settings --")]
    public Color selectedSlotColor = new Color(1f, 0.92f, 0.72f, 1f);
    public Color unlockedSlotColor = Color.white;
    public Color lockedSlotColor = Color.white;
    public Color undefinedSlotColor = new Color(1f, 1f, 1f, 0.55f);
    [Range(1f, 1.15f)]
    public float selectedSlotScale = 1.06f;
    [Tooltip("If true, clicking a defined locked level updates the right card with its locked info (Start remains disabled).")]
    public bool allowSelectingLockedLevels = true;
    public string totalCandyFormat = "x {0}";

    private static Sprite cachedDefaultCheckmarkSprite;

    private readonly List<LevelSlotEntry> slotEntries = new List<LevelSlotEntry>();
    private int selectedLevelIndex = 0;
    private bool confirmListenerBound = false;
    private bool hasSyncedInitialSelection = false;

    public int SelectedLevelIndex => selectedLevelIndex;

    private LevelDatabase ActiveDatabase
    {
        get
        {
            if (levelDatabase == null)
            {
                levelDatabase = LevelDatabase.Instance;
            }
            return levelDatabase;
        }
    }

    private int TotalLevels
    {
        get
        {
            LevelDatabase db = ActiveDatabase;
            return (db != null && db.levels != null) ? db.levels.Count : 0;
        }
    }

    private Sprite ActiveCandyIcon
    {
        get
        {
            if (candyIconSprite != null) return candyIconSprite;
            if (OutfitDatabase.Instance != null && OutfitDatabase.Instance.candyCurrencyIcon != null)
            {
                return OutfitDatabase.Instance.candyCurrencyIcon;
            }
            LevelDatabase db = ActiveDatabase;
            return db != null ? db.pinkCandyIcon : null;
        }
    }

    private void Awake()
    {
        EnsureScrollViewSetup(allowCreateInScene: Application.isPlaying);
        BindListeners();
    }

    private void OnEnable()
    {
        EnsureScrollViewSetup(allowCreateInScene: Application.isPlaying);
        BindListeners();
        SyncInitialSelectionFromController();
        RefreshUI();
        ScrollToSelectedSlot();
    }

    public void BindListeners()
    {
        if (!confirmListenerBound && confirmPlayButton != null)
        {
            confirmListenerBound = true;
            confirmPlayButton.onClick.RemoveAllListeners();
            confirmPlayButton.onClick.AddListener(OnConfirmPlayClicked);
        }

        BindSlotListeners();
    }

    /// <summary>
    /// Refreshes currency, all scrollable level slots, and the right-side info card.
    /// </summary>
    public void RefreshUI()
    {
        int totalLevels = TotalLevels;
        selectedLevelIndex = totalLevels > 0
            ? Mathf.Clamp(selectedLevelIndex, 0, totalLevels - 1)
            : 0;

        RefreshCurrencyUI();
        RefreshSlotsUI();
        RefreshInfoCardUI();
    }

    /// <summary>
    /// Selects a level by its global 0-based index in LevelDatabase and scrolls it into view.
    /// </summary>
    public void SelectLevelByIndex(int levelIndex)
    {
        int totalLevels = TotalLevels;
        selectedLevelIndex = totalLevels > 0
            ? Mathf.Clamp(levelIndex, 0, totalLevels - 1)
            : 0;

        RefreshUI();
        ScrollToSelectedSlot();
    }

    public void OnSlotClicked(int levelIndex)
    {
        LevelDatabase db = ActiveDatabase;
        LevelData clickedData = db != null ? db.GetLevelByIndex(levelIndex) : null;
        if (clickedData == null) return;

        bool isUnlocked = PlayerProgressManager.IsLevelUnlocked(clickedData);
        if (!isUnlocked && !allowSelectingLockedLevels) return;

        selectedLevelIndex = levelIndex;
        RefreshSlotsUI();
        RefreshInfoCardUI();
    }

    public void OnConfirmPlayClicked()
    {
        LevelDatabase db = ActiveDatabase;
        LevelData selectedData = db != null ? db.GetLevelByIndex(selectedLevelIndex) : null;
        if (selectedData != null && PlayerProgressManager.IsLevelUnlocked(selectedData))
        {
            LevelController.LoadLevelByIndex(selectedLevelIndex);
        }
    }

    /// <summary>
    /// Scrolls the vertical ScrollView so the currently selected level slot is comfortably visible.
    /// </summary>
    public void ScrollToSelectedSlot()
    {
        if (levelScrollRect == null || levelScrollRect.content == null || levelScrollRect.viewport == null)
        {
            return;
        }

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(levelScrollRect.content);

        float contentHeight = levelScrollRect.content.rect.height;
        float viewportHeight = levelScrollRect.viewport.rect.height;
        float scrollableHeight = contentHeight - viewportHeight;

        if (scrollableHeight <= 1f || selectedLevelIndex < 0 || selectedLevelIndex >= slotEntries.Count)
        {
            levelScrollRect.verticalNormalizedPosition = 1f;
            return;
        }

        GameObject slotObj = slotEntries[selectedLevelIndex].root;
        if (slotObj == null)
        {
            levelScrollRect.verticalNormalizedPosition = 1f;
            return;
        }

        RectTransform slotRt = slotObj.GetComponent<RectTransform>();
        if (slotRt == null) return;

        float slotCenterFromTop = -slotRt.anchoredPosition.y;
        float targetScrollFromTop = slotCenterFromTop - viewportHeight * 0.5f;
        float normalized = 1f - Mathf.Clamp01(targetScrollFromTop / scrollableHeight);
        levelScrollRect.verticalNormalizedPosition = normalized;
    }

    // =====================================================================
    // ScrollView Setup (Auto-Run at Runtime & Optional ContextMenu in Editor)
    // =====================================================================

#if UNITY_EDITOR
    [ContextMenu("Setup ScrollView Hierarchy in Scene")]
    private void SetupScrollViewInEditor()
    {
        Undo.SetCurrentGroupName("Setup LevelSelect ScrollView");
        int undoGroup = Undo.GetCurrentGroup();

        EnsureScrollViewSetup(allowCreateInScene: true, recordUndo: true);
        RefreshUI();

        EditorUtility.SetDirty(this);
        if (gameObject.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }

        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log("[LevelSelectUI] Converted LevelGridContainer into LevelScrollView in the scene. Save Scene (Ctrl+S) to keep this hierarchy.");
    }
#endif

    private void ResolveGridContent()
    {
        if (levelGridContent != null) return;

        if (levelScrollRect != null && levelScrollRect.content != null)
        {
            levelGridContent = levelScrollRect.content;
            return;
        }

        Transform found = transform.Find("LevelScrollView/Viewport/LevelGridContainer")
            ?? transform.Find("LevelScrollView/Viewport/Content")
            ?? transform.Find("LevelGridContainer");

        if (found != null)
        {
            levelGridContent = found;
            return;
        }

        if (levelSlotButtons != null)
        {
            for (int i = 0; i < levelSlotButtons.Length; i++)
            {
                if (levelSlotButtons[i] != null && levelSlotButtons[i].transform.parent != null)
                {
                    levelGridContent = levelSlotButtons[i].transform.parent;
                    return;
                }
            }
        }
    }

    private void EnsureScrollViewSetup(bool allowCreateInScene, bool recordUndo = false)
    {
        ResolveGridContent();
        if (levelGridContent == null) return;

        if (levelScrollRect == null)
        {
            levelScrollRect = levelGridContent.GetComponentInParent<ScrollRect>();
        }

        if (levelScrollRect != null)
        {
            ConfigureContentLayout(levelGridContent as RectTransform, recordUndo, applyDefaultPadding: false);
            levelScrollRect.horizontal = false;
            levelScrollRect.vertical = true;
            levelScrollRect.scrollSensitivity = scrollSensitivity;
            return;
        }

        if (!allowCreateInScene) return;

        Transform originalParent = levelGridContent.parent != null ? levelGridContent.parent : transform;
        int originalSiblingIndex = levelGridContent.GetSiblingIndex();

        // 1. Create LevelScrollView root at the exact sibling index (stays behind BackButton)
        GameObject scrollObj = new GameObject("LevelScrollView", typeof(RectTransform), typeof(CanvasRenderer), typeof(ScrollRect));
        scrollObj.layer = gameObject.layer;
        scrollObj.transform.SetParent(originalParent, false);
        scrollObj.transform.SetSiblingIndex(originalSiblingIndex);
#if UNITY_EDITOR
        if (recordUndo) Undo.RegisterCreatedObjectUndo(scrollObj, "Create LevelScrollView");
#endif

        RectTransform svRt = scrollObj.GetComponent<RectTransform>();
        svRt.anchorMin = new Vector2(0.5f, 0.5f);
        svRt.anchorMax = new Vector2(0.5f, 0.5f);
        svRt.pivot = new Vector2(0.5f, 0.5f);
        svRt.anchoredPosition = scrollViewportPosition;
        svRt.sizeDelta = scrollViewportSize;

        ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Elastic;
        sr.elasticity = 0.1f;
        sr.inertia = true;
        sr.decelerationRate = 0.135f;
        sr.scrollSensitivity = scrollSensitivity;

        // 2. Create Viewport with RectMask2D + transparent raycast catcher for smooth wheel/drag scrolling
        GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        viewportObj.layer = gameObject.layer;
        viewportObj.transform.SetParent(scrollObj.transform, false);

        RectTransform vpRt = viewportObj.GetComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero;
        vpRt.anchorMax = Vector2.one;
        vpRt.offsetMin = Vector2.zero;
        vpRt.offsetMax = Vector2.zero;
        vpRt.localScale = Vector3.one;

        Image vpImg = viewportObj.GetComponent<Image>();
        vpImg.color = new Color(1f, 1f, 1f, 0f);
        vpImg.raycastTarget = true;

        // 3. Re-parent LevelGridContainer inside Viewport as the scrollable Content
#if UNITY_EDITOR
        if (recordUndo) Undo.SetTransformParent(levelGridContent, viewportObj.transform, "Move LevelGridContainer into ScrollView");
        else levelGridContent.SetParent(viewportObj.transform, false);
#else
        levelGridContent.SetParent(viewportObj.transform, false);
#endif

        RectTransform contentRt = levelGridContent as RectTransform;
        ConfigureContentLayout(contentRt, recordUndo, applyDefaultPadding: true);

        sr.viewport = vpRt;
        sr.content = contentRt;

        // 4. Optional subtle vertical scrollbar along the inner right edge of the white frame
        if (showVerticalScrollbar)
        {
            Scrollbar scrollbar = CreateVerticalScrollbar(scrollObj.transform);
            sr.verticalScrollbar = scrollbar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

#if UNITY_EDITOR
        if (recordUndo) Undo.RecordObject(this, "Assign LevelScrollRect");
#endif
        levelScrollRect = sr;
    }

    private void ConfigureContentLayout(RectTransform contentRt, bool recordUndo, bool applyDefaultPadding)
    {
        if (contentRt == null) return;

#if UNITY_EDITOR
        if (recordUndo) Undo.RecordObject(contentRt, "Configure Scroll Content RectTransform");
#endif
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = new Vector2(0f, contentRt.sizeDelta.y);
        contentRt.localScale = Vector3.one;

        GridLayoutGroup grid = contentRt.GetComponent<GridLayoutGroup>();
        if (grid != null)
        {
#if UNITY_EDITOR
            if (recordUndo) Undo.RecordObject(grid, "Configure Scroll GridLayoutGroup");
#endif
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            if (applyDefaultPadding)
            {
                grid.padding = new RectOffset(
                    grid.padding.left,
                    grid.padding.right,
                    gridTopPadding,
                    gridBottomPadding);
            }
        }

        ContentSizeFitter fitter = contentRt.GetComponent<ContentSizeFitter>();
        if (fitter == null)
        {
#if UNITY_EDITOR
            fitter = recordUndo
                ? Undo.AddComponent<ContentSizeFitter>(contentRt.gameObject)
                : contentRt.gameObject.AddComponent<ContentSizeFitter>();
#else
            fitter = contentRt.gameObject.AddComponent<ContentSizeFitter>();
#endif
        }
        else
        {
#if UNITY_EDITOR
            if (recordUndo) Undo.RecordObject(fitter, "Configure Scroll ContentSizeFitter");
#endif
        }

        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private Scrollbar CreateVerticalScrollbar(Transform parent)
    {
        GameObject sbObj = new GameObject("LevelScrollbar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Scrollbar));
        sbObj.layer = gameObject.layer;
        sbObj.transform.SetParent(parent, false);

        RectTransform sbRt = sbObj.GetComponent<RectTransform>();
        sbRt.anchorMin = new Vector2(1f, 0f);
        sbRt.anchorMax = new Vector2(1f, 1f);
        sbRt.pivot = new Vector2(1f, 0.5f);
        sbRt.anchoredPosition = new Vector2(-6f, 0f);
        sbRt.sizeDelta = new Vector2(14f, -36f);

        Image trackImg = sbObj.GetComponent<Image>();
        trackImg.color = new Color(0.85f, 0.80f, 0.74f, 0.25f);

        GameObject slideArea = new GameObject("Sliding Area", typeof(RectTransform));
        slideArea.layer = gameObject.layer;
        slideArea.transform.SetParent(sbObj.transform, false);
        RectTransform saRt = slideArea.GetComponent<RectTransform>();
        saRt.anchorMin = Vector2.zero;
        saRt.anchorMax = Vector2.one;
        saRt.offsetMin = new Vector2(1f, 4f);
        saRt.offsetMax = new Vector2(-1f, -4f);

        GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        handleObj.layer = gameObject.layer;
        handleObj.transform.SetParent(slideArea.transform, false);
        RectTransform handleRt = handleObj.GetComponent<RectTransform>();
        handleRt.anchorMin = Vector2.zero;
        handleRt.anchorMax = Vector2.one;
        handleRt.offsetMin = Vector2.zero;
        handleRt.offsetMax = Vector2.zero;

        Image handleImg = handleObj.GetComponent<Image>();
        handleImg.color = new Color(0.76f, 0.67f, 0.56f, 0.85f);

        Scrollbar sb = sbObj.GetComponent<Scrollbar>();
        sb.handleRect = handleRt;
        sb.targetGraphic = handleImg;
        sb.direction = Scrollbar.Direction.BottomToTop;
        sb.size = 0.4f;
        sb.value = 1f;
        return sb;
    }

    // =====================================================================
    // Dynamic Slot Pool Management
    // =====================================================================

    private void SyncSlotPool(int requiredCount)
    {
        ResolveGridContent();
        if (levelGridContent == null) return;

        // Clean up any destroyed references
        for (int i = slotEntries.Count - 1; i >= 0; i--)
        {
            if (slotEntries[i].root == null)
            {
                slotEntries.RemoveAt(i);
            }
        }

        // Adopt existing slot children already under LevelGridContainer
        for (int i = 0; i < levelGridContent.childCount; i++)
        {
            Transform child = levelGridContent.GetChild(i);
            if (child == null) continue;
            if (slotTemplate != null && child.gameObject == slotTemplate && !slotTemplate.activeSelf) continue;

            Button btn = child.GetComponent<Button>();
            if (btn == null) continue;

            if (!ContainsSlotRoot(child.gameObject))
            {
                slotEntries.Add(BuildSlotEntry(child.gameObject));
            }
        }

        // Resolve template source (preserving the user's styled LevelSlot_1 font & visuals)
        GameObject cloneSource = slotTemplate != null
            ? slotTemplate
            : (slotEntries.Count > 0 ? slotEntries[0].root : null);

        // Only spawn extra slots at runtime so Edit Mode hierarchy stays clean
        if (Application.isPlaying && cloneSource != null)
        {
            while (slotEntries.Count < requiredCount)
            {
                GameObject instance = Instantiate(cloneSource, levelGridContent);
                instance.SetActive(true);
                instance.transform.localScale = Vector3.one;
                instance.name = $"LevelSlot_{slotEntries.Count + 1}";
                slotEntries.Add(BuildSlotEntry(instance));
            }
        }

        BindSlotListeners();
    }

    private bool ContainsSlotRoot(GameObject obj)
    {
        for (int i = 0; i < slotEntries.Count; i++)
        {
            if (slotEntries[i].root == obj) return true;
        }
        return false;
    }

    private static LevelSlotEntry BuildSlotEntry(GameObject slotObj)
    {
        Button btn = slotObj.GetComponent<Button>();

        Image bg = null;
        Transform visualTf = slotObj.transform.Find("SlotVisual");
        if (visualTf != null)
        {
            bg = visualTf.GetComponent<Image>();
        }
        if (bg == null && btn != null)
        {
            bg = btn.targetGraphic as Image;
        }
        if (bg == null)
        {
            bg = slotObj.GetComponent<Image>();
        }

        TextMeshProUGUI label = slotObj.GetComponentInChildren<TextMeshProUGUI>(true);

        return new LevelSlotEntry
        {
            root = slotObj,
            button = btn,
            background = bg,
            label = label
        };
    }

    private void BindSlotListeners()
    {
        for (int i = 0; i < slotEntries.Count; i++)
        {
            Button btn = slotEntries[i].button;
            if (btn == null) continue;

            int capturedIndex = i;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => OnSlotClicked(capturedIndex));
        }
    }

    // =====================================================================
    // UI Refresh Methods
    // =====================================================================

    private void SyncInitialSelectionFromController()
    {
        int totalLevels = TotalLevels;
        if (totalLevels <= 0) return;

        if (!hasSyncedInitialSelection)
        {
            hasSyncedInitialSelection = true;
            if (LevelController.HasActiveLevelRequest)
            {
                selectedLevelIndex = Mathf.Clamp(LevelController.CurrentLevelIndex, 0, totalLevels - 1);
            }
            else
            {
                selectedLevelIndex = Mathf.Clamp(selectedLevelIndex, 0, totalLevels - 1);
            }
        }
        else
        {
            selectedLevelIndex = Mathf.Clamp(selectedLevelIndex, 0, totalLevels - 1);
        }
    }

    private void RefreshCurrencyUI()
    {
        if (currencyAmountText != null)
        {
            currencyAmountText.text = PlayerProgressManager.GetTotalCurrency().ToString();
        }

        ApplyIconSprite(currencyIconImage, ActiveCandyIcon);
    }

    private void RefreshSlotsUI()
    {
        LevelDatabase db = ActiveDatabase;
        int totalLevels = TotalLevels;

        SyncSlotPool(totalLevels);

        for (int i = 0; i < slotEntries.Count; i++)
        {
            LevelSlotEntry entry = slotEntries[i];
            if (entry.root == null) continue;

            if (i >= totalLevels)
            {
                entry.root.SetActive(false);
                continue;
            }

            entry.root.SetActive(true);
            entry.root.name = $"LevelSlot_{i + 1}";

            LevelData slotData = db != null ? db.GetLevelByIndex(i) : null;
            bool exists = slotData != null;
            bool isUnlocked = exists && PlayerProgressManager.IsLevelUnlocked(slotData);
            bool isSelected = exists && i == selectedLevelIndex;

            if (entry.button != null)
            {
                entry.button.interactable = exists && (isUnlocked || allowSelectingLockedLevels);
                entry.button.transform.localScale = isSelected
                    ? Vector3.one * selectedSlotScale
                    : Vector3.one;
            }

            if (entry.background != null)
            {
                Sprite targetSprite = isUnlocked ? unlockedSlotSprite : lockedSlotSprite;
                if (targetSprite != null)
                {
                    entry.background.sprite = targetSprite;
                }

                if (isSelected)
                {
                    entry.background.color = selectedSlotColor;
                }
                else if (isUnlocked)
                {
                    entry.background.color = unlockedSlotColor;
                }
                else
                {
                    entry.background.color = exists ? lockedSlotColor : undefinedSlotColor;
                }
            }

            if (entry.label != null)
            {
                entry.label.gameObject.SetActive(isUnlocked);
                if (isUnlocked)
                {
                    entry.label.text = (i + 1).ToString();
                }
            }
        }
    }

    private void RefreshInfoCardUI()
    {
        LevelDatabase db = ActiveDatabase;
        LevelData selectedData = db != null ? db.GetLevelByIndex(selectedLevelIndex) : null;
        bool exists = selectedData != null;
        bool canPlay = exists && PlayerProgressManager.IsLevelUnlocked(selectedData);

        if (selectedLevelTitleText != null)
        {
            if (!exists)
            {
                selectedLevelTitleText.text = "NO LEVEL";
            }
            else
            {
                selectedLevelTitleText.text = canPlay
                    ? $"LEVEL {selectedLevelIndex + 1}"
                    : $"LEVEL {selectedLevelIndex + 1} (LOCKED)";
            }
        }

        if (levelThumbnailImage != null)
        {
            Sprite thumbSprite = (exists && selectedData.levelThumbnail != null)
                ? selectedData.levelThumbnail
                : defaultThumbnailSprite;

            levelThumbnailImage.sprite = thumbSprite;
            levelThumbnailImage.preserveAspect = true;
            levelThumbnailImage.enabled = thumbSprite != null;
            levelThumbnailImage.color = canPlay
                ? Color.white
                : new Color(0.75f, 0.75f, 0.75f, 0.85f);
        }

        Sprite candyIcon = ActiveCandyIcon;
        ApplyIconSprite(totalCandyIcon, candyIcon);

        int totalCandy = exists ? PlayerProgressManager.GetAvailableReward(selectedData) : 0;

        if (totalCandyText != null)
        {
            string fmt = string.IsNullOrEmpty(totalCandyFormat) ? "x {0}" : totalCandyFormat;
            totalCandyText.text = exists ? string.Format(fmt, totalCandy) : "x -";
        }

        bool isCleared = exists && PlayerProgressManager.IsLevelCleared(selectedData);
        RefreshClearedCheckmarkUI(isCleared);

        if (confirmPlayButton != null)
        {
            confirmPlayButton.interactable = canPlay;
            if (confirmPlayButton.transition == Selectable.Transition.None)
            {
                Image playImg = confirmPlayButton.targetGraphic as Image ?? confirmPlayButton.GetComponent<Image>();
                if (playImg != null)
                {
                    playImg.color = canPlay ? Color.white : new Color(0.72f, 0.72f, 0.72f, 0.55f);
                }
            }
        }
    }

    private void RefreshClearedCheckmarkUI(bool isCleared)
    {
        EnsureClearedCheckmarkImage();
        if (clearedCheckmarkImage == null) return;

        if (isCleared)
        {
            Sprite checkSprite = clearedCheckmarkSprite != null
                ? clearedCheckmarkSprite
                : GetOrCreateDefaultCheckmarkSprite();
            clearedCheckmarkImage.sprite = checkSprite;
            clearedCheckmarkImage.preserveAspect = true;
            clearedCheckmarkImage.color = clearedCheckmarkColor;
            clearedCheckmarkImage.raycastTarget = false;
            clearedCheckmarkImage.transform.SetAsLastSibling();
        }

        clearedCheckmarkImage.gameObject.SetActive(isCleared);
    }

    private void EnsureClearedCheckmarkImage()
    {
        if (clearedCheckmarkImage != null) return;

        Transform rowParent = totalCandyText != null
            ? totalCandyText.transform.parent
            : (totalCandyIcon != null ? totalCandyIcon.transform.parent : null);

        if (rowParent == null) return;

        Transform existing = rowParent.Find("ClearedCheckmark");
        if (existing != null)
        {
            clearedCheckmarkImage = existing.GetComponent<Image>();
            if (clearedCheckmarkImage != null) return;
        }

        if (!Application.isPlaying) return;

        GameObject checkObj = new GameObject("ClearedCheckmark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        checkObj.layer = rowParent.gameObject.layer;
        checkObj.transform.SetParent(rowParent, false);
        checkObj.transform.SetAsLastSibling();

        RectTransform rt = checkObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = clearedCheckmarkOffset;
        rt.sizeDelta = clearedCheckmarkSize;

        clearedCheckmarkImage = checkObj.GetComponent<Image>();
        clearedCheckmarkImage.raycastTarget = false;
        clearedCheckmarkImage.preserveAspect = true;
    }

    /// <summary>
    /// Procedurally generates a crisp anti-aliased green checkmark sprite with subtle dark-green outline
    /// so the cleared stamp works out of the box even before assigning a custom Sprite.
    /// </summary>
    private static Sprite GetOrCreateDefaultCheckmarkSprite()
    {
        if (cachedDefaultCheckmarkSprite != null) return cachedDefaultCheckmarkSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "ProceduralClearedCheckmark";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        Vector2 p0 = new Vector2(0.18f, 0.50f);
        Vector2 p1 = new Vector2(0.42f, 0.22f);
        Vector2 p2 = new Vector2(0.84f, 0.78f);

        const float innerRadius = 0.072f;
        const float outerRadius = 0.092f;
        const float aaWidth = 1.5f / size;

        Color fillColor = new Color(0.20f, 0.76f, 0.34f, 0.94f);
        Color outlineColor = new Color(0.08f, 0.36f, 0.16f, 0.94f);

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) / size;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size;
                Vector2 pt = new Vector2(nx, ny);

                float d1 = DistanceToSegment(pt, p0, p1);
                float d2 = DistanceToSegment(pt, p1, p2);
                float d = Mathf.Min(d1, d2);

                if (d >= outerRadius + aaWidth)
                {
                    pixels[y * size + x] = Color.clear;
                }
                else
                {
                    float outerAlpha = 1f - Mathf.SmoothStep(outerRadius - aaWidth, outerRadius + aaWidth, d);
                    float fillBlend = 1f - Mathf.SmoothStep(innerRadius - aaWidth, innerRadius + aaWidth, d);
                    Color c = Color.Lerp(outlineColor, fillColor, fillBlend);
                    c.a *= outerAlpha;
                    pixels[y * size + x] = c;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        cachedDefaultCheckmarkSprite = Sprite.Create(
            tex,
            new Rect(0f, 0f, size, size),
            new Vector2(0.5f, 0.5f),
            100f);
        cachedDefaultCheckmarkSprite.name = "ProceduralClearedCheckmarkSprite";
        return cachedDefaultCheckmarkSprite;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq <= 0.000001f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        return Vector2.Distance(p, a + ab * t);
    }

    private static void ApplyIconSprite(Image targetImage, Sprite sprite)
    {
        if (targetImage == null) return;
        if (sprite != null)
        {
            targetImage.sprite = sprite;
            targetImage.preserveAspect = true;
            targetImage.enabled = true;
        }
        else
        {
            targetImage.enabled = targetImage.sprite != null;
        }
    }
}
