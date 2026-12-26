using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// step by step guided tutorial for the llm minigame matching the other minigame tutorials
public class LLM_Minigame_Tutorial : MonoBehaviour
{
    public enum TutorialStep
    {
        None,
        IntroClipboard,
        PressTabForPhone,
        PickPhoneOption,
        ClickSend,
        WaitForPresetReply,
        ExplainTrust,
        FreePlayOutro,
        Done
    }

    private enum CalloutSide { Above, Below, Left, Right }

    public TutorialStep CurrentStep { get; private set; } = TutorialStep.None;
    public bool IsActive => CurrentStep != TutorialStep.None && CurrentStep != TutorialStep.Done;
    public bool IsWaitingForTutorialSend => CurrentStep == TutorialStep.ClickSend;
    public bool UsedClueInTutorial { get; private set; }

    private LLM_Minigame_Manager manager;
    private LLM_Minigame_UIController uiController;
    private LLM_Minigame_PropController propController;
    private LLM_Minigame_TrustMeter trustMeter;
    private LLM_Minigame_MouseParallax[] parallaxes;

    private Canvas overlayCanvas;
    private RectTransform overlayRoot;
    private RectTransform highlightBox;
    private Image highlightImage;
    private RectTransform handRect;
    private Image handImage;
    private RectTransform calloutBox;
    private TextMeshProUGUI calloutText;
    private RectTransform continueArrowRect;
    private Image continueArrowImg;

    private RectTransform trackedTarget;
    private Vector2 handDirection = Vector2.up;
    private CalloutSide calloutSide = CalloutSide.Above;
    private float highlightPad = 14f;
    private float marchTimer;
    private int marchFrame;
    private bool presetReplyFinished;
    private int requiredPresetIndex = 0;

    private Sprite[] compareFrames = new Sprite[2];
    private Sprite pillSprite;
    private Sprite handSprite;
    private Sprite continueArrowSprite;
    private TMP_FontAsset bodyFont;

    private static readonly Color Cream = new Color32(251, 246, 233, 255);
    private static readonly Color Amber = new Color32(245, 192, 74, 255);
    private static readonly Color Emerald = new Color32(61, 220, 151, 255);
    private static readonly Color NavyBg = new Color32(20, 27, 46, 245);

    public void Initialize(
        LLM_Minigame_Manager mgr,
        LLM_Minigame_UIController ui,
        LLM_Minigame_PropController props,
        LLM_Minigame_TrustMeter meter)
    {
        manager = mgr;
        uiController = ui;
        propController = props;
        trustMeter = meter;
        LoadArt();
    }

    public void BeginTutorial(Action onReturnToClipboard, Action onCompleted)
    {
        StopAllCoroutines();
        CurrentStep = TutorialStep.None;
        UsedClueInTutorial = false;
        presetReplyFinished = false;
        StartCoroutine(RunTutorialRoutine(onReturnToClipboard, onCompleted));
    }

    public void CancelTutorial()
    {
        StopAllCoroutines();
        CurrentStep = TutorialStep.None;
        trackedTarget = null;
        SetParallaxEnabled(true);
        RestoreAllControls();
        DestroyOverlay();
    }

    public void NotifyPresetReplyFinished()
    {
        presetReplyFinished = true;
    }

    public bool AllowTab()
    {
        if (!IsActive) return true;
        return CurrentStep == TutorialStep.PressTabForPhone;
    }

    public bool AllowPreset(int index)
    {
        if (!IsActive) return true;
        return CurrentStep == TutorialStep.PickPhoneOption && index == requiredPresetIndex;
    }

    public bool AllowSend()
    {
        if (!IsActive) return true;
        return CurrentStep == TutorialStep.ClickSend;
    }

    private void LoadArt()
    {
        compareFrames[0] = Resources.Load<Sprite>("AlgorithmChef/ac_compare_match_0");
        compareFrames[1] = Resources.Load<Sprite>("AlgorithmChef/ac_compare_match_1");
        pillSprite = Resources.Load<Sprite>("AlgorithmChef/ac_feedback_pill") ?? Resources.Load<Sprite>("PixelSkin/pixel_modal_navy");
        handSprite = Resources.Load<Sprite>("CutTheWires/icon_hand_pointer");
        continueArrowSprite = Resources.Load<Sprite>("PixelHUD/hud_continue_arrow") ?? BuildContinueArrowSprite();
        bodyFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
    }

