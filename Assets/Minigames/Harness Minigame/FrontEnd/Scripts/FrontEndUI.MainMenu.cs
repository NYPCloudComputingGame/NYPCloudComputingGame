using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// revamped pixel art left rail main menu with moving clouds carousel previews and sliding windows
public partial class FrontEndUI
{
    enum MenuWindow
    {
        None,
        Login,
        Signup,
        Minigames,
        Settings,
        Credits,
        LogoutConfirm
    }

    struct MinigameEntry
    {
        public string title;
        public string station;
        public string description;
        public string sceneName;
        public string previewPath;
        public Color32 accent;
    }

    static readonly Color32 MenuRailGlass = new Color32(11, 15, 28, 192);
    static readonly Color32 MenuRailEdge = new Color32(82, 102, 154, 180);
    static readonly Color32 MenuNavyDeep = new Color32(11, 15, 28, 255);
    static readonly Color32 MenuNavyCard = new Color32(18, 24, 44, 248);
    static readonly Color32 MenuNavySlot = new Color32(12, 17, 32, 255);
    static readonly Color32 MenuBorder = new Color32(62, 78, 122, 255);
    static readonly Color32 MenuAmber = new Color32(245, 192, 74, 255);
    static readonly Color32 MenuEmerald = new Color32(61, 220, 151, 255);
    static readonly Color32 MenuCream = new Color32(251, 246, 233, 255);
    static readonly Color32 MenuMuted = new Color32(178, 192, 226, 255);
    static readonly Color32 MenuRed = new Color32(232, 80, 91, 255);

    const float RailWidth = 492f;
    const float RailRestX = 72f;
    const float RailDockedX = 24f;
    const float RailCenterRestX = RailRestX + RailWidth * 0.5f;
    const float RailCenterDockedX = RailDockedX + RailWidth * 0.5f;
    const float CloudScrollSpeed = 0.010f;

    static readonly MinigameEntry[] QuickPlayGames =
    {
        new MinigameEntry
        {
            title = "VPC FIREWALL",
            station = "Denni's Showcase Room",
            description = "Slice hacked lab wires to quarantine breaches and route clean cloud bypass links.",
            sceneName = "FileTransferGame",
            previewPath = "MainMenu/Previews/preview_vpc",
            accent = new Color32(61, 220, 151, 255)
        },
        new MinigameEntry
        {
            title = "LLM MINIGAME",
            station = "Mr. Tan's Server Room",
            description = "Convince Mr. Tan's AI terminal with clear context, honest prompts, and campus clues.",
            sceneName = "LLM_Minigame",
            previewPath = "MainMenu/Previews/preview_llm",
            accent = new Color32(245, 192, 74, 255)
        },
        new MinigameEntry
        {
            title = "HARNESS",
            station = "Pixel's Booth Website",
            description = "Build a safe AI prompt harness to rescue Pixel's crashed NYP Open House booth page.",
            sceneName = "Harness_Minigame",
            previewPath = "MainMenu/Previews/preview_harness",
            accent = new Color32(114, 198, 255, 255)
        },
        new MinigameEntry
        {
            title = "ALGORITHM CHEF",
            station = "Ada's Coding Kitchen",
            description = "Match cloud and IT concepts quickly to keep Ada's Open House kitchen orders flowing.",
            sceneName = "AlgorithmChef",
            previewPath = "MainMenu/Previews/preview_chef",
            accent = new Color32(255, 162, 114, 255)
        }
    };

    bool mainMenuRevamped;
    bool menuAnimating;
    bool introPlaying;
    float skipBlockInputUntil;
    MenuWindow activeWindow = MenuWindow.None;
    Coroutine slideRoutine;
    Coroutine railIntroRoutine;

    GameObject revampedRoot;
    GameObject cloudLayerObj;
    GameObject buildingLayerObj;
    RectTransform buildingHolderRect;
    RawImage cloudRawImage;
    RectTransform railRect;
    RectTransform railRevealLine;
    CanvasGroup scrimGroup;
    GameObject scrimObj;
    RectTransform windowSafeArea;
    RectTransform windowHostRect;
    CanvasGroup windowHostGroup;
    RectTransform guestBtnRect;
    CanvasGroup guestBtnGroup;
    GameObject guestBtnObj;

    TMP_Text railPlayerText;
    GameObject railLoggedOutGroup;
    GameObject railLoggedInGroup;
    TMP_Text windowHeaderTitle;
    Button windowCloseBtn;

    readonly Dictionary<MenuWindow, GameObject> windowBodies = new Dictionary<MenuWindow, GameObject>();
    readonly Dictionary<MenuWindow, Image> railButtonBgs = new Dictionary<MenuWindow, Image>();

    int carouselIndex;
    Image carouselPreviewImg;
    AspectRatioFitter carouselPreviewFitter;
    TMP_Text carouselTitleText;
    TMP_Text carouselStationText;
    TMP_Text carouselDescText;
    TMP_Text carouselPageText;
    Image carouselAccentBar;
    readonly List<Image> carouselDots = new List<Image>();

    Slider menuMasterSlider, menuMusicSlider, menuSfxSlider;
    TMP_Text menuMasterVal, menuMusicVal, menuSfxVal;
    TMP_Text logoutConfirmBody;
    GameObject cachedCloudBar;
    TMP_FontAsset menuFont;

    Sprite sprMenuPanel, sprMenuBtnPrimary, sprMenuBtnSecondary, sprMenuBtnDanger, sprMenuBtnGuest;
    Sprite sprMenuInput, sprMenuScrollTrack, sprMenuScrollHandle, sprMenuLogo, sprArrowLeft, sprArrowRight;

    void BuildRevampedMainMenu()
    {
        if (mainMenuRevamped || frontEndRoot == null) return;

        // grab existing credits text asset before hiding legacy panels
        TextAsset existingCredits = null;
        string fallbackCredits = "";
        if (creditsPanel != null)
        {
            var ct = creditsPanel.GetComponentInChildren<CreditsText>(true);
            if (ct != null && ct.source != null) existingCredits = ct.source;
            var tmp = creditsPanel.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) fallbackCredits = tmp.text;
        }

