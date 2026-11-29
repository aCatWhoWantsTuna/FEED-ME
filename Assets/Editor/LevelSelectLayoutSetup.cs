using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Editor utility that rebuilds Canvas/CoverUI/LevelSelectPanel in the Menu scene
/// to match the new Level Select mockup layout, using the artwork in Assets/Image/LvSelect.
/// </summary>
public static class LevelSelectLayoutSetup
{
    private const string BackSpritePath = "Assets/Image/LvSelect/back.png";
    private const string UnlockedSlotSpritePath = "Assets/Image/LvSelect/LvSlot.png";
    private const string LockedSlotSpritePath = "Assets/Image/LvSelect/LvSlot_locked.png";
    private const string NextPageSpritePath = "Assets/Image/LvSelect/next_page.png";
    private const string RhsFrameSpritePath = "Assets/Image/LvSelect/rhs_frame.png";
    private const string MoneyFrameSpritePath = "Assets/Image/DressUp/dress up - money frame.png";
    private const string CandyIconSpritePath = "Assets/Image/pic_candy.png";
    private const string StartButtonSpritePath = "Assets/Image/Menu/pic_cover_start.png";
    private const string DefaultThumbnailSpritePath = "Assets/Image/Menu/pic_cover_monster.png";

    private static readonly Color PanelBackgroundColor = new Color(0.969f, 0.933f, 0.914f, 1f); // #F7EEE9
    private static readonly Color ThumbnailBackdropColor = new Color(0.976f, 0.953f, 0.937f, 1f);
    private static readonly Color InkColor = new Color(0.14f, 0.12f, 0.11f, 1f);
    private static readonly Color SubtleLabelColor = new Color(0.30f, 0.25f, 0.22f, 1f);

