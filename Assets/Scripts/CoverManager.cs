using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Manages the Main Menu in the Menu scene, including:
/// 1. Main Title Screen (Play button -> Level Select, Dress-Up button -> Dress-Up Panel, Replay Ending button)
/// 2. Level Select Panel (delegated to LevelSelectUI)
/// 3. Dress-Up Panel (delegated to DressUpShopUI)
/// </summary>
public class CoverUIManager : MonoBehaviour
{
    [Header("-- Cover UI Root & Title --")]
    public GameObject coverUIRoot;
    public RectTransform titleRect;

    [Header("-- Floating Title Animation --")]
    public float floatSpeed = 2f;
    public float floatHeight = 15f;

    [Header("-- Sub-Panels --")]
    public GameObject mainMenuPanel;
    public GameObject levelSelectPanel;
    public GameObject dressUpPanel;

    [Header("-- Main Menu Buttons --")]
    [Tooltip("Button A: Opens the Level Select panel (uses StartBottom).")]
    public Button openLevelSelectButton;

    [Tooltip("Button B: Opens the Dress-Up panel.")]
    public Button openDressUpButton;

    [Tooltip("Button C: Replays the Ending cutscene scene.")]
    public Button replayEndingButton;

    [Tooltip("If true, the Replay Ending button only shows after clearing the final level (or unlocking the ending). Set false to always show it.")]
    public bool onlyShowReplayEndingAfterClear = true;

    [Header("-- Level Select UI References --")]
    public Button levelSelectBackButton;
    public LevelSelectUI levelSelectUI;
    public Button[] levelSlotButtons = new Button[9];
    public Image[] levelSlotBackgrounds = new Image[9];
    public TextMeshProUGUI[] levelSlotLabels = new TextMeshProUGUI[9];
    public Image infoMonsterPreview;
    public TextMeshProUGUI selectedLevelTitleText;
    public Image availRewardIcon;
    public TextMeshProUGUI availRewardText;
    public Button confirmPlayButton;
    public Button nextPageButton;

    [Header("-- Level Slot Colors --")]
    public Color selectedSlotColor = new Color(0.82f, 0.96f, 0.60f, 1f);
    public Color availableSlotColor = Color.white;
    public Color lockedSlotColor = new Color(0.75f, 0.75f, 0.75f, 0.55f);

    [Header("-- Dress-Up UI References --")]
    public Button dressUpBackButton;
    public Image dressUpCurrencyIcon;
    public TextMeshProUGUI dressUpCurrencyText;
    public Button dressUpResetButton;
    public Button dressUpSaveButton;
    public DressUpShopUI dressUpShopUI;

    private Vector2 titleStartPos;
    private bool isTitleFloating = true;
    private int selectedLevelIndex = 0;
    private bool isLoadingEndingScene = false;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.visible = true;

        // Ensure saved player progress is hydrated (including WebGL localStorage restore on itch.io)
        PlayerProgressManager.EnsureInitialized();

        // Ensure Ctrl+D developer tools panel is available in the Menu scene
        if (GetComponent<MenuDevToolsPanel>() == null && FindAnyObjectByType<MenuDevToolsPanel>() == null)
        {
            gameObject.AddComponent<MenuDevToolsPanel>();
        }

        DisableGameplayObjectsInMainMenuScene();

        if (coverUIRoot != null)
        {
            coverUIRoot.SetActive(true);
        }

        if (titleRect != null)
        {
            titleStartPos = titleRect.anchoredPosition;
        }

        BindButtonEvents();