        // hide legacy home panels while keeping the shared front end canvas root
        if (homeBackground != null) homeBackground.SetActive(false);
        if (homePanel != null) homePanel.SetActive(false);
        if (loginPanel != null) loginPanel.SetActive(false);
        if (signupPanel != null) signupPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);

        // ensure front end canvas scales cleanly on 16 by 9 desktop and 667x375 mobile landscape
        var scaler = frontEndRoot.GetComponentInParent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        menuFont = UIFont.Font;
        if (menuFont == null) menuFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
        if (menuFont == null) menuFont = Resources.Load<TMP_FontAsset>("PixelSkin/PixelifySans SDF");

        sprMenuPanel = Resources.Load<Sprite>("MainMenu/menu_panel_frame");
        sprMenuBtnPrimary = Resources.Load<Sprite>("MainMenu/menu_btn_primary");
        sprMenuBtnSecondary = Resources.Load<Sprite>("MainMenu/menu_btn_secondary");
        sprMenuBtnDanger = Resources.Load<Sprite>("MainMenu/menu_btn_danger");
        sprMenuBtnGuest = Resources.Load<Sprite>("MainMenu/menu_btn_guest");
        sprMenuInput = Resources.Load<Sprite>("MainMenu/menu_input_bg");
        sprMenuScrollTrack = Resources.Load<Sprite>("MainMenu/menu_scroll_track");
        sprMenuScrollHandle = Resources.Load<Sprite>("MainMenu/menu_scroll_handle");
        sprMenuLogo = Resources.Load<Sprite>("MainMenu/menu_logo");
        sprArrowLeft = Resources.Load<Sprite>("MainMenu/menu_arrow_left");
        sprArrowRight = Resources.Load<Sprite>("MainMenu/menu_arrow_right");

        var rootRt = CreateMenuRect("RevampedMainMenu", frontEndRoot.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        revampedRoot = rootRt.gameObject;

        BuildLayeredBackground(rootRt);
        BuildScrim(rootRt);
        BuildRightWindowHost(rootRt, existingCredits, fallbackCredits);
        BuildLeftRail(rootRt);
        BuildTopRightGuestButton(rootRt);

        homeBackground = cloudLayerObj;
        mainMenuRevamped = true;
    }

    void BuildLayeredBackground(RectTransform parent)
    {
        // layer 1 back gentle drifting clouds with mirror wrap so there is zero seam
        var cloudRt = CreateMenuRect("CloudBackground", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        cloudLayerObj = cloudRt.gameObject;
        cloudRawImage = cloudRt.gameObject.AddComponent<RawImage>();
        cloudRawImage.raycastTarget = false;
        var cloudTex = Resources.Load<Texture2D>("MainMenu/cloudBGMain");
        if (cloudTex != null)
        {
            cloudTex.wrapMode = TextureWrapMode.Mirror;
            cloudTex.filterMode = FilterMode.Point;
            cloudRawImage.texture = cloudTex;
            cloudRawImage.color = Color.white;
        }
        else
        {
            cloudRawImage.color = new Color32(102, 174, 232, 255);
        }
        cloudRawImage.uvRect = new Rect(0f, 0f, 1f, 1f);

        // layer 2 front nyp building shown 100 percent on 16 by 9 and prioritizing top right text on other ratios
        buildingHolderRect = CreateMenuRect("BuildingHolder", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        buildingLayerObj = buildingHolderRect.gameObject;
        var bldgRt = CreateMenuRect("BuildingForeground", buildingHolderRect, Vector2.zero, Vector2.one, new Vector2(0.65f, 0.85f), Vector2.zero);
        var bldgImg = bldgRt.gameObject.AddComponent<Image>();
        bldgImg.raycastTarget = false;
        var bldgSpr = Resources.Load<Sprite>("MainMenu/buildingBGMain");
        if (bldgSpr != null)
        {
            bldgImg.sprite = bldgSpr;
            bldgImg.color = Color.white;
            var arf = bldgRt.gameObject.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            arf.aspectRatio = bldgSpr.rect.width / Mathf.Max(1f, bldgSpr.rect.height);
        }
        else
        {
            bldgImg.color = Color.clear;
        }
    }

    void BuildScrim(RectTransform parent)
    {
        var scrimRt = CreateMenuRect("WindowScrim", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        scrimObj = scrimRt.gameObject;
        var img = scrimRt.gameObject.AddComponent<Image>();
        img.color = new Color32(11, 15, 28, 128);
        var btn = scrimRt.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            if (inGamePopup && signupRequired) return;
            if (activeWindow != MenuWindow.None && !menuAnimating) CloseRightWindow();
        });
        scrimGroup = scrimRt.gameObject.AddComponent<CanvasGroup>();
        scrimGroup.alpha = 0f;
        scrimGroup.blocksRaycasts = false;
        scrimObj.SetActive(false);
    }

    void BuildLeftRail(RectTransform parent)
    {
        // floating vertical rail mask anchored at center so it expands left and right without stretching contents
        railRect = CreateMenuRect("LeftRail", parent, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero);
        railRect.sizeDelta = new Vector2(RailWidth, 0f);
        railRect.anchoredPosition = new Vector2(RailCenterRestX, 0f);
        railRect.gameObject.AddComponent<RectMask2D>();

        // vertical center line used during the startup reveal animation
        railRevealLine = CreateMenuRect("RailRevealLine", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(RailCenterRestX, 0f));
        railRevealLine.sizeDelta = new Vector2(4f, 0f);
        var lineImg = railRevealLine.gameObject.AddComponent<Image>();
        lineImg.color = MenuAmber;
        lineImg.raycastTarget = false;
        railRevealLine.gameObject.SetActive(false);

        // inner full width container stays unstretched while railRect expands outward
        var railInner = CreateMenuRect("RailInner", railRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero);
        railInner.sizeDelta = new Vector2(RailWidth, 0f);

        var railBg = railInner.gameObject.AddComponent<Image>();
        railBg.color = MenuRailGlass;

        // crisp thin vertical borders on left and right edges of the floating rail
        var leftEdge = CreateMenuRect("LeftEdge", railInner, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero);
        leftEdge.sizeDelta = new Vector2(3f, 0f);
        var leftEdgeImg = leftEdge.gameObject.AddComponent<Image>();
        leftEdgeImg.color = MenuRailEdge;
        leftEdgeImg.raycastTarget = false;

        var rightEdge = CreateMenuRect("RightEdge", railInner, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero);
        rightEdge.sizeDelta = new Vector2(3f, 0f);
        var rightEdgeImg = rightEdge.gameObject.AddComponent<Image>();
        rightEdgeImg.color = MenuRailEdge;
        rightEdgeImg.raycastTarget = false;

        // bespoke aseprite logo centered comfortably in the upper section of the left rail
        var logoArea = CreateMenuRect("LogoArea", railInner, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero);
        PlaceStretch(logoArea, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -330f), new Vector2(-24f, -46f));

        if (sprMenuLogo != null)
        {
            var logoRt = CreateMenuRect("MenuLogo", logoArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f));
            logoRt.sizeDelta = new Vector2(416f, 176f);
            var logoImg = logoRt.gameObject.AddComponent<Image>();
            logoImg.sprite = sprMenuLogo;
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;
        }
        else
        {
            var fallbackTitle = CreateMenuText("FallbackTitle", logoArea, "NYP\nOPEN HOUSE", 46f, MenuAmber, TextAlignmentOptions.Center, true);
            PlaceStretch(fallbackTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -170f), Vector2.zero);
        }

        railPlayerText = CreateMenuText("PlayerBadge", logoArea, "", 25f, MenuEmerald, TextAlignmentOptions.Center, true);
        PlaceStretch(railPlayerText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 44f));
        welcomeText = railPlayerText;

        // logged out main rail buttons
        var outGroup = CreateMenuRect("RailLoggedOut", railInner, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -52f));
        outGroup.sizeDelta = new Vector2(-60f, 450f);
        railLoggedOutGroup = outGroup.gameObject;
        loggedOutButtons = railLoggedOutGroup;

        var outLayout = outGroup.gameObject.AddComponent<VerticalLayoutGroup>();
        outLayout.spacing = 18f;
        outLayout.childAlignment = TextAnchor.UpperCenter;
        outLayout.childControlWidth = true;
        outLayout.childControlHeight = false;
        outLayout.childForceExpandWidth = true;
        outLayout.childForceExpandHeight = false;

        BuildRailButton(outGroup, "LOG IN", "MainMenu/Icons/icon_login", MenuWindow.Login, false, () => ToggleOrOpenWindow(MenuWindow.Login), 92f);
        BuildRailButton(outGroup, "SIGN UP", "MainMenu/Icons/icon_signup", MenuWindow.Signup, false, () => ToggleOrOpenWindow(MenuWindow.Signup), 92f);
        BuildRailButton(outGroup, "MINIGAMES", "MainMenu/Icons/icon_minigames", MenuWindow.Minigames, false, () => ToggleOrOpenWindow(MenuWindow.Minigames), 92f);
        BuildRailButton(outGroup, "SETTINGS", "MainMenu/Icons/icon_settings", MenuWindow.Settings, false, () => ToggleOrOpenWindow(MenuWindow.Settings), 92f);

        // logged in main rail buttons
        var inGroup = CreateMenuRect("RailLoggedIn", railInner, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -52f));
        inGroup.sizeDelta = new Vector2(-60f, 450f);
        railLoggedInGroup = inGroup.gameObject;
        loggedInButtons = railLoggedInGroup;

        var inLayout = inGroup.gameObject.AddComponent<VerticalLayoutGroup>();
        inLayout.spacing = 18f;
        inLayout.childAlignment = TextAnchor.UpperCenter;
        inLayout.childControlWidth = true;
        inLayout.childControlHeight = false;
        inLayout.childForceExpandWidth = true;
        inLayout.childForceExpandHeight = false;

        BuildRailButton(inGroup, "PLAY", "MainMenu/Icons/icon_play", MenuWindow.None, true, () => { if (Time.unscaledTime >= skipBlockInputUntil) Play(); }, 98f);
        BuildRailButton(inGroup, "MINIGAMES", "MainMenu/Icons/icon_minigames", MenuWindow.Minigames, false, () => ToggleOrOpenWindow(MenuWindow.Minigames), 90f);
        BuildRailButton(inGroup, "SETTINGS", "MainMenu/Icons/icon_settings", MenuWindow.Settings, false, () => ToggleOrOpenWindow(MenuWindow.Settings), 90f);
        BuildRailButton(inGroup, "LOG OUT", "MainMenu/Icons/icon_logout", MenuWindow.LogoutConfirm, false, () => ToggleOrOpenWindow(MenuWindow.LogoutConfirm), 90f);

        // compact credits footer button matching main rail button width so icons line up cleanly
        var footer = CreateMenuRect("RailFooter", railInner, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero);
        PlaceStretch(footer, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(30f, 28f), new Vector2(-30f, 102f));
        var footerLayout = footer.gameObject.AddComponent<VerticalLayoutGroup>();
        footerLayout.childAlignment = TextAnchor.MiddleCenter;
        footerLayout.childControlWidth = true;
        footerLayout.childControlHeight = true;
        footerLayout.childForceExpandWidth = true;
        footerLayout.childForceExpandHeight = true;
        BuildRailButton(footer, "CREDITS", "MainMenu/Icons/icon_credits", MenuWindow.Credits, false, () => ToggleOrOpenWindow(MenuWindow.Credits), 72f);
    }

    Button BuildRailButton(RectTransform parent, string label, string iconPath, MenuWindow targetTab, bool primary, UnityEngine.Events.UnityAction onClick, float height)
    {
        var btnRt = CreateMenuRect("Btn_" + label.Replace(" ", ""), parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        btnRt.sizeDelta = new Vector2(0f, height);
        AddLayoutHeight(btnRt.gameObject, height);

        var bg = btnRt.gameObject.AddComponent<Image>();
        var spr = primary ? sprMenuBtnPrimary : sprMenuBtnSecondary;
        ApplySlicedOrColor(bg, spr, primary ? MenuAmber : MenuNavyCard);

        // fixed column alignment so every icon and every label lines up cleanly top to bottom
        float iconSize = height <= 74f ? 40f : 48f;
        var iconRt = CreateMenuRect("Icon", btnRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(96f, 0f));
        iconRt.sizeDelta = new Vector2(iconSize, iconSize);
        var iconImg = iconRt.gameObject.AddComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        var iconSpr = Resources.Load<Sprite>(iconPath);
        if (iconSpr != null) iconImg.sprite = iconSpr;
        else iconImg.color = Color.clear;

        var txt = CreateMenuText("Label", btnRt, label, primary ? 34f : (height <= 74f ? 26f : 30f), primary ? MenuNavyDeep : MenuCream, TextAlignmentOptions.MidlineLeft, true);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        PlaceStretch(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(146f, 0f), new Vector2(-24f, 0f));

        var btn = btnRt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = primary ? new Color32(255, 240, 180, 255) : new Color32(214, 228, 255, 255);
        cb.pressedColor = primary ? new Color32(215, 165, 55, 255) : new Color32(168, 186, 224, 255);
        cb.selectedColor = Color.white;
        btn.colors = cb;
        btn.onClick.AddListener(onClick);
        AttachMenuHoverSfx(btnRt.gameObject);

        if (targetTab != MenuWindow.None && !railButtonBgs.ContainsKey(targetTab))
            railButtonBgs[targetTab] = bg;

        return btn;
    }

    void BuildTopRightGuestButton(RectTransform parent)
    {
        guestBtnRect = CreateMenuRect("Btn_PlayAsGuest", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -30f));
        guestBtnRect.sizeDelta = new Vector2(360f, 82f);
        guestBtnObj = guestBtnRect.gameObject;
        guestBtnGroup = guestBtnObj.AddComponent<CanvasGroup>();

        var bg = guestBtnObj.AddComponent<Image>();
        ApplySlicedOrColor(bg, sprMenuBtnGuest != null ? sprMenuBtnGuest : sprMenuBtnPrimary, MenuAmber);

        // centered icon plus label row for clean alignment
        var row = CreateMenuRect("Row", guestBtnRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        PlaceStretch(row, Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f));
        var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 14f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var iconRt = CreateMenuRect("Icon", row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        iconRt.sizeDelta = new Vector2(44f, 44f);
        var iconLe = iconRt.gameObject.AddComponent<LayoutElement>();
        iconLe.preferredWidth = 44f;
        iconLe.preferredHeight = 44f;
        iconLe.minWidth = 44f;
        iconLe.minHeight = 44f;
        var iconImg = iconRt.gameObject.AddComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        var spr = Resources.Load<Sprite>("MainMenu/Icons/icon_guest");
        if (spr != null) iconImg.sprite = spr;
        else iconImg.color = Color.clear;

        var lbl = CreateMenuText("Label", row, "PLAY AS GUEST", 26f, MenuNavyDeep, TextAlignmentOptions.MidlineLeft, true);
        lbl.textWrappingMode = TextWrappingModes.NoWrap;
        var fitter = lbl.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var btn = guestBtnObj.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(PlayAsGuest);
        AttachMenuHoverSfx(guestBtnObj);

        guestBtnObj.SetActive(BuildFlavor.AllowGuest);
    }

    void BuildRightWindowHost(RectTransform parent, TextAsset existingCredits, string fallbackCredits)
    {
        // safe area to the right of the docked left rail so content fitted windows never overlap the rail
        windowSafeArea = CreateMenuRect("RightWindowSafeArea", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        PlaceStretch(windowSafeArea, Vector2.zero, Vector2.one, new Vector2(RailDockedX + RailWidth + 32f, 36f), new Vector2(-36f, -36f));

        // centered window card resized per tab to fit its actual content cleanly
        windowHostRect = CreateMenuRect("RightWindowHost", windowSafeArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        windowHostRect.sizeDelta = new Vector2(680f, 640f);

        windowHostGroup = windowHostRect.gameObject.AddComponent<CanvasGroup>();
        windowHostGroup.alpha = 0f;

        var cardBg = windowHostRect.gameObject.AddComponent<Image>();
        ApplySlicedOrColor(cardBg, sprMenuPanel, MenuNavyCard);

        // header bar with title on left and properly inset back button on top right
        var header = CreateMenuRect("Header", windowHostRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero);
        PlaceStretch(header, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -104f), new Vector2(-36f, -20f));

        windowHeaderTitle = CreateMenuText("Title", header, "MENU", 36f, MenuAmber, TextAlignmentOptions.MidlineLeft, true);
        PlaceStretch(windowHeaderTitle.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-180f, 0f));

        var closeRt = CreateMenuRect("Btn_BackClose", header, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-6f, 0f));
        closeRt.sizeDelta = new Vector2(158f, 58f);
        var closeBg = closeRt.gameObject.AddComponent<Image>();
        ApplySlicedOrColor(closeBg, sprMenuBtnSecondary, MenuNavySlot);
        windowCloseBtn = closeRt.gameObject.AddComponent<Button>();
        windowCloseBtn.targetGraphic = closeBg;
        windowCloseBtn.onClick.AddListener(() =>
        {
            if (inGamePopup) SkipSignup();
            else CloseRightWindow();
        });
        AttachMenuHoverSfx(closeRt.gameObject);
        var closeLbl = CreateMenuText("Label", closeRt, "X  BACK", 24f, MenuCream, TextAlignmentOptions.Center, true);
        PlaceStretch(closeLbl.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var headerLine = CreateMenuRect("HeaderDivider", windowHostRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero);
        PlaceStretch(headerLine, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -112f), new Vector2(-36f, -109f));
        var hlImg = headerLine.gameObject.AddComponent<Image>();
        hlImg.color = MenuBorder;
        hlImg.raycastTarget = false;

        var bodyArea = CreateMenuRect("BodyArea", windowHostRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        PlaceStretch(bodyArea, Vector2.zero, Vector2.one, new Vector2(36f, 30f), new Vector2(-36f, -126f));

        windowBodies[MenuWindow.Login] = BuildLoginBody(bodyArea);
        windowBodies[MenuWindow.Signup] = BuildSignupBody(bodyArea);
        windowBodies[MenuWindow.Minigames] = BuildMinigamesCarouselBody(bodyArea);
        windowBodies[MenuWindow.Settings] = BuildSettingsBody(bodyArea);
        windowBodies[MenuWindow.Credits] = BuildCreditsBody(bodyArea, existingCredits, fallbackCredits);
        windowBodies[MenuWindow.LogoutConfirm] = BuildLogoutConfirmBody(bodyArea);

        foreach (var kv in windowBodies) kv.Value.SetActive(false);
        windowHostRect.gameObject.SetActive(false);
    }

    GameObject BuildLoginBody(RectTransform parent)
    {
        var root = CreateMenuRect("LoginBody", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        var vlg = root.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 12f;
        vlg.padding = new RectOffset(4, 4, 4, 4);
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var intro = CreateMenuText("Intro", root, "Sign in to load your saved campus progress.", 22f, MenuMuted, TextAlignmentOptions.MidlineLeft, false);
        AddLayoutHeight(intro.gameObject, 38f);

        CreateFieldLabel(root, "Email");
        loginEmail = CreateMenuInput(root, "LoginEmail", "you@example.com", false, false);

        CreateFieldLabel(root, "Password");
        loginPassword = CreateMenuInput(root, "LoginPassword", "Your password", true, false);

        loginError = CreateMenuText("LoginError", root, "", 22f, MenuRed, TextAlignmentOptions.MidlineLeft, true);
        AddLayoutHeight(loginError.gameObject, 34f);

        BuildWindowActionButton(root, "LOG IN", sprMenuBtnPrimary, MenuAmber, MenuNavyDeep, SubmitLogin, 72f);
        var altBtn = BuildWindowActionButton(root, "NEW HERE? SIGN UP", sprMenuBtnSecondary, MenuNavySlot, MenuCream, () =>
        {
            if (inGamePopup) ShowSignup();
            else OpenRightWindow(MenuWindow.Signup);
        }, 62f);
        loginAltLabel = altBtn.GetComponentInChildren<TMP_Text>(true);

        return root.gameObject;
    }

    GameObject BuildSignupBody(RectTransform parent)
    {
        var scrollRoot = BuildVerticalScrollBody("SignupBody", parent, out var content, includeScrollbar: true);

        signupReason = CreateMenuText("Reason", content, "Make a free account to save your progress and get your e-certificate.", 21f, MenuMuted, TextAlignmentOptions.MidlineLeft, false);
        AddLayoutHeight(signupReason.gameObject, 46f);

        CreateFieldLabel(content, "Full name *");
        signupName = CreateMenuInput(content, "SignupName", "Your name", false, false);

        CreateFieldLabel(content, "Email *");
        signupEmail = CreateMenuInput(content, "SignupEmail", "you@example.com", false, false);

        CreateFieldLabel(content, "Phone number (optional)");
        signupPhone = CreateMenuInput(content, "SignupPhone", "e.g. 9123 4567", false, true);

        CreateFieldLabel(content, "Password * (at least " + AccountManager.MinPasswordLength + " chars)");
        signupPassword = CreateMenuInput(content, "SignupPassword", "Make a password", true, false);

        var note = CreateMenuText("Disclaimer", content, "DISCLAIMER: your name, email and phone number are collected only for this NYP Open House game.", 19f, MenuAmber, TextAlignmentOptions.MidlineLeft, false);
        AddLayoutHeight(note.gameObject, 48f);

        signupError = CreateMenuText("SignupError", content, "", 22f, MenuRed, TextAlignmentOptions.MidlineLeft, true);
        AddLayoutHeight(signupError.gameObject, 34f);

        BuildWindowActionButton(content, "CREATE ACCOUNT", sprMenuBtnPrimary, MenuAmber, MenuNavyDeep, SubmitSignup, 72f);
        BuildWindowActionButton(content, "HAVE AN ACCOUNT? LOG IN", sprMenuBtnSecondary, MenuNavySlot, MenuCream, () => OpenRightWindow(MenuWindow.Login), 62f);

        signupTitle = windowHeaderTitle;
        return scrollRoot;
    }

    GameObject BuildMinigamesCarouselBody(RectTransform parent)
    {
        var root = CreateMenuRect("MinigamesBody", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);

        var note = CreateMenuText("QuickPlayNote", root, "Quick Play lets you try any minigame right away without saving story progress.", 21f, MenuMuted, TextAlignmentOptions.Center, false);
        PlaceStretch(note.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -34f), Vector2.zero);

        // screenshot preview frame flanked by crisp left and right arrow buttons
        var stageRow = CreateMenuRect("PreviewStage", root, new Vector2(0f, 0.36f), new Vector2(1f, 0.92f), new Vector2(0.5f, 0.5f), Vector2.zero);
        PlaceStretch(stageRow, new Vector2(0f, 0.36f), new Vector2(1f, 0.92f), Vector2.zero, Vector2.zero);

        // left previous arrow
        BuildCarouselArrow(stageRow, "Btn_PrevGame", true, () => StepCarousel(-1));
        // right next arrow
        BuildCarouselArrow(stageRow, "Btn_NextGame", false, () => StepCarousel(1));

        // framed edge to edge gameplay screenshot with zero empty bars
        var frameRt = CreateMenuRect("ScreenshotFrame", stageRow, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        PlaceStretch(frameRt, Vector2.zero, Vector2.one, new Vector2(104f, 6f), new Vector2(-104f, -6f));
        var frameBg = frameRt.gameObject.AddComponent<Image>();
        ApplySlicedOrColor(frameBg, sprMenuInput, MenuNavySlot);

        var previewMask = CreateMenuRect("PreviewMask", frameRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        PlaceStretch(previewMask, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -12f));
        previewMask.gameObject.AddComponent<RectMask2D>();

        var previewRt = CreateMenuRect("PreviewImage", previewMask, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        carouselPreviewImg = previewRt.gameObject.AddComponent<Image>();
        carouselPreviewImg.raycastTarget = false;
        carouselPreviewFitter = previewRt.gameObject.AddComponent<AspectRatioFitter>();
        carouselPreviewFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        carouselPreviewFitter.aspectRatio = 16f / 9f;

        carouselAccentBar = CreateMenuRect("AccentStrip", frameRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero).gameObject.AddComponent<Image>();
        PlaceStretch(carouselAccentBar.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(8f, -12f), new Vector2(-8f, -6f));
        carouselAccentBar.raycastTarget = false;

        // info block below screenshot
        var infoArea = CreateMenuRect("InfoArea", root, new Vector2(0f, 0f), new Vector2(1f, 0.35f), new Vector2(0.5f, 0.5f), Vector2.zero);
        PlaceStretch(infoArea, new Vector2(0f, 0f), new Vector2(1f, 0.35f), new Vector2(12f, 4f), new Vector2(-12f, -4f));

        carouselTitleText = CreateMenuText("GameTitle", infoArea, "", 34f, MenuAmber, TextAlignmentOptions.TopLeft, true);
        PlaceStretch(carouselTitleText.rectTransform, new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, -44f), Vector2.zero);

        carouselStationText = CreateMenuText("Station", infoArea, "", 20f, MenuCream, TextAlignmentOptions.TopLeft, false);
        PlaceStretch(carouselStationText.rectTransform, new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, -76f), new Vector2(0f, -46f));

        carouselDescText = CreateMenuText("Desc", infoArea, "", 22f, MenuMuted, TextAlignmentOptions.TopLeft, false);
        PlaceStretch(carouselDescText.rectTransform, new Vector2(0f, 0f), new Vector2(0.66f, 1f), new Vector2(0f, 40f), new Vector2(0f, -84f));

        // prominent play button on bottom right of info block
        var playRt = CreateMenuRect("Btn_PlaySelected", infoArea, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 12f));
        playRt.sizeDelta = new Vector2(276f, 84f);
        var playBg = playRt.gameObject.AddComponent<Image>();
        ApplySlicedOrColor(playBg, sprMenuBtnPrimary, MenuAmber);
        var playBtn = playRt.gameObject.AddComponent<Button>();
        playBtn.targetGraphic = playBg;
        playBtn.onClick.AddListener(() =>
        {
            if (OHPopup.IsOpen || menuAnimating || ScreenFader.IsTransitioning) return;
            var g = QuickPlayGames[carouselIndex];
            // warn player that quick play runs as guest and does not save account progress
            OHPopup.Ask(
                "ARE YOU SURE?",
                "Play " + g.title + " in Quick Play mode?\n\nYou will play as a Guest and progress here will not count toward your account.",
                "Play now",
                "Cancel",
                () => LaunchQuickPlayMinigame(g.sceneName, g.title),
                null);
        });
        AttachMenuHoverSfx(playRt.gameObject);
        var playLbl = CreateMenuText("Label", playRt, "PLAY NOW", 28f, MenuNavyDeep, TextAlignmentOptions.Center, true);
        PlaceStretch(playLbl.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // page indicator dots and counter centered at bottom
        var dotsRow = CreateMenuRect("DotsRow", infoArea, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f));
        dotsRow.sizeDelta = new Vector2(240f, 28f);
        var dotsLayout = dotsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        dotsLayout.spacing = 14f;
        dotsLayout.childAlignment = TextAnchor.MiddleCenter;
        dotsLayout.childControlWidth = false;
        dotsLayout.childControlHeight = false;
        dotsLayout.childForceExpandWidth = false;
        dotsLayout.childForceExpandHeight = false;

        carouselDots.Clear();
        for (int i = 0; i < QuickPlayGames.Length; i++)
        {
            int idx = i;
            var dotRt = CreateMenuRect("Dot_" + i, dotsRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
            dotRt.sizeDelta = new Vector2(16f, 16f);
            var dotImg = dotRt.gameObject.AddComponent<Image>();
            dotImg.color = MenuBorder;
            var dotBtn = dotRt.gameObject.AddComponent<Button>();
            dotBtn.targetGraphic = dotImg;
            dotBtn.onClick.AddListener(() => { carouselIndex = idx; RefreshCarousel(); });
            carouselDots.Add(dotImg);
        }

        carouselPageText = CreateMenuText("PageNum", infoArea, "1 / 4", 20f, MenuMuted, TextAlignmentOptions.BottomRight, true);
        PlaceStretch(carouselPageText.rectTransform, new Vector2(0.7f, 0f), new Vector2(1f, 0f), new Vector2(0f, 4f), new Vector2(0f, 32f));

        RefreshCarousel();
        return root.gameObject;
    }

    void BuildCarouselArrow(RectTransform parent, string name, bool isLeft, UnityEngine.Events.UnityAction onClick)
    {
        var rt = CreateMenuRect(name, parent, isLeft ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f), isLeft ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f), isLeft ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f), Vector2.zero);
        rt.sizeDelta = new Vector2(84f, 120f);
        var bg = rt.gameObject.AddComponent<Image>();
        ApplySlicedOrColor(bg, sprMenuBtnSecondary, MenuNavySlot);

        var iconRt = CreateMenuRect("Arrow", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        iconRt.sizeDelta = new Vector2(48f, 48f);
        var iconImg = iconRt.gameObject.AddComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        var spr = isLeft ? sprArrowLeft : sprArrowRight;
        if (spr != null) iconImg.sprite = spr;
        else
        {
            iconImg.color = Color.clear;
            var fallback = CreateMenuText("Glyph", rt, isLeft ? "<" : ">", 36f, MenuAmber, TextAlignmentOptions.Center, true);
            PlaceStretch(fallback.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(onClick);
        AttachMenuHoverSfx(rt.gameObject);
    }

    void StepCarousel(int delta)
    {
        carouselIndex = (carouselIndex + delta + QuickPlayGames.Length) % QuickPlayGames.Length;
        PlayMenuSlideSfx(delta > 0 ? 1.08f : 0.94f);
        RefreshCarousel();
    }

    void RefreshCarousel()
    {
        if (QuickPlayGames.Length == 0) return;
        var g = QuickPlayGames[carouselIndex];
        if (carouselTitleText != null) { carouselTitleText.text = g.title; carouselTitleText.color = g.accent; }
        if (carouselStationText != null) carouselStationText.text = g.station;
        if (carouselDescText != null) carouselDescText.text = g.description;
        if (carouselAccentBar != null) carouselAccentBar.color = g.accent;
        if (carouselPageText != null) carouselPageText.text = (carouselIndex + 1) + " / " + QuickPlayGames.Length;

        if (carouselPreviewImg != null)
        {
            var sp = Resources.Load<Sprite>(g.previewPath);
            carouselPreviewImg.sprite = sp;
            carouselPreviewImg.color = sp != null ? Color.white : new Color32(24, 32, 56, 255);
            if (sp != null && carouselPreviewFitter != null)
                carouselPreviewFitter.aspectRatio = sp.rect.width / Mathf.Max(1f, sp.rect.height);
        }

        for (int i = 0; i < carouselDots.Count; i++)
            if (carouselDots[i] != null) carouselDots[i].color = i == carouselIndex ? MenuAmber : MenuBorder;
    }

    GameObject BuildSettingsBody(RectTransform parent)
    {
        // direct vertical layout without scroll rect so sliders always drag smoothly
        var root = CreateMenuRect("SettingsBody", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        var vlg = root.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 18f;
        vlg.padding = new RectOffset(4, 4, 8, 8);
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var intro = CreateMenuText("SettingsNote", root, "Adjust audio levels below.", 22f, MenuMuted, TextAlignmentOptions.MidlineLeft, false);
        AddLayoutHeight(intro.gameObject, 38f);

        (menuMasterSlider, menuMasterVal) = BuildMenuVolumeRow(root, "ALL", AudioMixerRouter.MasterVolume, v =>
        {
            AudioMixerRouter.SetMasterVolume(v);
            if (menuMasterVal != null) menuMasterVal.text = Mathf.RoundToInt(v * 100f) + "%";
        });

        (menuMusicSlider, menuMusicVal) = BuildMenuVolumeRow(root, "MUSIC", AudioMixerRouter.MusicVolume, v =>
        {
            AudioMixerRouter.SetMusicVolume(v);
            if (menuMusicVal != null) menuMusicVal.text = Mathf.RoundToInt(v * 100f) + "%";
        });

        (menuSfxSlider, menuSfxVal) = BuildMenuVolumeRow(root, "SFX", AudioMixerRouter.SfxVolume, v =>
        {
            AudioMixerRouter.SetSfxVolume(v);
            if (menuSfxVal != null) menuSfxVal.text = Mathf.RoundToInt(v * 100f) + "%";
        });

        BuildWindowActionButton(root, "TEST SFX", sprMenuBtnSecondary, MenuNavySlot, MenuCream, () => GameAudio.PlayClick(), 64f);

        return root.gameObject;
    }

    GameObject BuildCreditsBody(RectTransform parent, TextAsset existingCredits, string fallbackCredits)
    {
        var scrollRoot = BuildVerticalScrollBody("CreditsBody", parent, out var content, includeScrollbar: true);

        var textRt = CreateMenuRect("CreditsText", content, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero);
        var ct = textRt.gameObject.AddComponent<TextMeshProUGUI>();
        if (menuFont != null) ct.font = menuFont;
        ct.fontSize = 26f;
        ct.color = MenuCream;
        ct.alignment = TextAlignmentOptions.Top;
        ct.textWrappingMode = TextWrappingModes.Normal;
        ct.lineSpacing = 8f;
        ct.raycastTarget = true;

        var cred = textRt.gameObject.AddComponent<CreditsText>();
        cred.source = existingCredits;
        ct.text = existingCredits != null ? existingCredits.text : fallbackCredits;

        var csf = textRt.gameObject.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        return scrollRoot;
    }

    GameObject BuildLogoutConfirmBody(RectTransform parent)
    {
        var root = CreateMenuRect("LogoutConfirmBody", parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);

        logoutConfirmBody = CreateMenuText("Body", root, "Are you sure you want to log out?\n\nYour progress is saved to your account.", 25f, MenuCream, TextAlignmentOptions.Center, false);
        PlaceStretch(logoutConfirmBody.rectTransform, new Vector2(0f, 0.36f), new Vector2(1f, 0.96f), new Vector2(12f, 0f), new Vector2(-12f, 0f));

        var btnRow = CreateMenuRect("ButtonRow", root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero);
        PlaceStretch(btnRow, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(8f, 8f), new Vector2(-8f, 84f));
        var rowLayout = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 20f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = true;

        BuildWindowActionButton(btnRow, "CANCEL", sprMenuBtnSecondary, MenuNavySlot, MenuCream, CloseRightWindow, 72f);
        BuildWindowActionButton(btnRow, "LOG OUT", sprMenuBtnDanger, MenuRed, MenuCream, () =>
        {
            void DoLogOut()
            {
                AccountManager.LogOut();
                SetWindowImmediate(MenuWindow.None);
                RefreshRailAuthState();
            }
            // play a smooth screen transition when logging out
            if (ScreenFader.Instance != null) ScreenFader.Instance.Cover(DoLogOut);
            else DoLogOut();
        }, 72f);

        return root.gameObject;
    }

    GameObject BuildVerticalScrollBody(string name, RectTransform parent, out RectTransform content, bool includeScrollbar)
    {
        var root = CreateMenuRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        float rightPad = includeScrollbar ? -34f : 0f;

        var view = CreateMenuRect("Viewport", root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        PlaceStretch(view, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(rightPad, 0f));
        view.gameObject.AddComponent<RectMask2D>();
        view.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);

        content = CreateMenuRect("Content", view, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero);

        var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(4, 8, 4, 16);
        vlg.spacing = 12f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var csf = content.gameObject.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var sr = view.gameObject.AddComponent<ScrollRect>();
        sr.viewport = view;
        sr.content = content;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 45f;

        if (includeScrollbar)
        {
            var sbRt = CreateMenuRect("Scrollbar", root, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero);
            PlaceStretch(sbRt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-24f, 4f), new Vector2(0f, -4f));
            var trackImg = sbRt.gameObject.AddComponent<Image>();
            ApplySlicedOrColor(trackImg, sprMenuScrollTrack, MenuNavySlot);

            var slideArea = CreateMenuRect("Sliding Area", sbRt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
            PlaceStretch(slideArea, Vector2.zero, Vector2.one, new Vector2(3f, 4f), new Vector2(-3f, -4f));

            var handleRt = CreateMenuRect("Handle", slideArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
            var handleImg = handleRt.gameObject.AddComponent<Image>();
            ApplySlicedOrColor(handleImg, sprMenuScrollHandle, MenuAmber);

            var sb = sbRt.gameObject.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handleRt;
            sb.targetGraphic = handleImg;

            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        }

        return root.gameObject;
    }

    void CreateFieldLabel(RectTransform parent, string text)
    {
        var lbl = CreateMenuText("Lbl_" + text, parent, text, 22f, MenuCream, TextAlignmentOptions.BottomLeft, true);
        AddLayoutHeight(lbl.gameObject, 28f);
    }

    TMP_InputField CreateMenuInput(RectTransform parent, string name, string placeholderText, bool isPassword, bool isPhone)
    {
        var box = CreateMenuRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        AddLayoutHeight(box.gameObject, 64f);

        var bg = box.gameObject.AddComponent<Image>();
        ApplySlicedOrColor(bg, sprMenuInput, MenuNavySlot);

        var textArea = CreateMenuRect("TextArea", box, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero);
        PlaceStretch(textArea, Vector2.zero, Vector2.one, new Vector2(18f, 8f), new Vector2(-18f, -8f));
        textArea.gameObject.AddComponent<RectMask2D>();

        var ph = CreateMenuText("Placeholder", textArea, placeholderText, 24f, new Color32(130, 144, 182, 200), TextAlignmentOptions.MidlineLeft, false);
        ph.textWrappingMode = TextWrappingModes.NoWrap;
        PlaceStretch(ph.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var txt = CreateMenuText("Text", textArea, "", 24f, MenuCream, TextAlignmentOptions.MidlineLeft, false);
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        PlaceStretch(txt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var field = box.gameObject.AddComponent<TMP_InputField>();
        field.textViewport = textArea;
        field.textComponent = txt;
        field.placeholder = ph;
        field.targetGraphic = bg;
        field.caretColor = MenuAmber;
        field.selectionColor = new Color32(245, 192, 74, 85);
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.characterLimit = isPhone ? 20 : 80;

        if (isPassword)
        {
            field.contentType = TMP_InputField.ContentType.Password;
            field.inputType = TMP_InputField.InputType.Password;
            field.asteriskChar = '*';
        }
        else if (isPhone)
        {
            field.contentType = TMP_InputField.ContentType.Standard;
            field.inputType = TMP_InputField.InputType.Standard;
            field.keyboardType = TouchScreenKeyboardType.PhonePad;
            field.onValidateInput = (text, index, c) => char.IsDigit(c) || c == '+' || c == ' ' ? c : '\0';
        }
        else
        {
            field.contentType = TMP_InputField.ContentType.Standard;
            field.keyboardType = TouchScreenKeyboardType.Default;
        }

        field.ForceLabelUpdate();
        return field;
    }

    Button BuildWindowActionButton(RectTransform parent, string label, Sprite spr, Color32 fallbackBg, Color32 textCol, UnityEngine.Events.UnityAction onClick, float height)
    {
        var rt = CreateMenuRect("Btn_" + label.Replace(" ", ""), parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        AddLayoutHeight(rt.gameObject, height);

        var bg = rt.gameObject.AddComponent<Image>();
        ApplySlicedOrColor(bg, spr, fallbackBg);

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.onClick.AddListener(onClick);
        AttachMenuHoverSfx(rt.gameObject);

        var txt = CreateMenuText("Label", rt, label, height >= 70f ? 26f : 23f, textCol, TextAlignmentOptions.Center, true);
        PlaceStretch(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f));
        return btn;
    }

    (Slider, TMP_Text) BuildMenuVolumeRow(RectTransform parent, string label, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
    {
        var row = CreateMenuRect("Vol_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        AddLayoutHeight(row.gameObject, 66f);

        var rowBg = row.gameObject.AddComponent<Image>();
        ApplySlicedOrColor(rowBg, sprMenuInput, MenuNavySlot);

        var lbl = CreateMenuText("Label", row, label, 24f, MenuCream, TextAlignmentOptions.MidlineLeft, true);
        PlaceStretch(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(20f, 0f), new Vector2(126f, 0f));

        var pct = CreateMenuText("Percent", row, Mathf.RoundToInt(initialValue * 100f) + "%", 24f, MenuAmber, TextAlignmentOptions.MidlineRight, true);
        PlaceStretch(pct.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-102f, 0f), new Vector2(-18f, 0f));

        var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderGo.transform.SetParent(row, false);
        var srt = sliderGo.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0f, 0.5f);
        srt.anchorMax = new Vector2(1f, 0.5f);
        srt.pivot = new Vector2(0.5f, 0.5f);
        srt.offsetMin = new Vector2(134f, -20f);
        srt.offsetMax = new Vector2(-112f, 20f);

        var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(sliderGo.transform, false);
        var bgrt = bgGo.GetComponent<RectTransform>();
        bgrt.anchorMin = new Vector2(0f, 0.28f);
        bgrt.anchorMax = new Vector2(1f, 0.72f);
        bgrt.offsetMin = bgrt.offsetMax = Vector2.zero;
        bgGo.GetComponent<Image>().color = new Color32(44, 53, 96, 255);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderGo.transform, false);
        var fart = fillArea.GetComponent<RectTransform>();
        fart.anchorMin = new Vector2(0f, 0.28f);
        fart.anchorMax = new Vector2(1f, 0.72f);
        fart.offsetMin = fart.offsetMax = Vector2.zero;

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(fillArea.transform, false);
        var frt = fillGo.GetComponent<RectTransform>();
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = frt.offsetMax = Vector2.zero;
        fillGo.GetComponent<Image>().color = MenuAmber;

        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderGo.transform, false);
        var hart = handleArea.GetComponent<RectTransform>();
        hart.anchorMin = Vector2.zero;
        hart.anchorMax = Vector2.one;
        hart.offsetMin = new Vector2(14f, 0f);
        hart.offsetMax = new Vector2(-14f, 0f);

        var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleGo.transform.SetParent(handleArea.transform, false);
        var hrt = handleGo.GetComponent<RectTransform>();
        hrt.sizeDelta = new Vector2(28f, 40f);
        var himg = handleGo.GetComponent<Image>();
        ApplySlicedOrColor(himg, sprMenuScrollHandle, MenuCream);

        var sl = sliderGo.GetComponent<Slider>();
        sl.minValue = 0f;
        sl.maxValue = 1f;
        sl.direction = Slider.Direction.LeftToRight;
        sl.fillRect = frt;
        sl.handleRect = hrt;
        sl.targetGraphic = himg;
        sl.SetValueWithoutNotify(Mathf.Clamp01(initialValue));
        sl.onValueChanged.AddListener(onChanged);

        return (sl, pct);
    }

    Vector2 GetWindowSizeFor(MenuWindow target)
    {
        Vector2 ideal;
        switch (target)
        {
            case MenuWindow.Login: ideal = new Vector2(640f, 620f); break;
            case MenuWindow.Signup: ideal = new Vector2(680f, 820f); break;
            case MenuWindow.Settings: ideal = new Vector2(640f, 520f); break;
            case MenuWindow.LogoutConfirm: ideal = new Vector2(600f, 390f); break;
            case MenuWindow.Minigames: ideal = new Vector2(1080f, 760f); break;
            case MenuWindow.Credits: ideal = new Vector2(980f, 840f); break;
            default: ideal = new Vector2(680f, 640f); break;
        }
        // clamp cleanly to safe area bounds so mobile 667x375 never clips any panel
        if (windowSafeArea != null)
        {
            var r = windowSafeArea.rect;
            if (r.width > 120f && r.height > 120f)
            {
                ideal.x = Mathf.Min(ideal.x, r.width - 16f);
                ideal.y = Mathf.Min(ideal.y, r.height - 16f);
            }
        }
        return ideal;
    }

    void OnMainMenuEntered(bool reopenMinigames)
    {
        if (!mainMenuRevamped) return;
        RefreshRailAuthState();
        SetWindowImmediate(MenuWindow.None);

        if (railIntroRoutine != null) StopCoroutine(railIntroRoutine);
        if (reopenMinigames)
        {
            FinishIntroImmediate();
            OpenRightWindow(MenuWindow.Minigames);
        }
        else
        {
            railIntroRoutine = StartCoroutine(StartupRevealRoutine());
        }
    }

    void FinishIntroImmediate()
    {
        introPlaying = false;
        menuAnimating = false;
        if (railIntroRoutine != null) { StopCoroutine(railIntroRoutine); railIntroRoutine = null; }
        if (buildingHolderRect != null) buildingHolderRect.anchoredPosition = Vector2.zero;
        if (railRevealLine != null) railRevealLine.gameObject.SetActive(false);
        if (railRect != null)
        {
            railRect.sizeDelta = new Vector2(RailWidth, 0f);
            railRect.anchoredPosition = new Vector2(activeWindow != MenuWindow.None ? RailCenterDockedX : RailCenterRestX, 0f);
        }
        RefreshRailAuthState();
    }

    void RefreshRailAuthState()
    {
        if (!mainMenuRevamped) return;
        bool loggedIn = AccountManager.LoggedIn;
        if (railLoggedOutGroup != null) railLoggedOutGroup.SetActive(!loggedIn);
        if (railLoggedInGroup != null) railLoggedInGroup.SetActive(loggedIn);
        if (railPlayerText != null)
            railPlayerText.text = loggedIn ? "Hi, " + AccountManager.DisplayName : "";

        bool showGuest = BuildFlavor.AllowGuest && !loggedIn && activeWindow == MenuWindow.None && !inGamePopup;
        if (guestBtnObj != null)
        {
            guestBtnObj.SetActive(showGuest);
            if (guestBtnGroup != null) guestBtnGroup.alpha = showGuest ? 1f : 0f;
            if (guestBtnRect != null) guestBtnRect.anchoredPosition = new Vector2(-34f, -30f);
        }

        if (cloudLayerObj != null) cloudLayerObj.SetActive(!inGamePopup);
        if (buildingLayerObj != null) buildingLayerObj.SetActive(!inGamePopup);
        if (railRect != null) railRect.gameObject.SetActive(!inGamePopup);
    }

    void ToggleOrOpenWindow(MenuWindow target)
    {
        if (menuAnimating || introPlaying || Time.unscaledTime < skipBlockInputUntil) return;
        if (activeWindow == target) CloseRightWindow();
        else OpenRightWindow(target);
    }

    void OpenRightWindow(MenuWindow target)
    {
        if (!mainMenuRevamped || menuAnimating) return;
        if (target == MenuWindow.None) { CloseRightWindow(); return; }

        PrepareWindowContent(target);

        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(OpenWindowRoutine(target));
    }

    void CloseRightWindow()
    {
        if (!mainMenuRevamped || menuAnimating) return;
        if (activeWindow == MenuWindow.None) return;

        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(CloseWindowRoutine());
    }

    void PrepareWindowContent(MenuWindow target)
    {
        if (windowHeaderTitle != null)
        {
            switch (target)
            {
                case MenuWindow.Login: windowHeaderTitle.text = "LOG IN"; break;
                case MenuWindow.Signup: windowHeaderTitle.text = inGamePopup ? "SAVE PROGRESS" : "SIGN UP"; break;
                case MenuWindow.Minigames: windowHeaderTitle.text = "MINIGAMES"; break;
                case MenuWindow.Settings: windowHeaderTitle.text = "SETTINGS"; break;
                case MenuWindow.Credits: windowHeaderTitle.text = "CREDITS"; break;
                case MenuWindow.LogoutConfirm: windowHeaderTitle.text = "LOG OUT?"; break;
            }
        }

        if (windowCloseBtn != null)
            windowCloseBtn.gameObject.SetActive(!(inGamePopup && signupRequired));

        if (target == MenuWindow.Login)
        {
            if (loginError != null) loginError.text = "";
            if (loginEmail != null) loginEmail.text = "";
            if (loginPassword != null) loginPassword.text = "";
            if (loginAltLabel != null) loginAltLabel.text = "NEW HERE? SIGN UP";
        }
        else if (target == MenuWindow.Signup)
        {
            if (signupError != null) signupError.text = "";
            if (signupName != null) signupName.text = "";
            if (signupEmail != null) signupEmail.text = "";
            if (signupPhone != null) signupPhone.text = "";
            if (signupPassword != null) signupPassword.text = "";
            if (!inGamePopup && signupReason != null)
                signupReason.text = "Make a free account to save your progress and get your e-certificate.";
        }
        else if (target == MenuWindow.Minigames)
        {
            RefreshCarousel();
        }
        else if (target == MenuWindow.Settings)
        {
            if (menuMasterSlider != null) menuMasterSlider.SetValueWithoutNotify(AudioMixerRouter.MasterVolume);
            if (menuMusicSlider != null) menuMusicSlider.SetValueWithoutNotify(AudioMixerRouter.MusicVolume);
            if (menuSfxSlider != null) menuSfxSlider.SetValueWithoutNotify(AudioMixerRouter.SfxVolume);
            if (menuMasterVal != null) menuMasterVal.text = Mathf.RoundToInt(AudioMixerRouter.MasterVolume * 100f) + "%";
            if (menuMusicVal != null) menuMusicVal.text = Mathf.RoundToInt(AudioMixerRouter.MusicVolume * 100f) + "%";
            if (menuSfxVal != null) menuSfxVal.text = Mathf.RoundToInt(AudioMixerRouter.SfxVolume * 100f) + "%";
        }
        else if (target == MenuWindow.LogoutConfirm)
        {
            string who = AccountManager.LoggedIn ? AccountManager.DisplayName : "this account";
            if (logoutConfirmBody != null)
                logoutConfirmBody.text = "Are you sure you want to log out of " + who + "?\n\nYour progress is saved to your account, so you can log back in anytime.";
        }
    }

    void SetWindowImmediate(MenuWindow target)
    {
        activeWindow = target;
        bool open = target != MenuWindow.None;
        foreach (var kv in windowBodies) kv.Value.SetActive(kv.Key == target);
        if (windowHostRect != null)
        {
            windowHostRect.gameObject.SetActive(open);
            if (open) windowHostRect.sizeDelta = GetWindowSizeFor(target);
            windowHostRect.anchoredPosition = Vector2.zero;
        }
        if (windowHostGroup != null) windowHostGroup.alpha = open ? 1f : 0f;
        if (scrimObj != null) scrimObj.SetActive(open);
        if (scrimGroup != null)
        {
            scrimGroup.alpha = open ? 1f : 0f;
            scrimGroup.blocksRaycasts = open;
        }
        if (railRect != null && !inGamePopup)
        {
            railRect.sizeDelta = new Vector2(RailWidth, 0f);
            railRect.anchoredPosition = new Vector2(open ? RailCenterDockedX : RailCenterRestX, 0f);
        }
        UpdateRailHighlights();
        RefreshRailAuthState();
    }

    // startup sequence rises foreground building then drops a center line and opens the left rail outward
    IEnumerator StartupRevealRoutine()
    {
        introPlaying = true;
        menuAnimating = true;

        bool wantGuest = BuildFlavor.AllowGuest && !AccountManager.LoggedIn && !inGamePopup;
        if (guestBtnObj != null) guestBtnObj.SetActive(false);

        if (buildingHolderRect != null) buildingHolderRect.anchoredPosition = new Vector2(0f, -210f);
        if (railRect != null)
        {
            railRect.sizeDelta = new Vector2(0f, 0f);
            railRect.anchoredPosition = new Vector2(RailCenterRestX, 0f);
        }
        if (railRevealLine != null)
        {
            railRevealLine.gameObject.SetActive(true);
            railRevealLine.anchoredPosition = new Vector2(RailCenterRestX, 0f);
            railRevealLine.sizeDelta = new Vector2(4f, 0f);
        }

        // wait two frames so startup frame hitch never skips the reveal
        yield return null;
        yield return null;

        // step 1 foreground building rises softly from bottom to top
        float bldgDur = 0.50f;
        float t = 0f;
        while (t < bldgDur)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.04f);
            float p = EaseOutCubic(Mathf.Clamp01(t / bldgDur));
            if (buildingHolderRect != null) buildingHolderRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-210f, 0f, p));
            yield return null;
        }
        if (buildingHolderRect != null) buildingHolderRect.anchoredPosition = Vector2.zero;

        // step 2 crisp vertical line drops from top to bottom along the rail center
        float fullH = railRect != null && railRect.parent is RectTransform pr ? pr.rect.height : 1080f;
        if (fullH < 100f) fullH = 1080f;
        float lineDur = 0.26f;
        t = 0f;
        while (t < lineDur)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.04f);
            float p = EaseOutCubic(Mathf.Clamp01(t / lineDur));
            if (railRevealLine != null) railRevealLine.sizeDelta = new Vector2(4f, Mathf.Lerp(0f, fullH, p));
            yield return null;
        }
        if (railRevealLine != null) railRevealLine.sizeDelta = new Vector2(4f, fullH);

        // step 3 expand mask left and right from center revealing unstretched logo and buttons
        PlayMenuSlideSfx(1.06f);
        float expandDur = 0.38f;
        t = 0f;
        if (wantGuest && guestBtnObj != null)
        {
            guestBtnObj.SetActive(true);
            if (guestBtnGroup != null) guestBtnGroup.alpha = 0f;
        }
        while (t < expandDur)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.04f);
            float p = EaseOutCubic(Mathf.Clamp01(t / expandDur));
            if (railRect != null) railRect.sizeDelta = new Vector2(Mathf.Lerp(4f, RailWidth, p), 0f);
            if (railRevealLine != null && p > 0.2f) railRevealLine.gameObject.SetActive(false);
            if (wantGuest && guestBtnGroup != null) guestBtnGroup.alpha = p;
            yield return null;
        }

        FinishIntroImmediate();
    }

    IEnumerator OpenWindowRoutine(MenuWindow target)
    {
        menuAnimating = true;
        bool wasOpen = activeWindow != MenuWindow.None;
        PlayMenuSlideSfx(1.02f);

        if (windowSafeArea != null)
        {
            if (inGamePopup) PlaceStretch(windowSafeArea, Vector2.zero, Vector2.one, new Vector2(120f, 36f), new Vector2(-120f, -36f));
            else PlaceStretch(windowSafeArea, Vector2.zero, Vector2.one, new Vector2(RailDockedX + RailWidth + 32f, 36f), new Vector2(-36f, -36f));
        }

        if (wasOpen)
        {
            // slide out old content slightly and slide in new tab without bouncing the left rail
            float swapOut = 0.14f;
            float t = 0f;
            while (t < swapOut)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.04f);
                float p = Mathf.Clamp01(t / swapOut);
                windowHostGroup.alpha = 1f - p;
                windowHostRect.anchoredPosition = new Vector2(Mathf.Lerp(0f, 140f, p), 0f);
                yield return null;
            }

            activeWindow = target;
            windowHostRect.sizeDelta = GetWindowSizeFor(target);
            foreach (var kv in windowBodies) kv.Value.SetActive(kv.Key == target);
            UpdateRailHighlights();

            float swapIn = 0.22f;
            t = 0f;
            while (t < swapIn)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.04f);
                float p = EaseOutCubic(Mathf.Clamp01(t / swapIn));
                windowHostGroup.alpha = p;
                windowHostRect.anchoredPosition = new Vector2(Mathf.Lerp(180f, 0f, p), 0f);
                yield return null;
            }
            windowHostGroup.alpha = 1f;
            windowHostRect.anchoredPosition = Vector2.zero;
        }
        else
        {
            activeWindow = target;
            windowHostRect.sizeDelta = GetWindowSizeFor(target);
            foreach (var kv in windowBodies) kv.Value.SetActive(kv.Key == target);
            UpdateRailHighlights();

            scrimObj.SetActive(true);
            scrimGroup.blocksRaycasts = true;
            windowHostRect.gameObject.SetActive(true);

            float startRailX = railRect.anchoredPosition.x;
            float startWinX = 960f;
            bool hadGuest = guestBtnObj != null && guestBtnObj.activeSelf;

            float dur = 0.34f;
            float t = 0f;
            while (t < dur)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.04f);
                float p = EaseOutCubic(Mathf.Clamp01(t / dur));
                scrimGroup.alpha = p;
                windowHostGroup.alpha = p;
                windowHostRect.anchoredPosition = new Vector2(Mathf.Lerp(startWinX, 0f, p), 0f);
                if (!inGamePopup) railRect.anchoredPosition = new Vector2(Mathf.Lerp(startRailX, RailCenterDockedX, p), 0f);
                if (hadGuest && guestBtnGroup != null && guestBtnRect != null)
                {
                    guestBtnGroup.alpha = 1f - p;
                    guestBtnRect.anchoredPosition = new Vector2(Mathf.Lerp(-34f, 240f, p), -30f);
                }
                yield return null;
            }

            scrimGroup.alpha = 1f;
            windowHostGroup.alpha = 1f;
            windowHostRect.anchoredPosition = Vector2.zero;
            if (!inGamePopup) railRect.anchoredPosition = new Vector2(RailCenterDockedX, 0f);
            if (hadGuest && guestBtnObj != null) guestBtnObj.SetActive(false);
        }

        menuAnimating = false;
        slideRoutine = null;
    }

    IEnumerator CloseWindowRoutine()
    {
        menuAnimating = true;
        PlayMenuSlideSfx(0.86f);

        float startRailX = railRect.anchoredPosition.x;
        bool wantGuest = BuildFlavor.AllowGuest && !AccountManager.LoggedIn && !inGamePopup;
        if (wantGuest && guestBtnObj != null)
        {
            guestBtnObj.SetActive(true);
            if (guestBtnGroup != null) guestBtnGroup.alpha = 0f;
        }

        float dur = 0.28f;
        float t = 0f;
        while (t < dur)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.04f);
            float p = EaseOutCubic(Mathf.Clamp01(t / dur));
            scrimGroup.alpha = 1f - p;
            windowHostGroup.alpha = 1f - p;
            windowHostRect.anchoredPosition = new Vector2(Mathf.Lerp(0f, 960f, p), 0f);
            if (!inGamePopup) railRect.anchoredPosition = new Vector2(Mathf.Lerp(startRailX, RailCenterRestX, p), 0f);
            if (wantGuest && guestBtnGroup != null && guestBtnRect != null)
            {
                guestBtnGroup.alpha = p;
                guestBtnRect.anchoredPosition = new Vector2(Mathf.Lerp(240f, -34f, p), -30f);
            }
            yield return null;
        }

        activeWindow = MenuWindow.None;
        foreach (var kv in windowBodies) kv.Value.SetActive(false);
        windowHostRect.gameObject.SetActive(false);
        scrimGroup.blocksRaycasts = false;
        scrimObj.SetActive(false);
        if (!inGamePopup) railRect.anchoredPosition = new Vector2(RailCenterRestX, 0f);
        if (wantGuest && guestBtnGroup != null && guestBtnRect != null)
        {
            guestBtnGroup.alpha = 1f;
            guestBtnRect.anchoredPosition = new Vector2(-34f, -30f);
        }
        UpdateRailHighlights();

        menuAnimating = false;
        slideRoutine = null;
    }

    void UpdateRailHighlights()
    {
        foreach (var kv in railButtonBgs)
        {
            if (kv.Value == null) continue;
            bool selected = kv.Key == activeWindow;
            kv.Value.color = selected ? new Color32(198, 224, 255, 255) : Color.white;
        }
    }

    void UpdateMainMenuVisuals()
    {
        if (!mainMenuRevamped || frontEndRoot == null || !frontEndRoot.activeInHierarchy) return;

        // allow player to skip the startup animation with any key or left click or tap
        if (introPlaying && CheckIntroSkipInput())
        {
            FinishIntroImmediate();
            skipBlockInputUntil = Time.unscaledTime + 0.14f;
        }

        // calm seamless left to right drifting clouds using mirror wrap
        if (cloudRawImage != null && cloudRawImage.texture != null)
        {
            var r = cloudRawImage.uvRect;
            r.x -= CloudScrollSpeed * Time.unscaledDeltaTime;
            if (r.x < -2f) r.x += 2f;
            cloudRawImage.uvRect = r;
        }
    }

    static bool CheckIntroSkipInput()
    {
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame) return true;
        if (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.anyKey.wasPressedThisFrame) return true;
        return false;
