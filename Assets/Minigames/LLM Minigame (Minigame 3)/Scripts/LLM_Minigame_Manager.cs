using System.Collections.Generic;
using UnityEngine;

public enum LLM_Minigame_State
{
    IntroWarning,
    NPCSpeaking,
    PlayerInput,
    PlayerSpeaking,
    NPCThinking,
    DeadEndModal,
    ResetConfirmModal,
    GameWonModal,
    TransitionLock
}

public class LLM_Minigame_Manager : MonoBehaviour
{
    [Header("controllers")]
    [SerializeField] private LLM_Minigame_ServiceBridge bridge;
    [SerializeField] private LLM_Minigame_UIController uiController;
    [SerializeField] private LLM_Minigame_TrustMeter trustMeter;
    [SerializeField] private LLM_Minigame_CharacterView characterView;
    [SerializeField] private LLM_Minigame_FocusController focusController;
    [SerializeField] private LLM_Minigame_PropController propController;
    [SerializeField] private LLM_Minigame_PlayerBubble playerBubble;

    [Header("rainbow reason text")]
    [SerializeField] private LLM_Minigame_RainbowText rainbowReasonText;

    [Header("modals")]
    [SerializeField] private LLM_Minigame_DeadEndModal deadEndModal;
    [SerializeField] private LLM_Minigame_ResetConfirmModal resetConfirmModal;

    [Header("intro and screen transitions")]
    [SerializeField] private LLM_Minigame_WarningBar warningBar;
    [SerializeField] private LLM_Minigame_ScreenFader screenFader;

    [Header("telemetry")]
    [SerializeField] private LLM_Minigame_Telemetry telemetry;

    [Header("difficulty (Open House: slightly harder than the first easy mode)")]
    [Tooltip("Trust gains are multiplied by this, and are at least Min Gain")]
    [SerializeField] private float gainMultiplier = 1.2f;
    [SerializeField] private float minGain = 10f;
    [Tooltip("Trust losses are multiplied by this (0.5 = half)")]
    [SerializeField] private float lossMultiplier = 0.75f;
    [Tooltip("No dead end before this many answers")]
    [SerializeField] private int noDeadEndBeforeTurn = 4;
    private int turnCount;

    private LLM_Minigame_State currentState;
    private LLM_Minigame_State stateBeforeConfirm;

    private string currentLockedReason = "";
    private float elapsedTime = 0f;
    private bool isTimerRunning = false;
    private string lastSubmittedPlayerText = "";
    private bool isReviewOpen = false;

    private bool isFirstBoot = true;
    private bool shouldRunTutorial = true;
    private bool phoneModeChosen;
    private bool deadEndIgnoredThisSession = false;
    private bool receivedStreamedDialogue = false;
    private LLM_Minigame_Tutorial tutorial;

    private void Start()
    {
        isFirstBoot = true;
        shouldRunTutorial = true;
        phoneModeChosen = false;

        tutorial = GetComponent<LLM_Minigame_Tutorial>();
        if (tutorial == null) tutorial = gameObject.AddComponent<LLM_Minigame_Tutorial>();
        tutorial.Initialize(this, uiController, propController, trustMeter);

        uiController.CanUseTabCheck = () => tutorial == null || tutorial.AllowTab();
        uiController.CanUsePresetCheck = idx => tutorial == null || tutorial.AllowPreset(idx);
        uiController.CanSendCheck = () => tutorial == null || tutorial.AllowSend();

        uiController.Setup(
            OnPlayerSubmittedAnswer,
            OnRestartConfirmed,
            OnReviewToggleRequested,
            OnTabRequested,
            CanPlayerInteract
        );

        StartNewGame();
    }

    private void Update()
    {
        if (isTimerRunning)
        {
            elapsedTime += Time.deltaTime;
        }

        if (Input.GetKeyDown(KeyCode.R) && !uiController.IsInputFieldFocused()
            && currentState != LLM_Minigame_State.TransitionLock
            && (tutorial == null || !tutorial.IsActive))
        {
            RequestResetConfirmation();
        }
    }

    public bool CanPlayerInteract()
    {
        if (currentState != LLM_Minigame_State.PlayerInput) return false;
        if (propController != null && propController.IsAnimating()) return false;
        if (playerBubble != null && playerBubble.IsAnimating()) return false;
        if (focusController != null && focusController.IsAnimating()) return false;
        return true;
    }

