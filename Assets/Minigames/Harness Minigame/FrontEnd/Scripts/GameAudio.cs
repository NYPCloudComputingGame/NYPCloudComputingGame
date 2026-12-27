using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Background music + UI / interact / teleport / quest-complete sounds.
// Lives on GameSystems, so it keeps playing across scenes. Built by Tools > Front End > Build.
public class GameAudio : MonoBehaviour
{
    public static GameAudio Instance;

    [Header("Clips")]
    public AudioClip music;            // hub / home screen loop
    public AudioClip uiClick;          // any UI button
    public AudioClip interact;         // pressing E on an NPC / station / door
    public AudioClip dialogueBlip;     // advancing dialogue
    public AudioClip teleport;         // quest-panel jumps, TP pads, doors
    public AudioClip questComplete;

    [Header("Volume")]
    [Range(0, 1)] public float musicVolume = 0.28f;
    [Range(0, 1)] public float sfxVolume = 0.65f;
    public float musicFadeSeconds = 0.8f;

    [Header("Scenes with their own audio")]
    public string[] musicOffInScenes = { };
    [Tooltip("Scenes where the main music keeps playing but quieter")]
    public string[] quietMusicInScenes = { };
    [Range(0, 1)] public float quietMusicScale = 0.6f;
    public string[] clickOffInScenes = { };

    AudioSource musicSource;
    AudioSource uiHoverSource;
    AudioSource uiClickSource;
    AudioSource[] sfxPool;
    int sfxPoolIndex;
    const int SfxPoolSize = 6;
    Coroutine fade;
    int lastDone = -1;
    readonly List<RaycastResult> hits = new List<RaycastResult>();
    Selectable lastHovered;
    float lastHoverTime = -1f;

