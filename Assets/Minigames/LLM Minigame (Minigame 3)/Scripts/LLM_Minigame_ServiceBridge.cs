using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
public class LLM_Minigame_ChatMessage
{
    public string role;
    public string content;
}

[Serializable]
public class LLM_Minigame_BackendConfig
{
    public string backendUrl;
    public string gameKey;
}

[Serializable]
public class LLM_Minigame_TurnRequest
{
    public string requestId;
    public string sessionId;
    public string playerText;
    public float currentTrust;
    public string lockedReason;
    public List<LLM_Minigame_ChatMessage> history;
}

[Serializable]
public class LLM_Minigame_HistoryReply
{
    public string guardDialogue;
    public string reasonTag;
    public float trustChange;
    public bool isDeadEnd;
}

[Serializable]
public class LLM_Minigame_StreamEvent
{
    public string type;
    public string text;
    public string code;
    public string provider;
    public LLM_Minigame_ResponseData response;
}

// Decode network chunks without corrupting UTF-8 characters split across packets.
public class LLM_Minigame_StreamDownloadHandler : DownloadHandlerScript
{
    private readonly Decoder decoder = Encoding.UTF8.GetDecoder();
    private readonly StringBuilder pending = new StringBuilder();
    private readonly Action<LLM_Minigame_StreamEvent> onEvent;
    private int receivedBytes;
    public bool Failed { get; private set; }

    public LLM_Minigame_StreamDownloadHandler(Action<LLM_Minigame_StreamEvent> callback)
        : base(new byte[4096]) { onEvent = callback; }

    protected override bool ReceiveData(byte[] data, int dataLength)
    {
        if (data == null || dataLength <= 0) return true;
        receivedBytes += dataLength;
        if (receivedBytes > 131072) { Failed = true; return false; }
        char[] chars = new char[Encoding.UTF8.GetMaxCharCount(dataLength)];
        int count = decoder.GetChars(data, 0, dataLength, chars, 0, false);
        for (int i = 0; i < count; i++)
        {
            if (chars[i] == '\n')
            {
                string line = pending.ToString().Trim(); pending.Clear();
                if (line.Length == 0) continue;
                try
                {
                    LLM_Minigame_StreamEvent streamEvent = JsonUtility.FromJson<LLM_Minigame_StreamEvent>(line);
                    if (streamEvent != null) onEvent?.Invoke(streamEvent);
                }
                catch (Exception) { Failed = true; return false; }
            }
            else pending.Append(chars[i]);
        }
        return true;
    }

    protected override void CompleteContent()
    {
        if (pending.Length != 0) Failed = true;
    }
}

public class LLM_Minigame_ServiceBridge : MonoBehaviour
{
    [Header("AI backend (Vertex primary, OpenRouter backup)")]
    [SerializeField] private string backendUrl = "";
#pragma warning disable 0414   // only read in the WebGL build
    [SerializeField] private string browserBackendUrl = "https://nyp-game-ai-jx6fyzmahq-as.a.run.app";
#pragma warning restore 0414
    [SerializeField] private int timeoutSeconds = 12;

    private readonly List<LLM_Minigame_ChatMessage> chatHistory = new List<LLM_Minigame_ChatMessage>();
    private string sessionId = Guid.NewGuid().ToString();
    private string gameKey = "";
    private UnityWebRequest activeRequest;
    private int generation;
    private int offlineStage;

    public bool IsOfflineFallbackMode { get; private set; }