    public void StartNewGame()
    {
        ResetStateAndBoards();

        // start directly on clipboard with opening speech followed by guided tutorial on first boot
        phoneModeChosen = false;
        uiController.SendPresetsDirectly = false;
        propController.SetupInitialState(false);
        SetState(LLM_Minigame_State.IntroWarning);
        BeginIntroWarning();
    }

    private void BeginIntroWarning()
    {
        // go straight into opening dialogue without choice popup
        OnWarningComplete();
    }

    private void ResetStateAndBoards()
    {
        isTimerRunning = false;
        elapsedTime = 0f;
        lastSubmittedPlayerText = "";
        isReviewOpen = false;
        deadEndIgnoredThisSession = false;
        receivedStreamedDialogue = false;
        turnCount = 0;

        if (telemetry != null) telemetry.StartNewSession();
        if (tutorial != null) tutorial.CancelTutorial();

        bridge.ResetSteps();
        trustMeter.ResetTrust();
        uiController.ClearAll();
        uiController.SetPhoneOnlyMode(false);

        currentLockedReason = "";
        if (rainbowReasonText != null) rainbowReasonText.SetReasonTag("");
        if (deadEndModal != null) deadEndModal.SnapClosed();
        if (resetConfirmModal != null) resetConfirmModal.SnapClosed();
        if (playerBubble != null) playerBubble.SnapClosed();

        characterView.ResetCharacter("Neutral");
        uiController.SendPresetsDirectly = phoneModeChosen;
        propController.SetupInitialState(phoneModeChosen);
        focusController.SnapToNPCFocus();
    }

    private void OnWarningComplete()
    {
        isTimerRunning = true;

        LLM_Minigame_ResponseData openingData = bridge.GetInstantOpeningLine();

        characterView.ApplyEmotion(openingData.emotionKey);
        uiController.SetPresets(openingData.presetOptions);

        SetState(LLM_Minigame_State.NPCSpeaking);
        uiController.UpdateHotkeyPrompt("");
        uiController.HidePlayerTurnButtons();

        if (isFirstBoot)
        {
            isFirstBoot = false;
            uiController.DisplayGuardDialogue(openingData.guardDialogue, OnOpeningDialogueFinished);
        }
        else
        {
            uiController.DisplayGuardDialogueInstant(openingData.guardDialogue);
            OnOpeningDialogueFinished();
        }
    }

    private void OnOpeningDialogueFinished()
    {
        SetState(LLM_Minigame_State.PlayerInput);
        focusController.TransitionToPlayerFocus();

        LLM_Minigame_AudioManager.Instance?.PlayPlayerTurnStart();

        propController.TransitionUnavailableToActive(() =>
        {
            uiController.RefreshPromptState();
            uiController.ShowPlayerTurnButtons();

            if (shouldRunTutorial && tutorial != null)
            {
                shouldRunTutorial = false;
                tutorial.BeginTutorial(OnTutorialReturnToClipboard, OnTutorialCompleted);
                return;
            }

            if (propController.IsClipboardActive())
            {
                uiController.FocusInputFieldSafe();
            }
        });
    }

    private void OnTutorialReturnToClipboard()
    {
        if (playerBubble != null) playerBubble.SnapClosed();
        OnPlayerBubbleDismissed();
    }

    private void OnTutorialCompleted()
    {
        if (propController != null && propController.IsClipboardActive())
        {
            uiController.FocusInputFieldSafe();
        }
        uiController.RefreshPromptState();
        uiController.ShowPlayerTurnButtons();
    }

    private void OnPlayerSubmittedAnswer(string spokenDialogue)
    {
        if (!CanPlayerInteract()) return;

        bool isTutorialTurn = tutorial != null && tutorial.IsWaitingForTutorialSend;
        bool usedClue = isTutorialTurn && tutorial.UsedClueInTutorial;
        if (isTutorialTurn) tutorial.AdvanceToWaitingForReply();

        lastSubmittedPlayerText = spokenDialogue;
        SetState(LLM_Minigame_State.PlayerSpeaking);
        uiController.UpdateHotkeyPrompt("");
        uiController.HidePlayerTurnButtons();

        propController.SwitchOutActiveProp(() =>
        {
            playerBubble.ShowPlayerDialogue(spokenDialogue, true);

            SetState(LLM_Minigame_State.NPCThinking);
            focusController.TransitionToNPCFocus();
            uiController.SetThinking(true);
            receivedStreamedDialogue = false;

            if (isTutorialTurn)
            {
                StartCoroutine(DeliverTutorialPresetReplyRoutine(lastSubmittedPlayerText, usedClue));
                return;
            }

            float currentTrust = trustMeter != null ? trustMeter.GetCurrentTrust() : 10f;
            bridge.SendPlayerMessage(lastSubmittedPlayerText, currentTrust, currentLockedReason,
                OnGuardResponseReceived, OnGuardDialogueStreaming, OnGuardStreamReset);
        });
    }

