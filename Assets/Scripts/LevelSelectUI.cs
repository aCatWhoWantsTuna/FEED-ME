using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Manages the redesigned Level Select UI in the Menu scene:
/// - Top-right currency counter (matching DressUpPanel)
/// - Paginated 3x3 grid of level slots (9 slots per page: 1~9, 10~18, ...)
///   using LvSlot.png + level number for unlocked levels and LvSlot_locked.png for locked levels
/// - Left / right page navigation arrows (auto-hidden when no previous / next page exists)
/// - Right-side Level Info Card showing level thumbnail, total & earned candy counts, and Start button
/// </summary>
public class LevelSelectUI : MonoBehaviour
{
    public const int SlotsPerPage = 9;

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

    [Header("-- 3x3 Level Grid (9 Slots Per Page) --")]
    public Button[] levelSlotButtons = new Button[SlotsPerPage];
    public Image[] levelSlotBackgrounds = new Image[SlotsPerPage];
    public TextMeshProUGUI[] levelSlotLabels = new TextMeshProUGUI[SlotsPerPage];

    [Header("-- Pagination Controls --")]
    public Button prevPageButton;
    public Button nextPageButton;
    public TextMeshProUGUI pageIndicatorText;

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

    private int currentPage = 0;
    private int selectedLevelIndex = 0;
    private bool listenersBound = false;
    private bool hasSyncedInitialSelection = false;

    public int CurrentPage => currentPage;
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