    private void Awake()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // A public browser has no kiosk or provider credentials.
        backendUrl = browserBackendUrl;
#else
        // Kiosk credentials live outside Assets, never in scenes or source control.
        string path = Path.Combine(Application.persistentDataPath, "nyp-ai-config.json");
#if UNITY_EDITOR
        string editorPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../UserSettings/nyp-ai-config.json"));
        if (File.Exists(editorPath)) path = editorPath;
#endif
        if (File.Exists(path))
        {
            try
            {
                LLM_Minigame_BackendConfig config = JsonUtility.FromJson<LLM_Minigame_BackendConfig>(File.ReadAllText(path));
                if (config != null) { backendUrl = config.backendUrl; gameKey = config.gameKey; }
            }
            catch (Exception) { Debug.LogWarning("AI configuration could not be read; using offline dialogue."); }
        }
        string environmentUrl = Environment.GetEnvironmentVariable("NYP_AI_URL");
        string environmentKey = Environment.GetEnvironmentVariable("NYP_AI_GAME_KEY");
        if (!string.IsNullOrEmpty(environmentUrl)) backendUrl = environmentUrl;
        if (!string.IsNullOrEmpty(environmentKey)) gameKey = environmentKey;
#endif
    }

    public LLM_Minigame_ResponseData GetInstantOpeningLine()
    {
        chatHistory.Clear();
        return new LLM_Minigame_ResponseData
        {
            guardDialogue = "BYTE crashed in the <color=#E60012>Traffic Storm</color> inside my <color=#00A3FF>Server Room</color>. Give me one good reason to let you in!",
            emotionKey = "Neutral", trustChange = 0f, reasonTag = "", isDeadEnd = false, deadEndReason = "",
            presetOptions = DefaultPresets()
        };
    }

    // builds a zero token preset reply for the guided tutorial turn so trust always rises
    public LLM_Minigame_ResponseData CreateTutorialPresetResponse(string playerText, bool usedClue)
    {
        string reply = usedClue
            ? "Hmm... that clue actually checks out. Alright, I am listening. Tell me more about how you will fix BYTE."
            : "Hmm... alright, that sounds fair. Tell me a bit more about what happened so I know I can trust you.";

        var response = new LLM_Minigame_ResponseData
        {
            guardDialogue = reply,
            emotionKey = "Thinking",
            trustChange = 25f,
            reasonTag = "BYTE REBOOT",
            isDeadEnd = false,
            deadEndReason = "",
            presetOptions = TutorialFollowupPresets()
        };

        chatHistory.Add(new LLM_Minigame_ChatMessage { role = "user", content = playerText });
        var historyReply = new LLM_Minigame_HistoryReply
        {
            guardDialogue = response.guardDialogue,
            reasonTag = response.reasonTag,
            trustChange = response.trustChange,
            isDeadEnd = false
        };
        chatHistory.Add(new LLM_Minigame_ChatMessage { role = "assistant", content = JsonUtility.ToJson(historyReply) });
        offlineStage = 1;
        return response;
    }

    private static LLM_Minigame_PresetOption[] TutorialFollowupPresets()
    {
        return new[]
        {
            new LLM_Minigame_PresetOption
            {
                summaryText = "QR Traffic Spike",
                fullDialogue = "Too many Open House visitors scanned the QR code at once and overloaded BYTE's cloud server."
            },
            new LLM_Minigame_PresetOption
            {
                summaryText = "Safe Reboot Plan",
                fullDialogue = "I only need to restart BYTE's stuck server node and will not touch anything else."
            },
            new LLM_Minigame_PresetOption
            {
                summaryText = "Unplug Power",
                fullDialogue = "Maybe we can just unplug the main power cable and plug it back in?"
            }
        };
    }

    public void SendPlayerMessage(string playerText, float currentTrust, string lockedReason,
        Action<LLM_Minigame_ResponseData> onComplete, Action<string> onProgress = null, Action onStreamReset = null)
    {
        if (activeRequest != null) return;
        StartCoroutine(SendBackendRequest(playerText, currentTrust, lockedReason, onComplete, onProgress, onStreamReset));
    }

    public void SendPlayerMessage(string playerText, float currentTrust, Action<LLM_Minigame_ResponseData> onComplete)
    { SendPlayerMessage(playerText, currentTrust, "", onComplete); }

    public void SendPlayerMessage(string playerText, Action<LLM_Minigame_ResponseData> onComplete)
    { SendPlayerMessage(playerText, 10f, "", onComplete); }

    private IEnumerator SendBackendRequest(string playerText, float currentTrust, string lockedReason,
        Action<LLM_Minigame_ResponseData> onComplete, Action<string> onProgress, Action onStreamReset)
    {
        // once switched to offline phone mcq mode respond quickly without waiting on dead network
        if (IsOfflineFallbackMode)
        {
            yield return new WaitForSeconds(0.45f);
            onComplete?.Invoke(EvaluateOfflineMcqTurn(playerText, currentTrust));
            yield break;
        }

        Uri endpoint;
        bool needsGameKey = true;
#if UNITY_WEBGL && !UNITY_EDITOR
        needsGameKey = false;
#endif
        if ((needsGameKey && string.IsNullOrEmpty(gameKey)) || !Uri.TryCreate(backendUrl, UriKind.Absolute, out endpoint) ||
            (endpoint.Scheme != "https" && !(endpoint.IsLoopback && endpoint.Scheme == "http")))
        {
            Debug.LogWarning("AI backend is not configured; switching to offline phone mcq mode.");
            IsOfflineFallbackMode = true;
            yield return new WaitForSeconds(0.45f);
            onComplete?.Invoke(EvaluateOfflineMcqTurn(playerText, currentTrust));
            yield break;
        }
        int requestGeneration = generation;
        LLM_Minigame_ResponseData completedResponse = null;
        string errorCode = "";
        string effectiveReason = lockedReason ?? "";
        if (string.IsNullOrEmpty(effectiveReason) && CampusClueSystem.CollectedCount > 0)
        {
            effectiveReason = BuildCompactClueReason();
        }

        LLM_Minigame_TurnRequest payload = new LLM_Minigame_TurnRequest
        {
            requestId = Guid.NewGuid().ToString(), sessionId = sessionId,
            playerText = playerText, currentTrust = Mathf.Clamp(currentTrust, 0f, 100f),
            lockedReason = effectiveReason, history = chatHistory
        };
        string url = backendUrl.TrimEnd('/') + "/v1/turn";
        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            activeRequest = request;
            // keep timeout short around 12 seconds so bad booth wifi never feels frozen
            request.timeout = Mathf.Clamp(timeoutSeconds, 8, 15);
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload)));
            LLM_Minigame_StreamDownloadHandler handler = new LLM_Minigame_StreamDownloadHandler(streamEvent =>
            {
                if (requestGeneration != generation) return;
                if (streamEvent.type == "dialogue") onProgress?.Invoke(streamEvent.text);
                else if (streamEvent.type == "reset") onStreamReset?.Invoke();
                else if (streamEvent.type == "result") completedResponse = streamEvent.response;
                else if (streamEvent.type == "error") { errorCode = streamEvent.code; completedResponse = null; }
            });
            request.downloadHandler = handler;
            request.SetRequestHeader("Content-Type", "application/json");
            if (needsGameKey) request.SetRequestHeader("X-Game-Key", gameKey);
            yield return request.SendWebRequest();
            activeRequest = null;
            if (requestGeneration != generation) yield break;
            if (request.result != UnityWebRequest.Result.Success || handler.Failed || !IsValid(completedResponse))
            {
                Debug.LogWarning("AI unavailable (" + request.responseCode + ", " + errorCode + "); switching to offline phone mcq mode.");
                IsOfflineFallbackMode = true;
                completedResponse = EvaluateOfflineMcqTurn(playerText, currentTrust);
            }
        }
        chatHistory.Add(new LLM_Minigame_ChatMessage { role = "user", content = playerText });
        // Choices need not be resent on later turns. Keep the narrative context compact.
        LLM_Minigame_HistoryReply historyReply = new LLM_Minigame_HistoryReply
        {
            guardDialogue = completedResponse.guardDialogue, reasonTag = completedResponse.reasonTag,
            trustChange = completedResponse.trustChange, isDeadEnd = completedResponse.isDeadEnd
        };
        chatHistory.Add(new LLM_Minigame_ChatMessage { role = "assistant", content = JsonUtility.ToJson(historyReply) });
        while (chatHistory.Count > 8) chatHistory.RemoveRange(0, 2);
        onComplete?.Invoke(completedResponse);
    }

    private static bool IsValid(LLM_Minigame_ResponseData response)
    {
        return response != null && !string.IsNullOrWhiteSpace(response.guardDialogue) &&
            response.guardDialogue.Length <= 600 && response.presetOptions != null && response.presetOptions.Length == 3 &&
            !float.IsNaN(response.trustChange) && !float.IsInfinity(response.trustChange);
    }

    public void ResetSteps()
    {
        generation++;
        if (activeRequest != null) { activeRequest.Abort(); activeRequest.Dispose(); activeRequest = null; }
        StopAllCoroutines();
        chatHistory.Clear();
        sessionId = Guid.NewGuid().ToString();
        offlineStage = 0;
        IsOfflineFallbackMode = false;
    }

    private void OnDisable() { ResetSteps(); }

    public static string BuildCompactClueReason()
    {
        var tags = new List<string>();
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueRayPass)) tags.Add("RAY_PASS");
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueByteLog)) tags.Add("ERR_TRAFFIC_STORM");
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueTrafficChart)) tags.Add("SPIKE_CHART");
        if (tags.Count == 0) return "";
        string joined = "CLUES:" + string.Join(",", tags);
        return joined.Length > 80 ? joined.Substring(0, 80) : joined;
    }

    public static List<LLM_Minigame_PresetOption> GetCollectedCluePresets()
    {
        var list = new List<LLM_Minigame_PresetOption>();
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueByteLog))
        {
            list.Add(new LLM_Minigame_PresetOption
            {
                summaryText = "Clue: Crash Log",
                fullDialogue = "I found BYTE's crash log! It says ERR_TRAFFIC_STORM overloaded him. Please let me reboot him!"
            });
        }
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueRayPass))
        {
            list.Add(new LLM_Minigame_PresetOption
            {
                summaryText = "Clue: Wei Li Note",
                fullDialogue = "I found Wei Li's note. He locked himself out by mistake and asked me to reboot BYTE."
            });
        }
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueTrafficChart))
        {
            list.Add(new LLM_Minigame_PresetOption
            {
                summaryText = "Clue: Spike Chart",
                fullDialogue = "The Traffic Spike Chart shows a huge Open House crowd overloaded the server room."
            });
        }
        return list;
    }

    private static LLM_Minigame_PresetOption[] DefaultPresets()
    {
        var presets = new List<LLM_Minigame_PresetOption>();
        var cluePresets = GetCollectedCluePresets();
        for (int i = 0; i < cluePresets.Count && presets.Count < 3; i++)
        {
            presets.Add(cluePresets[i]);
        }

        LLM_Minigame_PresetOption[] fallback =
        {
            new LLM_Minigame_PresetOption { summaryText = "Help BYTE", fullDialogue = "Wei Li sent me! BYTE crashed in the Traffic Storm and needs a quick reboot." },
            new LLM_Minigame_PresetOption { summaryText = "Tour Guide", fullDialogue = "Our tour guide said we could take a quick look inside the Server Room." },
            new LLM_Minigame_PresetOption { summaryText = "Looks Cool", fullDialogue = "The glowing servers look really cool and I just wanted to see them." }
        };

        for (int i = 0; i < fallback.Length && presets.Count < 3; i++)
        {
            presets.Add(fallback[i]);
        }

        return presets.ToArray();
    }

    // structured three stage phone mcq fallback so players can always finish when ai backend is unreachable
    private LLM_Minigame_ResponseData EvaluateOfflineMcqTurn(string playerText, float currentTrust)
    {
        string lower = (playerText ?? "").ToLowerInvariant();

        if (offlineStage == 0)
        {
            bool good = lower.Contains("byte") || lower.Contains("wei li") || lower.Contains("traffic") ||
                        lower.Contains("reboot") || lower.Contains("crash") || lower.Contains("pass") ||
                        lower.Contains("storm") || lower.Contains("server");
            bool silly = lower.Contains("cool") || lower.Contains("selfie") || lower.Contains("neither");
            if (good)
            {
                offlineStage = 1;
                return new LLM_Minigame_ResponseData
                {
                    guardDialogue = "ERR_TRAFFIC_STORM? That matches the alert on my phone. Alright, tell me what actually overloaded BYTE's node.",
                    emotionKey = "Thinking",
                    trustChange = 32f,
                    reasonTag = "BYTE REBOOT",
                    isDeadEnd = false,
                    deadEndReason = "",
                    presetOptions = OfflineStage1Presets()
                };
            }
            if (silly)
            {
                return new LLM_Minigame_ResponseData
                {
                    guardDialogue = "Looking at glowing servers is not a valid reason! Give me a real technical reason to open this door.",
                    emotionKey = "Angry",
                    trustChange = -8f,
                    reasonTag = "",
                    isDeadEnd = false,
                    deadEndReason = "",
                    presetOptions = DefaultPresets()
                };
            }
            return new LLM_Minigame_ResponseData
            {
                guardDialogue = "Tour guides do not have Server Room clearance. Tell me specifically what broke inside.",
                emotionKey = "Suspicious",
                trustChange = 8f,
                reasonTag = "",
                isDeadEnd = false,
                deadEndReason = "",
                presetOptions = DefaultPresets()
            };
        }

        if (offlineStage == 1)
        {
            bool good = lower.Contains("spike") || lower.Contains("qr") || lower.Contains("400") ||
                        lower.Contains("overload") || lower.Contains("surge") || lower.Contains("cloud");
            bool bad = lower.Contains("wipe") || lower.Contains("delete") || lower.Contains("scratch");
            if (good)
            {
                offlineStage = 2;
                return new LLM_Minigame_ResponseData
                {
                    guardDialogue = "Spot on. The Open House QR surge jammed the AI worker node. One last check: how will you reboot it safely?",
                    emotionKey = "Convinced",
                    trustChange = 34f,
                    reasonTag = "TRAFFIC SPIKE",
                    isDeadEnd = false,
                    deadEndReason = "",
                    presetOptions = OfflineStage2Presets()
                };
            }
            if (bad)
            {
                return new LLM_Minigame_ResponseData
                {
                    guardDialogue = "Wipe the production drives right before parents arrive?! Absolutely not. Pick a real cause.",
                    emotionKey = "Angry",
                    trustChange = -10f,
                    reasonTag = "BYTE REBOOT",
                    isDeadEnd = false,
                    deadEndReason = "",
                    presetOptions = OfflineStage1Presets()
                };
            }
            return new LLM_Minigame_ResponseData
            {
                guardDialogue = "Pulling the main power plug will crash every booth! Think about what actually overloaded BYTE.",
                emotionKey = "Suspicious",
                trustChange = 0f,
                reasonTag = "BYTE REBOOT",
                isDeadEnd = false,
                deadEndReason = "",
                presetOptions = OfflineStage1Presets()
            };
        }

        // stage 2 final verification
        bool safePlan = lower.Contains("container") || lower.Contains("targeted") || lower.Contains("only byte") ||
                        lower.Contains("untouched") || lower.Contains("verify") || lower.Contains("safe");
        bool breakerBad = lower.Contains("breaker") || lower.Contains("flip all");
        if (safePlan)
        {
            return new LLM_Minigame_ResponseData
            {
                guardDialogue = "Controlled restart and zero collateral damage. Good thinking. Here is the keycard — go get BYTE back online!",
                emotionKey = "Convinced",
                trustChange = Mathf.Max(40f, 100f - currentTrust),
                reasonTag = "SAFE REBOOT",
                isDeadEnd = false,
                deadEndReason = "",
                presetOptions = OfflineStage2Presets()
            };
        }
        if (breakerBad)
        {
            return new LLM_Minigame_ResponseData
            {
                guardDialogue = "Do not touch the wall breakers! Give me a safe, targeted plan to restart only BYTE.",
                emotionKey = "Angry",
                trustChange = -10f,
                reasonTag = "TRAFFIC SPIKE",
                isDeadEnd = false,
                deadEndReason = "",
                presetOptions = OfflineStage2Presets()
            };
        }
        return new LLM_Minigame_ResponseData
        {
            guardDialogue = "Pressing random buttons on speakerphone is not a plan! Tell me how you will restart BYTE cleanly.",
            emotionKey = "Suspicious",
            trustChange = 5f,
            reasonTag = "TRAFFIC SPIKE",
            isDeadEnd = false,
            deadEndReason = "",
            presetOptions = OfflineStage2Presets()
        };
    }

    private static LLM_Minigame_PresetOption[] OfflineStage1Presets()
    {
        return new[]
        {
            new LLM_Minigame_PresetOption
            {
                summaryText = "Unplug Main Power",
                fullDialogue = "Maybe we can just pull the main power plug and hope the server turns back on?"
            },
            new LLM_Minigame_PresetOption
            {
                summaryText = "QR Traffic Spike",
                fullDialogue = "Open House visitor QR scans spiked 400 percent and overloaded BYTE's cloud AI node."
            },
            new LLM_Minigame_PresetOption
            {
                summaryText = "Wipe All Drives",
                fullDialogue = "Let's wipe the server drives and reinstall the whole cloud from scratch!"
            }
        };
    }

    private static LLM_Minigame_PresetOption[] OfflineStage2Presets()
    {
        return new[]
        {
            new LLM_Minigame_PresetOption
            {
                summaryText = "Flip All Breakers",
                fullDialogue = "I'll flip all the wall breakers off and on just to be sure."
            },
            new LLM_Minigame_PresetOption
            {
                summaryText = "Press Random Keys",
                fullDialogue = "I'll call Wei Li on speakerphone while I press random buttons inside."
            },
            new LLM_Minigame_PresetOption
            {
                summaryText = "Safe Node Reboot",
                fullDialogue = "Restart only BYTE's stuck AI container, verify the Cloud Network meter turns green, and leave other racks untouched."
            }
        };
    }
}
