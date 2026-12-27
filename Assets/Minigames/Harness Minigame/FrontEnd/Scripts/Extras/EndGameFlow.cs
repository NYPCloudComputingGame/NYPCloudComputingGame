using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// after the 3 required quests reach 100 percent players meet bez in the lobby.
// bez first offers the bonus harness game (skipped if it is already done), then the hall of fame or log out
public class EndGameFlow : MonoBehaviour
{
    public static EndGameFlow Instance { get; private set; }
    public static bool PendingAsk;              // set when the last quest is finished; handled once back on the map
    public static bool Announced { get; private set; }         // the "meet Nimbus" card was shown for this visitor
    public static bool WaitingForNimbus { get; private set; }   // all done: go talk to Nimbus in the lobby
    public const string MeetNimbus = "Meet Nimbus";             // MapArea on the lobby Nimbus (guide path target)
    public static bool HallLocked { get; private set; }   // in the Hall of Fame for the final minutes: no teleports out
    public static bool BonusAccepted { get; private set; }   // said yes to the Harness bonus: ask about the courses when back
    public static float HallSeconds = 180f;

    float endsAt;
    readonly System.Collections.Generic.List<GameObject> hiddenPads = new System.Collections.Generic.List<GameObject>();
    TextMeshProUGUI timerText;
    GameObject timerRoot;
    bool asking;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (Instance != null) return;
        var go = new GameObject("[EndGameFlow]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EndGameFlow>();
    }

    // called by QuestNavigator once the map has loaded after the last quest
    public static void AskSoon()
    {
        if (Instance != null && !Instance.asking) Instance.StartCoroutine(Instance.AskWhenFree());
    }

    IEnumerator AskWhenFree()
    {
        asking = true;
        yield return new WaitForSecondsRealtime(1.2f);
        // wait for the sign-up pop-up / any card to be closed first
        while (OHPopup.IsOpen || (FrontEndUI.Instance != null && FrontEndUI.Instance.frontEndRoot != null && FrontEndUI.Instance.frontEndRoot.activeSelf))
            yield return new WaitForSecondsRealtime(0.3f);
        asking = false;
        if (!PendingAsk) yield break;
        PendingAsk = false;
        if (Announced || HallLocked) yield break;
        Announced = true;
        WaitingForNimbus = true;
        // offer go to bez try build a website bonus if unfinished or stay here
        if (BonusLeft())
        {
            OHPopup.Ask3("ALL QUESTS COMPLETE!",
                "You brought the NYP Cloud back to 100%! Nice work.\n\n" +
                "Head back to <b>Bez in the Lobby</b> to wrap up, or try Ashley's bonus <b>Build a Website</b> station.",
                "Go to Bez", "Build a Website", "Stay here",
                TeleportToNimbus,
                TeleportToBonusHarness,
                () => { if (QuestNavigator.Instance != null) QuestNavigator.Instance.Track(MeetNimbus); });
        }
        else
        {
            OHPopup.Ask("ALL QUESTS COMPLETE!",
                "You brought the NYP Cloud back to 100%! Nice work.\n\n" +
                "Head back to <b>Bez in the Lobby</b> to wrap up your visit.",
                "Go to Bez", "Stay here",
                TeleportToNimbus,
                () => { if (QuestNavigator.Instance != null) QuestNavigator.Instance.Track(MeetNimbus); });
        }
    }