    private System.Collections.IEnumerator DeliverTutorialPresetReplyRoutine(string playerText, bool usedClue)
    {
        yield return new WaitForSeconds(0.55f);
        var presetResponse = bridge.CreateTutorialPresetResponse(playerText, usedClue);
        OnGuardResponseReceived(presetResponse);
    }

    private void OnGuardDialogueStreaming(string dialogue)
    {
        if (currentState != LLM_Minigame_State.NPCThinking) return;
        receivedStreamedDialogue = true;
        uiController.DisplayGuardDialogueInstant(dialogue);
    }

    private void OnGuardStreamReset()
    {
        if (currentState != LLM_Minigame_State.NPCThinking) return;
        receivedStreamedDialogue = false;
        uiController.SetThinking(true);
    }

    private void OnGuardResponseReceived(LLM_Minigame_ResponseData response)
    {
        uiController.SetThinking(false);
        characterView.ApplyEmotion(response.emotionKey);

        if (!string.IsNullOrEmpty(response.reasonTag))
        {
            currentLockedReason = response.reasonTag;
            if (rainbowReasonText != null) rainbowReasonText.SetReasonTag(currentLockedReason);
        }

        if (response.presetOptions != null && response.presetOptions.Length > 0)
        {
            var finalPresets = bridge.IsOfflineFallbackMode
                ? response.presetOptions
                : MergeCollectedCluePresets(response.presetOptions);
            uiController.SetPresets(finalPresets);
        }

        // switch seamlessly into phone only mcq mode if ai backend was unreachable
        if (bridge.IsOfflineFallbackMode)
        {
            uiController.SetPhoneOnlyMode(true);
            if (propController != null && propController.IsClipboardActive())
            {
                propController.SetupInitialState(true);
                OHPopup.Show("PHONE MODE", "The AI can't be reached right now, so typing is switched off.\n\nPick a reply on the <color=#F5C04A>Phone</color> instead. You can still win!",
                    null, 0f, 6f, "OK");
            }
        }

        // easy mode: bigger gains, smaller losses, no early dead ends
        turnCount++;
        if (response.trustChange > 0f) response.trustChange = Mathf.Max(minGain, response.trustChange * gainMultiplier);
        else if (response.trustChange < 0f) response.trustChange *= lossMultiplier;
        if (turnCount >= 8 && response.trustChange >= 0f) response.trustChange += 10f;     // still going after 8 answers: help them over the line
        if (response.isDeadEnd && turnCount < noDeadEndBeforeTurn) response.isDeadEnd = false;
        trustMeter.ChangeTrust(response.trustChange);

        if (telemetry != null)
        {
            string modeUsed = propController.IsClipboardActive() ? "Clipboard" : "Phone";
            bool won = (trustMeter.GetCurrentTrust() >= 100f);

            telemetry.RecordTurn(
                inputMode: modeUsed,
                playerText: lastSubmittedPlayerText,
                reasonTag: currentLockedReason,
                guardReply: response.guardDialogue,
                emotionKey: response.emotionKey,
                trustDelta: response.trustChange,
                totalTrust: trustMeter.GetCurrentTrust(),
                isDeadEnd: response.isDeadEnd,
                deadEndReason: response.deadEndReason,
                hasWon: won
            );
        }

        SetState(LLM_Minigame_State.NPCSpeaking);

        System.Action onDialogueFinished = () =>
        {
            if (tutorial != null && tutorial.IsActive)
            {
                tutorial.NotifyPresetReplyFinished();
                return;
            }

            if (response.isDeadEnd && !deadEndIgnoredThisSession)
            {
                TriggerDeadEndModal(response.deadEndReason);
            }
            else
            {
                uiController.ShowContinuePrompt();
                playerBubble.EnableContinuePrompt(OnPlayerBubbleDismissed);
            }
        };
        if (receivedStreamedDialogue)
        {
            uiController.DisplayGuardDialogueInstant(response.guardDialogue);
            onDialogueFinished();
        }
        else uiController.DisplayGuardDialogue(response.guardDialogue, onDialogueFinished);
    }