    public int TotalPages => Mathf.Max(1, Mathf.CeilToInt(TotalLevels / (float)SlotsPerPage));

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
        BindListeners();
    }

    private void OnEnable()
    {
        BindListeners();
        SyncInitialSelectionFromController();
        RefreshUI();
    }

    public void BindListeners()
    {
        if (listenersBound) return;
        listenersBound = true;

        if (levelSlotButtons != null)
        {
            for (int i = 0; i < levelSlotButtons.Length; i++)
            {
                if (levelSlotButtons[i] == null) continue;
                int capturedSlot = i;
                levelSlotButtons[i].onClick.RemoveAllListeners();
                levelSlotButtons[i].onClick.AddListener(() => OnSlotClicked(capturedSlot));
            }
        }

        if (prevPageButton != null)
        {
            prevPageButton.onClick.RemoveAllListeners();
            prevPageButton.onClick.AddListener(GoToPreviousPage);
        }

        if (nextPageButton != null)
        {
            nextPageButton.onClick.RemoveAllListeners();
            nextPageButton.onClick.AddListener(GoToNextPage);
        }

        if (confirmPlayButton != null)
        {
            confirmPlayButton.onClick.RemoveAllListeners();
            confirmPlayButton.onClick.AddListener(OnConfirmPlayClicked);
        }
    }

    /// <summary>
    /// Refreshes currency, pagination arrows, 3x3 level slots, and the right-side info card.
    /// </summary>
    public void RefreshUI()
    {
        int totalLevels = TotalLevels;
        int totalPages = TotalPages;

        if (totalLevels > 0)
        {
            selectedLevelIndex = Mathf.Clamp(selectedLevelIndex, 0, totalLevels - 1);
            currentPage = Mathf.Clamp(currentPage, 0, totalPages - 1);
        }
        else
        {
            selectedLevelIndex = 0;
            currentPage = 0;
        }

        RefreshCurrencyUI();
        RefreshPaginationUI(totalPages);
        RefreshSlotsUI();
        RefreshInfoCardUI();
    }

    /// <summary>
    /// Selects a level by its global 0-based index in LevelDatabase and flips to its page.
    /// </summary>
    public void SelectLevelByIndex(int levelIndex)
    {
        int totalLevels = TotalLevels;
        if (totalLevels <= 0)
        {
            selectedLevelIndex = 0;
            currentPage = 0;
            RefreshUI();
            return;
        }

        selectedLevelIndex = Mathf.Clamp(levelIndex, 0, totalLevels - 1);
        currentPage = Mathf.Clamp(selectedLevelIndex / SlotsPerPage, 0, TotalPages - 1);
        RefreshUI();
    }

    /// <summary>
    /// Switches to the previous page of 9 level slots (e.g. 10~18 -> 1~9).
    /// </summary>
    public void GoToPreviousPage()
    {
        if (currentPage <= 0) return;
        SetPage(currentPage - 1);
    }

    /// <summary>
    /// Switches to the next page of 9 level slots (e.g. 1~9 -> 10~18).
    /// </summary>
    public void GoToNextPage()
    {
        if (currentPage >= TotalPages - 1) return;
        SetPage(currentPage + 1);
    }

    public void SetPage(int pageIndex)
    {
        int clampedPage = Mathf.Clamp(pageIndex, 0, TotalPages - 1);
        currentPage = clampedPage;

        // Auto-select the first unlocked level on the new page (fallback to first slot on the page)
        int startIndex = currentPage * SlotsPerPage;
        int endExclusive = Mathf.Min(startIndex + SlotsPerPage, TotalLevels);
        int preferredSelection = startIndex;

        LevelDatabase db = ActiveDatabase;
        for (int idx = startIndex; idx < endExclusive; idx++)
        {
            LevelData data = db != null ? db.GetLevelByIndex(idx) : null;
            if (data != null && PlayerProgressManager.IsLevelUnlocked(data))
            {
                preferredSelection = idx;
                break;
            }
        }

        if (TotalLevels > 0)
        {
            selectedLevelIndex = Mathf.Clamp(preferredSelection, 0, TotalLevels - 1);
        }

        RefreshUI();
    }

    public void OnSlotClicked(int localSlotIndex)
    {
        int levelIndex = currentPage * SlotsPerPage + localSlotIndex;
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

        currentPage = Mathf.Clamp(selectedLevelIndex / SlotsPerPage, 0, TotalPages - 1);
    }

    private void RefreshCurrencyUI()
    {
        if (currencyAmountText != null)
        {
            currencyAmountText.text = PlayerProgressManager.GetTotalCurrency().ToString();
        }

        ApplyIconSprite(currencyIconImage, ActiveCandyIcon);
    }

    private void RefreshPaginationUI(int totalPages)
    {
        bool hasPrev = currentPage > 0;
        bool hasNext = currentPage < totalPages - 1;

        if (prevPageButton != null)
        {
            prevPageButton.gameObject.SetActive(hasPrev);
        }

        if (nextPageButton != null)
        {
            nextPageButton.gameObject.SetActive(hasNext);
        }

        if (pageIndicatorText != null)
        {
            pageIndicatorText.gameObject.SetActive(totalPages > 1);
            pageIndicatorText.text = $"{currentPage + 1} / {totalPages}";
        }
    }

    private void RefreshSlotsUI()
    {
        if (levelSlotButtons == null) return;

        LevelDatabase db = ActiveDatabase;
        int startIndex = currentPage * SlotsPerPage;

        for (int i = 0; i < levelSlotButtons.Length; i++)
        {
            int levelIndex = startIndex + i;
            LevelData slotData = db != null ? db.GetLevelByIndex(levelIndex) : null;
            bool exists = slotData != null;
            bool isUnlocked = exists && PlayerProgressManager.IsLevelUnlocked(slotData);
            bool isSelected = exists && levelIndex == selectedLevelIndex;

            if (levelSlotButtons[i] != null)
            {
                levelSlotButtons[i].interactable = exists && (isUnlocked || allowSelectingLockedLevels);
                levelSlotButtons[i].transform.localScale = isSelected
                    ? Vector3.one * selectedSlotScale
                    : Vector3.one;
            }

            if (levelSlotBackgrounds != null && i < levelSlotBackgrounds.Length && levelSlotBackgrounds[i] != null)
            {
                Image bg = levelSlotBackgrounds[i];
                Sprite targetSprite = isUnlocked ? unlockedSlotSprite : lockedSlotSprite;
                if (targetSprite != null)
                {
                    bg.sprite = targetSprite;
                }

                if (isSelected)
                {
                    bg.color = selectedSlotColor;
                }
                else if (isUnlocked)
                {
                    bg.color = unlockedSlotColor;
                }
                else
                {
                    bg.color = exists ? lockedSlotColor : undefinedSlotColor;
                }
            }

            if (levelSlotLabels != null && i < levelSlotLabels.Length && levelSlotLabels[i] != null)
            {
                TextMeshProUGUI label = levelSlotLabels[i];
                label.gameObject.SetActive(isUnlocked);
                if (isUnlocked)
                {
                    label.text = (levelIndex + 1).ToString();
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
