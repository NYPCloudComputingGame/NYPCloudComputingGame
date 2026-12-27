using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// always visible non blocking visitor session timer counting up from 0:00 and turning red at 15:00
public class VisitorSessionTimer : MonoBehaviour
{
    public static VisitorSessionTimer Instance { get; private set; }

    const float LimitSeconds = 15f * 60f;

    static readonly Color32 BgNormal = new Color32(11, 15, 28, 212);
    static readonly Color32 BorderNormal = new Color32(82, 102, 154, 210);
    static readonly Color32 TextNormal = new Color32(251, 246, 233, 255);

    static readonly Color32 BgOver = new Color32(46, 14, 22, 230);
    static readonly Color32 BorderOver = new Color32(255, 92, 108, 255);
    static readonly Color32 TextOver = new Color32(255, 92, 108, 255);

    GameObject pillObj;
    RectTransform pillRect;
    Image borderImg;
    Image bgImg;
    TextMeshProUGUI timeText;

    bool hasStarted;
    float elapsedSeconds;
    int lastDisplayedSecond = -1;
    bool wasOverLimit;
    string activeVisitorId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("[VisitorSessionTimer]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<VisitorSessionTimer>();
    }

    public static void NotifySessionStarted()
    {
        if (Instance == null) Boot();
        if (Instance != null) Instance.StartSession();
    }

    public static void ResetForNewVisitor()
    {
        if (Instance == null) return;
        Instance.ResetInternal();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        BuildUI();
        SetVisible(false);
    }

    void OnEnable()
    {
        FrontEndUI.OnGameStarted += StartSession;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        FrontEndUI.OnGameStarted -= StartSession;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        var nav = QuestNavigator.Instance;
        string mapScene = nav != null ? nav.mapSceneName : "newmap";
        if (s.name != mapScene)
        {
            StartSession();
        }
    }

    static bool IsMobile()
    {
        return DeviceDetect.IsMobile || MobileControls.IsMobileActive || BuildFlavor.PhoneControls;
    }

    void StartSession()
    {
        if (IsMobile())
        {
            ResetInternal();
            return;
        }

        string currentId = AccountManager.LoggedIn && AccountManager.Current != null
            ? AccountManager.Current.email
            : "guest";

        if (hasStarted && !string.IsNullOrEmpty(activeVisitorId) && activeVisitorId != "guest" && currentId != "guest" && activeVisitorId != currentId)
        {
            ResetInternal();
        }

        activeVisitorId = currentId;
        if (!hasStarted)
        {
            hasStarted = true;
            elapsedSeconds = 0f;
            lastDisplayedSecond = -1;
            wasOverLimit = false;
            RefreshDisplay(force: true);
        }
        SetVisible(true);
    }

    void ResetInternal()
    {
        hasStarted = false;
        elapsedSeconds = 0f;
        lastDisplayedSecond = -1;
        wasOverLimit = false;
        activeVisitorId = null;
        RefreshDisplay(force: true);
        SetVisible(false);
    }

    bool IsOnMainMenu()
    {
        if (QuestNavigator.PendingReopenMinigames) return true;
        var fe = FrontEndUI.Instance;
        return fe != null && fe.frontEndRoot != null && fe.frontEndRoot.activeInHierarchy;
    }

    void Update()
    {
        // never show or run on mobile and always reset back to 0:00 when on the main menu
        if (IsMobile() || IsOnMainMenu())
        {
            if (hasStarted) ResetInternal();
            else SetVisible(false);
            return;
        }

        if (!hasStarted)
        {
            SetVisible(false);
            return;
        }

        SetVisible(true);
        elapsedSeconds += Time.unscaledDeltaTime;
        RefreshDisplay(force: false);
        UpdateSafePosition();
    }

    void RefreshDisplay(bool force)
    {
        if (timeText == null) return;
        float remaining = LimitSeconds - elapsedSeconds;
        bool overLimit = remaining <= 0f;
        int displaySec = overLimit
            ? -Mathf.FloorToInt(elapsedSeconds - LimitSeconds)
            : Mathf.CeilToInt(remaining);

        if (!force && displaySec == lastDisplayedSecond && overLimit == wasOverLimit) return;

        lastDisplayedSecond = displaySec;
        wasOverLimit = overLimit;

        int absSec = Mathf.Abs(displaySec);
        int mins = absSec / 60;
        int secs = absSec % 60;
        timeText.text = (displaySec < 0 ? "-" : "") + mins + ":" + secs.ToString("00");
        timeText.color = overLimit ? TextOver : TextNormal;
        if (bgImg != null) bgImg.color = overLimit ? BgOver : BgNormal;
        if (borderImg != null) borderImg.color = overLimit ? BorderOver : BorderNormal;
    }

    void UpdateSafePosition()
    {
        if (pillRect == null) return;
        bool mobile = MobileControls.IsMobileActive;
        float padLeft = mobile && Screen.width > 0 ? (Screen.safeArea.xMin / Screen.width) * 1920f : 0f;
        float padTop = mobile && Screen.height > 0 ? ((Screen.height - Screen.safeArea.yMax) / Screen.height) * 1080f : 0f;
        pillRect.anchoredPosition = new Vector2(16f + padLeft, -14f - padTop);
    }

    void SetVisible(bool on)
    {
        if (pillObj != null && pillObj.activeSelf != on)
            pillObj.SetActive(on);
    }

    void BuildUI()
    {
        var canvasGo = new GameObject("VisitorTimerCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var c = canvasGo.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 560;

        var sc = canvasGo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;

        var cg = canvasGo.AddComponent<CanvasGroup>();
        cg.interactable = false;
        cg.blocksRaycasts = false;

        pillObj = new GameObject("TimerPill", typeof(RectTransform), typeof(Image));
        pillObj.transform.SetParent(canvasGo.transform, false);
        pillRect = pillObj.GetComponent<RectTransform>();
        pillRect.anchorMin = new Vector2(0f, 1f);
        pillRect.anchorMax = new Vector2(0f, 1f);
        pillRect.pivot = new Vector2(0f, 1f);
        pillRect.anchoredPosition = new Vector2(16f, -14f);
        pillRect.sizeDelta = new Vector2(138f, 44f);

        borderImg = pillObj.GetComponent<Image>();
        borderImg.color = BorderNormal;
        borderImg.raycastTarget = false;

        var innerGo = new GameObject("Inner", typeof(RectTransform), typeof(Image));
        innerGo.transform.SetParent(pillRect, false);
        var innerRt = innerGo.GetComponent<RectTransform>();
        innerRt.anchorMin = Vector2.zero;
        innerRt.anchorMax = Vector2.one;
        innerRt.offsetMin = new Vector2(3f, 3f);
        innerRt.offsetMax = new Vector2(-3f, -3f);
        bgImg = innerGo.GetComponent<Image>();
        bgImg.color = BgNormal;
        bgImg.raycastTarget = false;

        var txtGo = new GameObject("TimeText", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(innerRt, false);
        var txtRt = txtGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(6f, 2f);
        txtRt.offsetMax = new Vector2(-6f, -2f);

        timeText = txtGo.GetComponent<TextMeshProUGUI>();
        var font = UIFont.Font ?? Resources.Load<TMP_FontAsset>("OHFont SDF");
        if (font != null) timeText.font = font;
        timeText.fontSize = 24f;
        timeText.fontStyle = FontStyles.Bold;
        timeText.alignment = TextAlignmentOptions.Center;
        timeText.color = TextNormal;
        timeText.text = "15:00";
        timeText.raycastTarget = false;
    }
}