    [MenuItem("Tools/Level Select/Step 2 - Rebuild LevelSelectPanel Layout in Active Scene")]
    public static void RebuildLevelSelectPanelInActiveScene()
    {
        CoverUIManager coverUI = Object.FindAnyObjectByType<CoverUIManager>();
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        Transform coverRoot = coverUI != null && coverUI.coverUIRoot != null
            ? coverUI.coverUIRoot.transform
            : (canvas != null ? canvas.transform.Find("CoverUI") : null);

        if (coverRoot == null)
        {
            Debug.LogError("[LevelSelectLayoutSetup] Could not find CoverUI under Canvas. Please open the Menu scene first!");
            return;
        }

        LevelDatabase levelDb = AssetDatabase.LoadAssetAtPath<LevelDatabase>("Assets/Resources/LevelDatabase.asset");

        Undo.SetCurrentGroupName("Rebuild LevelSelectPanel Layout");
        int undoGroup = Undo.GetCurrentGroup();

        // Clear selection before destroying old objects to prevent Inspector SerializedObjectNotCreatableException
        Selection.activeObject = null;

        int siblingIndex = -1;
        Transform oldPanel = coverRoot.Find("LevelSelectPanel");
        if (oldPanel != null)
        {
            siblingIndex = oldPanel.GetSiblingIndex();
            Undo.DestroyObjectImmediate(oldPanel.gameObject);
        }

        // Load sprites
        Sprite backSprite = LoadFirstSpriteAtPath(BackSpritePath);
        Sprite unlockedSlotSprite = LoadFirstSpriteAtPath(UnlockedSlotSpritePath);
        Sprite lockedSlotSprite = LoadFirstSpriteAtPath(LockedSlotSpritePath);
        Sprite nextPageSprite = LoadFirstSpriteAtPath(NextPageSpritePath);
        Sprite rhsFrameSprite = LoadFirstSpriteAtPath(RhsFrameSpritePath);
        Sprite moneyFrameSprite = LoadFirstSpriteAtPath(MoneyFrameSpritePath);
        Sprite candyIconSprite = LoadFirstSpriteAtPath(CandyIconSpritePath);
        Sprite startBtnSprite = LoadFirstSpriteAtPath(StartButtonSpritePath);
        Sprite defaultThumbSprite = LoadFirstSpriteAtPath(DefaultThumbnailSpritePath);

        // 1. Root LevelSelectPanel (Full-screen warm cream background)
        GameObject panelObj = CreateUIObject("LevelSelectPanel", coverRoot);
        Undo.RegisterCreatedObjectUndo(panelObj, "Create Rebuilt LevelSelectPanel");
        if (siblingIndex >= 0 && siblingIndex < coverRoot.childCount)
        {
            panelObj.transform.SetSiblingIndex(siblingIndex);
        }

        StretchFull(panelObj.GetComponent<RectTransform>());
        Image panelBgImg = panelObj.AddComponent<Image>();
        panelBgImg.color = PanelBackgroundColor;
        panelBgImg.raycastTarget = true;

        LevelSelectUI levelSelectUI = panelObj.AddComponent<LevelSelectUI>();
        levelSelectUI.levelDatabase = levelDb;
        levelSelectUI.unlockedSlotSprite = unlockedSlotSprite;
        levelSelectUI.lockedSlotSprite = lockedSlotSprite;
        levelSelectUI.candyIconSprite = candyIconSprite;
        levelSelectUI.defaultThumbnailSprite = defaultThumbSprite;

        // 2. Top-Left BackButton (Assets/Image/LvSelect/back.png)
        GameObject backBtnObj = CreateFittedImageButton(
            "BackButton",
            panelObj.transform,
            backSprite,
            BackSpritePath,
            anchorMin: new Vector2(0f, 1f),
            anchorMax: new Vector2(0f, 1f),
            anchoredPos: new Vector2(137f, -79f),
            visibleSize: new Vector2(194f, 100f));
        Button backBtn = backBtnObj.GetComponent<Button>();

        // 3. Top-Right CurrencyBox (same style as DressUpPanel, using pic_candy.png)
        GameObject currencyBoxObj = CreateUIObject("CurrencyBox", panelObj.transform);
        RectTransform cbRt = currencyBoxObj.GetComponent<RectTransform>();
        cbRt.anchorMin = new Vector2(1f, 1f);
        cbRt.anchorMax = new Vector2(1f, 1f);
        cbRt.pivot = new Vector2(0.5f, 0.5f);
        cbRt.anchoredPosition = new Vector2(-382f, -106f);
        cbRt.sizeDelta = new Vector2(294f, 105f);

        CreateFittedVisualChild(
            "FrameVisual",
            currencyBoxObj.transform,
            moneyFrameSprite,
            MoneyFrameSpritePath,
            new Vector2(294f, 105f));

        GameObject currencyIconObj = CreateUIObject("CurrencyIcon", currencyBoxObj.transform);
        RectTransform ciRt = currencyIconObj.GetComponent<RectTransform>();
        ciRt.anchoredPosition = new Vector2(-72f, 0f);
        ciRt.sizeDelta = new Vector2(86f, 56f);
        Image ciImg = currencyIconObj.AddComponent<Image>();
        ciImg.sprite = candyIconSprite;
        ciImg.preserveAspect = true;
        ciImg.raycastTarget = false;
        ciImg.enabled = candyIconSprite != null;

        TextMeshProUGUI currencyText = CreateTMP(
            "CurrencyAmountText",
            currencyBoxObj.transform,
            new Vector2(46f, 0f),
            new Vector2(150f, 64f),
            "0",
            40f,
            TextAlignmentOptions.Center,
            InkColor);

        levelSelectUI.currencyIconImage = ciImg;
        levelSelectUI.currencyAmountText = currencyText;

        // 4. Left 3x3 LevelGridContainer (9 slots per page)
        GameObject gridObj = CreateUIObject("LevelGridContainer", panelObj.transform);
        RectTransform gridRt = gridObj.GetComponent<RectTransform>();
        gridRt.anchoredPosition = new Vector2(-363f, -23f);
        gridRt.sizeDelta = new Vector2(730f, 740f);

        GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(210f, 210f);
        grid.spacing = new Vector2(45f, 50f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.MiddleCenter;

        levelSelectUI.levelSlotButtons = new Button[LevelSelectUI.SlotsPerPage];
        levelSelectUI.levelSlotBackgrounds = new Image[LevelSelectUI.SlotsPerPage];
        levelSelectUI.levelSlotLabels = new TextMeshProUGUI[LevelSelectUI.SlotsPerPage];

        for (int i = 0; i < LevelSelectUI.SlotsPerPage; i++)
        {
            GameObject slotObj = CreateUIObject($"LevelSlot_{i + 1}", gridObj.transform);
            RectTransform slotRt = slotObj.GetComponent<RectTransform>();
            slotRt.sizeDelta = new Vector2(210f, 210f);

            // Transparent raycast hitbox matching exact cell size so neighbor slots never overlap
            Image hitImg = slotObj.AddComponent<Image>();
            hitImg.color = new Color(1f, 1f, 1f, 0f);
            hitImg.raycastTarget = true;

            Image visualImg = CreateFittedVisualChild(
                "SlotVisual",
                slotObj.transform,
                i == 0 ? unlockedSlotSprite : lockedSlotSprite,
                i == 0 ? UnlockedSlotSpritePath : LockedSlotSpritePath,
                new Vector2(208f, 210f));

            Button slotBtn = slotObj.AddComponent<Button>();
            slotBtn.targetGraphic = visualImg;
            ConfigureNoNavButton(slotBtn);
            slotObj.AddComponent<UIButtonSound>();

            TextMeshProUGUI label = CreateTMP(
                "Label",
                slotObj.transform,
                new Vector2(0f, 2f),
                new Vector2(160f, 110f),
                (i + 1).ToString(),
                72f,
                TextAlignmentOptions.Center,
                InkColor);

            levelSelectUI.levelSlotButtons[i] = slotBtn;
            levelSelectUI.levelSlotBackgrounds[i] = visualImg;
            levelSelectUI.levelSlotLabels[i] = label;
        }

        // 5. Right LevelInfoCard (rhs_frame.png + Title + Thumbnail + Candy Info + Start Button)
        GameObject infoCardObj = CreateUIObject("LevelInfoCard", panelObj.transform);
        RectTransform infoCardRt = infoCardObj.GetComponent<RectTransform>();
        infoCardRt.anchoredPosition = new Vector2(437f, -25f);
        infoCardRt.sizeDelta = new Vector2(592f, 756f);

        CreateFittedVisualChild(
            "FrameVisual",
            infoCardObj.transform,
            rhsFrameSprite,
            RhsFrameSpritePath,
            new Vector2(592f, 756f));

        // 5a. Selected Level Title (Top)
        TextMeshProUGUI titleText = CreateTMP(
            "SelectedLevelTitle",
            infoCardObj.transform,
            new Vector2(0f, 310f),
            new Vector2(500f, 56f),
            "LEVEL 1",
            42f,
            TextAlignmentOptions.Center,
            InkColor);

        // 5b. Upper-Half Level Thumbnail Frame (16:9 area)
        GameObject thumbFrameObj = CreateUIObject("ThumbnailFrame", infoCardObj.transform);
        RectTransform tfRt = thumbFrameObj.GetComponent<RectTransform>();
        tfRt.anchoredPosition = new Vector2(0f, 125f);
        tfRt.sizeDelta = new Vector2(480f, 270f);

        Image tfBg = thumbFrameObj.AddComponent<Image>();
        tfBg.color = ThumbnailBackdropColor;
        tfBg.raycastTarget = false;

        Outline tfOutline = thumbFrameObj.AddComponent<Outline>();
        tfOutline.effectColor = new Color(0.14f, 0.12f, 0.11f, 0.35f);
        tfOutline.effectDistance = new Vector2(3f, -3f);

        GameObject thumbImgObj = CreateUIObject("LevelThumbnail", thumbFrameObj.transform);
        RectTransform tiRt = thumbImgObj.GetComponent<RectTransform>();
        StretchFull(tiRt);
        tiRt.offsetMin = new Vector2(8f, 8f);
        tiRt.offsetMax = new Vector2(-8f, -8f);

        Image thumbImg = thumbImgObj.AddComponent<Image>();
        thumbImg.sprite = defaultThumbSprite;
        thumbImg.preserveAspect = true;
        thumbImg.raycastTarget = false;
        thumbImg.enabled = defaultThumbSprite != null;

        // 5c. Candy Info Rows (Total & Earned)
        GameObject rewardInfoObj = CreateUIObject("RewardInfoGroup", infoCardObj.transform);
        RectTransform riRt = rewardInfoObj.GetComponent<RectTransform>();
        riRt.anchoredPosition = new Vector2(0f, -95f);
        riRt.sizeDelta = new Vector2(460f, 130f);

        CreateRewardRow(
            "TotalCandyRow",
            rewardInfoObj.transform,
            yPos: 32f,
            rowTitle: "TOTAL",
            candySprite: candyIconSprite,
            out Image totalCandyIcon,
            out TextMeshProUGUI totalCandyText);

        CreateRewardRow(
            "EarnedCandyRow",
            rewardInfoObj.transform,
            yPos: -32f,
            rowTitle: "GET",
            candySprite: candyIconSprite,
            out Image earnedCandyIcon,
            out TextMeshProUGUI earnedCandyText);

        // 5d. Bottom Start Button (Assets/Image/Menu/pic_cover_start.png)
        GameObject confirmPlayObj = CreateFittedImageButton(
            "ConfirmPlayButton",
            infoCardObj.transform,
            startBtnSprite,
            StartButtonSpritePath,
            anchorMin: new Vector2(0.5f, 0.5f),
            anchorMax: new Vector2(0.5f, 0.5f),
            anchoredPos: new Vector2(0f, -265f),
            visibleSize: new Vector2(290f, 118f));
        Button confirmPlayBtn = confirmPlayObj.GetComponent<Button>();

        levelSelectUI.selectedLevelTitleText = titleText;
        levelSelectUI.levelThumbnailImage = thumbImg;
        levelSelectUI.totalCandyIcon = totalCandyIcon;
        levelSelectUI.totalCandyText = totalCandyText;
        levelSelectUI.earnedCandyIcon = earnedCandyIcon;
        levelSelectUI.earnedCandyText = earnedCandyText;
        levelSelectUI.confirmPlayButton = confirmPlayBtn;

        // 6. Far-Left PrevPageButton & Far-Right NextPageButton (Assets/Image/LvSelect/next_page.png)
        GameObject prevPageObj = CreateFittedImageButton(
            "PrevPageButton",
            panelObj.transform,
            nextPageSprite,
            NextPageSpritePath,
            anchorMin: new Vector2(0.5f, 0.5f),
            anchorMax: new Vector2(0.5f, 0.5f),
            anchoredPos: new Vector2(-847f, -11f),
            visibleSize: new Vector2(92f, 112f),
            flipHorizontal: true);
        Button prevPageBtn = prevPageObj.GetComponent<Button>();

        GameObject nextPageObj = CreateFittedImageButton(
            "NextPageButton",
            panelObj.transform,
            nextPageSprite,
            NextPageSpritePath,
            anchorMin: new Vector2(0.5f, 0.5f),
            anchorMax: new Vector2(0.5f, 0.5f),
            anchoredPos: new Vector2(847f, -11f),
            visibleSize: new Vector2(92f, 112f),
            flipHorizontal: false);
        Button nextPageBtn = nextPageObj.GetComponent<Button>();

        levelSelectUI.prevPageButton = prevPageBtn;
        levelSelectUI.nextPageButton = nextPageBtn;

        // 7. Wire CoverUIManager references (both new LevelSelectUI and legacy fields for Inspector clarity)
        if (coverUI != null)
        {
            Undo.RecordObject(coverUI, "Wire CoverUIManager LevelSelect References");
            coverUI.levelSelectPanel = panelObj;
            coverUI.levelSelectUI = levelSelectUI;
            coverUI.levelSelectBackButton = backBtn;
            coverUI.levelSlotButtons = levelSelectUI.levelSlotButtons;
            coverUI.levelSlotBackgrounds = levelSelectUI.levelSlotBackgrounds;
            coverUI.levelSlotLabels = levelSelectUI.levelSlotLabels;
            coverUI.infoMonsterPreview = thumbImg;
            coverUI.selectedLevelTitleText = titleText;
            coverUI.availRewardIcon = totalCandyIcon;
            coverUI.availRewardText = totalCandyText;
            coverUI.getRewardIcon = earnedCandyIcon;
            coverUI.getRewardText = earnedCandyText;
            coverUI.confirmPlayButton = confirmPlayBtn;
            coverUI.nextPageButton = nextPageBtn;
            EditorUtility.SetDirty(coverUI);
        }

        // Refresh immediately so Edit Mode preview reflects current LevelDatabase & progress
        levelSelectUI.RefreshUI();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(panelObj.scene);

        EditorApplication.delayCall += () =>
        {
            if (panelObj != null)
            {
                Selection.activeGameObject = panelObj;
            }
        };

        int levelCount = levelDb != null && levelDb.levels != null ? levelDb.levels.Count : 0;
        Debug.Log(
            $"[LevelSelectLayoutSetup] LevelSelectPanel rebuilt and wired! " +
            $"(LevelDatabase count: {levelCount}, pages: {levelSelectUI.TotalPages}. " +
            $"Prev/Next arrows auto-hide when only 1 page exists.) Inspect in Game View (16:9) and Save Scene (Ctrl+S).");
    }

    private static void CreateRewardRow(
        string rowName,
        Transform parent,
        float yPos,
        string rowTitle,
        Sprite candySprite,
        out Image iconImage,
        out TextMeshProUGUI valueText)
    {
        GameObject rowObj = CreateUIObject(rowName, parent);
        RectTransform rowRt = rowObj.GetComponent<RectTransform>();
        rowRt.anchoredPosition = new Vector2(0f, yPos);
        rowRt.sizeDelta = new Vector2(440f, 54f);

        CreateTMP(
            "TitleLabel",
            rowObj.transform,
            new Vector2(-115f, 0f),
            new Vector2(150f, 50f),
            rowTitle,
            32f,
            TextAlignmentOptions.MidlineRight,
            SubtleLabelColor);

        GameObject iconObj = CreateUIObject("CandyIcon", rowObj.transform);
        RectTransform iconRt = iconObj.GetComponent<RectTransform>();
        iconRt.anchoredPosition = new Vector2(5f, 0f);
        iconRt.sizeDelta = new Vector2(60f, 44f);
        iconImage = iconObj.AddComponent<Image>();
        iconImage.sprite = candySprite;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        iconImage.enabled = candySprite != null;

        valueText = CreateTMP(
            "ValueText",
            rowObj.transform,
            new Vector2(115f, 0f),
            new Vector2(140f, 50f),
            "x 0",
            36f,
            TextAlignmentOptions.MidlineLeft,
            InkColor);
    }

    private static GameObject CreateFittedImageButton(
        string name,
        Transform parent,
        Sprite sprite,
        string assetPath,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 anchoredPos,
        Vector2 visibleSize,
        bool flipHorizontal = false)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = visibleSize;

        // Transparent hitbox sized exactly to visible bounds
        Image hitImg = btnObj.AddComponent<Image>();
        hitImg.color = new Color(1f, 1f, 1f, 0f);
        hitImg.raycastTarget = true;

        Image visualImg = CreateFittedVisualChild(
            "Visual",
            btnObj.transform,
            sprite,
            assetPath,
            visibleSize,
            flipHorizontal);

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = visualImg;
        ConfigureNoNavButton(btn);
        btnObj.AddComponent<UIButtonSound>();

        return btnObj;
    }