    // matches the crisp downward gold pixel arrow used by dialogue manager
    private static Sprite BuildContinueArrowSprite()
    {
        Texture2D tex = new Texture2D(14, 10, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color gold = new Color32(245, 192, 74, 255);
        Color dark = new Color32(20, 27, 46, 255);
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 14; x++)
                tex.SetPixel(x, y, clear);

        for (int row = 0; row < 7; row++)
        {
            int minX = row;
            int maxX = 13 - row;
            int py = 9 - row;
            for (int x = minX; x <= maxX; x++)
            {
                bool edge = row == 0 || x == minX || x == maxX;
                tex.SetPixel(x, py, edge ? dark : gold);
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, 14, 10), new Vector2(0.5f, 0.5f), 16f);
    }

    private static bool IsMobileNow()
    {
        try { return LLM_Minigame_MobileLayout.IsMobileMode || MobileControls.IsMobileActive || BuildFlavor.PhoneControls; }
        catch { return Application.isMobilePlatform; }
    }

    private IEnumerator RunTutorialRoutine(Action onReturnToClipboard, Action onCompleted)
    {
        SetParallaxEnabled(false);
        BuildOverlay();

        // step 1 highlight clipboard input area with compact box directly above it
        CurrentStep = TutorialStep.IntroClipboard;
        LockControlsForStep();
        RectTransform inputRt = uiController.PlayerInputField != null
            ? uiController.PlayerInputField.GetComponent<RectTransform>()
            : null;
        ShowStep(
            inputRt,
            IsMobileNow() ? "Tap here to type a message!" : "Type your own message here!",
            CalloutSide.Above,
            Vector2.up,
            showContinueArrow: true,
            pad: 12f);
        uiController.DeactivateInputField();

        yield return WaitForAnyAdvanceInput();

        // step 2 highlight top right phone tab button with box close to its left
        CurrentStep = TutorialStep.PressTabForPhone;
        LockControlsForStep();
        RectTransform tabRt = uiController.PhoneSlideButtonRect;
        string tabMsg = IsMobileNow()
            ? "Tap here for ideas or clues!"
            : "Press TAB or click here for ideas!";
        ShowStep(
            tabRt,
            tabMsg,
            CalloutSide.Left,
            Vector2.left,
            showContinueArrow: false,
            pad: 12f);

        // hide step 2 visuals immediately the moment the player triggers phone mode
        while (propController.IsClipboardActive() && !propController.IsAnimating())
        {
            yield return null;
        }
        HideVisualsTemporarily();

        while (propController.IsClipboardActive() || propController.IsAnimating())
        {
            yield return null;
        }

        // step 3 highlight clue or first preset on phone rotated with the phone prop
        CurrentStep = TutorialStep.PickPhoneOption;
        bool hasClue = LLM_Minigame_ServiceBridge.GetCollectedCluePresets().Count > 0;
        UsedClueInTutorial = hasClue;
        requiredPresetIndex = 0;
        LockControlsForStep();

        RectTransform presetRt = uiController.GetPresetButtonRect(requiredPresetIndex);
        bool mobileNow = IsMobileNow();
        string pickMsg = hasClue
            ? (mobileNow ? "Tap the clue you found!" : "Click the clue you found!")
            : (mobileNow ? "Tap this idea to use it!" : "Click this idea to use it!");
        ShowStep(
            presetRt,
            pickMsg,
            CalloutSide.Left,
            Vector2.left,
            showContinueArrow: false,
            pad: 12f);

        // hide immediately once clicked and wait until phone flips back and finishes auto typing
        while (!propController.IsClipboardActive() && !propController.IsAnimating())
        {
            yield return null;
        }
        HideVisualsTemporarily();

        while (!propController.IsClipboardActive() || propController.IsAnimating() || uiController.IsAutoTypingPreset)
        {
            yield return null;
        }

        // step 4 highlight send button rotated with clipboard and wait for player to send
        CurrentStep = TutorialStep.ClickSend;
        LockControlsForStep();
        RectTransform sendRt = uiController.SendButtonRect;
        string sendMsg = IsMobileNow()
            ? "Tap SEND to reply!"
            : "Click SEND or press ENTER!";
        ShowStep(
            sendRt,
            sendMsg,
            CalloutSide.Left,
            Vector2.left,
            showContinueArrow: false,
            pad: 12f);

        while (CurrentStep == TutorialStep.ClickSend)
        {
            yield return null;
        }

        // step 5 hide overlay while mr tan delivers the preset reply and trust rises
        HideVisualsTemporarily();
        while (!presetReplyFinished)
        {
            yield return null;
        }

        yield return new WaitForSeconds(0.28f);

        // step 6 highlight trust meter cleanly with compact box right beside it
        CurrentStep = TutorialStep.ExplainTrust;
        RectTransform trustRt = trustMeter != null ? trustMeter.MeterRect : null;
        ShowStep(
            trustRt,
            "Trust went up! Fill the bar to win!",
            CalloutSide.Right,
            Vector2.right,
            showContinueArrow: true,
            pad: 10f);

        yield return WaitForAnyAdvanceInput();

        // bring clipboard back up for step 7 freedom outro
        HideVisualsTemporarily();
        onReturnToClipboard?.Invoke();

        yield return null;
        while (propController.IsAnimating() || !propController.IsClipboardActive())
        {
            yield return null;
        }

        // step 7 reassure player they can freely type anything on clipboard or use phone anytime
        CurrentStep = TutorialStep.FreePlayOutro;
        LockControlsForStep();
        uiController.DeactivateInputField();
        string freeMsg = IsMobileNow()
            ? "Type anything here, or open phone anytime!"
            : "Type anything here, or press TAB anytime!";
        ShowStep(
            inputRt,
            freeMsg,
            CalloutSide.Above,
            Vector2.up,
            showContinueArrow: true,
            pad: 12f);

        yield return WaitForAnyAdvanceInput();

        // finish tutorial cleanly and restore mouse parallax and full controls
        CurrentStep = TutorialStep.Done;
        trackedTarget = null;
        DestroyOverlay();
        RestoreAllControls();
        SetParallaxEnabled(true);
        onCompleted?.Invoke();
    }

