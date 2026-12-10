using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Editor utility that rebuilds Canvas/CoverUI/DressUpPanel in the Menu scene
/// to match the new Dress-Up Shop layout, using the artwork in Assets/Image/DressUp.
/// </summary>
public static class DressUpLayoutSetup
{
    private const string BgSpritePath = "Assets/Image/DressUp/dress up - background.png";
    private const string BackSpritePath = "Assets/Image/DressUp/dress up - back.png";
    private const string MoneyFrameSpritePath = "Assets/Image/DressUp/dress up - money frame.png";
    private const string PriceFrameSpritePath = "Assets/Image/DressUp/dress up - price frame.png";
    private const string ClothGetSpritePath = "Assets/Image/DressUp/dress up - cloth get.png";
    private const string ClothUsingSpritePath = "Assets/Image/DressUp/dress up - cloth using.png";
    private const string BuyingWindowSpritePath = "Assets/Image/DressUp/dress up - buying window.png";
    private const string BuyingWindowOffSpritePath = "Assets/Image/DressUp/dress up - buying window off.png";
    private const string BuyButtonSpritePath = "Assets/Image/DressUp/dress up - buy.png";

    private const string DefaultPinkNormalPath = "Assets/Image/DressUp/Clothes/normal/monster_normal_pink.png";
    private const string DefaultBlueNormalPath = "Assets/Image/DressUp/Clothes/normal/monster_normal_blue.png";

    private static readonly Color InkColor = new Color(0.14f, 0.12f, 0.11f, 1f);