    private void TriggerDeadEndModal(string deadEndExplanation)
    {
        SetState(LLM_Minigame_State.DeadEndModal);
        uiController.UpdateHotkeyPrompt("");
        uiController.HidePlayerTurnButtons();

        LLM_Minigame_AudioManager.Instance?.PlayDeadEnd();

        string explanation = string.IsNullOrEmpty(deadEndExplanation) 
            ? "Your story has fallen apart. Mr. Tan caught you in a contradiction." 
            : deadEndExplanation;

        deadEndModal.ShowModal(
            explanation,
            onContinue: () =>
            {
                deadEndIgnoredThisSession = true;
                deadEndModal.HideModal(() =>
                {
                    uiController.ShowContinuePrompt();
                    playerBubble.EnableContinuePrompt(OnPlayerBubbleDismissed);
                });
            },
            onRestart: () =>
            {
                deadEndModal.HideModal(() =>
                {
                    OnRestartConfirmed();
                });
            }
        );
    }

    private void OnPlayerBubbleDismissed()
    {
        uiController.UpdateHotkeyPrompt("");

        if (trustMeter.GetCurrentTrust() >= 100f)
        {
            TriggerWin();
            return;
        }

        SetState(LLM_Minigame_State.PlayerInput);
        focusController.TransitionToPlayerFocus();
        propController.SwitchInActiveProp(() =>
        {
            if (propController.IsClipboardActive())
            {
                uiController.FocusInputFieldSafe();
            }

            uiController.RefreshPromptState();
            uiController.ShowPlayerTurnButtons();
        });
    }

    public void OnTabRequested()
    {
        if (bridge != null && bridge.IsOfflineFallbackMode) return;
        if (tutorial != null && !tutorial.AllowTab()) return;
        if (isReviewOpen || !CanPlayerInteract()) return;
        uiController.ExecutePropToggle();
    }

    public void OnReviewToggleRequested()
    {
        if (!CanPlayerInteract()) return;

        if (isReviewOpen)
        {
            if (playerBubble != null && playerBubble.IsAnimating()) return;
            CloseReview();
            return;
        }

        if (string.IsNullOrEmpty(lastSubmittedPlayerText)) return;

        isReviewOpen = true;
        uiController.DeactivateInputField();
        uiController.UpdateHotkeyPrompt("");

        // slide out top right buttons when reviewing dialogue
        uiController.HidePlayerTurnButtons();

        propController.TransitionActiveToUnavailable(() =>
        {
            playerBubble.ReopenForReview(
                onClosed: () =>
                {
                    FinishClosingReview();
                },
                onSettled: () =>
                {
                    uiController.ShowReviewPrompt();
                }
            );
        });
    }

    private void CloseReview()
    {
        if (!isReviewOpen) return;
        isReviewOpen = false;

        uiController.UpdateHotkeyPrompt("");
        playerBubble.DismissBubble();
    }

    private void FinishClosingReview()
    {
        isReviewOpen = false;
        uiController.UpdateHotkeyPrompt("");

        propController.TransitionUnavailableToActive(() =>
        {
            if (propController.IsClipboardActive())
            {
                uiController.FocusInputFieldSafe();
            }

            uiController.RefreshPromptState();
            uiController.ShowPlayerTurnButtons();
        });
    }

    public void RequestResetConfirmation()
    {
        if (currentState == LLM_Minigame_State.ResetConfirmModal || currentState == LLM_Minigame_State.TransitionLock)
        {
            return;
        }

        stateBeforeConfirm = currentState;
        SetState(LLM_Minigame_State.ResetConfirmModal);
        uiController.UpdateHotkeyPrompt("");
        uiController.HidePlayerTurnButtons();

        if (resetConfirmModal != null)
        {
            resetConfirmModal.Show(
                confirmCallback: OnRestartConfirmed,
                cancelCallback: OnRestartCancelled
            );
        }
        else
        {
            OnRestartConfirmed();
        }
    }

