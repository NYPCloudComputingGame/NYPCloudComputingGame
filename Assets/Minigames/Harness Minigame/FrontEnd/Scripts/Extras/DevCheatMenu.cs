using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// context aware developer cheat menu toggled by holding f6 f7 and f8 together
public class DevCheatMenu : MonoBehaviour
{
    public static DevCheatMenu Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.panelRoot != null && Instance.panelRoot.activeSelf;

    GameObject canvasGo;
    GameObject panelRoot;
    RectTransform buttonList;
    TextMeshProUGUI statusText;
    TMP_FontAsset font;
    bool chordWasDown;

    static readonly Color Bg = new Color32(14, 19, 34, 245);
    static readonly Color BtnBg = new Color32(36, 48, 80, 255);
    static readonly Color Accent = new Color32(245, 192, 74, 255);
    static readonly Color Cream = new Color32(251, 246, 233, 255);
    static readonly Color Muted = new Color32(158, 172, 206, 255);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("[DevCheatMenu]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<DevCheatMenu>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (IsOpen) Close();
    }

    void Update()
    {
        bool chordDown = IsChordHeld();
        if (chordDown && !chordWasDown)
        {
            if (IsOpen) Close();
            else Open();
        }
        chordWasDown = chordDown;

        if (IsOpen && EscapePressed())
            Close();
    }

