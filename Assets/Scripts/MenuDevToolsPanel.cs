using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Developer debug overlay for the Menu scene, toggled via Ctrl+D.
/// Provides quick testing actions:
/// 1. Reset all game progress
/// 2. Unlock all levels
/// 3. Give +999 candies
/// 4. Reset Dress-Up purchase history
/// Plus a storage self-test button to verify local save reliability in WebGL builds.
/// </summary>
public class MenuDevToolsPanel : MonoBehaviour
{
    private GameObject panelRoot;
    private TextMeshProUGUI statusText;
    private TextMeshProUGUI feedbackText;
    private bool isOpen = false;

    void Update()
    {
        if (Keyboard.current == null) return;

        bool ctrlHeld =
            Keyboard.current.leftCtrlKey.isPressed ||
            Keyboard.current.rightCtrlKey.isPressed ||
            Keyboard.current.leftCommandKey.isPressed ||
            Keyboard.current.rightCommandKey.isPressed;

        if (ctrlHeld && Keyboard.current.dKey.wasPressedThisFrame)
        {
            TogglePanel();
            return;
        }

        if (isOpen && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            SetPanelOpen(false);
        }
    }

    /// <summary>
    /// Toggles visibility of the developer tools overlay.
    /// </summary>
    public void TogglePanel()
    {
        SetPanelOpen(!isOpen);
    }

    /// <summary>
    /// Opens or closes the developer tools overlay, constructing its UI on first use.
    /// </summary>
    public void SetPanelOpen(bool open)
    {
        if (open && panelRoot == null)
        {
            BuildPanelUI();
        }

        isOpen = open;
        if (panelRoot != null)
        {
            panelRoot.SetActive(isOpen);
            if (isOpen)
            {
                panelRoot.transform.SetAsLastSibling();
                RefreshStatusDisplay();
            }
        }
    }