    [MenuItem("Tools/Dress Up/Step 2 - Rebuild DressUpPanel Layout in Active Scene")]
    public static void RebuildDressUpPanelInActiveScene()
    {
        // Ensure OutfitDatabase exists first
        OutfitDatabase outfitDb = AssetDatabase.LoadAssetAtPath<OutfitDatabase>("Assets/Resources/OutfitDatabase.asset");
        if (outfitDb == null)
        {
            OutfitDatabaseBuilder.GenerateOrUpdateOutfitDatabase();
            outfitDb = AssetDatabase.LoadAssetAtPath<OutfitDatabase>("Assets/Resources/OutfitDatabase.asset");
        }

        CoverUIManager coverUI = Object.FindAnyObjectByType<CoverUIManager>();
        Canvas canvas = Object.FindAnyObjectByType<Canvas>();
        Transform coverRoot = coverUI != null && coverUI.coverUIRoot != null
            ? coverUI.coverUIRoot.transform
            : (canvas != null ? canvas.transform.Find("CoverUI") : null);

        if (coverRoot == null)
        {
            Debug.LogError("[DressUpLayoutSetup] Could not find CoverUI under Canvas. Please open the Menu scene first!");
            return;
        }

        Undo.SetCurrentGroupName("Rebuild DressUpPanel Layout");
        int undoGroup = Undo.GetCurrentGroup();

        // Clear selection before destroying old objects to prevent Inspector SerializedObjectNotCreatableException
        Selection.activeObject = null;

        // Remove old DressUpPanel so we build a clean hierarchy matching the new design
        Transform oldPanel = coverRoot.Find("DressUpPanel");
        if (oldPanel != null)
        {
            Undo.DestroyObjectImmediate(oldPanel.gameObject);
        }

        // Load sprites
        Sprite bgSprite = LoadFirstSpriteAtPath(BgSpritePath);
        Sprite backSprite = LoadFirstSpriteAtPath(BackSpritePath);
        Sprite moneyFrameSprite = LoadFirstSpriteAtPath(MoneyFrameSpritePath);
        Sprite priceFrameSprite = LoadFirstSpriteAtPath(PriceFrameSpritePath);
        Sprite clothGetSprite = LoadFirstSpriteAtPath(ClothGetSpritePath);
        Sprite clothUsingSprite = LoadFirstSpriteAtPath(ClothUsingSpritePath);
        Sprite buyingWindowSprite = LoadFirstSpriteAtPath(BuyingWindowSpritePath);
        Sprite buyingWindowOffSprite = LoadFirstSpriteAtPath(BuyingWindowOffSpritePath);
        Sprite buyBtnSprite = LoadFirstSpriteAtPath(BuyButtonSpritePath);
        Sprite defaultPinkSprite = LoadFirstSpriteAtPath(DefaultPinkNormalPath);
        Sprite defaultBlueSprite = LoadFirstSpriteAtPath(DefaultBlueNormalPath);

        // 1. Root DressUpPanel (Full-screen background)
        GameObject panelObj = CreateUIObject("DressUpPanel", coverRoot);
        Undo.RegisterCreatedObjectUndo(panelObj, "Create Rebuilt DressUpPanel");
        StretchFull(panelObj.GetComponent<RectTransform>());
        Image panelBgImg = panelObj.AddComponent<Image>();
        panelBgImg.sprite = bgSprite;
        panelBgImg.color = Color.white;
        panelBgImg.preserveAspect = false;

        DressUpShopUI shopUI = panelObj.AddComponent<DressUpShopUI>();
        shopUI.outfitDatabase = outfitDb;
        shopUI.priceFrameSprite = priceFrameSprite;
        shopUI.clothGetSprite = clothGetSprite;
        shopUI.clothUsingSprite = clothUsingSprite;

        // 2. Top-Left BackButton
        GameObject backBtnObj = CreateImageButton(
            "BackButton",
            panelObj.transform,
            backSprite,
            anchorMin: new Vector2(0f, 1f),
            anchorMax: new Vector2(0f, 1f),
            anchoredPos: new Vector2(150f, -76f),
            sizeDelta: new Vector2(240f, 140f));
        Button backBtn = backBtnObj.GetComponent<Button>();

        // 3. Top-Right CurrencyBox (inside the awning)
        GameObject currencyBoxObj = CreateUIObject("CurrencyBox", panelObj.transform);
        RectTransform cbRt = currencyBoxObj.GetComponent<RectTransform>();
        cbRt.anchorMin = new Vector2(1f, 1f);
        cbRt.anchorMax = new Vector2(1f, 1f);
        cbRt.pivot = new Vector2(0.5f, 0.5f);
        cbRt.anchoredPosition = new Vector2(-195f, -78f);
        cbRt.sizeDelta = new Vector2(255f, 112f);

        Image cbImg = currencyBoxObj.AddComponent<Image>();
        cbImg.sprite = moneyFrameSprite;
        cbImg.preserveAspect = true;
        cbImg.color = Color.white;
        cbImg.raycastTarget = false;

        GameObject currencyIconObj = CreateUIObject("CurrencyIcon", currencyBoxObj.transform);
        RectTransform ciRt = currencyIconObj.GetComponent<RectTransform>();
        ciRt.anchoredPosition = new Vector2(-56f, 0f);
        ciRt.sizeDelta = new Vector2(42f, 42f);
        Image ciImg = currencyIconObj.AddComponent<Image>();
        ciImg.preserveAspect = true;
        ciImg.raycastTarget = false;
        ciImg.sprite = outfitDb != null ? outfitDb.candyCurrencyIcon : null;
        ciImg.enabled = ciImg.sprite != null;

        TextMeshProUGUI currencyText = CreateTMP(
            "CurrencyAmountText",
            currencyBoxObj.transform,
            new Vector2(26f, 0f),
            new Vector2(130f, 52f),
            "0",
            34f,
            TextAlignmentOptions.Center);

        shopUI.currencyIconImage = ciImg;
        shopUI.currencyAmountText = currencyText;

        // 4. Left Character Preview Area (Pink & Blue monsters side by side in normal state)
        GameObject previewAreaObj = CreateUIObject("CharacterPreviewArea", panelObj.transform);
        RectTransform paRt = previewAreaObj.GetComponent<RectTransform>();
        paRt.anchoredPosition = new Vector2(-508f, -10f);
        paRt.sizeDelta = new Vector2(740f, 920f);

        // Blue monster slightly behind on the right (clickable by sprite shape)
        GameObject bluePreviewObj = CreateUIObject("BlueMonsterPreview", previewAreaObj.transform);
        RectTransform bpRt = bluePreviewObj.GetComponent<RectTransform>();
        bpRt.anchoredPosition = new Vector2(140f, 25f);
        bpRt.sizeDelta = new Vector2(360f, 360f);
        Image bluePreviewImg = bluePreviewObj.AddComponent<Image>();
        bluePreviewImg.sprite = defaultBlueSprite;
        bluePreviewImg.preserveAspect = true;
        bluePreviewImg.raycastTarget = true;
        Button bluePreviewBtn = bluePreviewObj.AddComponent<Button>();
        bluePreviewBtn.transition = Selectable.Transition.None;
        ConfigureNoNavButton(bluePreviewBtn);
        bluePreviewObj.AddComponent<UIButtonSound>();

        // Pink monster in front on the left (clickable by sprite shape)
        GameObject pinkPreviewObj = CreateUIObject("PinkMonsterPreview", previewAreaObj.transform);
        RectTransform ppRt = pinkPreviewObj.GetComponent<RectTransform>();
        ppRt.anchoredPosition = new Vector2(-125f, 5f);
        ppRt.sizeDelta = new Vector2(390f, 390f);
        Image pinkPreviewImg = pinkPreviewObj.AddComponent<Image>();
        pinkPreviewImg.sprite = defaultPinkSprite;
        pinkPreviewImg.preserveAspect = true;
        pinkPreviewImg.raycastTarget = true;
        Button pinkPreviewBtn = pinkPreviewObj.AddComponent<Button>();
        pinkPreviewBtn.transition = Selectable.Transition.None;
        ConfigureNoNavButton(pinkPreviewBtn);
        pinkPreviewObj.AddComponent<UIButtonSound>();

        shopUI.leftPinkMonsterPreview = pinkPreviewImg;
        shopUI.leftBlueMonsterPreview = bluePreviewImg;

        // 5. Right Shop ScrollView (3-column grid + vertical scrollbar matching background track)
        GameObject scrollViewObj = CreateUIObject("ShopScrollView", panelObj.transform);
        RectTransform svRt = scrollViewObj.GetComponent<RectTransform>();
        svRt.anchoredPosition = new Vector2(405f, -58f);
        svRt.sizeDelta = new Vector2(850f, 820f);

        ScrollRect scrollRect = scrollViewObj.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Elastic;
        scrollRect.scrollSensitivity = 35f;

        GameObject viewportObj = CreateUIObject("Viewport", scrollViewObj.transform);
        StretchFull(viewportObj.GetComponent<RectTransform>());
        viewportObj.AddComponent<RectMask2D>();
        Image viewportImg = viewportObj.AddComponent<Image>();
        viewportImg.color = new Color(1f, 1f, 1f, 0f); // Transparent raycast catcher for wheel scrolling

        GameObject contentObj = CreateUIObject("Content", viewportObj.transform);
        RectTransform contentRt = contentObj.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.anchoredPosition = Vector2.zero;
        contentRt.sizeDelta = new Vector2(0f, 820f);

        GridLayoutGroup grid = contentObj.AddComponent<GridLayoutGroup>();
        grid.padding = new RectOffset(28, 28, 24, 36);
        grid.cellSize = new Vector2(240f, 265f);
        grid.spacing = new Vector2(32f, 22f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        grid.childAlignment = TextAnchor.UpperLeft;

        ContentSizeFitter fitter = contentObj.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.viewport = viewportObj.GetComponent<RectTransform>();
        scrollRect.content = contentRt;

        // Vertical Scrollbar aligned over the right track drawn in dress up - background.png
        Scrollbar scrollbar = CreateVerticalScrollbar(panelObj.transform);
        scrollRect.verticalScrollbar = scrollbar;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        // Slot Template (inactive; instantiated at runtime by DressUpShopUI)
        OutfitShopSlotUI slotTemplate = CreateSlotTemplate(
            contentObj.transform,
            defaultPinkSprite,
            priceFrameSprite,
            outfitDb != null ? outfitDb.candyCurrencyIcon : null);
        slotTemplate.gameObject.SetActive(false);

        shopUI.shopGridContent = contentObj.transform;
        shopUI.slotTemplate = slotTemplate;
        shopUI.shopScrollRect = scrollRect;

        // 6. Center Purchase Confirmation Popup (BuyingWindowOverlay)
        BuildBuyingWindowOverlay(
            panelObj.transform,
            shopUI,
            buyingWindowSprite,
            buyingWindowOffSprite,
            buyBtnSprite,
            defaultPinkSprite,
            defaultBlueSprite);

        // 7. Wire CoverUIManager references
        if (coverUI != null)
        {
            Undo.RecordObject(coverUI, "Wire CoverUIManager DressUp References");
            coverUI.dressUpPanel = panelObj;
            coverUI.dressUpBackButton = backBtn;
            coverUI.dressUpCurrencyIcon = ciImg;
            coverUI.dressUpCurrencyText = currencyText;
            coverUI.dressUpResetButton = null;
            coverUI.dressUpSaveButton = null;
            coverUI.dressUpShopUI = shopUI;
            EditorUtility.SetDirty(coverUI);
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(panelObj.scene);

        EditorApplication.delayCall += () =>
        {
            if (panelObj != null)
            {
                Selection.activeGameObject = panelObj;
            }
        };
        Debug.Log("[DressUpLayoutSetup] DressUpPanel rebuilt and wired! Inspect in Game View (16:9) and Save Scene (Ctrl+S).");
    }

    [MenuItem("Tools/Dress Up/Clean Saved Outfit Slots in Active Scene")]
    public static void CleanSavedOutfitSlotsInActiveScene()
    {
        DressUpShopUI shopUI = Object.FindAnyObjectByType<DressUpShopUI>(FindObjectsInactive.Include);
        if (shopUI == null || shopUI.shopGridContent == null)
        {
            Debug.LogWarning("[DressUpLayoutSetup] No DressUpShopUI / shopGridContent found in active scene.");
            return;
        }

        Selection.activeObject = null;
        Undo.SetCurrentGroupName("Clean Saved Outfit Slots");
        int undoGroup = Undo.GetCurrentGroup();

        int removed = 0;
        for (int i = shopUI.shopGridContent.childCount - 1; i >= 0; i--)
        {
            Transform child = shopUI.shopGridContent.GetChild(i);
            if (child == null) continue;
            if (shopUI.slotTemplate != null && child == shopUI.slotTemplate.transform) continue;

            if (child.GetComponent<OutfitShopSlotUI>() != null)
            {
                Undo.DestroyObjectImmediate(child.gameObject);
                removed++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(shopUI.gameObject.scene);
        Debug.Log($"[DressUpLayoutSetup] Removed {removed} leftover OutfitSlot objects from shopGridContent. Save Scene (Ctrl+S).");
    }

    private static OutfitShopSlotUI CreateSlotTemplate(
        Transform parent,
        Sprite defaultPreviewSprite,
        Sprite priceFrameSprite,
        Sprite candyIconSprite)
    {
        GameObject slotObj = CreateUIObject("OutfitSlotTemplate", parent);
        RectTransform slotRt = slotObj.GetComponent<RectTransform>();
        slotRt.sizeDelta = new Vector2(240f, 265f);

        OutfitShopSlotUI slotUI = slotObj.AddComponent<OutfitShopSlotUI>();

        // Top monster preview image (also clickable)
        GameObject previewObj = CreateUIObject("PreviewImage", slotObj.transform);
        RectTransform prevRt = previewObj.GetComponent<RectTransform>();
        prevRt.anchoredPosition = new Vector2(0f, 38f);
        prevRt.sizeDelta = new Vector2(195f, 175f);

        Image prevImg = previewObj.AddComponent<Image>();
        prevImg.sprite = defaultPreviewSprite;
        prevImg.preserveAspect = true;
        prevImg.color = Color.white;

        Button prevBtn = previewObj.AddComponent<Button>();
        ConfigureNoNavButton(prevBtn);
        previewObj.AddComponent<UIButtonSound>();

        // Bottom state button (price frame / cloth get / cloth using)
        GameObject actionBtnObj = CreateImageButton(
            "StateButton",
            slotObj.transform,
            priceFrameSprite,
            anchorMin: new Vector2(0.5f, 0.5f),
            anchorMax: new Vector2(0.5f, 0.5f),
            anchoredPos: new Vector2(0f, -86f),
            sizeDelta: new Vector2(204f, 134f));

        Image actionImg = actionBtnObj.GetComponent<Image>();
        Button actionBtn = actionBtnObj.GetComponent<Button>();

        // Price content group (visible only in Unowned state)
        GameObject priceGroupObj = CreateUIObject("PriceContent", actionBtnObj.transform);
        RectTransform pgRt = priceGroupObj.GetComponent<RectTransform>();
        pgRt.anchoredPosition = Vector2.zero;
        pgRt.sizeDelta = new Vector2(140f, 44f);

        HorizontalLayoutGroup hlg = priceGroupObj.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        GameObject candyIconObj = CreateUIObject("CandyIcon", priceGroupObj.transform);
        RectTransform candyRt = candyIconObj.GetComponent<RectTransform>();
        candyRt.sizeDelta = new Vector2(30f, 30f);
        Image candyImg = candyIconObj.AddComponent<Image>();
        candyImg.sprite = candyIconSprite;
        candyImg.preserveAspect = true;
        candyImg.raycastTarget = false;
        candyIconObj.SetActive(candyIconSprite != null);

        TextMeshProUGUI priceTmp = CreateTMP(
            "PriceText",
            priceGroupObj.transform,
            Vector2.zero,
            new Vector2(84f, 38f),
            "x 20",
            26f,
            TextAlignmentOptions.Center);

        slotUI.previewImage = prevImg;
        slotUI.previewClickButton = prevBtn;
        slotUI.actionButton = actionBtn;
        slotUI.actionButtonImage = actionImg;
        slotUI.priceContentGroup = priceGroupObj;
        slotUI.priceCandyIcon = candyImg;
        slotUI.priceText = priceTmp;

        return slotUI;
    }

    private static Scrollbar CreateVerticalScrollbar(Transform parent)
    {
        GameObject sbObj = CreateUIObject("ShopScrollbar", parent);
        RectTransform sbRt = sbObj.GetComponent<RectTransform>();
        sbRt.anchoredPosition = new Vector2(883f, -68f);
        sbRt.sizeDelta = new Vector2(46f, 800f);

        Image trackImg = sbObj.AddComponent<Image>();
        trackImg.color = new Color(0f, 0f, 0f, 0f); // Track is already drawn on dress up - background.png

        GameObject slideArea = CreateUIObject("Sliding Area", sbObj.transform);
        RectTransform saRt = slideArea.GetComponent<RectTransform>();
        StretchFull(saRt);
        saRt.offsetMin = new Vector2(2f, 12f);
        saRt.offsetMax = new Vector2(-2f, -12f);

        GameObject handleObj = CreateUIObject("Handle", slideArea.transform);
        RectTransform handleRt = handleObj.GetComponent<RectTransform>();
        StretchFull(handleRt);
        Image handleImg = handleObj.AddComponent<Image>();
        handleImg.color = new Color(0.80f, 0.72f, 0.60f, 1f);

        Outline outline = handleObj.AddComponent<Outline>();
        outline.effectColor = InkColor;
        outline.effectDistance = new Vector2(3f, -3f);

        Scrollbar sb = sbObj.AddComponent<Scrollbar>();
        sb.handleRect = handleRt;
        sb.targetGraphic = handleImg;
        sb.direction = Scrollbar.Direction.BottomToTop;
        sb.size = 0.35f;
        sb.value = 1f;
        return sb;
    }

    private static void BuildBuyingWindowOverlay(
        Transform parent,
        DressUpShopUI shopUI,
        Sprite windowSprite,
        Sprite closeSprite,
        Sprite buySprite,
        Sprite defaultPinkSprite,
        Sprite defaultBlueSprite)
    {
        GameObject overlayObj = CreateUIObject("BuyingWindowOverlay", parent);
        StretchFull(overlayObj.GetComponent<RectTransform>());
        Image dimImg = overlayObj.AddComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0.25f);
        Button backdropBtn = overlayObj.AddComponent<Button>();
        backdropBtn.transition = Selectable.Transition.None;
        ConfigureNoNavButton(backdropBtn);

        // Main Window Card
        GameObject windowObj = CreateUIObject("BuyingWindow", overlayObj.transform);
        RectTransform winRt = windowObj.GetComponent<RectTransform>();
        winRt.anchoredPosition = new Vector2(-10f, 0f);
        winRt.sizeDelta = new Vector2(615f, 720f);
        Image winImg = windowObj.AddComponent<Image>();
        winImg.sprite = windowSprite;
        winImg.preserveAspect = true;
        winImg.color = Color.white;
        winImg.raycastTarget = true; // Blocks clicks from hitting backdrop

        // Close Button (X) in top-right corner
        GameObject closeBtnObj = CreateImageButton(
            "CloseButton",
            windowObj.transform,
            closeSprite,
            anchorMin: new Vector2(0.5f, 0.5f),
            anchorMax: new Vector2(0.5f, 0.5f),
            anchoredPos: new Vector2(242f, 290f),
            sizeDelta: new Vector2(72f, 70f));

        // Blue Monster Preview (back-right)
        GameObject popBlueObj = CreateUIObject("PopupBlueMonsterPreview", windowObj.transform);
        RectTransform pbRt = popBlueObj.GetComponent<RectTransform>();
        pbRt.anchoredPosition = new Vector2(92f, 122f);
        pbRt.sizeDelta = new Vector2(255f, 255f);
        Image popBlueImg = popBlueObj.AddComponent<Image>();
        popBlueImg.sprite = defaultBlueSprite;
        popBlueImg.preserveAspect = true;
        popBlueImg.raycastTarget = false;

        // Pink Monster Preview (front-left)
        GameObject popPinkObj = CreateUIObject("PopupPinkMonsterPreview", windowObj.transform);
        RectTransform ppRt = popPinkObj.GetComponent<RectTransform>();
        ppRt.anchoredPosition = new Vector2(-84f, 102f);
        ppRt.sizeDelta = new Vector2(270f, 270f);
        Image popPinkImg = popPinkObj.AddComponent<Image>();
        popPinkImg.sprite = defaultPinkSprite;
        popPinkImg.preserveAspect = true;
        popPinkImg.raycastTarget = false;

        // Price Number aligned right next to the artwork's "[candy] x"
        TextMeshProUGUI priceValueText = CreateTMP(
            "PriceValueText",
            windowObj.transform,
            new Vector2(102f, -168f),
            new Vector2(170f, 64f),
            "20",
            44f,
            TextAlignmentOptions.MidlineLeft);

        // BUY Button at bottom center
        GameObject buyBtnObj = CreateImageButton(
            "BuyButton",
            windowObj.transform,
            buySprite,
            anchorMin: new Vector2(0.5f, 0.5f),
            anchorMax: new Vector2(0.5f, 0.5f),
            anchoredPos: new Vector2(0f, -262f),
            sizeDelta: new Vector2(290f, 152f));

        shopUI.buyingWindowOverlay = overlayObj;
        shopUI.popupPinkMonsterPreview = popPinkImg;
        shopUI.popupBlueMonsterPreview = popBlueImg;
        shopUI.popupPriceValueText = priceValueText;
        shopUI.popupCloseButton = closeBtnObj.GetComponent<Button>();
        shopUI.popupBuyButton = buyBtnObj.GetComponent<Button>();
        shopUI.popupBackdropButton = backdropBtn;

        overlayObj.SetActive(false);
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

    private static GameObject CreateImageButton(
        string name,
        Transform parent,
        Sprite sprite,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 anchoredPos,
        Vector2 sizeDelta)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;

        Image img = btnObj.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.color = Color.white;

        Button btn = btnObj.AddComponent<Button>();
        ConfigureNoNavButton(btn);
        btnObj.AddComponent<UIButtonSound>();

        return btnObj;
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
        TextAlignmentOptions alignment)
    {
        GameObject obj = CreateUIObject(name, parent);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = InkColor;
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