    static bool IsChordHeld()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.f6Key.isPressed && k.f7Key.isPressed && k.f8Key.isPressed;
#else
        return Input.GetKey(KeyCode.F6) && Input.GetKey(KeyCode.F7) && Input.GetKey(KeyCode.F8);
#endif
    }

    static bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    void Open()
    {
        EnsureUI();
        RebuildButtons();
        panelRoot.SetActive(true);
    }

    void Close()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    void EnsureUI()
    {
        if (canvasGo != null) return;
        font = Resources.Load<TMP_FontAsset>("OHFont SDF");

        canvasGo = new GameObject("DevCheatCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        panelRoot = new GameObject("CheatPanel", typeof(RectTransform), typeof(Image));
        panelRoot.transform.SetParent(canvasGo.transform, false);
        var prt = panelRoot.GetComponent<RectTransform>();
        prt.anchorMin = new Vector2(0.5f, 0.5f);
        prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = new Vector2(920f, 620f);
        prt.anchoredPosition = Vector2.zero;
        panelRoot.GetComponent<Image>().color = Bg;

        var title = MakeText("Title", prt, "DEV CHEAT MENU  (F6+F7+F8)", 26f, Accent, TextAlignmentOptions.Center);
        var trt = title.rectTransform;
        trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0.5f, 1f); trt.anchoredPosition = new Vector2(0f, -16f); trt.sizeDelta = new Vector2(-40f, 38f);

        statusText = MakeText("Status", prt, "", 17f, Muted, TextAlignmentOptions.Center);
        var srt = statusText.rectTransform;
        srt.anchorMin = new Vector2(0f, 1f); srt.anchorMax = new Vector2(1f, 1f);
        srt.pivot = new Vector2(0.5f, 1f); srt.anchoredPosition = new Vector2(0f, -56f); srt.sizeDelta = new Vector2(-40f, 30f);

        var listGo = new GameObject("ButtonGrid", typeof(RectTransform), typeof(GridLayoutGroup));
        listGo.transform.SetParent(prt, false);
        buttonList = listGo.GetComponent<RectTransform>();
        buttonList.anchorMin = new Vector2(0f, 0f); buttonList.anchorMax = new Vector2(1f, 1f);
        buttonList.offsetMin = new Vector2(28f, 84f); buttonList.offsetMax = new Vector2(-28f, -96f);
        var grid = listGo.GetComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        grid.cellSize = new Vector2(424f, 64f);
        grid.spacing = new Vector2(16f, 14f);
        grid.childAlignment = TextAnchor.UpperCenter;

        var closeBtn = MakeButton("Close", prt, "CLOSE  (ESC)", new Color32(160, 56, 68, 255), Close);
        var crt = closeBtn.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(0.5f, 0f); crt.anchorMax = new Vector2(0.5f, 0f);
        crt.pivot = new Vector2(0.5f, 0f); crt.anchoredPosition = new Vector2(0f, 18f); crt.sizeDelta = new Vector2(260f, 48f);

        panelRoot.SetActive(false);
    }

    void RebuildButtons()
    {
        for (int i = buttonList.childCount - 1; i >= 0; i--)
            Destroy(buttonList.GetChild(i).gameObject);

        string scene = SceneManager.GetActiveScene().name;
        var nav = QuestNavigator.Instance;
        string mapScene = nav != null ? nav.mapSceneName : "newmap";
        bool inMap = scene == mapScene;
        bool inMainMenu = FrontEndUI.Instance != null && FrontEndUI.Instance.frontEndRoot != null && FrontEndUI.Instance.frontEndRoot.activeInHierarchy;
        bool busy = ScreenFader.IsTransitioning;

        statusText.text = "Scene: " + scene + (inMainMenu ? "  |  Main Menu" : "  |  In Game");

        if (busy)
        {
            AddLabel("Transition in progress. Wait a moment...");
            return;
        }

        if (inMainMenu)
        {
            AddCheat("Reset Visitor Progress (Guest)", () =>
            {
                if (PauseMenu.Instance != null) PauseMenu.Instance.NewVisitor();
                else CampusStoryDirector.ResetForNewVisitor();
                Close();
            });
            AddCheat("Toggle Mobile / Desktop Controls", ToggleMobileMode);
            return;
        }

        if (inMap)
        {
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning)
            {
                AddCheat("Force Stop Active Dialogue", () =>
                {
                    DialogueManager.Instance.ForceStopForSceneChange();
                    Close();
                });
            }

            if (!CampusStoryDirector.IsQuestHudUnlocked)
            {
                AddCheat("Skip Opening & Unlock Quest Menu", () =>
                {
                    CampusStoryDirector.UnlockStoryProgressCheat();
                    Close();
                });
            }

            if (CampusClueSystem.CollectedCount < 3)
            {
                AddCheat("Collect All 3 Campus Clues (" + CampusClueSystem.CollectedCount + "/3)", () =>
                {
                    CampusClueSystem.CollectAllCluesCheat();
                    RebuildButtons();
                });
            }

            var qm = QuestManager.Instance;
            if (qm != null)
            {
                var nextMain = qm.quests.Find(q => q.type == QuestType.Main && !QuestManager.IsOptional(q) && !q.completed);
                if (nextMain != null)
                {
                    AddCheat("Complete Next Quest: " + QuestManager.Shown(nextMain.questName), () =>
                    {
                        qm.CompleteQuest(nextMain.questName);
                        if (WinnerRoom.Unlocked && !EndGameFlow.Announced)
                        {
                            EndGameFlow.PendingAsk = true;
                            EndGameFlow.AskSoon();
                        }
                        Close();
                    });

                    AddCheat("Complete All 3 Main Quests (100%)", () =>
                    {
                        CampusStoryDirector.UnlockStoryProgressCheat();
                        foreach (var q in qm.quests)
                            if (q.type == QuestType.Main && !QuestManager.IsOptional(q) && !q.completed)
                                qm.CompleteQuest(q.questName);
                        EndGameFlow.PendingAsk = true;
                        EndGameFlow.AskSoon();
                        Close();
                    });
                }

                if (!qm.IsCompleted("Harness Game"))
                {
                    AddCheat("Complete Bonus: Build a Website", () =>
                    {
                        qm.CompleteQuest("Harness Game");
                        RebuildButtons();
                    });
                }
            }

            if (!EndGameFlow.HallLocked && !OHPopup.IsOpen)
            {
                AddCheat("Teleport to Bez (Lobby)", () =>
                {
                    Close();
                    EndGameFlow.TeleportToNimbus();
                });

                if (WinnerRoom.Unlocked)
                {
                    AddCheat("Teleport to Hall of Fame", () =>
                    {
                        Close();
                        if (QuestNavigator.Instance != null) QuestNavigator.Instance.GoToHallOfFame();
                    });
                }
            }

            AddCheat("Open SUMO Preview", () => { Close(); SumoEmbed.Open(SumoSettings.Url); });
            AddCheat("Reset All Progress (New Visitor)", () =>
            {
                Close();
                if (PauseMenu.Instance != null) PauseMenu.Instance.NewVisitor();
            });
            return;
        }

        // minigame specific cheats
        if (scene == "LLM_Minigame")
        {
            var mgr = FindFirstObjectByType<LLM_Minigame_Manager>();
            if (mgr != null)
            {
                if (mgr.IsTutorialRunning)
                    AddCheat("Skip Tutorial", () => { mgr.CheatSkipTutorial(); Close(); });
                AddCheat("+30 Trust", () => { mgr.CheatAddTrust(30f); Close(); });
                AddCheat("Instant Win (100% Trust)", () => { mgr.CheatAddTrust(100f); Close(); });
            }
        }
        else if (scene == "AlgorithmChef")
        {
            AddCheat("Instant Win Career Match", () => { Close(); QuestNavigator.FinishQuest("Wire Game"); });
        }
        else if (scene == "FileTransferGame" || scene == "CutTheWires")
        {
            AddCheat("Instant Win Stop the Hack", () => { Close(); QuestNavigator.FinishQuest("Download/Upload Game"); });
        }
        else if (scene == "Harness_Minigame")
        {
            AddCheat("Instant Win Build a Website", () => { Close(); QuestNavigator.FinishQuest("Harness Game"); });
        }

        AddCheat("Exit Minigame Safely", () => { Close(); QuestNavigator.ExitToMap(); });
        AddCheat("Toggle Mobile / Desktop Controls", ToggleMobileMode);
    }

    void ToggleMobileMode()
    {
        MobileControls.SetMobileMode(!MobileControls.IsMobileActive);
        Close();
    }

    void AddLabel(string text)
    {
        var t = MakeText("Info", buttonList, text, 20f, Cream, TextAlignmentOptions.Center);
        var le = t.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 44f;
    }

    void AddCheat(string label, Action action)
    {
        var btn = MakeButton("Cheat_" + label, buttonList, label, BtnBg, action);
        var le = btn.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 50f;
    }

    Button MakeButton(string name, Transform parent, string label, Color bg, Action onClick)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = bg;
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        var cols = btn.colors;
        cols.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
        cols.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        btn.colors = cols;
        btn.onClick.AddListener(() => onClick?.Invoke());

        var txt = MakeText("Label", go.transform, label, 20f, Cream, TextAlignmentOptions.Center);
        txt.enableAutoSizing = true;
        txt.fontSizeMin = 15f;
        txt.fontSizeMax = 20f;
        var rt = txt.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(12f, 4f); rt.offsetMax = new Vector2(-12f, -4f);
        return btn;
    }

    TextMeshProUGUI MakeText(string name, Transform parent, string content, float size, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = content;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.fontStyle = FontStyles.Bold;
        t.raycastTarget = false;
        return t;
    }
}