        if (LevelController.OpenLevelSelectOnLoad)
        {
            LevelController.OpenLevelSelectOnLoad = false;
            ShowLevelSelectPanel();
        }
        else
        {
            ShowMainMenuPanel();
        }
    }

    void Update()
    {
        if (isTitleFloating && titleRect != null && (mainMenuPanel == null || mainMenuPanel.activeInHierarchy))
        {
            float newY = titleStartPos.y + Mathf.Sin(Time.unscaledTime * floatSpeed) * floatHeight;
            titleRect.anchoredPosition = new Vector2(titleStartPos.x, newY);
        }
    }

    /// <summary>
    /// Disables legacy tutorial gameplay objects in Level_0 so Menu acts as a dedicated Main Menu scene.
    /// </summary>
    public void DisableGameplayObjectsInMainMenuScene()
    {
        GameFlowManager flow = GetComponent<GameFlowManager>();
        if (flow != null) flow.enabled = false;

        DrawManager draw = GetComponent<DrawManager>();
        if (draw != null)
        {
            if (draw.customPenCursor != null) draw.customPenCursor.SetActive(false);
            draw.enabled = false;
        }

        Monster[] monsters = FindObjectsByType<Monster>(FindObjectsInactive.Include);
        foreach (Monster m in monsters)
        {
            if (m == null) continue;
            GameObject group = m.transform.parent != null ? m.transform.parent.gameObject : m.gameObject;
            group.SetActive(false);
        }

        string[] sceneObjectsToHide = { "Pipe", "SpawnPoint", "CandyQueue_pllot", "CustomPenCursor", "DeadZone" };
        foreach (string objName in sceneObjectsToHide)
        {
            GameObject go = GameObject.Find(objName);
            if (go != null) go.SetActive(false);
        }

        if (coverUIRoot != null && coverUIRoot.transform.parent != null)
        {
            Transform canvasTransform = coverUIRoot.transform.parent;
            string[] hudElementsToHide = { "Pen1", "Pen2", "PenContainer", "Play_Pause", "Reset", "PreviewPanel" };
            foreach (string hudName in hudElementsToHide)
            {
                Transform child = canvasTransform.Find(hudName);
                if (child != null) child.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// Registers click listeners on all Main Menu, Level Select, and Dress-Up buttons.
    /// </summary>
    public void BindButtonEvents()
    {
        if (openLevelSelectButton != null)
        {
            openLevelSelectButton.onClick.RemoveAllListeners();
            openLevelSelectButton.onClick.AddListener(ShowLevelSelectPanel);
        }

        if (openDressUpButton != null)
        {
            openDressUpButton.onClick.RemoveAllListeners();
            openDressUpButton.onClick.AddListener(ShowDressUpPanel);
        }

        if (replayEndingButton == null && mainMenuPanel != null)
        {
            Transform replayTf = mainMenuPanel.transform.Find("ReplayEndingButton");
            if (replayTf != null)
            {
                replayEndingButton = replayTf.GetComponent<Button>();
            }
        }

        if (replayEndingButton != null)
        {
            replayEndingButton.onClick.RemoveAllListeners();
            replayEndingButton.onClick.AddListener(OnReplayEndingClicked);
        }

        if (levelSelectBackButton != null)
        {
            levelSelectBackButton.onClick.RemoveAllListeners();
            levelSelectBackButton.onClick.AddListener(ShowMainMenuPanel);
        }

        if (dressUpBackButton != null)
        {
            dressUpBackButton.onClick.RemoveAllListeners();
            dressUpBackButton.onClick.AddListener(ShowMainMenuPanel);
        }

        if (levelSelectUI == null && levelSelectPanel != null)
        {
            levelSelectUI = levelSelectPanel.GetComponent<LevelSelectUI>();
        }

        if (levelSelectUI != null)
        {
            levelSelectUI.BindListeners();
            return;
        }

        if (confirmPlayButton != null)
        {
            confirmPlayButton.onClick.RemoveAllListeners();
            confirmPlayButton.onClick.AddListener(OnConfirmPlayClicked);
        }

        if (levelSlotButtons != null)
        {
            for (int i = 0; i < levelSlotButtons.Length; i++)
            {
                if (levelSlotButtons[i] == null) continue;
                int capturedIndex = i;
                levelSlotButtons[i].onClick.RemoveAllListeners();
                levelSlotButtons[i].onClick.AddListener(() => OnLevelSlotClicked(capturedIndex));
            }
        }
    }

    // =====================================================================
    // Navigation & Panel Switching
    // =====================================================================

    /// <summary>
    /// Legacy callback name kept so existing StartBottom persistent onClick calls open Level Select.
    /// </summary>
    public void OnStartButtonClicked()
    {
        ShowLevelSelectPanel();
    }

    /// <summary>
    /// Displays the Main Menu title screen and hides sub-panels.
    /// </summary>
    public void ShowMainMenuPanel()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);
        if (dressUpPanel != null) dressUpPanel.SetActive(false);
        isTitleFloating = true;

        RefreshReplayEndingButtonVisibility();
    }

    /// <summary>
    /// Updates visibility of the Replay Ending button on the Main Menu based on unlock state.
    /// </summary>
    public void RefreshReplayEndingButtonVisibility()
    {
        if (replayEndingButton == null) return;

        bool shouldShow = !onlyShowReplayEndingAfterClear || PlayerProgressManager.IsEndingUnlocked();
        replayEndingButton.gameObject.SetActive(shouldShow);
    }

    /// <summary>
    /// Button callback: Launches the Ending cutscene scene to replay the ending animation.
    /// </summary>
    public void OnReplayEndingClicked()
    {
        if (isLoadingEndingScene) return;
        isLoadingEndingScene = true;

        if (replayEndingButton != null)
        {
            replayEndingButton.interactable = false;
        }

        LevelController.LoadEndingScene();
    }

    /// <summary>
    /// Opens the Level Select popup panel and refreshes level reward information.
    /// </summary>
    public void ShowLevelSelectPanel()
    {
        bool wasActive = levelSelectPanel != null && levelSelectPanel.activeSelf;

        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(true);
        if (dressUpPanel != null) dressUpPanel.SetActive(false);
        isTitleFloating = false;

        if (levelSelectUI == null && levelSelectPanel != null)
        {
            levelSelectUI = levelSelectPanel.GetComponent<LevelSelectUI>();
        }

        if (levelSelectUI != null)
        {
            if (wasActive || !Application.isPlaying)
            {
                levelSelectUI.RefreshUI();
            }
        }
        else
        {
            SelectLevelSlot(selectedLevelIndex);
        }
    }

    /// <summary>
    /// Opens the Dress-Up panel and updates the displayed total currency.
    /// </summary>
    public void ShowDressUpPanel()
    {
        bool wasActive = dressUpPanel != null && dressUpPanel.activeSelf;

        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (levelSelectPanel != null) levelSelectPanel.SetActive(false);
        if (dressUpPanel != null) dressUpPanel.SetActive(true);
        isTitleFloating = false;

        if (dressUpShopUI == null && dressUpPanel != null)
        {
            dressUpShopUI = dressUpPanel.GetComponent<DressUpShopUI>();
        }

        if (dressUpShopUI != null)
        {
            // OnEnable already triggers RefreshUI when transitioning from inactive -> active
            if (wasActive)
            {
                dressUpShopUI.RefreshUI();
            }
        }
        else if (dressUpCurrencyText != null)
        {
            dressUpCurrencyText.text = PlayerProgressManager.GetTotalCurrency().ToString();
        }
    }

    // =====================================================================
    // Level Selection & Info Card Fallback Logic
    // =====================================================================

    public void OnLevelSlotClicked(int slotIndex)
    {
        SelectLevelSlot(slotIndex);
    }

    /// <summary>
    /// Selects a level slot (delegates to LevelSelectUI when present).
    /// </summary>
    public void SelectLevelSlot(int slotIndex)
    {
        if (levelSelectUI != null)
        {
            levelSelectUI.SelectLevelByIndex(slotIndex);
            return;
        }

        selectedLevelIndex = Mathf.Clamp(slotIndex, 0, 8);
        LevelDatabase db = LevelDatabase.Instance;
        int totalDefinedLevels = (db != null && db.levels != null) ? db.levels.Count : 0;

        for (int i = 0; i < levelSlotButtons.Length; i++)
        {
            LevelData slotData = (i < totalDefinedLevels && db != null) ? db.GetLevelByIndex(i) : null;
            bool isUnlocked = slotData != null && PlayerProgressManager.IsLevelUnlocked(slotData);

            if (levelSlotBackgrounds != null && i < levelSlotBackgrounds.Length && levelSlotBackgrounds[i] != null)
            {
                if (i == selectedLevelIndex)
                {
                    levelSlotBackgrounds[i].color = selectedSlotColor;
                }
                else
                {
                    levelSlotBackgrounds[i].color = isUnlocked ? availableSlotColor : lockedSlotColor;
                }
            }

            if (levelSlotLabels != null && i < levelSlotLabels.Length && levelSlotLabels[i] != null)
            {
                levelSlotLabels[i].text = (i + 1).ToString();
            }
        }

        LevelData selectedData = (db != null) ? db.GetLevelByIndex(selectedLevelIndex) : null;
        bool exists = selectedData != null;
        bool canPlay = exists && PlayerProgressManager.IsLevelUnlocked(selectedData);

        if (selectedLevelTitleText != null)
        {
            selectedLevelTitleText.text = canPlay
                ? $"LEVEL {selectedLevelIndex + 1}"
                : $"LEVEL {selectedLevelIndex + 1} (LOCKED)";
        }

        int availReward = exists ? PlayerProgressManager.GetAvailableReward(selectedData) : 0;

        if (availRewardText != null)
        {
            availRewardText.text = exists ? $"AVAIL:      x {availReward}" : "AVAIL:      x -";
        }

        if (confirmPlayButton != null)
        {
            confirmPlayButton.interactable = canPlay;
        }
    }

    /// <summary>
    /// Starts gameplay for the currently selected level slot if it exists and is unlocked.
    /// </summary>
    public void OnConfirmPlayClicked()
    {
        if (levelSelectUI != null)
        {
            levelSelectUI.OnConfirmPlayClicked();
            return;
        }

        LevelDatabase db = LevelDatabase.Instance;
        LevelData selectedData = db != null ? db.GetLevelByIndex(selectedLevelIndex) : null;
        if (selectedData != null && PlayerProgressManager.IsLevelUnlocked(selectedData))
        {
            LevelController.LoadLevelByIndex(selectedLevelIndex);
        }
    }
}
