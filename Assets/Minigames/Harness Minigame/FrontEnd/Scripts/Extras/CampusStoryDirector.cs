using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CampusStoryDirector : MonoBehaviour
{
    public static CampusStoryDirector Instance { get; private set; }
    public static bool IsOpeningCutsceneRunning { get; private set; }
    public static bool IsQuestHudUnlocked { get; private set; } = false;
    public static bool IsFullTeleportUnlocked { get; private set; } = false;
    public static bool ShowQuestOpenPrompt { get; private set; }
    public static bool ShowMinimapGuideHint { get; private set; }

    static bool playedOpeningThisSession;
    static bool playedCorridorTip;
    static bool playedIntersectionCutscene;
    static bool talkedToLobbyNimbus;
    const float AfterOpeningPause = 0.9f;
    static bool playedHarnessUnlockLine;
    static bool appliedNimbusEnding;
    static string storyPlayerId;      // who the flags above belong to (a different login starts their own story)

    // remembers that this player already met Nimbus, so a page refresh doesn't replay the opening
    static string PlayerId => AccountManager.LoggedIn ? AccountManager.Current.email : "guest";
    static string MetNimbusKey(string id) => "nyp_oh_met_nimbus_" + id;
    static readonly HashSet<string> arrivedStations = new HashSet<string>();

    GameObject tempMrTanActor;
    GameObject tempNimbusActor;
    bool usingSceneCutsceneActors;
    Transform cachedPlayer;
    BoxCollider2D corridorTipTrigger;
    BoxCollider2D intersectionTrigger;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("[CampusStoryDirector]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<CampusStoryDirector>();
    }

    public static void ResetForNewVisitor()
    {
        playedOpeningThisSession = false;
        playedCorridorTip = false;
        playedIntersectionCutscene = false;
        talkedToLobbyNimbus = false;
        playedHarnessUnlockLine = false;
        appliedNimbusEnding = false;
        storyPlayerId = null;
        PlayerPrefs.DeleteKey(MetNimbusKey("guest"));
        PlayerPrefs.Save();
        arrivedStations.Clear();
        CutTheWiresGame.ResetSessionFlags();
        IsOpeningCutsceneRunning = false;
        IsQuestHudUnlocked = false;
        IsFullTeleportUnlocked = false;
        ShowQuestOpenPrompt = false;
        ShowMinimapGuideHint = false;
        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null) qp.ResetForNewVisitor();
        if (Instance != null)
        {
            Instance.StopAllCoroutines();
            Instance.CleanupTempActors();
        }
    }

    public static void DismissQuestOpenPrompt()
    {
        ShowQuestOpenPrompt = false;
    }

    public static void UnlockStoryProgressCheat()
    {
        if (Instance != null)
        {
            Instance.StopAllCoroutines();
            Instance.CleanupTempActors();
        }
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning)
            DialogueManager.Instance.ForceStopForSceneChange();
        playedOpeningThisSession = true;
        playedCorridorTip = true;
        playedIntersectionCutscene = true;
        talkedToLobbyNimbus = true;
        IsOpeningCutsceneRunning = false;
        IsQuestHudUnlocked = true;
        IsFullTeleportUnlocked = true;
        ShowQuestOpenPrompt = false;
        ShowMinimapGuideHint = false;
        PlayerPrefs.SetInt(MetNimbusKey(PlayerId), 1);
        PlayerPrefs.Save();
        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null) qp.RevealCollapsedFromLeft();
    }

    public void CancelActiveRoutinesForMenu()
    {
        StopAllCoroutines();
        CleanupTempActors();
        IsOpeningCutsceneRunning = false;
        ShowMinimapGuideHint = false;
    }

    public static void OnLobbyNimbusTalked()
    {
        if (talkedToLobbyNimbus) return;
        talkedToLobbyNimbus = true;
        IsQuestHudUnlocked = true;
        IsFullTeleportUnlocked = true;
        ShowQuestOpenPrompt = true;
        ShowMinimapGuideHint = false;
        PlayerPrefs.SetInt(MetNimbusKey(PlayerId), 1);
        PlayerPrefs.Save();
        // reveal the quest menu tab and show the one time open prompt after talking to nimbus
        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null) qp.RevealCollapsedFromLeft();
        // clear nimbus guide objective once player has talked to him in the lobby
        if (QuestNavigator.Instance != null && QuestNavigator.Instance.TrackedQuest == EndGameFlow.MeetNimbus)
            QuestNavigator.Instance.Track(null);
        ApplyNpc("NPC - Lobby Guide", GetNimbusReminderLines());
    }

    void OnEnable()
    {
        FrontEndUI.OnGameStarted += OnGameStarted;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        FrontEndUI.OnGameStarted -= OnGameStarted;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        ApplyAllNpcScriptsInScene();
        TryTriggerIfGameActive();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        cachedPlayer = null;
        corridorTipTrigger = null;
        intersectionTrigger = null;
        ApplyAllNpcScriptsInScene();
        TryTriggerIfGameActive();
    }

    void TryTriggerIfGameActive()
    {
        // never auto start the game if main menu exists in the scene or is opening
        if (QuestNavigator.PendingReopenMinigames || FrontEndUI.IsMenuInputLocked) return;
        var fe = FrontEndUI.Instance ?? FindFirstObjectByType<FrontEndUI>(FindObjectsInactive.Include);
        if (fe != null) return;
        OnGameStarted();
    }

    void OnGameStarted()
    {
        // double check main menu is actually closed before starting gameplay
        if (QuestNavigator.PendingReopenMinigames) return;
        var fe = FrontEndUI.Instance;
        if (fe != null && fe.frontEndRoot != null && fe.frontEndRoot.activeInHierarchy) return;

        // someone else logged in on this device: their story starts from their own save, not the last player's
        if (storyPlayerId != null && storyPlayerId != PlayerId && !IsOpeningCutsceneRunning)
        {
            playedOpeningThisSession = playedCorridorTip = playedIntersectionCutscene = false;
            talkedToLobbyNimbus = playedHarnessUnlockLine = appliedNimbusEnding = false;
            arrivedStations.Clear();
        CutTheWiresGame.ResetSessionFlags();
        }
        if (playedOpeningThisSession || IsOpeningCutsceneRunning) return;

        var nav = QuestNavigator.Instance;
        string mapScene = nav != null ? nav.mapSceneName : "newmap";
        if (SceneManager.GetActiveScene().name != mapScene) return;

        var qm = QuestManager.Instance;
        storyPlayerId = PlayerId;
        bool hasProgress = qm != null && qm.quests.Exists(q => q.completed);
        if (hasProgress || PlayerPrefs.GetInt(MetNimbusKey(PlayerId), 0) == 1)
        {
            playedOpeningThisSession = true;
            playedCorridorTip = true;
            playedIntersectionCutscene = true;
            talkedToLobbyNimbus = true;
            IsQuestHudUnlocked = true;
            IsFullTeleportUnlocked = true;
            ShowQuestOpenPrompt = false;
            return;
        }

        // keep quest menu hidden until player talks to nimbus in the lobby
        playedOpeningThisSession = true;
        playedCorridorTip = true;
        IsOpeningCutsceneRunning = true;
        IsQuestHudUnlocked = false;
        IsFullTeleportUnlocked = false;
        ShowQuestOpenPrompt = false;
        ShowMinimapGuideHint = false;
        StartCoroutine(PlayCorridorOpeningRoutine());
    }

    void Update()
    {
        if (!playedOpeningThisSession || IsOpeningCutsceneRunning) return;
        if (ScreenFader.IsTransitioning || QuestNavigator.PendingReopenMinigames || FrontEndUI.IsMenuInputLocked) return;
        var fe = FrontEndUI.Instance;
        if (fe != null && fe.frontEndRoot != null && fe.frontEndRoot.activeInHierarchy) return;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) return;
        if (OHPopup.IsOpen || PauseMenu.IsPaused || PauseMenu.MapOpen) return;

        var nav = QuestNavigator.Instance;
        string mapScene = nav != null ? nav.mapSceneName : "newmap";
        if (SceneManager.GetActiveScene().name != mapScene) return;

        // swap lobby nimbus to relieved ending wrap up once all four main quests are done
        if (EndGameFlow.WaitingForNimbus && !appliedNimbusEnding)
        {
            appliedNimbusEnding = true;
            ApplyNpc("NPC - Lobby Guide", GetNimbusEndingLines());
        }

        // play a short narrator line once the first three quests are done and only harness is left
        var qmCheck = QuestManager.Instance;
        if (!playedHarnessUnlockLine && qmCheck != null && !qmCheck.IsOptional("Harness Game") && qmCheck.FirstThreeMainQuestsDone() && !qmCheck.IsCompleted("Harness Game"))
        {
            playedHarnessUnlockLine = true;
            StartCoroutine(PlayHarnessUnlockLineRoutine());
            return;
        }

        if (cachedPlayer == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) cachedPlayer = p.transform;
        }
        if (cachedPlayer == null) return;

        if (corridorTipTrigger == null)
        {
            var go = GameObject.Find("Trigger_CorridorQuestTip");
            if (go != null) corridorTipTrigger = go.GetComponent<BoxCollider2D>();
        }
        if (intersectionTrigger == null)
        {
            var go = GameObject.Find("Trigger_IntersectionPan");
            if (go != null) intersectionTrigger = go.GetComponent<BoxCollider2D>();
        }

        Vector3 pos = cachedPlayer.position;

        // step two unlock top left quest button after player reaches corridor trigger
        bool hitCorridorTip = corridorTipTrigger != null
            ? corridorTipTrigger.bounds.Contains(new Vector3(pos.x, pos.y, corridorTipTrigger.bounds.center.z))
            : (pos.y > 18f && pos.x > -148.5f);
        if (!playedCorridorTip && hitCorridorTip)
        {
            playedCorridorTip = true;
            StartCoroutine(PlayCorridorQuestTipRoutine());
            return;
        }

        // step three pan down to nimbus when player reaches intersection trigger
        bool hitIntersection = intersectionTrigger != null
            ? intersectionTrigger.bounds.Contains(new Vector3(pos.x, pos.y, intersectionTrigger.bounds.center.z))
            : (pos.x >= -121f && pos.x <= -109f && pos.y >= 17f && pos.y <= 26.5f);
        if (!playedIntersectionCutscene && hitIntersection)
        {
            playedIntersectionCutscene = true;
            StartCoroutine(PlayIntersectionCutsceneRoutine());
            return;
        }

        // trigger once per station arrival greeting when player enters a minigame room
        TryTriggerStationArrival(pos);
    }

    void TryTriggerStationArrival(Vector3 playerPos)
    {
        MapZone playerZone = MapZone.At(playerPos);
        if (playerZone == null) return;

        TryStationArrivalCheck(playerZone, playerPos, "Station - Wire Game", "Wire Game", "Ada",
            new[]
            {
                "Hey! Did Bez send you over? Come to my booth when you are ready!"
            });

        TryStationArrivalCheck(playerZone, playerPos, "Station - File Transfer", "Download/Upload Game", "Denni",
            new[]
            {
                "Hey, over here! Bez said help was on the way! Come by my desk when you are ready!"
            });

        TryStationArrivalCheck(playerZone, playerPos, "NPC 1 - Server Admin", "LLM Game", "Wei Li",
            new[]
            {
                "Psst, over here! Keep it low, Mr. Tan is right down the hall. Come talk to me when you are ready!"
            });

        TryStationArrivalCheck(playerZone, playerPos, "Station - Harness Game", "Harness Game", "Ashley",
            new[]
            {
                "Hey! Guessing Bez sent you over to check on our website? Come to my table whenever you are free!"
            });
    }

    void TryStationArrivalCheck(MapZone playerZone, Vector3 playerPos, string npcObjName, string questName, string speaker, string[] speech)
    {
        if (arrivedStations.Contains(npcObjName)) return;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) return;

        var qm = QuestManager.Instance;
        if (qm != null)
        {
            var q = qm.quests.Find(x => x.questName == questName);
            if (q != null && q.completed)
            {
                arrivedStations.Add(npcObjName);
                return;
            }
        }

        var npc = GameObject.Find(npcObjName);
        if (npc == null || !npc.activeInHierarchy) return;
        if (MapZone.At(npc.transform.position) != playerZone) return;

        arrivedStations.Add(npcObjName);
        StartCoroutine(PlayStationArrivalCutscene(npc, npcObjName, speaker, speech));
    }

    IEnumerator PlayStationArrivalCutscene(GameObject npc, string actorKey, string speaker, string[] speech)
    {
        var dm = DialogueManager.Instance;
        if (dm == null || npc == null || cachedPlayer == null || speech == null || speech.Length == 0) yield break;

        Vector3 npcOrigin = npc.transform.position;
        Vector3 playerPos = cachedPlayer.position;
        Vector3 delta = npcOrigin - playerPos;
        float dist = delta.magnitude;
        Vector3 dir = dist > 0.01f ? (delta / dist) : Vector3.right;
        Vector3 approachPos = dist > 1.7f ? (playerPos + dir * 1.45f) : npcOrigin;
        approachPos.z = npcOrigin.z;
        float walkDur = Mathf.Clamp(Vector2.Distance(npcOrigin, approachPos) / 4.2f, 0.45f, 1.35f);

        dm.RegisterCutsceneActor("Player", cachedPlayer.gameObject);
        dm.RegisterCutsceneActor(actorKey, npc);

        // build obstacle avoiding waypoints to the player and reverse them for the walk back
        var toPlayerWaypoints = PathGuide.FindWalkableWaypoints(npcOrigin, approachPos);
        var returnWaypoints = new List<Vector2>();
        for (int w = toPlayerWaypoints.Count - 2; w >= 0; w--)
            returnWaypoints.Add(toPlayerWaypoints[w]);
        returnWaypoints.Add(new Vector2(npcOrigin.x, npcOrigin.y));

        var lines = new List<DialogueLine>();
        for (int i = 0; i < speech.Length; i++)
        {
            var line = QuestNpcState.Line(speaker, speech[i]);
            if (i == 0 && Vector2.Distance(npcOrigin, approachPos) > 0.25f)
            {
                Vector2 prev = new Vector2(npcOrigin.x, npcOrigin.y);
                for (int w = 0; w < toPlayerWaypoints.Count; w++)
                {
                    Vector2 wp = toPlayerWaypoints[w];
                    float segDist = Vector2.Distance(prev, wp);
                    if (segDist < 0.08f) continue;
                    line.cutsceneEvents.Add(new DialogueCutsceneEvent
                    {
                        type = CutsceneEventType.MoveNpc,
                        timing = CutsceneEventTiming.BeforeLine,
                        targetName = actorKey,
                        targetPosition = wp,
                        duration = Mathf.Clamp(segDist / 4.2f, 0.12f, 1.2f),
                        waitForCompletion = true
                    });
                    prev = wp;
                }
                line.cutsceneEvents.Add(new DialogueCutsceneEvent
                {
                    type = CutsceneEventType.FaceNpc,
                    timing = CutsceneEventTiming.BeforeLine,
                    targetName = actorKey,
                    lookDirection = new Vector2(playerPos.x - prev.x, playerPos.y - prev.y),
                    waitForCompletion = false
                });
                line.cutsceneEvents.Add(new DialogueCutsceneEvent
                {
                    type = CutsceneEventType.FaceNpc,
                    timing = CutsceneEventTiming.BeforeLine,
                    targetName = "Player",
                    lookDirection = new Vector2(prev.x - playerPos.x, prev.y - playerPos.y),
                    waitForCompletion = false
                });
            }
            if (i == speech.Length - 1 && Vector2.Distance(npcOrigin, approachPos) > 0.25f)
            {
                Vector2 prev = toPlayerWaypoints.Count > 0 ? toPlayerWaypoints[toPlayerWaypoints.Count - 1] : new Vector2(approachPos.x, approachPos.y);
                for (int w = 0; w < returnWaypoints.Count; w++)
                {
                    Vector2 wp = returnWaypoints[w];
                    float segDist = Vector2.Distance(prev, wp);
                    if (segDist < 0.08f) continue;
                    line.cutsceneEvents.Add(new DialogueCutsceneEvent
                    {
                        type = CutsceneEventType.MoveNpc,
                        timing = CutsceneEventTiming.AfterLine,
                        targetName = actorKey,
                        targetPosition = wp,
                        duration = Mathf.Clamp(segDist / 4.2f, 0.12f, 1.2f),
                        waitForCompletion = true
                    });
                    prev = wp;
                }
                line.cutsceneEvents.Add(new DialogueCutsceneEvent
                {
                    type = CutsceneEventType.FaceNpc,
                    timing = CutsceneEventTiming.AfterLine,
                    targetName = actorKey,
                    lookDirection = new Vector2(playerPos.x - npcOrigin.x, playerPos.y - npcOrigin.y),
                    waitForCompletion = false
                });
            }
            lines.Add(line);
        }

        bool done = false;
        dm.StartDialogue(lines, () => done = true, speaker + " greets you and asks you to come over to their station when you are ready.");
        while (!done) yield return null;
    }

    IEnumerator PlayCorridorOpeningRoutine()
    {
        // abort immediately if main menu is open or reopening
        var feCheck = FrontEndUI.Instance;
        if (QuestNavigator.PendingReopenMinigames || (feCheck != null && feCheck.frontEndRoot != null && feCheck.frontEndRoot.activeInHierarchy))
        {
            playedOpeningThisSession = false;
            IsOpeningCutsceneRunning = false;
            yield break;
        }

        // wait until front end overlay finishes fading out and closing
        float wait = 0f;
        while (wait < 4f)
        {
            var fe = FrontEndUI.Instance;
            bool frontOpen = fe != null && fe.frontEndRoot != null && fe.frontEndRoot.activeInHierarchy;
            if (!frontOpen) break;
            wait += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return null;

        DialogueManager dm = null;
        GameObject playerGo = null;
        float settle = 0f;
        while (settle < 2f)
        {
            dm = DialogueManager.Instance;
            playerGo = GameObject.FindWithTag("Player");
            if (dm != null && playerGo != null && !dm.IsDialogueRunning) break;
            settle += Time.unscaledDeltaTime;
            yield return null;
        }

        if (dm == null || playerGo == null || dm.IsDialogueRunning)
        {
            IsOpeningCutsceneRunning = false;
            IsQuestHudUnlocked = true;
            IsFullTeleportUnlocked = true;
            yield break;
        }

        // snap camera immediately to top corridor with zero initial pan
        Vector3 corridorCenter = new Vector3(-151.5f, 23.5f, 0f);
        Vector3 playerOffLeft = new Vector3(-162.2f, 23.5f, playerGo.transform.position.z);
        Vector3 playerEntryStop = new Vector3(-154.6f, 23.5f, playerGo.transform.position.z);
        Vector3 nimbusSpot = new Vector3(-148.0f, 24.0f, 0f);
        Vector3 tanSpot = new Vector3(-145.6f, 23.3f, 0f);
        Vector3 exitRight = new Vector3(-138.0f, 23.6f, 0f);

        var rb = playerGo.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.position = playerOffLeft;
        }
        playerGo.transform.position = playerOffLeft;

        var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (cam != null)
        {
            cam.BeginCutsceneOverride(true);
            cam.SetCutscenePosition(corridorCenter);
            cam.transform.position = new Vector3(corridorCenter.x, corridorCenter.y, cam.transform.position.z);
        }

        SpawnCorridorActors(nimbusSpot, tanSpot);
        dm.RegisterCutsceneActor("Player", playerGo);
        if (tempNimbusActor != null) dm.RegisterCutsceneActor("Cutscene_Nimbus", tempNimbusActor);
        if (tempMrTanActor != null) dm.RegisterCutsceneActor("Cutscene_MrTan", tempMrTanActor);

        var lines = BuildCorridorOpeningLines(playerEntryStop, exitRight);
        bool finished = false;
        dm.StartDialogue(lines, () => finished = true, "Mr. Tan warns Bez that the Open House demos are broken and walks off. Bez notices you and hurries toward the lobby.");

        while (!finished)
            yield return null;

        // a moment to breathe after the last line before the player is in control
        var pm = playerGo != null ? playerGo.GetComponent<PlayerMovement>() : null;
        if (pm != null) pm.SetMovementBlocked(true);
        yield return new WaitForSecondsRealtime(AfterOpeningPause);
        if (pm != null) pm.SetMovementBlocked(false);

        CleanupTempActors();
        IsOpeningCutsceneRunning = false;
    }

    IEnumerator PlayCorridorQuestTipRoutine()
    {
        var dm = DialogueManager.Instance;
        if (dm == null)
        {
            RevealQuestHud();
            yield break;
        }

        var lines = new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = "You can open the top-left Quest and Teleport menu anytime to check your tasks.",
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.024f
            }
        };

        bool done = false;
        dm.StartDialogue(lines, () => done = true, "You can open the top-left Quest and Teleport menu anytime to check your tasks.");
        while (!done) yield return null;

        RevealQuestHud();
    }

    void RevealQuestHud()
    {
        IsQuestHudUnlocked = true;
        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null) qp.RevealCollapsedFromLeft();
    }

    IEnumerator PlayIntersectionCutsceneRoutine()
    {
        var dm = DialogueManager.Instance;
        var nimbus = GameObject.Find("NPC - Lobby Guide");
        if (dm == null || nimbus == null || cachedPlayer == null) yield break;

        Vector3 nimbusPos = nimbus.transform.position;
        Vector3 playerPos = cachedPlayer.position;

        var line = new DialogueLine
        {
            speakerName = "Narrator",
            sentence = "You should go talk to him.",
            displayMode = DialogueDisplayMode.Narrator,
            typingSpeed = 0.025f
        };
        line.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraPan,
            timing = CutsceneEventTiming.BeforeLine,
            targetPosition = new Vector2(nimbusPos.x, nimbusPos.y),
            duration = 1.15f,
            waitForCompletion = true
        });
        line.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.Wait,
            timing = CutsceneEventTiming.BeforeLine,
            duration = 0.6f,
            waitForCompletion = true
        });
        line.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraPan,
            timing = CutsceneEventTiming.BeforeLine,
            targetPosition = new Vector2(playerPos.x, playerPos.y),
            duration = 0.95f,
            waitForCompletion = true
        });

        var line2 = new DialogueLine
        {
            speakerName = "Narrator",
            sentence = "Follow the blue dots and yellow arrow on your top right minimap to reach him.",
            displayMode = DialogueDisplayMode.Narrator,
            typingSpeed = 0.024f
        };

        bool done = false;
        dm.StartDialogue(new List<DialogueLine> { line, line2 }, () => done = true, "You spot Bez down in the lobby. Follow the minimap path to go talk to him.");
        while (!done) yield return null;

        // set minimap pathfinding objective to bez in the lobby and point at the minimap until player talks to him
        if (!talkedToLobbyNimbus) ShowMinimapGuideHint = true;
        if (QuestNavigator.Instance != null)
            QuestNavigator.Instance.Track(EndGameFlow.MeetNimbus);
    }

    IEnumerator PlayHarnessUnlockLineRoutine()
    {
        var dm = DialogueManager.Instance;
        if (dm == null) yield break;

        var lines = new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = "Only Ashley's Build a Website station is left.",
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.024f
            }
        };

        bool done = false;
        dm.StartDialogue(lines, () => done = true, "Only Ashley's Harness station is left before you can claim your e-certificate.");
        while (!done) yield return null;

        if (QuestNavigator.Instance != null)
            QuestNavigator.Instance.Track("Harness Game");
    }

    void SpawnCorridorActors(Vector3 nimbusPos, Vector3 tanPos)
    {
        CleanupTempActors();

        // prefer real scene cutscene objects so sprites render in full color
        var sceneRoot = GameObject.Find("[OpeningCutsceneObjects]");
        if (sceneRoot != null)
        {
            var nT = sceneRoot.transform.Find("Cutscene_Nimbus");
            var tT = sceneRoot.transform.Find("Cutscene_MrTan");
            if (nT != null && tT != null)
            {
                usingSceneCutsceneActors = true;
                tempNimbusActor = nT.gameObject;
                tempMrTanActor = tT.gameObject;
                tempNimbusActor.transform.position = nimbusPos;
                tempMrTanActor.transform.position = tanPos;
                tempNimbusActor.SetActive(true);
                tempMrTanActor.SetActive(true);
                ResetActorBody(tempNimbusActor, false);
                ResetActorBody(tempMrTanActor, true);
                CharacterContactShadow.AttachToRoot(tempNimbusActor);
                CharacterContactShadow.AttachToRoot(tempMrTanActor);
                return;
            }
        }

        usingSceneCutsceneActors = false;
        tempNimbusActor = CloneNpcActor("NPC - Lobby Guide", "Cutscene_Nimbus", nimbusPos, flipX: false);
        tempMrTanActor = CloneNpcActor("NPC 3 - Mr. Tan", "Cutscene_MrTan", tanPos, flipX: true);
    }

    void ResetActorBody(GameObject actor, bool flipX)
    {
        if (actor == null) return;
        actor.layer = 0;
        var body = actor.transform.Find("Body");
        if (body != null)
        {
            body.gameObject.layer = 0;
            var sr = body.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = Color.white;
                sr.flipX = flipX;
                sr.sortingOrder = 22;
            }
        }
    }

    GameObject CloneNpcActor(string sourceName, string actorName, Vector3 startPos, bool flipX)
    {
        // find source npc even if inactive or hidden in another room
        GameObject src = GameObject.Find(sourceName);
        if (src == null)
        {
            var allTrigs = FindObjectsByType<DialogueTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTrigs.Length; i++)
            {
                if (allTrigs[i] != null && allTrigs[i].gameObject.name == sourceName)
                {
                    src = allTrigs[i].gameObject;
                    break;
                }
            }
        }

        Transform srcBody = src != null ? src.transform.Find("Body") : null;
        SpriteRenderer srcSr = srcBody != null ? srcBody.GetComponent<SpriteRenderer>() : null;
        NpcIdleAnim srcAnim = srcBody != null ? srcBody.GetComponent<NpcIdleAnim>() : null;

        var root = new GameObject(actorName);
        root.layer = 0;
        root.transform.position = startPos;

        var bodyGo = new GameObject("Body");
        bodyGo.layer = 0;
        bodyGo.transform.SetParent(root.transform, false);
        bodyGo.transform.localPosition = srcBody != null ? srcBody.localPosition : new Vector3(0f, 0.1676f, 0f);
        bodyGo.transform.localScale = srcBody != null ? srcBody.localScale : Vector3.one;

        var sr = bodyGo.AddComponent<SpriteRenderer>();
        Sprite picked = srcSr != null ? srcSr.sprite : null;
        if (picked == null && srcAnim != null && srcAnim.frames != null && srcAnim.frames.Length > 0)
            picked = srcAnim.frames[0];
        sr.sprite = picked;
        sr.color = Color.white;
        if (srcSr != null)
        {
            sr.sharedMaterial = srcSr.sharedMaterial;
            sr.sortingLayerID = srcSr.sortingLayerID;
            sr.sortingOrder = Mathf.Max(22, srcSr.sortingOrder);
        }
        else
        {
            sr.sortingOrder = 22;
        }
        sr.flipX = flipX;

        if (srcAnim != null && srcAnim.frames != null && srcAnim.frames.Length > 0)
        {
            var anim = bodyGo.AddComponent<NpcIdleAnim>();
            anim.target = sr;
            anim.frames = srcAnim.frames;
            anim.framesPerSecond = srcAnim.framesPerSecond;
        }

        CharacterContactShadow.AttachToRoot(root);
        return root;
    }

    void CleanupTempActors()
    {
        var dm = DialogueManager.Instance;
        if (dm != null)
        {
            dm.UnregisterCutsceneActor("Cutscene_MrTan");
            dm.UnregisterCutsceneActor("Cutscene_Nimbus");
        }
        if (tempMrTanActor != null)
        {
            if (usingSceneCutsceneActors) tempMrTanActor.SetActive(false);
            else Destroy(tempMrTanActor);
            tempMrTanActor = null;
        }
        if (tempNimbusActor != null)
        {
            if (usingSceneCutsceneActors) tempNimbusActor.SetActive(false);
            else Destroy(tempNimbusActor);
            tempNimbusActor = null;
        }
        usingSceneCutsceneActors = false;
    }

    List<DialogueLine> BuildCorridorOpeningLines(Vector3 playerEntryStop, Vector3 exitRight)
    {
        var list = new List<DialogueLine>();

        // brief beat then player walks in from off screen left while mr tan confronts nimbus
        var line1 = QuestNpcState.Line("Mr. Tan", "Bez. Doors open in ten minutes. Why are our showcase stations still down?", expression: "sus");
        line1.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.Wait,
            timing = CutsceneEventTiming.BeforeLine,
            duration = 0.4f,
            waitForCompletion = true
        });
        line1.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.MoveNpc,
            timing = CutsceneEventTiming.BeforeLine,
            targetName = "Player",
            targetPosition = new Vector2(playerEntryStop.x, playerEntryStop.y),
            duration = 1.35f,
            waitForCompletion = true
        });
        line1.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.FaceNpc,
            timing = CutsceneEventTiming.BeforeLine,
            targetName = "Player",
            lookDirection = Vector2.right,
            waitForCompletion = false
        });
        list.Add(line1);

        list.Add(QuestNpcState.Line("Bez", "Sorry, Mr. Tan! An early wave of QR scans overloaded the NYP Cloud, and everything broke at once."));

        // mr tan warns nimbus and walks off right and despawns
        var line3 = QuestNpcState.Line("Mr. Tan", "Parents and students are already downstairs. Fix every station before we open.", expression: "thinking");
        line3.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.MoveNpc,
            timing = CutsceneEventTiming.AfterLine,
            targetName = "Cutscene_MrTan",
            targetPosition = new Vector2(exitRight.x, exitRight.y - 0.3f),
            duration = 1.15f,
            waitForCompletion = true
        });
        line3.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.SetObjectActive,
            timing = CutsceneEventTiming.AfterLine,
            targetName = "Cutscene_MrTan",
            boolValue = false,
            waitForCompletion = false
        });
        list.Add(line3);

        // nimbus sighs then turns left to spot the player
        list.Add(QuestNpcState.Line("Bez", "Oh man, why did we promise four live cloud demos on the same morning..."));

        var line5 = QuestNpcState.Line("Bez", "Oh! Hi! Sorry, I did not see you there! Are you here early for Open House? Come find me at the lobby booth!");
        line5.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.FaceNpc,
            timing = CutsceneEventTiming.BeforeLine,
            targetName = "Cutscene_Nimbus",
            lookDirection = Vector2.left,
            waitForCompletion = false
        });
        line5.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.Wait,
            timing = CutsceneEventTiming.BeforeLine,
            duration = 0.28f,
            waitForCompletion = true
        });
        line5.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.MoveNpc,
            timing = CutsceneEventTiming.AfterLine,
            targetName = "Cutscene_Nimbus",
            targetPosition = new Vector2(exitRight.x, exitRight.y + 0.4f),
            duration = 1.05f,
            waitForCompletion = true
        });
        line5.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.SetObjectActive,
            timing = CutsceneEventTiming.AfterLine,
            targetName = "Cutscene_Nimbus",
            boolValue = false,
            waitForCompletion = false
        });
        list.Add(line5);

        // pan smoothly onto player then show platform specific movement hint
        string moveHint = MobileControls.IsMobileActive
            ? "Use the bottom left D pad to walk down the corridor."
            : "Use WASD or Arrow keys to walk down the corridor.";

        var line6 = new DialogueLine
        {
            speakerName = "Narrator",
            sentence = moveHint,
            displayMode = DialogueDisplayMode.Narrator,
            typingSpeed = 0.024f
        };
        line6.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraPan,
            timing = CutsceneEventTiming.BeforeLine,
            targetPosition = new Vector2(playerEntryStop.x, playerEntryStop.y),
            duration = 0.65f,
            waitForCompletion = true
        });
        list.Add(line6);

        return list;
    }

    public static List<DialogueLine> GetNimbusFirstLobbyLines()
    {
        // silent protagonist style conversation where bez reacts to the player showing up
        return new List<DialogueLine>
        {
            QuestNpcState.Line("Bez", "Hey, you actually came down! Welcome to Open House! I am Bez from the Cloud Computing Club."),
            QuestNpcState.Line("Bez", "Sorry about the rush earlier! Three of our Level 3 booths are down, and we could really use an extra hand."),
            QuestNpcState.Line("Bez", "If you help Ada, Denni, and Wei Li get their stations back up, you will totally save our morning!"),
            QuestNpcState.Line("Bez", "Once the NYP Cloud hits 100 percent, you will unlock the Hall of Fame and your Open House certificate! Ashley has a fun bonus station after that too."),
            QuestNpcState.Line("Bez", "I turned on your top left Quest menu so you can jump straight to each room. Keep an eye out for helpful notes in the labs along the way!")
        };
    }

    public static List<DialogueLine> GetNimbusEndingLines()
    {
        // hyped and relieved ending wrap up played before hall of fame choice
        return new List<DialogueLine>
        {
            QuestNpcState.Line("Bez", "No way! Look at the Cloud Network bar! It is actually back at 100 percent!"),
            QuestNpcState.Line("Bez", "Career Match, Denni's lab network, and BYTE are all running super smoothly right before the crowd arrives!"),
            QuestNpcState.Line("Bez", "You actually pulled it off! I can finally breathe and enjoy Open House!"),
            QuestNpcState.Line("Bez", "Thank you so much for jumping in to help us today! Go check out the Hall of Fame, you earned it!")
        };
    }

    public static List<DialogueLine> GetNimbusBriefing()
    {
        if (EndGameFlow.WaitingForNimbus) return GetNimbusEndingLines();
        return talkedToLobbyNimbus ? GetNimbusReminderLines() : GetNimbusFirstLobbyLines();
    }

    public static List<DialogueLine> GetNimbusReminderLines()
    {
        return new List<DialogueLine>
        {
            QuestNpcState.Line("Bez", "Open the top left Quest menu anytime to jump straight to any booth!"),
            QuestNpcState.Line("Bez", "Help Ada, Denni, and Wei Li first. Once those three are green, Ashley's bonus station will open right up!")
        };
    }

    public static void ApplyAllNpcScriptsInScene()
    {
        var lobbyNimbus = GameObject.Find("NPC - Lobby Guide");
        if (lobbyNimbus != null)
        {
            var trig = lobbyNimbus.GetComponent<DialogueTrigger>();
            if (trig != null)
            {
                if (EndGameFlow.WaitingForNimbus)
                {
                    appliedNimbusEnding = true;
                    trig.SetLines(GetNimbusEndingLines());
                }
                else
                {
                    trig.SetLines(talkedToLobbyNimbus ? GetNimbusReminderLines() : GetNimbusFirstLobbyLines());
                }
                trig.AddCompletionListener(OnLobbyNimbusTalked);
            }
        }

        // warm lively student dialogue with one clear personality per character and no triple repetition
        ApplyQuestNpc("Station - Wire Game",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Ada", "Hey! I am Ada, welcome to Career Match!"),
                QuestNpcState.Line("Ada", "Someone pushed a messy update this morning, so all our student skills and course cards got scrambled."),
                QuestNpcState.Line("Ada", "Help me sort them back out before visitors try the kiosk? Let's do this!")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Ada", "The cards are still spinning on the belt! Ready to jump back in and sort them out?")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Ada", "Yes! Every student is getting the right courses again! That was super smooth!"),
                QuestNpcState.Line("Ada", "Thanks so much for stepping in! Go check in with Bez or try the other booths!")
            });

        ApplyQuestNpc("Station - File Transfer",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Denni", "Hey! I am Denni! Just ignore the blinking red lights behind me, totally under control!"),
                QuestNpcState.Line("Denni", "Okay, maybe not. A few lab PCs got hacked right in the middle of my Open House video upload!"),
                QuestNpcState.Line("Denni", "Help me cut off the hacked PCs and save my showcase video?")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Denni", "Still flashing red over here! Ready to jump back in and slice those bad wires?")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Denni", "Boom! Hacked PCs cut off and my video is live! Just like I planned!"),
                QuestNpcState.Line("Denni", "Okay, I will admit it, you totally saved my demo! Thanks a ton!")
            });

        ApplyQuestNpc("NPC 1 - Server Admin",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Wei Li", "Hey! I am Wei Li. BYTE just crashed from the early Open House QR rush and needs a quick reboot inside the Server Room."),
                QuestNpcState.Line("Wei Li", "I already tried asking Mr. Tan to open the door, but I forgot to bring proof and he turned me right back!"),
                QuestNpcState.Line("Wei Li", "He is definitely not listening to me right now. Check BYTE's terminal first for the error code, then see if you can talk to Mr. Tan calmly!"),
                QuestNpcState.Line("Wei Li", "If you spot any lab logs or my maintenance note around the rooms, grab those too! Mr. Tan loves solid facts.")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Wei Li", "Check BYTE's terminal right over there, then talk to Mr. Tan by the door! Any notes or logs you find in the labs will really help.")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Wei Li", "No way, you actually got Mr. Tan to say yes and reboot BYTE?! You are a lifesaver!"),
                QuestNpcState.Line("Wei Li", "Seriously, thanks for handling that! You just saved me from another lecture!")
            });

        ApplyQuestNpc("NPC 2 - AI Assistant",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("BYTE", "Warning! Traffic overload detected. Running at two percent capacity."),
                QuestNpcState.Line("BYTE", "Error code is ERR_TRAFFIC_STORM. My server inside the Server Room needs a manual reboot."),
                QuestNpcState.Line("BYTE", "Mr. Tan holds the Server Room keycard. Please tell him the error code so I can restart!")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("BYTE", "Still offline! Please tell Mr. Tan by the Server Room door that I have error ERR_TRAFFIC_STORM.")
            },
            wait: new List<DialogueLine>
            {
                QuestNpcState.Line("BYTE", "Error ERR_TRAFFIC_STORM. Reboot required. Please check with Wei Li first!")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("BYTE", "System online! All cloud services are running at 100 percent!"),
                QuestNpcState.Line("BYTE", "Thank you for the reboot! I am ready to guide Open House visitors again!")
            });

        ApplyQuestNpc("NPC 3 - Mr. Tan",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "Hold on. Visitors are not allowed near the Server Room.", expression: "sus"),
                QuestNpcState.Line("Mr. Tan", "You say BYTE crashed inside and needs a reboot?", expression: "thinking"),
                QuestNpcState.Line("Mr. Tan", "I do not open this door without clear facts. Tell me why I should trust you.", expression: "thinking")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "The Server Room is still locked. Give me a clear, logical reason to open it.", expression: "sus")
            },
            wait: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "Hold on. The Server Room is off limits to visitors.", expression: "sus"),
                QuestNpcState.Line("Mr. Tan", "If something actually broke, check with Wei Li or BYTE first. I need facts.", expression: "neutral")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "BYTE is back online and nothing caught fire. Good work. Do not touch anything else on your way out.", expression: "convinced")
            });

        ApplyQuestNpc("Station - Harness Game",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Ashley", "Hey! I am Ashley! Nice job fixing all the other booths!"),
                QuestNpcState.Line("Ashley", "Our Open House website is stuck on Error 503, so let's build a fresh one fast with our AI website builder!"),
                QuestNpcState.Line("Ashley", "AI works best when you give it clear rules. Ready to help me write the instructions?")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Ashley", "The booth page is still showing Error 503! Want to jump back in and finish building it?")
            },
            locked: new List<DialogueLine>
            {
                QuestNpcState.Line("Ashley", "Hey! Our booth website is stuck on Error 503 right now."),
                QuestNpcState.Line("Ashley", "I need the main NYP Cloud back online before we can rebuild it. Help Ada, Denni, and Wei Li first, then come back to me!")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Ashley", "Clean layout, works great on phones, and zero errors! That looks awesome!"),
                QuestNpcState.Line("Ashley", "I will pull your custom prompt back up in case you want to copy it or try SUMO!")
            });
    }

    static void ApplyNpc(string goName, List<DialogueLine> lines)
    {
        var go = GameObject.Find(goName);
        if (go == null) return;
        var trig = go.GetComponent<DialogueTrigger>();
        if (trig != null) trig.SetLines(lines);
    }

    static void ApplyQuestNpc(
        string goName,
        List<DialogueLine> intro,
        List<DialogueLine> reentry = null,
        List<DialogueLine> wait = null,
        List<DialogueLine> locked = null,
        List<DialogueLine> done = null)
    {
        var go = GameObject.Find(goName);
        if (go == null) return;
        var qns = go.GetComponent<QuestNpcState>();
        if (qns != null)
            qns.SetScriptSets(intro, reentry, wait, locked, done);
        else
            ApplyNpc(goName, intro);
    }

    public static List<DialogueLine> GetCluePickupLines(string clueId)
    {
        string text;
        switch (clueId)
        {
            case "ray_pass":
                text = "[MAINTENANCE NOTE] Wei Li's server room reboot slip for BYTE. Signed for Open House morning setup. Useful proof for Mr. Tan.";
                break;
            case "byte_log":
                text = "[CRASH LOG] Error ERR_TRAFFIC_STORM. Cloud AI node frozen at 9:02 AM. Manual reboot required inside the Server Room.";
                break;
            default:
                text = "[TRAFFIC CHART] Early Open House QR scans jumped 400 percent at 9:00 AM, right before the NYP Cloud went down.";
                break;
        }
        return new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = text,
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.024f
            }
        };
    }

    public static List<DialogueLine> GetLabNoteLines(string noteId)
    {
        string text;
        if (noteId == "wire")
        {
            text = "[LAB WHITEBOARD] Career Match tip: Compare each card with the student's 3 skills on the left. Recommend matches and reject everything else.";
        }
        else
        {
            text = "[LAB WHITEBOARD] Stop the Hack tip: Cut every wire touching a red hacked PC, and plug in clean bypass cables so green PCs stay linked to the server.";
        }
        return new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = text,
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.024f
            }
        };
    }
}