    void Awake()
    {
        if (Instance != null && Instance != this) { enabled = false; return; }
        Instance = this;
        // keep main scene music playing seamlessly in llm minigame
        var filtered = new List<string>();
        if (musicOffInScenes != null)
            foreach (var sc in musicOffInScenes)
                if (!string.IsNullOrEmpty(sc) && sc != "LLM_Minigame") filtered.Add(sc);
        musicOffInScenes = filtered.ToArray();
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true; musicSource.playOnAwake = false; musicSource.volume = 0;
        AudioMixerRouter.RouteAsMusic(musicSource);

        // dedicated ui hover and click voices so rapid hovers never clip vanish or warp other sfx pitch
        uiHoverSource = gameObject.AddComponent<AudioSource>();
        uiHoverSource.playOnAwake = false;
        AudioMixerRouter.RouteAsSFX(uiHoverSource);

        uiClickSource = gameObject.AddComponent<AudioSource>();
        uiClickSource.playOnAwake = false;
        AudioMixerRouter.RouteAsSFX(uiClickSource);

        // pooled sfx voices so every sound keeps its own independent pitch and volume
        sfxPool = new AudioSource[SfxPoolSize];
        for (int i = 0; i < SfxPoolSize; i++)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            AudioMixerRouter.RouteAsSFX(src);
            sfxPool[i] = src;
        }
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        PlayerTeleport.OnTeleportStarted += OnTeleportStarted;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        PlayerTeleport.OnTeleportStarted -= OnTeleportStarted;
        if (QuestManager.Instance != null) QuestManager.Instance.OnQuestsChanged -= OnQuestsChanged;
    }

    void Start()
    {
        if (QuestManager.Instance != null) QuestManager.Instance.OnQuestsChanged += OnQuestsChanged;
        UpdateMusic(SceneManager.GetActiveScene().name);
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        lastHovered = null;
        UpdateMusic(s.name);
    }

    // ---------------- music ----------------
    void UpdateMusic(string scene)
    {
        if (music == null) return;
        bool want = System.Array.IndexOf(musicOffInScenes, scene) < 0;
        if (want && !musicSource.isPlaying) { musicSource.clip = music; musicSource.Play(); }
        bool quiet = System.Array.IndexOf(quietMusicInScenes, scene) >= 0;
        FadeMusic(want ? musicVolume * (quiet ? quietMusicScale : 1f) : 0f);
    }

    void FadeMusic(float to)
    {
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(FadeRoutine(to));
    }

    IEnumerator FadeRoutine(float to)
    {
        float from = musicSource.volume, t = 0;
        while (t < musicFadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(from, to, t / musicFadeSeconds);
            yield return null;
        }
        musicSource.volume = to;
        if (to <= 0.001f) musicSource.Pause();
    }

    public void SetMusicVolume(float v) { musicVolume = Mathf.Clamp01(v); if (musicSource.isPlaying) musicSource.volume = musicVolume; }

    // ---------------- sfx ----------------
    public void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null || sfxPool == null || sfxPool.Length == 0) return;
        // pick a free voice or steal the oldest voice cleanly so pitch never warps playing sounds
        AudioSource chosen = null;
        for (int i = 0; i < sfxPool.Length; i++)
        {
            int idx = (sfxPoolIndex + i) % sfxPool.Length;
            if (!sfxPool[idx].isPlaying)
            {
                chosen = sfxPool[idx];
                sfxPoolIndex = (idx + 1) % sfxPool.Length;
                break;
            }
        }
        if (chosen == null)
        {
            chosen = sfxPool[sfxPoolIndex];
            sfxPoolIndex = (sfxPoolIndex + 1) % sfxPool.Length;
            chosen.Stop();
        }
        chosen.clip = clip;
        chosen.pitch = pitch;
        chosen.volume = Mathf.Clamp01(sfxVolume * volume);
        chosen.Play();
    }

    public static void PlayClick()
    {
        if (Instance == null || Instance.uiClick == null || Instance.uiClickSource == null) return;
        Instance.uiClickSource.Stop();
        Instance.uiClickSource.clip = Instance.uiClick;
        Instance.uiClickSource.pitch = 1f;
        Instance.uiClickSource.volume = Mathf.Clamp01(Instance.sfxVolume * 0.55f);
        Instance.uiClickSource.Play();
    }

    public static void PlayHover()
    {
        if (Instance == null || Instance.uiHoverSource == null) return;
        var clip = Instance.dialogueBlip != null ? Instance.dialogueBlip : Instance.uiClick;
        if (clip == null) return;
        // retrigger dedicated hover voice cleanly so spamming never stacks louder or goes silent
        Instance.uiHoverSource.Stop();
        Instance.uiHoverSource.clip = clip;
        Instance.uiHoverSource.pitch = 1.32f;
        Instance.uiHoverSource.volume = Mathf.Clamp01(Instance.sfxVolume * 0.11f);
        Instance.uiHoverSource.Play();
    }
    public static void PlayInteract() { if (Instance) Instance.Play(Instance.interact, 0.38f, 1f); }
    public static void PlayDialogueAdvance() { if (Instance) Instance.Play(Instance.dialogueBlip, 0.42f, 1f); }
    public static void PlayTransitionIn() { if (Instance) Instance.Play(Instance.teleport, 0.36f, 0.94f); }
    public static void PlayTransitionOut() { if (Instance) Instance.Play(Instance.teleport, 0.30f, 1.12f); }

    void OnTeleportStarted() => Play(teleport, 0.44f, 1f);

    void OnQuestsChanged()
    {
        var qm = QuestManager.Instance;
        if (qm == null) return;
        int done = qm.CompletedNames().Count;
        if (lastDone >= 0 && done > lastDone) Play(questComplete, 0.36f, 1f);
        lastDone = done;
    }

    void Update()
    {
        string scene = SceneManager.GetActiveScene().name;

        // ui button clicks across scenes only when input is not locked by animation or transition
        if (!ScreenFader.IsTransitioning && !FrontEndUI.IsMenuInputLocked
            && PointerPressed(out Vector2 pos) && System.Array.IndexOf(clickOffInScenes, scene) < 0 && OverButton(pos))
            PlayClick();

        // subtle hover blip on any interactable button toggle or dropdown across all scenes
        if (!ScreenFader.IsTransitioning && !FrontEndUI.IsMenuInputLocked
            && System.Array.IndexOf(clickOffInScenes, scene) < 0 && MousePointerPosition(out Vector2 hoverPos))
        {
            var hovered = HoveredButton(hoverPos);
            if (hovered != lastHovered)
            {
                lastHovered = hovered;
                if (hovered != null && Time.unscaledTime - lastHoverTime > 0.04f)
                {
                    lastHoverTime = Time.unscaledTime;
                    PlayHover();
                }
            }
        }
        else if (lastHovered != null)
        {
            lastHovered = null;
        }

        // play click when toggling pause menu with escape key
#if ENABLE_INPUT_SYSTEM
        if (!ScreenFader.IsTransitioning && !FrontEndUI.IsMenuInputLocked
            && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !TypingGuard.IsTyping)
            PlayClick();
#endif

        // interact sound when pressing e on a world target outside dialogue
        if (InteractPressed())
        {
            var dm = DialogueManager.Instance;
            if (dm == null || !dm.IsDialogueRunning)
            {
                var player = GameObject.FindWithTag("Player");
                var pi = player != null ? player.GetComponent<PlayerInteraction>() : null;
                if (pi != null && pi.isActiveAndEnabled && pi.CurrentTarget != null) PlayInteract();
            }
        }
    }

    bool OverButton(Vector2 pos) => HoveredButton(pos, forHover: false) != null;

    Selectable HoveredButton(Vector2 pos, bool forHover = true)
    {
        var es = EventSystem.current;
        if (es == null) return null;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = pos }, hits);
        if (hits.Count == 0) return null;

        var topGo = hits[0].gameObject;
        var sel = topGo.GetComponentInParent<Selectable>();
        if (sel == null || !sel.IsInteractable() || !(sel is Button || sel is Toggle || sel is TMPro.TMP_Dropdown))
            return null;

        // never hover or click buttons blocked behind an open popup
        if (OHPopup.IsOpen && OHPopup.Current != null && !sel.transform.IsChildOf(OHPopup.Current.transform))
            return null;

        // during dialogue only the skip button is actually clickable
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning)
        {
            if (sel.gameObject.name != "SkipDialogueButton") return null;
        }

        // skip buttons explicitly opted out of hover sfx such as minimap or locked quests
        if (forHover)
        {
            var filter = sel.GetComponentInParent<UIHoverFilter>();
            if (filter != null && filter.suppressHoverSfx) return null;
        }

        return sel;
    }

    static bool MousePointerPosition(out Vector2 pos)
    {
        pos = default;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            pos = Mouse.current.position.ReadValue();
            return true;
        }
        return false;
#else
        if (Input.mousePresent)
        {
            pos = Input.mousePosition;
            return true;
        }
        return false;
#endif
    }

    static bool PointerPressed(out Vector2 pos)
    {
        pos = default;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) { pos = Mouse.current.position.ReadValue(); return true; }
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        { pos = Touchscreen.current.primaryTouch.position.ReadValue(); return true; }
        return false;
#else
        if (Input.GetMouseButtonDown(0)) { pos = Input.mousePosition; return true; }
        return false;
#endif
    }

    static bool InteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame && !TypingGuard.IsTyping;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }
}