    /// <summary>
    /// Creates a non-raycast child Image sized and offset so that the sprite's actual opaque artwork
    /// fits centered inside desiredVisibleSize, regardless of transparent margins in the source PNG.
    /// </summary>
    private static Image CreateFittedVisualChild(
        string name,
        Transform parent,
        Sprite sprite,
        string assetPath,
        Vector2 desiredVisibleSize,
        bool flipHorizontal = false)
    {
        GameObject visObj = CreateUIObject(name, parent);
        RectTransform visRt = visObj.GetComponent<RectTransform>();
        visRt.anchorMin = new Vector2(0.5f, 0.5f);
        visRt.anchorMax = new Vector2(0.5f, 0.5f);
        visRt.pivot = new Vector2(0.5f, 0.5f);

        Vector2 finalSize = desiredVisibleSize;
        Vector2 finalOffset = Vector2.zero;

        if (sprite != null && TryMeasureOpaqueBounds(sprite, assetPath, out Vector2 contentSizePx, out Vector2 contentOffsetPx))
        {
            float scale = Mathf.Min(desiredVisibleSize.x / contentSizePx.x, desiredVisibleSize.y / contentSizePx.y);
            finalSize = new Vector2(sprite.rect.width * scale, sprite.rect.height * scale);
            float offsetX = -contentOffsetPx.x * scale;
            if (flipHorizontal) offsetX = -offsetX;
            finalOffset = new Vector2(offsetX, -contentOffsetPx.y * scale);
        }

        visRt.sizeDelta = finalSize;
        visRt.anchoredPosition = finalOffset;
        visRt.localScale = flipHorizontal ? new Vector3(-1f, 1f, 1f) : Vector3.one;

        Image img = visObj.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.color = Color.white;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>
    /// Measures the opaque pixel bounding box within sprite.rect directly from the source image file,
    /// without needing Read/Write Enabled in texture import settings.
    /// </summary>
    private static bool TryMeasureOpaqueBounds(
        Sprite sprite,
        string assetPath,
        out Vector2 contentSizePx,
        out Vector2 contentCenterOffsetPx)
    {
        contentSizePx = Vector2.zero;
        contentCenterOffsetPx = Vector2.zero;

        if (sprite == null || string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
        {
            return false;
        }

        Texture2D tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            byte[] fileBytes = File.ReadAllBytes(assetPath);
            if (!tempTex.LoadImage(fileBytes))
            {
                return false;
            }

            Rect r = sprite.rect;
            int xStart = Mathf.Clamp(Mathf.FloorToInt(r.xMin), 0, tempTex.width - 1);
            int yStart = Mathf.Clamp(Mathf.FloorToInt(r.yMin), 0, tempTex.height - 1);
            int xEnd = Mathf.Clamp(Mathf.CeilToInt(r.xMax) - 1, xStart, tempTex.width - 1);
            int yEnd = Mathf.Clamp(Mathf.CeilToInt(r.yMax) - 1, yStart, tempTex.height - 1);

            Color32[] pixels = tempTex.GetPixels32();
            int texW = tempTex.width;

            int minX = xEnd;
            int maxX = xStart;
            int minY = yEnd;
            int maxY = yStart;
            bool foundOpaque = false;

            for (int y = yStart; y <= yEnd; y++)
            {
                int rowOffset = y * texW;
                for (int x = xStart; x <= xEnd; x++)
                {
                    if (pixels[rowOffset + x].a > 12)
                    {
                        foundOpaque = true;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (!foundOpaque)
            {
                return false;
            }

            contentSizePx = new Vector2(maxX - minX + 1, maxY - minY + 1);
            Vector2 contentCenter = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            Vector2 spriteCenter = new Vector2((xStart + xEnd) * 0.5f, (yStart + yEnd) * 0.5f);
            contentCenterOffsetPx = contentCenter - spriteCenter;
            return true;
        }
        finally
        {
            Object.DestroyImmediate(tempTex);
        }
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        obj.layer = parent.gameObject.layer;
        obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
    }

    private static void ConfigureNoNavButton(Button btn)
    {
        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
    }

    private static TextMeshProUGUI CreateTMP(
        string name,
        Transform parent,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        string text,
        float fontSize,
        TextAlignmentOptions alignment,
        Color color)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Sprite LoadFirstSpriteAtPath(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        foreach (Object obj in subAssets)
        {
            if (obj is Sprite sprite) return sprite;
        }
        return null;
    }
}