    public void AdvanceToWaitingForReply()
    {
        if (CurrentStep == TutorialStep.ClickSend)
        {
            CurrentStep = TutorialStep.WaitForPresetReply;
            presetReplyFinished = false;
        }
    }

    private IEnumerator WaitForAnyAdvanceInput()
    {
        yield return new WaitForSecondsRealtime(0.22f);
        while (true)
        {
            if (AnyAdvancePressed()) break;
            yield return null;
        }
        PlayCue(1.12f);
    }

    private static bool AnyAdvancePressed()
    {
        if (OHPopup.IsOpen || PauseMenu.IsPaused) return false;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
        if (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame ||
            Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame ||
            Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame))
            return true;
        return false;
#else
        return Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) ||
            Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F);
#endif
    }

    private void LockControlsForStep()
    {
        if (uiController == null) return;
        switch (CurrentStep)
        {
            case TutorialStep.IntroClipboard:
            case TutorialStep.FreePlayOutro:
                uiController.SetSendButtonInteractable(false);
                uiController.SetPhoneSlideButtonInteractable(false);
                uiController.SetPresetButtonsInteractableMask(-2);
                break;
            case TutorialStep.PressTabForPhone:
                uiController.SetSendButtonInteractable(false);
                uiController.SetPhoneSlideButtonInteractable(true);
                uiController.SetPresetButtonsInteractableMask(-2);
                break;
            case TutorialStep.PickPhoneOption:
                uiController.SetSendButtonInteractable(false);
                uiController.SetPhoneSlideButtonInteractable(false);
                uiController.SetPresetButtonsInteractableMask(requiredPresetIndex);
                break;
            case TutorialStep.ClickSend:
                uiController.SetSendButtonInteractable(true);
                uiController.SetPhoneSlideButtonInteractable(false);
                uiController.SetPresetButtonsInteractableMask(-2);
                break;
        }
    }

    private void RestoreAllControls()
    {
        if (uiController == null) return;
        uiController.SetSendButtonInteractable(true);
        uiController.SetPhoneSlideButtonInteractable(true);
        uiController.SetPresetButtonsInteractableMask(-1);
    }

    private void SetParallaxEnabled(bool enabled)
    {
        if (parallaxes == null || parallaxes.Length == 0)
        {
            parallaxes = FindObjectsByType<LLM_Minigame_MouseParallax>(FindObjectsSortMode.None);
        }
        for (int i = 0; i < parallaxes.Length; i++)
        {
            if (parallaxes[i] != null) parallaxes[i].SetActive(enabled);
        }
    }

    private void BuildOverlay()
    {
        DestroyOverlay();

        var go = new GameObject("LLM_TutorialOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(transform, false);
        overlayCanvas = go.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 45;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        overlayRoot = go.GetComponent<RectTransform>();

        // marching pixel highlight rectangle
        var hlGo = new GameObject("HighlightBox", typeof(RectTransform), typeof(Image));
        hlGo.transform.SetParent(overlayRoot, false);
        highlightBox = hlGo.GetComponent<RectTransform>();
        highlightBox.anchorMin = new Vector2(0.5f, 0.5f);
        highlightBox.anchorMax = new Vector2(0.5f, 0.5f);
        highlightImage = hlGo.GetComponent<Image>();
        highlightImage.raycastTarget = false;
        if (compareFrames[0] != null)
        {
            highlightImage.sprite = compareFrames[0];
            highlightImage.type = Image.Type.Sliced;
            highlightImage.color = Color.white;
        }
        else
        {
            highlightImage.color = new Color(Emerald.r, Emerald.g, Emerald.b, 0.35f);
        }

        // bouncing hand pointer
        var handGo = new GameObject("HandPointer", typeof(RectTransform), typeof(Image));
        handGo.transform.SetParent(overlayRoot, false);
        handRect = handGo.GetComponent<RectTransform>();
        handRect.anchorMin = new Vector2(0.5f, 0.5f);
        handRect.anchorMax = new Vector2(0.5f, 0.5f);
        handRect.sizeDelta = new Vector2(72f, 72f);
        handImage = handGo.GetComponent<Image>();
        handImage.sprite = handSprite;
        handImage.preserveAspect = true;
        handImage.raycastTarget = false;
        handImage.color = handSprite != null ? Color.white : Amber;

        // compact callout box positioned right next to each highlighted target
        var boxGo = new GameObject("CalloutBox", typeof(RectTransform), typeof(Image));
        boxGo.transform.SetParent(overlayRoot, false);
        calloutBox = boxGo.GetComponent<RectTransform>();
        calloutBox.anchorMin = new Vector2(0.5f, 0.5f);
        calloutBox.anchorMax = new Vector2(0.5f, 0.5f);
        calloutBox.sizeDelta = new Vector2(480f, 104f);
        var boxImg = boxGo.GetComponent<Image>();
        if (pillSprite != null)
        {
            boxImg.sprite = pillSprite;
            boxImg.type = Image.Type.Sliced;
            boxImg.color = Color.white;
        }
        else
        {
            boxImg.color = NavyBg;
        }
        boxImg.raycastTarget = false;

        var textGo = new GameObject("CalloutText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(calloutBox, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(24f, 14f);
        trt.offsetMax = new Vector2(-58f, -14f);
        calloutText = textGo.GetComponent<TextMeshProUGUI>();
        if (bodyFont != null) calloutText.font = bodyFont;
        calloutText.fontSize = 27f;
        calloutText.enableAutoSizing = true;
        calloutText.fontSizeMin = 19f;
        calloutText.fontSizeMax = 27f;
        calloutText.fontStyle = FontStyles.Bold;
        calloutText.color = Cream;
        calloutText.alignment = TextAlignmentOptions.Center;
        calloutText.raycastTarget = false;

        // crisp pixel triangle continue arrow pinned to bottom right clear of text
        var arrowGo = new GameObject("ContinueArrow", typeof(RectTransform), typeof(Image));
        arrowGo.transform.SetParent(calloutBox, false);
        continueArrowRect = arrowGo.GetComponent<RectTransform>();
        continueArrowRect.anchorMin = new Vector2(1f, 0f);
        continueArrowRect.anchorMax = new Vector2(1f, 0f);
        continueArrowRect.pivot = new Vector2(1f, 0f);
        continueArrowRect.anchoredPosition = new Vector2(-18f, 14f);
        continueArrowRect.sizeDelta = new Vector2(28f, 20f);
        continueArrowImg = arrowGo.GetComponent<Image>();
        continueArrowImg.sprite = continueArrowSprite;
        continueArrowImg.preserveAspect = true;
        continueArrowImg.color = Color.white;
        continueArrowImg.raycastTarget = false;
        arrowGo.SetActive(false);
    }

    private void ShowStep(
        RectTransform target,
        string message,
        CalloutSide side,
        Vector2 pointerDir,
        bool showContinueArrow,
        float pad = 12f)
    {
        trackedTarget = target;
        calloutSide = side;
        handDirection = pointerDir.sqrMagnitude > 0.01f ? pointerDir.normalized : Vector2.up;
        highlightPad = pad;

        if (calloutBox != null)
        {
            calloutBox.gameObject.SetActive(true);
            calloutText.text = message;
            // keep text centered cleanly whether or not the right side arrow is visible
            var trt = calloutText.rectTransform;
            trt.offsetMin = new Vector2(22f, 12f);
            trt.offsetMax = new Vector2(showContinueArrow ? -56f : -22f, -12f);
            StartCoroutine(SlamIn(calloutBox, 1.12f, 0.16f));
        }

        if (continueArrowRect != null)
            continueArrowRect.gameObject.SetActive(showContinueArrow);

        bool hasTarget = target != null;
        if (highlightBox != null) highlightBox.gameObject.SetActive(hasTarget);
        if (handRect != null) handRect.gameObject.SetActive(hasTarget);

        UpdateTargetTracking();
        if (hasTarget && highlightBox != null) StartCoroutine(SlamIn(highlightBox, 1.12f, 0.16f));
        PlayCue(1.06f);
    }

    private void HideVisualsTemporarily()
    {
        trackedTarget = null;
        if (highlightBox != null) highlightBox.gameObject.SetActive(false);
        if (handRect != null) handRect.gameObject.SetActive(false);
        if (calloutBox != null) calloutBox.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (overlayRoot == null) return;

        // animate marching pixel highlight frames
        if (highlightImage != null && highlightImage.gameObject.activeInHierarchy && compareFrames[0] != null && compareFrames[1] != null)
        {
            marchTimer += Time.unscaledDeltaTime;
            if (marchTimer >= 0.22f)
            {
                marchTimer = 0f;
                marchFrame = 1 - marchFrame;
                highlightImage.sprite = compareFrames[marchFrame];
            }
        }

        // bob continue arrow up and down when waiting for click or key advance
        if (continueArrowRect != null && continueArrowRect.gameObject.activeInHierarchy)
        {
            float bobY = Mathf.Sin(Time.unscaledTime * 6.5f) * 5f;
            continueArrowRect.anchoredPosition = new Vector2(-18f, 16f + bobY);
        }

        UpdateTargetTracking();
    }

    private void UpdateTargetTracking()
    {
        if (trackedTarget == null || highlightBox == null || overlayRoot == null) return;
        if (!trackedTarget.gameObject.activeInHierarchy) return;

        ProjectOrientedRect(trackedTarget, out Vector2 center, out float width, out float height, out float angleDeg, out Rect aabb);

        float boxW = Mathf.Max(56f, width + highlightPad * 2f);
        float boxH = Mathf.Max(48f, height + highlightPad * 2f);
        highlightBox.anchoredPosition = center;
        highlightBox.sizeDelta = new Vector2(boxW, boxH);
        highlightBox.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

        if (handRect != null && handRect.gameObject.activeInHierarchy)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector2 rightAxis = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            Vector2 upAxis = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad));
            Vector2 worldDir = (rightAxis * handDirection.x + upAxis * handDirection.y).normalized;

            float halfExtent = Mathf.Abs(handDirection.x) * (boxW * 0.5f) + Mathf.Abs(handDirection.y) * (boxH * 0.5f);
            float bob = Mathf.Sin(Time.unscaledTime * 7f) * 8f;
            handRect.anchoredPosition = center + worldDir * (halfExtent + 44f + bob);

            Vector2 towardTarget = -worldDir;
            float handAngle = Mathf.Atan2(towardTarget.y, towardTarget.x) * Mathf.Rad2Deg - 90f;
            handRect.localRotation = Quaternion.Euler(0f, 0f, handAngle);
        }

        // place callout right beside the highlighted target clear of hand pointer and other ui
        if (calloutBox != null && calloutBox.gameObject.activeInHierarchy)
        {
            float cw = calloutBox.sizeDelta.x;
            float ch = calloutBox.sizeDelta.y;
            float gap = 92f;
            Vector2 pos = center;

            switch (calloutSide)
            {
                case CalloutSide.Above:
                    pos = new Vector2(aabb.center.x, aabb.yMax + ch * 0.5f + gap);
                    break;
                case CalloutSide.Below:
                    pos = new Vector2(aabb.center.x, aabb.yMin - ch * 0.5f - gap);
                    break;
                case CalloutSide.Left:
                    pos = new Vector2(aabb.xMin - cw * 0.5f - gap, aabb.center.y);
                    break;
                case CalloutSide.Right:
                    pos = new Vector2(aabb.xMax + cw * 0.5f + gap, aabb.center.y);
                    break;
            }

            float halfRootW = overlayRoot.rect.width * 0.5f;
            float halfRootH = overlayRoot.rect.height * 0.5f;
            float margin = 28f;
            pos.x = Mathf.Clamp(pos.x, -halfRootW + cw * 0.5f + margin, halfRootW - cw * 0.5f - margin);
            pos.y = Mathf.Clamp(pos.y, -halfRootH + ch * 0.5f + margin, halfRootH - ch * 0.5f - margin);
            calloutBox.anchoredPosition = pos;
        }
    }

    private void ProjectOrientedRect(RectTransform target, out Vector2 center, out float width, out float height, out float angleDeg, out Rect aabb)
    {
        Vector3[] worldCorners = new Vector3[4];
        target.GetWorldCorners(worldCorners);

        Canvas srcCanvas = target.GetComponentInParent<Canvas>();
        Camera srcCam = (srcCanvas != null && srcCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? srcCanvas.worldCamera
            : null;

        Vector2[] pts = new Vector2[4];
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(srcCam, worldCorners[i]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(overlayRoot, screenPt, null, out pts[i]);
            if (pts[i].x < min.x) min.x = pts[i].x;
            if (pts[i].y < min.y) min.y = pts[i].y;
            if (pts[i].x > max.x) max.x = pts[i].x;
            if (pts[i].y > max.y) max.y = pts[i].y;
        }

        aabb = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        center = (pts[0] + pts[1] + pts[2] + pts[3]) * 0.25f;
        Vector2 bottomEdge = pts[3] - pts[0];
        Vector2 leftEdge = pts[1] - pts[0];
        width = bottomEdge.magnitude;
        height = leftEdge.magnitude;
        angleDeg = Mathf.Atan2(bottomEdge.y, bottomEdge.x) * Mathf.Rad2Deg;
    }

    private IEnumerator SlamIn(RectTransform rt, float startScale, float dur)
    {
        if (rt == null) yield break;
        float t = 0f;
        while (t < dur && rt != null)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dur);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            float s = Mathf.Lerp(startScale, 1f, ease);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        if (rt != null) rt.localScale = Vector3.one;
    }

    private void PlayCue(float pitch)
    {
        var ga = GameAudio.Instance;
        if (ga != null)
        {
            var clip = ga.dialogueBlip != null ? ga.dialogueBlip : ga.uiClick;
            if (clip != null) { ga.Play(clip, 0.22f, pitch); return; }
        }
        LLM_Minigame_AudioManager.Instance?.PlayButtonClick();
    }

    private void DestroyOverlay()
    {
        if (overlayCanvas != null) Destroy(overlayCanvas.gameObject);
        overlayCanvas = null;
        overlayRoot = null;
        highlightBox = null;
        highlightImage = null;
        handRect = null;
        handImage = null;
        calloutBox = null;
        calloutText = null;
        continueArrowRect = null;
        continueArrowImg = null;
    }

    private void OnDestroy()
    {
        SetParallaxEnabled(true);
        DestroyOverlay();
    }
}