    public static void TeleportToBonusHarness()
    {
        BonusAccepted = true;
        WaitingForNimbus = true;
        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null) qp.CollapseForTeleport();
        var nav = QuestNavigator.Instance;
        var area = MapArea.ForQuest("Harness Game");
        if (area != null)
        {
            PlayerTeleport.To(area.SpawnPosition, area.areaName, true);
            if (nav != null) nav.Track("Harness Game");
        }
        else if (nav != null) nav.GoToQuest("Harness Game");
    }

    public static void TeleportToNimbus()
    {
        // hide quest menu before starting the teleport wipe just like clicking a quest row
        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null) qp.CollapseForTeleport();

        var nav = QuestNavigator.Instance;
        var area = MapArea.ForQuest(MeetNimbus);
        if (area != null)
        {
            PlayerTeleport.To(area.SpawnPosition + new Vector3(0f, -1.3f, 0f), "Lobby", true);
            if (nav != null) nav.Track(MeetNimbus);
        }
        else if (nav != null)
        {
            nav.GoToQuest(MeetNimbus);
        }
    }

    // NimbusFinish (lobby Nimbus): the chat after finishing everything ends -> the Hall of Fame choice
    public static void NimbusTalked()
    {
        if (!WaitingForNimbus || Instance == null || HallLocked) return;
        WaitingForNimbus = false;
        if (QuestNavigator.Instance != null && QuestNavigator.Instance.TrackedQuest == MeetNimbus) QuestNavigator.Instance.Track(null);
        Instance.StartCoroutine(Instance.AskChoice());
    }

    IEnumerator AskChoice()
    {
        yield return new WaitForSecondsRealtime(0.3f);
        if (BonusLeft()) AskBonus(); else AskCourses();
    }

    static bool BonusLeft()
    {
        var qm = QuestManager.Instance;
        return qm != null && qm.quests.Exists(q => QuestManager.IsOptional(q) && !q.completed && qm.IsUnlocked(q));
    }

    // 1. the optional Build a Website bonus game
    void AskBonus()
    {
        OHPopup.Ask("BONUS GAME?",
            "Thanks for saving our Open House showcase!\n\n" +
            "Want to visit Ashley for the optional <b>Build a Website</b> station? You give an AI clear rules to rebuild our booth website.",
            "Go to Ashley", "No thanks",
            TeleportToBonusHarness,
            () => StartCoroutine(AfterPopup(AskCourses)));
    }

    static bool IsMobile() => DeviceDetect.IsMobile || MobileControls.IsMobileActive || BuildFlavor.PhoneControls;

    // 2. show hall of fame or end game choice after bez ending talk
    void AskCourses()
    {
        WaitingForNimbus = false;
        BonusAccepted = false;
        string body = IsMobile()
            ? "Want to visit the Hall of Fame and explore NYP's School of Information Technology courses?\n\n" +
              "Pick any course from the list to jump in and read about it at your own pace, or end and log out whenever you are ready."
            : "Want to visit the Hall of Fame and explore NYP's School of Information Technology courses?\n\n" +
              "Pick any course from the list to jump in and read about it. You'll have " +
              Mathf.RoundToInt(HallSeconds / 60f) + " minutes, or you can end and log out now.";
        OHPopup.Ask("EXPLORE THE HALL OF FAME?",
            body,
            "Go to Hall of Fame", "End / Log Out", StartHall, () => EndGame("Thanks for playing!"));
    }

    // QuestNavigator: back on the map after the bonus game (finished or not) -> ask about the hall of fame
    public static void AfterBonus()
    {
        if (!BonusAccepted || Instance == null || HallLocked) return;
        BonusAccepted = false;
        Instance.StartCoroutine(Instance.AfterPopup(Instance.AskCourses, 1.2f));
    }

    // waits until no card / home screen is showing, then runs the next question
    IEnumerator AfterPopup(System.Action next, float delay = 0.2f)
    {
        yield return new WaitForSecondsRealtime(delay);
        while (OHPopup.IsOpen || (FrontEndUI.Instance != null && FrontEndUI.Instance.frontEndRoot != null && FrontEndUI.Instance.frontEndRoot.activeSelf))
            yield return new WaitForSecondsRealtime(0.3f);
        next();
    }

    void StartHall()
    {
        // mobile visitors explore freely with no countdown timer or forced logout
        if (IsMobile())
        {
            HallLocked = false;
            ShowTimer(false);
            if (QuestNavigator.Instance != null) QuestNavigator.Instance.GoToHallOfFame();
            return;
        }
        HallLocked = true;
        endsAt = Time.unscaledTime + HallSeconds;
        // no way back out: hide the teleport pads (they come back when the game resets)
        hiddenPads.Clear();
        foreach (var t in FindObjectsByType<ZoneTeleporter>(FindObjectsSortMode.None)) { t.gameObject.SetActive(false); hiddenPads.Add(t.gameObject); }
        ShowTimer(true);
        if (QuestNavigator.Instance != null) QuestNavigator.Instance.GoToHallOfFame();
    }

    void Update()
    {
        if (!HallLocked) return;
        float left = endsAt - Time.unscaledTime;
        if (timerText != null)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(left));
            timerText.text = "HALL OF FAME  " + (s / 60) + ":" + (s % 60).ToString("00") + " left";
            timerText.color = s <= 30 && (s % 2 == 0) ? new Color32(255, 120, 120, 255) : new Color32(255, 214, 90, 255);
        }
        if (left <= 0f) EndGame("Time's up!");
    }

    void EndGame(string title)
    {
        HallLocked = false;
        ShowTimer(false);
        if (OHPopup.Current != null) OHPopup.Current.Close(false);
        OHPopup.Show(title.ToUpper(),
            "Thanks for visiting NYP's School of Information Technology Open House!\n\nThe game is resetting for the next visitor.",
            null, 0f, 5f, "OK", () => { if (PauseMenu.Instance != null) PauseMenu.Instance.NewVisitor(); });
    }

    // pause menu "New visitor" (and the end of the game) clear everything
    public static void ResetState()
    {
        PendingAsk = false;
        HallLocked = false;
        WaitingForNimbus = false;
        BonusAccepted = false;
        Announced = false;
        if (Instance == null) return;
        Instance.ShowTimer(false);
        foreach (var p in Instance.hiddenPads) if (p != null) p.SetActive(true);
        Instance.hiddenPads.Clear();
    }

    void ShowTimer(bool on)
    {
        if (on && timerRoot == null)
        {
            timerRoot = new GameObject("[Hall Timer]", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            timerRoot.transform.SetParent(transform, false);
            var c = timerRoot.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 330;
            var sc = timerRoot.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            var bg = OHPopup.Rect("Bg", timerRoot.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(560, 64));
            bg.gameObject.AddComponent<Image>().color = new Color32(20, 27, 46, 230);
            timerText = OHPopup.Text("Time", bg, "", 34, new Color32(255, 214, 90, 255), TextAlignmentOptions.Center);
            OHPopup.Place(timerText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            timerText.fontStyle = FontStyles.Bold;
        }
        if (timerRoot != null) timerRoot.SetActive(on);
    }

    // used by teleporters / the map / the quest panel while the visitor is in the Hall for the final minutes
    public static bool BlockTeleport()
    {
        if (!HallLocked) return false;
        if (QuestNavigator.Instance != null) QuestNavigator.Instance.ShowBanner("The Hall of Fame is your final stop - enjoy!");
        return true;
    }
}