#else
        return Input.GetMouseButtonDown(0) || Input.anyKeyDown;
#endif
    }

    void LaunchQuickPlayMinigame(string sceneName, string displayName)
    {
        if (menuAnimating || ScreenFader.IsTransitioning) return;
        if (QuestNavigator.Instance == null)
        {
            Debug.LogWarning("[FrontEndUI] QuestNavigator missing for quick play");
            return;
        }
        QuestNavigator.Instance.OpenMinigameFromMainMenu(sceneName, displayName);
    }

    // called when returning from a standalone main menu minigame
    public void ReturnFromQuickPlayMinigame()
    {
        startedThisSession = false;
        SetCloudBarHiddenForQuickPlay(false);
        frontEndRoot.SetActive(true);
        if (gameHudRoot != null) gameHudRoot.SetActive(false);
        BlockPlayer(true);
        if (mainMenuRevamped) OnMainMenuEntered(reopenMinigames: true);
        else ShowHome();
    }

    // hides main menu and enables back to menu hud when a quick play minigame scene loads
    void HandleMainMenuSceneLoaded(Scene s)
    {
        if (!QuestNavigator.LaunchedFromMainMenu)
        {
            if (InMap()) SetCloudBarHiddenForQuickPlay(false);
            return;
        }
        if (InMap()) return;

        if (frontEndRoot != null) frontEndRoot.SetActive(false);
        if (gameHudRoot != null) gameHudRoot.SetActive(true);
        if (playerNameText != null) playerNameText.text = "Guest";
        SetCloudBarHiddenForQuickPlay(true);
    }

    void SetCloudBarHiddenForQuickPlay(bool hide)
    {
        if (gameHudRoot == null) return;
        if (cachedCloudBar == null)
        {
            var t = gameHudRoot.transform.Find("CloudNetworkBar");
            if (t != null) cachedCloudBar = t.gameObject;
        }
        if (cachedCloudBar != null) cachedCloudBar.SetActive(!hide);
    }

    static void ApplySlicedOrColor(Image img, Sprite spr, Color32 fallback)
    {
        if (spr != null)
        {
            img.sprite = spr;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 0.25f;
            img.color = Color.white;
        }
        else
        {
            img.color = fallback;
        }
    }

    static float EaseOutCubic(float t)
    {
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    static void PlayMenuSlideSfx(float pitch)
    {
        var ga = GameAudio.Instance;
        if (ga == null) return;
        var clip = ga.dialogueBlip != null ? ga.dialogueBlip : ga.uiClick;
        if (clip != null) ga.Play(clip, 0.22f, pitch);
    }

    static void AttachMenuHoverSfx(GameObject go)
    {
        if (go == null) return;
        var trigger = go.GetComponent<EventTrigger>();
        if (trigger == null) trigger = go.AddComponent<EventTrigger>();
        var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener(_ =>
        {
            var ga = GameAudio.Instance;
            if (ga != null && ga.uiClick != null) ga.Play(ga.uiClick, 0.18f, 1.22f);
        });
        trigger.triggers.Add(entry);
    }

    static RectTransform CreateMenuRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        if (pos != Vector2.zero) rt.anchoredPosition = pos;
        return rt;
    }

    static void PlaceStretch(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    static void AddLayoutHeight(GameObject go, float height)
    {
        var rt = go.GetComponent<RectTransform>();
        if (rt != null) rt.sizeDelta = new Vector2(rt.sizeDelta.x, height);
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = go.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0f;
    }

    TMP_Text CreateMenuText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align, bool bold)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (menuFont != null) t.font = menuFont;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }
}