    private void OnRestartConfirmed()
    {
        if (resetConfirmModal != null) resetConfirmModal.SnapClosed();

        SetState(LLM_Minigame_State.TransitionLock);

        if (screenFader != null)
        {
            screenFader.DoFullTransition(
                onBlack: () =>
                {
                    ResetStateAndBoards();
                },
                onFinished: () =>
                {
                    SetState(LLM_Minigame_State.IntroWarning);
                    if (warningBar != null)
                    {
                        warningBar.PlayWarning(OnWarningComplete);
                    }
                    else
                    {
                        OnWarningComplete();
                    }
                }
            );
        }
        else
        {
            StartNewGame();
        }
    }

    private void OnRestartCancelled()
    {
        if (resetConfirmModal != null) resetConfirmModal.Hide();
        SetState(stateBeforeConfirm);

        if (currentState == LLM_Minigame_State.PlayerInput)
        {
            uiController.RefreshPromptState();
            uiController.ShowPlayerTurnButtons();

            if (propController.IsClipboardActive())
            {
                uiController.FocusInputFieldSafe();
            }
        }
    }

    public bool IsTutorialRunning => tutorial != null && tutorial.IsActive;

    public void CheatSkipTutorial()
    {
        if (tutorial == null || !tutorial.IsActive) return;
        tutorial.CancelTutorial();
        if (playerBubble != null) playerBubble.SnapClosed();
        SetState(LLM_Minigame_State.PlayerInput);
        if (propController != null && !propController.IsClipboardActive())
            propController.SetupInitialState(false);
        if (propController != null)
            propController.TransitionUnavailableToActive(() =>
            {
                uiController.FocusInputFieldSafe();
                uiController.RefreshPromptState();
                uiController.ShowPlayerTurnButtons();
            });
    }

    public void CheatAddTrust(float amount)
    {
        if (trustMeter == null || currentState == LLM_Minigame_State.GameWonModal || currentState == LLM_Minigame_State.TransitionLock)
            return;
        if (tutorial != null && tutorial.IsActive) tutorial.CancelTutorial();
        trustMeter.ChangeTrust(amount);
        if (trustMeter.GetCurrentTrust() >= 100f)
            TriggerWin();
    }

    private void TriggerWin()
    {
        isTimerRunning = false;
        SetState(LLM_Minigame_State.GameWonModal);

        LLM_Minigame_AudioManager.Instance?.PlayGameWin();
        // open house game: mark the LLM quest done (progress bar + quest panel). Use BACK TO MAP to return.
        if (QuestManager.Instance != null) QuestManager.Instance.CompleteQuest("LLM Game");

        int minutes = Mathf.FloorToInt(elapsedTime / 60f);
        int seconds = Mathf.FloorToInt(elapsedTime % 60f);
        string formattedTime = string.Format("{0:00}:{1:00}", minutes, seconds);

        uiController.ShowWinModal(formattedTime);
    }

    public void OnDialogueBoxClicked()
    {
        if (currentState == LLM_Minigame_State.NPCSpeaking)
        {
            if (isFirstBoot)
            {
                uiController.OnDialogueBoxClicked(OnOpeningDialogueFinished);
            }
            else
            {
                uiController.OnDialogueBoxClicked(() =>
                {
                    uiController.ShowContinuePrompt();
                    playerBubble.EnableContinuePrompt(OnPlayerBubbleDismissed);
                });
            }
        }
    }

    private LLM_Minigame_PresetOption[] MergeCollectedCluePresets(LLM_Minigame_PresetOption[] incoming)
    {
        var cluePresets = LLM_Minigame_ServiceBridge.GetCollectedCluePresets();
        if (cluePresets.Count == 0) return incoming;

        var merged = new List<LLM_Minigame_PresetOption>();
        for (int i = 0; i < incoming.Length; i++)
        {
            if (incoming[i] != null) merged.Add(incoming[i]);
        }

        // keep up to one uncollected or relevant clue preset at front when slots allow
        for (int c = 0; c < cluePresets.Count; c++)
        {
            var cp = cluePresets[c];
            bool alreadyShown = false;
            for (int m = 0; m < merged.Count; m++)
            {
                if (merged[m].summaryText == cp.summaryText)
                {
                    alreadyShown = true;
                    break;
                }
            }
            if (!alreadyShown && merged.Count > 0)
            {
                merged[merged.Count - 1] = cp;
                break;
            }
        }

        return merged.ToArray();
    }

    private void SetState(LLM_Minigame_State newState)
    {
        currentState = newState;
    }
}