    private void BuildPanelUI()
    {
        Canvas targetCanvas = FindTargetCanvas();
        if (targetCanvas == null)
        {
            Debug.LogError("[MenuDevToolsPanel] No Canvas found in Menu scene.");
            return;
        }

        // Full-screen translucent dimmer backdrop
        panelRoot = new GameObject("DevToolsPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelRoot.transform.SetParent(targetCanvas.transform, false);
        panelRoot.transform.SetAsLastSibling();

        RectTransform rootRt = panelRoot.GetComponent<RectTransform>();
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.anchoredPosition = Vector2.zero;
        rootRt.sizeDelta = Vector2.zero;

        Image backdrop = panelRoot.GetComponent<Image>();
        backdrop.color = new Color(0.05f, 0.06f, 0.08f, 0.65f);

        // Centered dialog window
        GameObject window = new GameObject("Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        window.transform.SetParent(panelRoot.transform, false);

        RectTransform winRt = window.GetComponent<RectTransform>();
        winRt.anchorMin = new Vector2(0.5f, 0.5f);
        winRt.anchorMax = new Vector2(0.5f, 0.5f);
        winRt.anchoredPosition = Vector2.zero;
        winRt.sizeDelta = new Vector2(640f, 700f);

        Image winImg = window.GetComponent<Image>();
        winImg.color = new Color(0.14f, 0.16f, 0.20f, 0.97f);

        // Title
        CreateText(
            "Title",
            window.transform,
            new Vector2(0f, 300f),
            new Vector2(580f, 52f),
            "DEVELOPER TOOLS (Ctrl+D)",
            34f,
            new Color(1f, 0.90f, 0.45f, 1f),
            TextAlignmentOptions.Center);

        // Live player data status box
        statusText = CreateText(
            "StatusText",
            window.transform,
            new Vector2(0f, 222f),
            new Vector2(580f, 92f),
            string.Empty,
            21f,
            new Color(0.86f, 0.90f, 0.96f, 1f),
            TextAlignmentOptions.Center);

        // 1. Reset Game Progress
        CreateActionButton(
            "Btn_ResetAllProgress",
            window.transform,
            new Vector2(0f, 120f),
            new Vector2(520f, 68f),
            "1. Reset Game Progress",
            new Color(0.86f, 0.34f, 0.34f, 1f),
            OnResetAllProgressClicked);

        // 2. Unlock All Levels
        CreateActionButton(
            "Btn_UnlockAllLevels",
            window.transform,
            new Vector2(0f, 38f),
            new Vector2(520f, 68f),
            "2. Unlock All Levels",
            new Color(0.28f, 0.64f, 0.86f, 1f),
            OnUnlockAllLevelsClicked);

        // 3. Give +999 Candies
        CreateActionButton(
            "Btn_Give999Candies",
            window.transform,
            new Vector2(0f, -44f),
            new Vector2(520f, 68f),
            "3. Give +999 Candies",
            new Color(0.32f, 0.72f, 0.46f, 1f),
            OnGive999CandiesClicked);

        // 4. Reset Dress-Up Purchase History
        CreateActionButton(
            "Btn_ResetDressUp",
            window.transform,
            new Vector2(0f, -126f),
            new Vector2(520f, 68f),
            "4. Reset Dress-Up Purchases",
            new Color(0.84f, 0.56f, 0.26f, 1f),
            OnResetDressUpClicked);

        // Utility row: Test Save Storage & Close
        CreateActionButton(
            "Btn_TestStorage",
            window.transform,
            new Vector2(-135f, -214f),
            new Vector2(250f, 56f),
            "Test Save Storage",
            new Color(0.45f, 0.48f, 0.60f, 1f),
            OnTestStorageClicked);

        CreateActionButton(
            "Btn_Close",
            window.transform,
            new Vector2(135f, -214f),
            new Vector2(250f, 56f),
            "Close (Ctrl+D)",
            new Color(0.32f, 0.34f, 0.40f, 1f),
            () => SetPanelOpen(false));

        // Action feedback line
        feedbackText = CreateText(
            "FeedbackText",
            window.transform,
            new Vector2(0f, -292f),
            new Vector2(580f, 64f),
            "Ready.",
            20f,
            new Color(0.68f, 0.94f, 0.72f, 1f),
            TextAlignmentOptions.Center);
    }

    // =====================================================================
    // Developer Actions
    // =====================================================================

    private void OnResetAllProgressClicked()
    {
        PlayerProgressManager.ResetAllProgress();
        RefreshMenuSceneUI();
        SetFeedback("All game progress, levels, outfits, and candies were reset.");
    }

    private void OnUnlockAllLevelsClicked()
    {
        PlayerProgressManager.UnlockAllLevels();
        RefreshMenuSceneUI();
        SetFeedback("All levels are now unlocked.");
    }

    private void OnGive999CandiesClicked()
    {
        PlayerProgressManager.AddCurrency(999);
        RefreshMenuSceneUI();
        SetFeedback($"Added +999 candies (Total: {PlayerProgressManager.GetTotalCurrency()}).");
    }

    private void OnResetDressUpClicked()
    {
        PlayerProgressManager.ResetDressUpPurchases();
        RefreshMenuSceneUI();
        SetFeedback("Dress-Up purchase history reset to default outfit.");
    }

    private void OnTestStorageClicked()
    {
        bool ok = PlayerProgressManager.VerifyStorageRoundTrip(out string report);
        SetFeedback(ok ? $"PASS - {report}" : $"FAIL - {report}");
    }

    // =====================================================================
    // UI Refresh & Creation Helpers
    // =====================================================================

    private void RefreshMenuSceneUI()
    {
        // Refresh redesigned LevelSelectUI if present
        LevelSelectUI[] levelSelectUIs = FindObjectsByType<LevelSelectUI>(FindObjectsInactive.Include);
        foreach (LevelSelectUI ui in levelSelectUIs)
        {
            if (ui != null && ui.gameObject.activeInHierarchy)
            {
                ui.RefreshUI();
            }
        }

        // Refresh DressUpShopUI if present
        DressUpShopUI[] dressUpUIs = FindObjectsByType<DressUpShopUI>(FindObjectsInactive.Include);
        foreach (DressUpShopUI ui in dressUpUIs)
        {
            if (ui == null) continue;
            ui.CloseBuyingWindow();
            if (ui.gameObject.activeInHierarchy)
            {
                ui.RefreshUI();
            }
        }

        // Refresh CoverUIManager fields (including Replay Ending button visibility)
        CoverUIManager cover = GetComponent<CoverUIManager>();
        if (cover == null) cover = FindAnyObjectByType<CoverUIManager>();
        if (cover != null)
        {
            cover.RefreshReplayEndingButtonVisibility();

            if (cover.dressUpCurrencyText != null)
            {
                cover.dressUpCurrencyText.text = PlayerProgressManager.GetTotalCurrency().ToString();
            }
            if (cover.levelSelectPanel != null && cover.levelSelectPanel.activeInHierarchy && cover.levelSelectUI == null)
            {
                cover.SelectLevelSlot(0);
            }
        }

        RefreshStatusDisplay();
    }

    private void RefreshStatusDisplay()
    {
        if (statusText == null) return;

        int candies = PlayerProgressManager.GetTotalCurrency();
        string outfit = PlayerProgressManager.GetEquippedOutfitId();
        bool allUnlocked = PlayerProgressManager.AreAllLevelsUnlocked();
        string storage = PlayerProgressManager.GetStorageStatusSummary();

        statusText.text =
            $"Candies: {candies}  |  Outfit: {outfit}  |  UnlockAll: {(allUnlocked ? "ON" : "OFF")}\n" +
            $"Storage: {storage}";
    }

    private void SetFeedback(string message)
    {
        RefreshStatusDisplay();
        if (feedbackText != null)
        {
            feedbackText.text = message;
        }
    }

    private Canvas FindTargetCanvas()
    {
        CoverUIManager cover = GetComponent<CoverUIManager>();
        if (cover == null) cover = FindAnyObjectByType<CoverUIManager>();
        if (cover != null && cover.coverUIRoot != null)
        {
            Canvas c = cover.coverUIRoot.GetComponentInParent<Canvas>();
            if (c != null) return c;
        }
        return FindAnyObjectByType<Canvas>();
    }

    private static Button CreateActionButton(
        string name,
        Transform parent,
        Vector2 anchoredPos,
        Vector2 size,
        string label,
        Color bgColor,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(
            name,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button));
        btnObj.transform.SetParent(parent, false);

        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = btnObj.GetComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.GetComponent<Button>();
        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        btn.onClick.AddListener(onClick);

        CreateText(
            "Label",
            btnObj.transform,
            Vector2.zero,
            size - new Vector2(20f, 8f),
            label,
            26f,
            Color.white,
            TextAlignmentOptions.Center);

        return btn;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        Vector2 anchoredPos,
        Vector2 size,
        string content,
        float fontSize,
        Color color,
        TextAlignmentOptions alignment)
    {
        GameObject txtObj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(parent, false);

        RectTransform rt = txtObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        TextMeshProUGUI tmp = txtObj.GetComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }
}
