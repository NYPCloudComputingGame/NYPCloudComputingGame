using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// algorithm chef minigame with animated papers please compare card drop student switch and hover feedback
public class AlgorithmChef : MonoBehaviour
{
    [Tooltip("Quest id in QuestManager")]
    public string questName = "Wire Game";
    public float secondsPerStudent = 60f;
    [Tooltip("Conveyor speed for the first student and increase per student")]
    public float beltSpeed = 105f, beltSpeedStep = 10f;
    public int lives = 3;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip clickClip, correctClip, wrongClip, completeClip;
    [Range(0, 1)] public float correctVolume = 0.35f, wrongVolume = 0.35f, completeVolume = 0.5f;

    class Course { public string full, shortTitle, portrait; public string[] skills, icons; }
    class Card
    {
        public string name;
        public int course, skill;
        public bool career;
        public string icon;
    }

    static readonly Course[] Courses =
    {
        new Course { full = "Diploma in Cybersecurity & Digital Forensics (C54)", shortTitle = "Cybersecurity (C54)", portrait = "AlgorithmChef/ac_student_0",
            skills = new[] { "ETHICAL HACKING", "NETWORK SECURITY", "DIGITAL FORENSICS" }, icons = new[] { "shield", "lock", "search" } },
        new Course { full = "Diploma in Applied AI & Analytics (C43)", shortTitle = "Applied AI (C43)", portrait = "AlgorithmChef/ac_student_1",
            skills = new[] { "ARTIFICIAL INTELLIGENCE", "DATA ANALYTICS", "MACHINE LEARNING" }, icons = new[] { "chip", "chart", "net" } },
        new Course { full = "Diploma in Computing (C85)", shortTitle = "Computing (C85)", portrait = "AlgorithmChef/ac_student_2",
            skills = new[] { "CLOUD COMPUTING", "FULL STACK DEV", "UX & AGILE DESIGN" }, icons = new[] { "cloud", "code", "phone" } },
        new Course { full = "Diploma in Business & Financial Technology (C35)", shortTitle = "FinTech (C35)", portrait = "AlgorithmChef/ac_student_3",
            skills = new[] { "BLOCKCHAIN", "DIGITAL BANKING", "FINANCE & BUSINESS" }, icons = new[] { "chain", "bank", "case" } },
    };

    static List<Card> deckData;
    static List<Card> AllCards()
    {
        if (deckData != null) return deckData;
        var d = new List<Card>();
        void M(int course, int skill, params string[] names) { foreach (var n in names) d.Add(new Card { course = course, skill = skill, name = n }); }
        void J(int course, int skill, params string[] names) { foreach (var n in names) d.Add(new Card { course = course, skill = skill, name = n, career = true }); }
        void X(string name, string icon, bool career) => d.Add(new Card { course = -1, skill = -1, name = name, icon = icon, career = career });

        M(0, 0, "Ethical Hacking", "Secure Software Development");
        J(0, 0, "Penetration Tester");
        M(0, 1, "Network Security & Firewalls", "Cryptography & Encryption", "Cloud Security Operations");
        J(0, 1, "Security Engineer");
        M(0, 2, "Digital Evidence Recovery", "Malware Analysis");
        J(0, 2, "Forensics Investigator", "Incident Response Specialist");

        M(1, 0, "Generative AI & Prompting", "Computer Vision");
        J(1, 0, "AI Solutions Architect");
        M(1, 1, "Data Visualisation & Dashboards", "Big Data Analytics", "Python for Data Science");
        J(1, 1, "Data Analyst", "Business Intelligence Analyst");
        M(1, 2, "Machine Learning", "Deep Learning & Neural Nets");
        J(1, 2, "Data Scientist");

        M(2, 0, "Cloud Architecture", "Cloud Infrastructure & Networks", "Database Management Systems");
        J(2, 0, "Cloud Developer");
        M(2, 1, "Web Application Development", "Internet of Things (IoT)");
        J(2, 1, "Full Stack Developer", "Mobile App Developer");
        M(2, 2, "Agile Software Development");
        J(2, 2, "UI/UX Designer");

        M(3, 0, "Blockchain Technology", "Smart Contracts & Web3");
        M(3, 1, "Digital Payments & E-Wallets", "Digital Banking Systems");
        J(3, 1, "FinTech Specialist", "FinTech Application Developer");
        M(3, 2, "Financial Analytics", "Tech Innovation for Business");
        J(3, 2, "Digital Product Manager", "IT Business Consultant");

        X("Barista Latte Art", "cup", false); X("Bubble Tea Mixology", "cup", false); X("Pastry Baking Basics", "cup", false);
        X("Intro to Dental Care", "what", false); X("Origami Folding 101", "what", false); X("Scuba Diving Basics", "wave", false);
        X("Horseback Riding", "what", false); X("Pottery & Ceramics", "what", false); X("Ballroom Dancing", "star", false);
        X("Astronaut", "star", true); X("Florist", "flower", true); X("Lifeguard", "wave", true); X("Magician", "star", true); X("Zookeeper", "what", true);
        deckData = d;
        return d;
    }

    static string SkillOf(Card c) => c.course < 0 ? "NOT AN IT SKILL" : Courses[c.course].skills[c.skill];
    static string IconOf(Card c) => c.course < 0 ? c.icon : Courses[c.course].icons[c.skill];

    static readonly Color Navy = Hex("#141B2E"), Ink = Hex("#0B0F1C"), Cream = Hex("#FBF6E9"), Aqua = Hex("#6FD8FF"),
        Emerald = Hex("#3DDC97"), Amber = Hex("#F5C04A"), DeepBlue = Hex("#1E2942"), Slate = Hex("#2C3560"),
        Muted = Hex("#AEB8DA"), Red = Hex("#E8505B"), CardInk = Hex("#1B2440");
    static readonly Vector2 C = new Vector2(0.5f, 0.5f);

    const int Slots = 3;
    const int TotalStudents = 3;
    const float LeftColX = -420f, RightColX = 395f;
    const float LeftPanelRestY = -36f;
    const float BeltY = 30f, BeltW = 670f, BeltH = 528f;
    const float CardW = 556f, CardH = 166f, CardGap = 216f;
    const float ZoneHalf = 100f, SpawnY = 345f, ExitY = -345f;
    const float ZoneSlowFactor = 0.38f;
    const float GapCatchupFactor = 2.25f;

    Sprite panelMain, modalWin, btnRecommend, btnReject, btnRecommendHover, btnRejectHover, btnAqua, btnSlate, slotEmpty, slotFilled;
    Sprite cardFrame, feedbackPill, glowSprite, tagSprite, handPointer;
    Sprite heartOn, heartOff, clockIcon, checkIcon;
    Sprite badgeCareer, badgeModule, badgeOther;
    readonly Texture2D[] beltFrames = new Texture2D[4];
    readonly Sprite[] zoneFrames = new Sprite[3];
    readonly Sprite[] compareMatchFrames = new Sprite[2];
    readonly Sprite[] compareMissFrames = new Sprite[2];
    TMP_FontAsset headFont, bodyFont;
    readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

    class SkillSlot { public RectTransform rt; public Image back, icon, tick; public TextMeshProUGUI label; public bool filled; }
    class View { public RectTransform rt, skillChip; public CanvasGroup cg; public Image glow; public Card card; public bool on; }

    Canvas canvas;
    RectTransform canvasRT, root, belt, rejectBtn, recommendBtn, leftPanelOutline, skillsListGroup, beltPanel;
    CanvasGroup rootGroup;
    RawImage beltImage;
    Image zoneImage, portrait, skillsOutline;
    Button rejectButton, recommendButton;
    TextMeshProUGUI timeText, courseText, studentSubText;
    GameObject overlay;
    readonly List<Image> hearts = new List<Image>();
    readonly SkillSlot[] slots = new SkillSlot[Slots];
    readonly List<Image> studentPips = new List<Image>();
    readonly List<TextMeshProUGUI> studentPipTexts = new List<TextMeshProUGUI>();

    readonly List<View> cards = new List<View>();
    View inZone;
    readonly List<string> recent = new List<string>();
    readonly List<int> order = new List<int>();
    readonly List<int> lost = new List<int>();

    int student, roundId, courseIdx, livesLeft, cardsSeen, sinceMatch, lastTickSec;
    float timeLeft, pauseLeft, beltAnimAccum, zoneAnimTimer, compareAnimTimer;
    bool playing, dialogueActive, transitioningStudent;

    // guided tutorial and animated papers please compare state
    IEnumerator tutorial;
    RectTransform tutRoot, tutHand, tutPill, compareRoot;
    readonly List<Image> activeCompareBoxes = new List<Image>();
    bool activeCompareIsMatch;
    Coroutine compareFlashRoutine;
    Vector2 tutHandBase;
    int practiceWant = -1;

    Course Me => Courses[courseIdx];
    int Filled { get { int n = 0; foreach (var k in slots) if (k.filled) n++; return n; } }
    bool Fits(Card c) => c.course == courseIdx;

    void Start()
    {
        if (audioSource != null) AudioMixerRouter.RouteAsSFX(audioSource);
        LoadArt();
        BuildUI();

        var pool = new List<int>();
        for (int i = 0; i < Courses.Length; i++) pool.Insert(Random.Range(0, pool.Count + 1), i);
        for (int i = 0; i < TotalStudents && i < pool.Count; i++) order.Add(pool[i]);

        NewRound(0);
        StartCoroutine(tutorial = IntroAndTutorialRoutine());
    }

    void NewRound(int index, bool spawnOffTop = false)
    {
        student = index;
        roundId++;
        courseIdx = order[student];
        livesLeft = lives;
        cardsSeen = 0;
        sinceMatch = 0;
        pauseLeft = 0f;
        timeLeft = secondsPerStudent;
        lastTickSec = Mathf.CeilToInt(timeLeft);
        recent.Clear();
        ClearCompareLink();

        foreach (var v in cards) if (v.rt != null) Destroy(v.rt.gameObject);
        cards.Clear();
        inZone = null;

        for (int i = 0; i < Slots; i++)
        {
            slots[i].filled = false;
            slots[i].label.text = Me.skills[i];
            slots[i].icon.sprite = Icon(Me.icons[i]);
            PaintSlot(i);
        }
        PaintPips(student);
        courseText.text = Me.shortTitle;
        if (studentSubText != null) studentSubText.text = "STUDENT " + (student + 1) + " OF " + order.Count + "  -  MATCH 3 SKILLS";

        var p = Resources.Load<Sprite>(Me.portrait);
        portrait.sprite = p;
        portrait.color = p != null ? Color.white : new Color(1, 1, 1, 0);

        float startY = spawnOffTop ? SpawnY + 120f : 195f;
        cards.Add(Spawn(startY));
        cards.Add(Spawn(startY + CardGap));
        RefreshStats();
        ShowButtonsReady();
    }

    void PaintSlot(int i)
    {
        var k = slots[i];
        k.back.sprite = k.filled ? slotFilled : slotEmpty;
        k.back.color = Color.white;
        k.label.color = k.filled ? Ink : Cream;
        k.tick.gameObject.SetActive(k.filled);
    }

    void PaintPips(int current)
    {
        for (int i = 0; i < studentPips.Count; i++)
        {
            studentPips[i].sprite = i < current ? (lost.Contains(i) ? btnReject : btnRecommend) : i == current ? btnAqua : btnSlate;
            studentPipTexts[i].color = i <= current ? Ink : Muted;
        }
    }

    Card Draw()
    {
        cardsSeen++;
        var open = new List<int>();
        for (int i = 0; i < Slots; i++)
            if (!slots[i].filled && !cards.Exists(v => Fits(v.card) && v.card.skill == i)) open.Add(i);

        bool match = open.Count > 0 && (cardsSeen == 1 || (cardsSeen != 2 && (sinceMatch >= 2 || Random.value < 0.45f)));
        sinceMatch = match ? 0 : sinceMatch + 1;
        bool otherIT = cardsSeen == 2 || Random.value < 0.75f;
        int skill = match ? open[Random.Range(0, open.Count)] : -1;

        System.Predicate<Card> want = k => match ? Fits(k) && k.skill == skill : otherIT ? k.course >= 0 && !Fits(k) : k.course < 0;
        var pool = AllCards().FindAll(k => want(k) && !recent.Contains(k.name));
        if (pool.Count == 0) pool = AllCards().FindAll(want);
        var card = pool[Random.Range(0, pool.Count)];
        recent.Add(card.name);
        if (recent.Count > 8) recent.RemoveAt(0);
        return card;
    }

    // subtle board slide up then ada persona dialogue then animated papers please tutorial
    IEnumerator IntroAndTutorialRoutine()
    {
        rootGroup.alpha = 0f;
        root.anchoredPosition = new Vector2(0f, -56f);

        while (ScreenFader.IsTransitioning) yield return null;
        yield return new WaitForSecondsRealtime(0.14f);

        const float dur = 0.38f;
        for (float t = 0f; t < dur; t += Mathf.Min(Time.unscaledDeltaTime, 0.04f))
        {
            float p = Mathf.Clamp01(t / dur);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            rootGroup.alpha = ease;
            root.anchoredPosition = new Vector2(0f, Mathf.Lerp(-56f, 0f, ease));
            yield return null;
        }
        rootGroup.alpha = 1f;
        root.anchoredPosition = Vector2.zero;

        yield return new WaitForSecondsRealtime(0.20f);

        bool introDone = false;
        PlayAdaDialogue(
            new[]
            {
                "The Traffic Storm scrambled our Open House course kiosk, so students are getting random cards!",
                "Compare each card's skill against the student's 3 skills on the left. Recommend matches and reject the rest."
            },
            () => introDone = true,
            "Ada asks you to help fix the scrambled course kiosk by comparing each card against the student's 3 skills on the left."
        );
        while (!introDone) yield return null;

        yield return new WaitForSecondsRealtime(0.15f);

        // step 1 show compare boxes first then prompt and hand pointer on recommend
        yield return BringCardToZone();
        if (inZone != null && Fits(inZone.card))
        {
            PlayUiCue(0.24f, 1.18f, useInteract: true);
            ShowCompareLink(slots[inZone.card.skill].rt, inZone.skillChip, true, "SAME SKILL!");
        }
        yield return new WaitForSecondsRealtime(0.45f);

        string recPrompt = IsMobile()
            ? "SAME SKILL! Tap RECOMMEND"
            : "SAME SKILL! Click RECOMMEND";
        yield return PracticeStep(1, recommendBtn, recPrompt);
        ClearCompareLink();

        // step 2 show no match compare boxes first then prompt and hand pointer on reject
        yield return BringCardToZone();
        if (inZone != null)
        {
            PlayUiCue(0.24f, 0.92f, useInteract: true);
            ShowCompareLink(skillsListGroup, inZone.skillChip, false, "NO MATCH!");
        }
        yield return new WaitForSecondsRealtime(0.45f);

        string rejPrompt = IsMobile()
            ? "NOT ON THEIR LIST! Tap REJECT"
            : "NOT ON THEIR LIST! Click REJECT";
        yield return PracticeStep(0, rejectBtn, rejPrompt);
        ClearCompareLink();

        tutorial = null;
        ClearTutorialGuide();
        playing = true;
        ShowButtonsReady();
    }

    IEnumerator BringCardToZone()
    {
        while (inZone == null || inZone.rt.anchoredPosition.y > 4f)
        {
            MoveBelt(Time.deltaTime * 2.4f, ignoreSpeedMod: true);
            yield return null;
        }
    }

    IEnumerator PracticeStep(int want, RectTransform targetBtn, string prompt)
    {
        PlayUiCue(0.20f, 1.08f, useInteract: false);
        ShowTutorialGuide(targetBtn, prompt);
        if (tutHand != null) tutHand.gameObject.SetActive(false);
        yield return new WaitForSecondsRealtime(0.22f);
        if (tutHand != null)
        {
            tutHand.gameObject.SetActive(true);
            PlayUiCue(0.18f, 1.24f, useInteract: false);
            StartCoroutine(SlamIn(tutHand, 1.45f, 0.22f));
        }
        practiceWant = want;
        ShowButtonsReady();
        while (practiceWant >= 0) yield return null;
        ClearTutorialGuide();
        yield return new WaitForSeconds(0.40f);
    }

    void ShowTutorialGuide(RectTransform targetBtn, string prompt)
    {
        ClearTutorialGuide();
        tutRoot = R("TutorialGuide", root, C, C, Vector2.zero, new Vector2(1920, 1080));

        // place banner cleanly above the select zone so it never collides with the hand pointer
        tutPill = Panel("TutPill", tutRoot, RightColX, BeltY + 210f, 646f, 78f, feedbackPill);
        var txt = T("Text", tutPill, prompt, 30f, Amber, TextAlignmentOptions.Center, bodyFont);
        OHPopup.Place(txt.rectTransform, Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-16, -4));
        txt.enableAutoSizing = true; txt.fontSizeMin = 20f; txt.fontSizeMax = 30f; txt.fontStyle = FontStyles.Bold;
        StartCoroutine(SlamIn(tutPill, 1.48f, 0.24f));

        // bounce pointing finger cleanly above the target button clear of all text
        if (targetBtn != null)
        {
            tutHandBase = targetBtn.anchoredPosition + new Vector2(0f, 84f);
            tutHand = R("TutHand", tutRoot, C, C, tutHandBase, new Vector2(82f, 82f));
            var img = tutHand.gameObject.AddComponent<Image>();
            img.sprite = handPointer;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = handPointer != null ? Color.white : Amber;
            tutHand.localRotation = Quaternion.Euler(0f, 0f, 180f);
            StartCoroutine(SlamIn(tutHand, 1.45f, 0.22f));
        }
    }

    void ClearTutorialGuide()
    {
        if (tutRoot != null) Destroy(tutRoot.gameObject);
        tutRoot = null;
        tutHand = null;
        tutPill = null;
    }

    // draws animated high contrast aseprite compare boxes connecting line and slam in badge
    void ShowCompareLink(RectTransform leftTarget, RectTransform rightTarget, bool isMatch, string badgeText)
    {
        ClearCompareLink();
        if (leftTarget == null || rightTarget == null) return;

        compareRoot = R("CompareOverlay", root, C, C, Vector2.zero, new Vector2(1920, 1080));
        var cg = compareRoot.gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        activeCompareBoxes.Clear();
        activeCompareIsMatch = isMatch;

        Rect lRect = LocalRectInRoot(leftTarget);
        Rect rRect = LocalRectInRoot(rightTarget);

        var leftBox = CreateCompareBox(compareRoot, lRect, isMatch);
        var rightBox = CreateCompareBox(compareRoot, rRect, isMatch);
        StartCoroutine(SlamIn(leftBox, 1.24f, 0.20f));
        StartCoroutine(SlamIn(rightBox, 1.28f, 0.22f));

        // connecting line with dark outline so it stays crisp over any background
        Vector2 pA = new Vector2(lRect.xMax, lRect.center.y);
        Vector2 pB = new Vector2(rRect.xMin, rRect.center.y);
        Vector2 delta = pB - pA;
        float dist = delta.magnitude;
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

        var lineHolder = R("LinkLine", compareRoot, C, C, pA, new Vector2(dist, 12f));
        lineHolder.pivot = new Vector2(0f, 0.5f);
        lineHolder.localRotation = Quaternion.Euler(0f, 0f, angle);

        var borderImg = lineHolder.gameObject.AddComponent<Image>();
        borderImg.color = Ink;
        borderImg.raycastTarget = false;

        var innerRt = R("Inner", lineHolder, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        OHPopup.Place(innerRt, Vector2.zero, Vector2.one, new Vector2(2f, 3f), new Vector2(-2f, -3f));
        var innerImg = innerRt.gameObject.AddComponent<Image>();
        innerImg.color = isMatch ? Emerald : Red;
        innerImg.raycastTarget = false;

        StartCoroutine(GrowLine(lineHolder, dist, 0.20f));

        // crisp anchor nodes at both ends
        MakeAnchorDot(compareRoot, pA, isMatch ? Emerald : Red);
        MakeAnchorDot(compareRoot, pB, isMatch ? Emerald : Red);

        // badge placed cleanly in the open center gap between the left and right columns
        if (!string.IsNullOrEmpty(badgeText))
        {
            float gapX = (lRect.xMax + rRect.xMin) * 0.5f;
            float badgeY = Mathf.Clamp((pA.y + pB.y) * 0.5f + 42f, -150f, 220f);
            var pill = Panel("LinkBadge", compareRoot, gapX, badgeY, 214f, 52f, feedbackPill);
            var bt = T("Text", pill, badgeText, 24f, isMatch ? Emerald : Red, TextAlignmentOptions.Center, bodyFont);
            OHPopup.Place(bt.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 2), new Vector2(-10, -2));
            bt.fontStyle = FontStyles.Bold;
            StartCoroutine(SlamIn(pill, 1.65f, 0.24f));
        }
    }

    RectTransform CreateCompareBox(Transform parent, Rect rect, bool isMatch)
    {
        // expand outward so the thin outline frames the skill without touching any letters
        var rt = R("CompareBox", parent, C, C, rect.center, new Vector2(rect.width + 18f, rect.height + 16f));
        var img = rt.gameObject.AddComponent<Image>();
        var spr = isMatch ? compareMatchFrames[0] : compareMissFrames[0];
        if (spr != null)
        {
            img.sprite = spr;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = Color.white;
        }
        else img.color = isMatch ? Emerald : Red;
        img.raycastTarget = false;
        activeCompareBoxes.Add(img);
        return rt;
    }

    void MakeAnchorDot(Transform parent, Vector2 pos, Color fill)
    {
        var outer = R("Dot", parent, C, C, pos, new Vector2(18f, 18f));
        outer.gameObject.AddComponent<Image>().color = Ink;
        outer.GetComponent<Image>().raycastTarget = false;
        var inner = R("Fill", outer, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        OHPopup.Place(inner, Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3));
        var img = inner.gameObject.AddComponent<Image>();
        img.color = fill; img.raycastTarget = false;
    }

    IEnumerator GrowLine(RectTransform lineRt, float targetWidth, float dur)
    {
        for (float t = 0f; t < dur; t += Mathf.Min(Time.unscaledDeltaTime, 0.04f))
        {
            if (lineRt == null) yield break;
            float p = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
            lineRt.sizeDelta = new Vector2(targetWidth * p, lineRt.sizeDelta.y);
            yield return null;
        }
        if (lineRt != null) lineRt.sizeDelta = new Vector2(targetWidth, lineRt.sizeDelta.y);
    }

    // big to normal size slam in animation so new ui callouts grab attention immediately
    IEnumerator SlamIn(RectTransform rt, float startScale = 1.5f, float dur = 0.22f)
    {
        if (rt == null) yield break;
        for (float t = 0f; t < dur; t += Mathf.Min(Time.unscaledDeltaTime, 0.04f))
        {
            if (rt == null) yield break;
            float p = Mathf.Clamp01(t / dur);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            rt.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, ease);
            yield return null;
        }
        if (rt != null) rt.localScale = Vector3.one;
    }

    void FlashCompareBriefly(RectTransform leftTarget, RectTransform rightTarget, bool isMatch, string badgeText, float seconds)
    {
        if (compareFlashRoutine != null) StopCoroutine(compareFlashRoutine);
        compareFlashRoutine = StartCoroutine(FlashCompareRoutine(leftTarget, rightTarget, isMatch, badgeText, seconds));
    }

    IEnumerator FlashCompareRoutine(RectTransform leftTarget, RectTransform rightTarget, bool isMatch, string badgeText, float seconds)
    {
        ShowCompareLink(leftTarget, rightTarget, isMatch, badgeText);
        yield return new WaitForSecondsRealtime(seconds);
        ClearCompareLink();
        compareFlashRoutine = null;
    }

    void ClearCompareLink()
    {
        activeCompareBoxes.Clear();
        if (compareRoot != null) Destroy(compareRoot.gameObject);
        compareRoot = null;
    }

    Rect LocalRectInRoot(RectTransform rt)
    {
        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Vector2 min = root.InverseTransformPoint(corners[0]);
        Vector2 max = root.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(min.x - 2f, min.y - 2f, max.x + 2f, max.y + 2f);
    }

    void PracticePick(bool recommend)
    {
        if (practiceWant < 0 || inZone == null || (recommend ? 1 : 0) != practiceWant) return;
        practiceWant = -1;
        ClearTutorialGuide();
        ClearCompareLink();
        Take(recommend, true);
    }

    void SetBackToMapVisible(bool visible)
    {
        var btm = FindFirstObjectByType<BackToMapButton>(FindObjectsInactive.Include);
        if (btm != null && btm.button != null) btm.button.SetActive(visible);
    }

    void PlayAdaDialogue(string[] lines, System.Action onDone, string skipSummary = null)
    {
        dialogueActive = true;
        SetBackToMapVisible(false);

        var dm = DialogueManager.Instance;
        if (dm == null) dm = FindFirstObjectByType<DialogueManager>(FindObjectsInactive.Include);

        if (dm != null)
        {
            var list = new List<DialogueLine>();
            foreach (var text in lines)
            {
                list.Add(new DialogueLine
                {
                    speakerName = "Ada",
                    sentence = text,
                    expression = "neutral",
                    displayMode = DialogueDisplayMode.Character
                });
            }
            dm.StartDialogue(list, () =>
            {
                dialogueActive = false;
                SetBackToMapVisible(true);
                onDone?.Invoke();
            }, skipSummary);
        }
        else
        {
            dialogueActive = false;
            SetBackToMapVisible(true);
            onDone?.Invoke();
        }
    }

    void Update()
    {
        if (tutHand != null)
            tutHand.anchoredPosition = tutHandBase + Vector2.up * (Mathf.Sin(Time.unscaledTime * 7.5f) * 11f);

        // calm gentle pulse on scanner brackets
        if (zoneImage != null && zoneFrames[0] != null)
        {
            zoneAnimTimer += Time.unscaledDeltaTime * 1.6f;
            int zf = Mathf.FloorToInt(zoneAnimTimer) % 2;
            if (zoneFrames[zf] != null) zoneImage.sprite = zoneFrames[zf];
        }

        // animate marching pixel compare boxes
        if (activeCompareBoxes.Count > 0)
        {
            compareAnimTimer += Time.unscaledDeltaTime * 6f;
            int cf = Mathf.FloorToInt(compareAnimTimer) % 2;
            var spr = activeCompareIsMatch ? compareMatchFrames[cf] : compareMissFrames[cf];
            if (spr != null)
                for (int i = 0; i < activeCompareBoxes.Count; i++)
                    if (activeCompareBoxes[i] != null) activeCompareBoxes[i].sprite = spr;
        }

        if (dialogueActive || transitioningStudent) return;
        if (tutorial == null && (!playing || overlay != null)) return;

        if (KeyLeft()) Decide(false);
        else if (KeyRight()) Decide(true);

        if (tutorial != null || !playing) return;

        if (pauseLeft > 0f)
        {
            pauseLeft -= Time.deltaTime;
            return;
        }

        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f)
        {
            timeLeft = 0f;
            RefreshStats();
            Fail("TIME'S UP!", "You matched " + Filled + " of 3 skills.");
            return;
        }

        // soft countdown tick in the last ten seconds
        int secNow = Mathf.CeilToInt(timeLeft);
        if (secNow <= 10 && secNow != lastTickSec)
        {
            lastTickSec = secNow;
            PlayPitched(clickClip, 0.22f, 1.42f);
        }

        MoveBelt(Time.deltaTime, ignoreSpeedMod: false);
        RefreshStats();
    }

    void MoveBelt(float dt, bool ignoreSpeedMod)
    {
        // fast forward between cards so there is no dead wait then slow down inside the scanner zone
        float speedMult = 1f;
        if (!ignoreSpeedMod)
            speedMult = inZone != null ? ZoneSlowFactor : GapCatchupFactor;

        float move = (beltSpeed + beltSpeedStep * student) * speedMult * Mathf.Min(dt, 0.2f);

        beltAnimAccum += move;
        if (beltImage != null && beltFrames[0] != null)
        {
            int frameIdx = Mathf.FloorToInt(beltAnimAccum / 24f) % beltFrames.Length;
            if (beltFrames[frameIdx] != null) beltImage.texture = beltFrames[frameIdx];
        }

        for (int i = cards.Count - 1; i >= 0; i--)
        {
            var v = cards[i];
            v.rt.anchoredPosition += Vector2.down * move;
            v.rt.localScale = Vector3.one * Mathf.Lerp(v.rt.localScale.x, v.on ? 1.03f : 0.93f, 1f - Mathf.Exp(-14f * dt));
            if (v.rt.anchoredPosition.y < ExitY)
            {
                Destroy(v.rt.gameObject);
                cards.RemoveAt(i);
            }
        }

        float top = cards.Count > 0 ? cards[cards.Count - 1].rt.anchoredPosition.y : SpawnY - CardGap;
        if (top <= SpawnY - CardGap) cards.Add(Spawn(top + CardGap));

        View found = null;
        foreach (var v in cards) if (Mathf.Abs(v.rt.anchoredPosition.y) <= ZoneHalf) { found = v; break; }
        if (found == inZone) return;

        if (inZone != null)
        {
            SetActive(inZone, false);
            inZone.cg.alpha = 0.4f;
            if (playing && Fits(inZone.card) && !slots[inZone.card.skill].filled)
            {
                pauseLeft = 0.95f;
                Play(wrongClip);
                ShowFeedback("MISSED! Wanted " + SkillOf(inZone.card), Amber, 1.25f);
                StartCoroutine(FlashSingleSlot(inZone.card.skill, Amber));
            }
        }

        inZone = found;
        SetActive(inZone, true);
        if (inZone != null && playing) PlayUiCue(0.12f, 1.38f, useInteract: false);
        ShowButtonsReady();
    }

    void ShowButtonsReady()
    {
        bool canAct = !dialogueActive && !transitioningStudent && inZone != null && (tutorial == null || practiceWant >= 0);
        rejectButton.interactable = canAct && (tutorial == null || practiceWant == 0);
        recommendButton.interactable = canAct && (tutorial == null || practiceWant == 1);
    }

    void RefreshStats()
    {
        int s = Mathf.CeilToInt(timeLeft);
        timeText.text = (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        timeText.color = timeLeft <= 10f && playing ? Red : Cream;
        for (int i = 0; i < hearts.Count; i++) hearts[i].sprite = i < livesLeft ? heartOn : heartOff;
    }

    void Decide(bool recommend)
    {
        if (dialogueActive || transitioningStudent) return;
        if (tutorial != null) { PracticePick(recommend); return; }
        if (!playing || inZone == null || overlay != null) return;

        var card = inZone.card;
        bool right = recommend == Fits(card);
        StartCoroutine(PopIn(recommend ? recommendBtn : rejectBtn, 0.91f));
        Take(recommend, right);

        if (!right)
        {
            livesLeft--;
            pauseLeft = 0.85f;
            if (livesLeft >= 0 && livesLeft < hearts.Count) StartCoroutine(PopIn(hearts[livesLeft].rectTransform, 1.5f));
            if (Fits(card)) StartCoroutine(FlashSingleSlot(card.skill, Red));
            else StartCoroutine(FlashSkillsOutline());
        }

        RefreshStats();

        if (Filled >= Slots)
        {
            playing = false;
            StartCoroutine(StudentDone("STUDENT " + (student + 1) + " SORTED!", "All 3 skills matched!", true));
        }
        else if (livesLeft <= 0)
        {
            Fail("OUT OF HEARTS!", "Only recommend the 3 skills on the left.");
        }
    }

    void Take(bool recommend, bool right)
    {
        var v = inZone;
        var card = v.card;
        bool fits = Fits(card);
        cards.Remove(v);
        inZone = null;
        SetActive(v, false);
        ShowButtonsReady();
        Play(!right ? wrongClip : fits ? correctClip : clickClip);

        if (right && fits)
        {
            slots[card.skill].filled = true;
            ShowFeedback("MATCHED!", Emerald, 0.85f);
            StartCoroutine(FlyToSlot(v, card.skill));
            return;
        }

        if (right)
            ShowFeedback("GOOD REJECT!", Aqua, 0.75f);
        else if (fits)
            ShowFeedback("OH NO! Wanted " + SkillOf(card), Red, 1.15f);
        else
            ShowFeedback(card.course < 0 ? "NOT AN IT SKILL!" : "NOT ONE OF THE 3!", Red, 1.15f);

        StartCoroutine(SlideOff(v, recommend ? 1 : -1));
    }

    IEnumerator FlashSingleSlot(int index, Color flashColor)
    {
        if (index < 0 || index >= slots.Length) yield break;
        var img = slots[index].back;
        var rt = slots[index].rt;
        Vector2 home = rt.anchoredPosition;
        for (int i = 0; i < 6; i++)
        {
            img.color = i % 2 == 0 ? flashColor : Color.white;
            rt.anchoredPosition = home + new Vector2((i % 2 == 0 ? 1 : -1) * 7f, 0f);
            yield return new WaitForSecondsRealtime(0.08f);
        }
        img.color = Color.white;
        rt.anchoredPosition = home;
    }

    IEnumerator FlashSkillsOutline()
    {
        if (skillsOutline == null) yield break;
        for (int i = 0; i < 6; i++)
        {
            skillsOutline.color = i % 2 == 0 ? Red : Aqua;
            yield return new WaitForSecondsRealtime(0.09f);
        }
        skillsOutline.color = Aqua;
    }

    IEnumerator SlideOff(View v, int side)
    {
        Vector2 from = v.rt.anchoredPosition;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.20f)
        {
            v.rt.anchoredPosition = from + new Vector2(side * 540f * t * t, 0f);
            v.cg.alpha = 1f - t;
            yield return null;
        }
        Destroy(v.rt.gameObject);
    }

    IEnumerator FlyToSlot(View v, int slot)
    {
        int round = roundId;
        v.rt.SetParent(root, true);
        Vector3 from = v.rt.position, to = slots[slot].rt.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.34f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            v.rt.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 46f * canvas.scaleFactor;
            v.rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.28f, k);
            v.cg.alpha = Mathf.Lerp(1f, 0.25f, k);
            yield return null;
        }
        Destroy(v.rt.gameObject);
        if (round != roundId) yield break;
        PaintSlot(slot);
        StartCoroutine(MinigameHint.Pulse(slots[slot].rt, 1));
    }

    void Fail(string title, string body)
    {
        if (!playing) return;
        playing = false;
        lost.Add(student);
        StartCoroutine(StudentDone(title, body, false));
    }

    IEnumerator StudentDone(string title, string body, bool won)
    {
        Play(won ? completeClip : wrongClip);
        PaintPips(student + 1);
        ShowFeedback(title, won ? Emerald : Amber, 0.9f);
        yield return new WaitForSeconds(0.85f);
        bool last = student + 1 >= order.Count;
        if (last) { Ending(); yield break; }
        StartCoroutine(CardDropNextStudentRoutine(student + 1));
    }

    // drops left profile card down while zipping old belt cards up at matching belt speed then rolls new cards down
    IEnumerator CardDropNextStudentRoutine(int nextIndex)
    {
        transitioningStudent = true;
        ShowButtonsReady();

        var oldStarts = new List<Vector2>();
        foreach (var v in cards) oldStarts.Add(v.rt != null ? v.rt.anchoredPosition : Vector2.zero);

        const float dropDur = 0.30f;
        const float zipDistance = 680f;
        float prevUp = 0f;
        for (float t = 0f; t < dropDur; t += Mathf.Min(Time.unscaledDeltaTime, 0.04f))
        {
            float p = Mathf.Clamp01(t / dropDur);
            float ease = p * p;
            leftPanelOutline.anchoredPosition = new Vector2(LeftColX, Mathf.Lerp(LeftPanelRestY, -1040f, ease));
            leftPanelOutline.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -10f, ease));

            // keep conveyor belt frame speed locked one to one with the cards zipping up
            float curUp = zipDistance * ease;
            float deltaUp = curUp - prevUp;
            prevUp = curUp;

            for (int i = 0; i < cards.Count && i < oldStarts.Count; i++)
                if (cards[i].rt != null)
                    cards[i].rt.anchoredPosition = oldStarts[i] + Vector2.up * curUp;

            beltAnimAccum -= deltaUp;
            if (beltImage != null && beltFrames[0] != null)
            {
                int fi = ((Mathf.FloorToInt(beltAnimAccum / 24f) % beltFrames.Length) + beltFrames.Length) % beltFrames.Length;
                if (beltFrames[fi] != null) beltImage.texture = beltFrames[fi];
            }
            yield return null;
        }

        // spawn new student cards off top and roll them down at exact matching belt speed
        NewRound(nextIndex, spawnOffTop: true);
        PlaySwapSfx(1.14f);
        leftPanelOutline.anchoredPosition = new Vector2(LeftColX, -1040f);
        leftPanelOutline.localRotation = Quaternion.Euler(0f, 0f, 8f);

        var newStarts = new List<Vector2>();
        var newTargets = new List<Vector2>();
        for (int i = 0; i < cards.Count; i++)
        {
            newStarts.Add(cards[i].rt.anchoredPosition);
            newTargets.Add(new Vector2(0f, 195f + i * CardGap));
        }

        const float riseDur = 0.38f;
        float travelDown = newStarts.Count > 0 ? (newStarts[0].y - newTargets[0].y) : 270f;
        float prevDown = 0f;
        for (float t = 0f; t < riseDur; t += Mathf.Min(Time.unscaledDeltaTime, 0.04f))
        {
            float p = Mathf.Clamp01(t / riseDur);
            float ease = 1f - Mathf.Pow(1f - p, 3f);
            leftPanelOutline.anchoredPosition = new Vector2(LeftColX, Mathf.Lerp(-1040f, LeftPanelRestY, ease));
            leftPanelOutline.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(8f, 0f, ease));

            // keep conveyor belt frame speed locked one to one with the new cards rolling down
            float curDown = travelDown * ease;
            float deltaDown = curDown - prevDown;
            prevDown = curDown;

            for (int i = 0; i < cards.Count && i < newStarts.Count; i++)
                if (cards[i].rt != null)
                    cards[i].rt.anchoredPosition = Vector2.Lerp(newStarts[i], newTargets[i], ease);

            beltAnimAccum += deltaDown;
            if (beltImage != null && beltFrames[0] != null)
            {
                int fi = ((Mathf.FloorToInt(beltAnimAccum / 24f) % beltFrames.Length) + beltFrames.Length) % beltFrames.Length;
                if (beltFrames[fi] != null) beltImage.texture = beltFrames[fi];
            }
            yield return null;
        }

        leftPanelOutline.anchoredPosition = new Vector2(LeftColX, LeftPanelRestY);
        leftPanelOutline.localRotation = Quaternion.identity;
        for (int i = 0; i < cards.Count && i < newTargets.Count; i++)
            if (cards[i].rt != null) cards[i].rt.anchoredPosition = newTargets[i];

        transitioningStudent = false;
        playing = true;
        ShowButtonsReady();
    }

    void Ending()
    {
        int sorted = order.Count - lost.Count;
        Play(completeClip);
        string line1 = sorted == order.Count
            ? "Awesome work! You matched all " + order.Count + " students with the right NYP skills!"
            : "Nice job! You sorted " + sorted + " of " + order.Count + " students and got our course kiosk running again!";
        PlayAdaDialogue(
            new[]
            {
                line1,
                "NYP's course-matching kiosk is back online. Let's head back!"
            },
            () => QuestNavigator.FinishQuest(questName),
            "Ada congratulates you on fixing the course kiosk and sends you back."
        );
    }

    static bool KeyLeft()
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
#endif
    }

    static bool KeyRight()
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
#endif
    }

    static bool IsMobile()
    {
        try { return BuildFlavor.PhoneControls || MobileControls.IsMobileActive || Application.isMobilePlatform; } catch { return Application.isMobilePlatform; }
    }

    void LoadArt()
    {
        panelMain = Resources.Load<Sprite>("AlgorithmChef/ac_panel_main") ?? Resources.Load<Sprite>("PixelSkin/pixel_modal_navy");
        modalWin = Resources.Load<Sprite>("PixelSkin/pixel_modal_win") ?? panelMain;
        slotEmpty = Resources.Load<Sprite>("AlgorithmChef/ac_slot_empty") ?? Resources.Load<Sprite>("PixelSkin/pixel_btn_slate");
        slotFilled = Resources.Load<Sprite>("AlgorithmChef/ac_slot_filled") ?? Resources.Load<Sprite>("AlgorithmChef/ac_btn_green");
        btnRecommend = Resources.Load<Sprite>("AlgorithmChef/ac_btn_recommend") ?? Resources.Load<Sprite>("AlgorithmChef/ac_btn_green");
        btnReject = Resources.Load<Sprite>("AlgorithmChef/ac_btn_reject") ?? Resources.Load<Sprite>("PixelSkin/pixel_btn_red");
        btnRecommendHover = Resources.Load<Sprite>("AlgorithmChef/ac_btn_recommend_hover") ?? btnRecommend;
        btnRejectHover = Resources.Load<Sprite>("AlgorithmChef/ac_btn_reject_hover") ?? btnReject;
        btnAqua = Resources.Load<Sprite>("AlgorithmChef/ac_btn_aqua") ?? Resources.Load<Sprite>("PixelSkin/pixel_btn_amber");
        btnSlate = Resources.Load<Sprite>("PixelSkin/pixel_btn_slate");
        cardFrame = Resources.Load<Sprite>("AlgorithmChef/ac_card_frame") ?? Icon("card");
        feedbackPill = Resources.Load<Sprite>("AlgorithmChef/ac_feedback_pill") ?? panelMain;
        handPointer = Resources.Load<Sprite>("CutTheWires/icon_hand_pointer");

        badgeCareer = Resources.Load<Sprite>("AlgorithmChef/ac_badge_career");
        badgeModule = Resources.Load<Sprite>("AlgorithmChef/ac_badge_module");
        badgeOther = Resources.Load<Sprite>("AlgorithmChef/ac_badge_other");

        for (int i = 0; i < beltFrames.Length; i++) beltFrames[i] = Resources.Load<Texture2D>("AlgorithmChef/ac_belt_" + i);
        for (int i = 0; i < zoneFrames.Length; i++) zoneFrames[i] = Resources.Load<Sprite>("AlgorithmChef/ac_zone_" + i);
        for (int i = 0; i < 2; i++)
        {
            compareMatchFrames[i] = Resources.Load<Sprite>("AlgorithmChef/ac_compare_match_" + i);
            compareMissFrames[i] = Resources.Load<Sprite>("AlgorithmChef/ac_compare_miss_" + i);
        }

        glowSprite = Icon("glow");
        tagSprite = Icon("tag");
        heartOn = Icon("heart");
        heartOff = Icon("heart_off");
        clockIcon = Icon("clock");
        checkIcon = Icon("check");

        bodyFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
        headFont = Resources.Load<TMP_FontAsset>("AlgorithmChef/ChefTitle SDF") ?? bodyFont;
        if (headFont != null && headFont.atlasTexture != null) headFont.atlasTexture.filterMode = FilterMode.Bilinear;
    }

    Sprite Icon(string key)
    {
        if (string.IsNullOrEmpty(key)) key = "what";
        if (!icons.TryGetValue(key, out var s)) { s = Resources.Load<Sprite>("AlgorithmChef/ac_" + key); icons[key] = s; }
        return s;
    }

    void BuildUI()
    {
        var canvasGO = new GameObject("Algorithm Chef UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasRT = canvasGO.GetComponent<RectTransform>();
        OHPopup.EnsureEventSystem();

        var bg = R("Background", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        bg.gameObject.AddComponent<Image>().color = Navy;
        GridBackdrop(bg);

        root = R("Layout", canvasRT, C, C, Vector2.zero, new Vector2(1920, 1080));
        rootGroup = root.gameObject.AddComponent<CanvasGroup>();

        // slim top status bar with crisp unstretched 9 slice corners
        var bar = Panel("TopBar", root, 0, 382, 1480, 68, panelMain);
        bar.GetComponent<Image>().pixelsPerUnitMultiplier = 2.5f;
        Pic("Clock", bar, -670, 0, 34, clockIcon);
        timeText = T("Time", bar, "01:00", 34, Cream, TextAlignmentOptions.Left, headFont);
        Box(timeText.rectTransform, -552, 0, 170, 52);

        var st = T("Students", bar, "STUDENT", 22, Muted, TextAlignmentOptions.Right, headFont);
        Box(st.rectTransform, -160, 0, 180, 44);
        for (int i = 0; i < TotalStudents; i++)
        {
            var pip = Panel("Student " + (i + 1), bar, -24 + i * 64, 0, 52, 42, btnSlate);
            studentPips.Add(pip.GetComponent<Image>());
            var pt = T("Num", pip, (i + 1).ToString(), 22, Muted, TextAlignmentOptions.Center, headFont);
            OHPopup.Place(pt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, -3), new Vector2(0, 3));
            studentPipTexts.Add(pt);
        }
        for (int i = 0; i < lives; i++) hearts.Add(Pic("Heart " + i, bar, 535 + i * 54, 0, 40, heartOn));

        // left column centered vertically in the playable area below top cloud bar
        leftPanelOutline = Panel("SkillsOutline", root, LeftColX, LeftPanelRestY, 704, 660, null);
        skillsOutline = leftPanelOutline.GetComponent<Image>();
        skillsOutline.color = Aqua;
        var leftCard = Panel("StudentAndSkills", leftPanelOutline, 0, 0, 692, 648, panelMain);

        var pFrame = Panel("PortraitFrame", leftCard, -240, 224, 130, 130, slotEmpty);
        pFrame.gameObject.AddComponent<RectMask2D>();
        portrait = Pic("Portrait", pFrame, 0, 0, 118, null);

        courseText = T("Course", leftCard, "", 35, Cream, TextAlignmentOptions.Left, bodyFont);
        Box(courseText.rectTransform, 88, 248, 456, 60);
        courseText.enableAutoSizing = true; courseText.fontSizeMin = 24; courseText.fontSizeMax = 36; courseText.fontStyle = FontStyles.Bold;

        studentSubText = T("Sub", leftCard, "STUDENT 1 OF 3  -  MATCH 3 SKILLS", 21, Aqua, TextAlignmentOptions.Left, bodyFont);
        Box(studentSubText.rectTransform, 88, 194, 456, 40);
        studentSubText.enableAutoSizing = true; studentSubText.fontSizeMin = 17; studentSubText.fontSizeMax = 21; studentSubText.fontStyle = FontStyles.Bold;

        var div = R("Divider", leftCard, C, C, new Vector2(0, 144), new Vector2(620, 3)).gameObject.AddComponent<Image>();
        div.color = Slate; div.raycastTarget = false;

        skillsListGroup = R("SkillsList", leftCard, C, C, new Vector2(0, -80), new Vector2(632, 430));
        for (int i = 0; i < Slots; i++)
        {
            var row = Panel("Skill " + (i + 1), skillsListGroup, 0, 138 - i * 138, 628, 126, slotEmpty);
            var k = slots[i] = new SkillSlot { rt = row, back = row.GetComponent<Image>() };
            var box = Panel("IconBox", row, -244, 0, 90, 90, tagSprite);
            k.icon = Pic("Icon", box, 0, 0, 68, null);
            k.label = T("Label", row, "", 33, Cream, TextAlignmentOptions.Left, bodyFont);
            Box(k.label.rectTransform, 30, 0, 404, 96);
            k.label.enableAutoSizing = true; k.label.fontSizeMin = 22; k.label.fontSizeMax = 33; k.label.fontStyle = FontStyles.Bold;
            k.tick = Pic("Tick", row, 266, 0, 48, checkIcon);
        }

        // right column animated conveyor belt aligned cleanly with left panel top
        beltPanel = R("Conveyor", root, C, C, new Vector2(RightColX, BeltY), new Vector2(BeltW, BeltH));
        beltImage = beltPanel.gameObject.AddComponent<RawImage>();
        beltImage.texture = beltFrames[0];
        beltImage.uvRect = new Rect(0, 0, 1, 1);
        beltImage.raycastTarget = false;

        // generous mask width so scaled up active cards never clip on the left or right edges
        var beltMask = R("BeltMask", beltPanel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        OHPopup.Place(beltMask, Vector2.zero, Vector2.one, new Vector2(26, 4), new Vector2(-26, -4));
        beltMask.gameObject.AddComponent<RectMask2D>();
        belt = R("Cards", beltMask, C, C, Vector2.zero, new Vector2(BeltW - 52, BeltH));

        var zone = R("SelectZone", beltPanel, C, C, Vector2.zero, new Vector2(632, 220));
        zoneImage = zone.gameObject.AddComponent<Image>();
        if (zoneFrames[0] != null) { zoneImage.sprite = zoneFrames[0]; zoneImage.preserveAspect = false; zoneImage.color = Color.white; }
        else zoneImage.color = new Color(Aqua.r, Aqua.g, Aqua.b, 0.22f);
        zoneImage.raycastTarget = false;

        // clean centered reject and recommend buttons with crisp hover sprite swap
        rejectBtn = CleanActionButton("Reject", RightColX - 170f, "REJECT", btnReject, btnRejectHover, Cream, () => Decide(false));
        recommendBtn = CleanActionButton("Recommend", RightColX + 170f, "RECOMMEND", btnRecommend, btnRecommendHover, Ink, () => Decide(true));
        rejectButton = rejectBtn.GetComponent<Button>();
        recommendButton = recommendBtn.GetComponent<Button>();
    }

    RectTransform CleanActionButton(string name, float x, string label, Sprite normalSprite, Sprite hoverSprite, Color fg, System.Action click)
    {
        var b = Btn(root, label, new Vector2(x, -310f), new Vector2(324f, 112f), normalSprite, fg);
        b.name = name;
        var t = b.GetComponentInChildren<TextMeshProUGUI>();
        t.fontSizeMin = 20f;
        t.fontSizeMax = 28f;
        t.alignment = TextAlignmentOptions.Center;
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 8), new Vector2(-14, -4));
        var cb = b.colors; cb.disabledColor = new Color(0.55f, 0.55f, 0.6f, 1f); cb.fadeDuration = 0.05f; b.colors = cb;
        b.onClick.AddListener(() => click());
        AttachHoverFeedback(b, normalSprite, hoverSprite);
        return (RectTransform)b.transform;
    }

    // subtle hover sprite swap and gentle scale bump without blocking the button art
    void AttachHoverFeedback(Button btn, Sprite normalSprite = null, Sprite hoverSprite = null)
    {
        if (btn == null) return;
        var rt = (RectTransform)btn.transform;
        var img = btn.GetComponent<Image>();
        if (normalSprite == null && img != null) normalSprite = img.sprite;
        if (hoverSprite == null) hoverSprite = normalSprite;

        var trig = btn.gameObject.GetComponent<EventTrigger>() ?? btn.gameObject.AddComponent<EventTrigger>();

        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ =>
        {
            if (!btn.interactable) return;
            rt.localScale = Vector3.one * 1.04f;
            if (img != null && hoverSprite != null) img.sprite = hoverSprite;
            if (GameAudio.Instance == null) PlayPitched(clickClip, 0.16f, 1.32f);
        });
        trig.triggers.Add(enter);

        var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exit.callback.AddListener(_ =>
        {
            rt.localScale = Vector3.one;
            if (img != null && normalSprite != null) img.sprite = normalSprite;
        });
        trig.triggers.Add(exit);
    }

    View Spawn(float y)
    {
        var card = Draw();
        var rt = R("Card - " + card.name, belt, C, C, new Vector2(0, y), new Vector2(CardW, CardH));
        var v = new View { rt = rt, card = card, cg = rt.gameObject.AddComponent<CanvasGroup>() };
        v.cg.alpha = 0.65f;
        rt.localScale = Vector3.one * 0.93f;

        var glow = R("Glow", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        OHPopup.Place(glow, Vector2.zero, Vector2.one, new Vector2(-10, -10), new Vector2(10, 10));
        v.glow = glow.gameObject.AddComponent<Image>();
        v.glow.sprite = glowSprite; v.glow.type = Image.Type.Sliced; v.glow.raycastTarget = false;
        glow.gameObject.SetActive(false);

        var bgImg = rt.gameObject.AddComponent<Image>();
        bgImg.sprite = cardFrame; bgImg.type = Image.Type.Sliced; bgImg.raycastTarget = false;
        if (cardFrame == null) bgImg.color = Cream;

        var iconBox = Panel("IconBox", rt, -194, 0, 114, 114, tagSprite);
        Pic("Icon", iconBox, 0, 0, 82, Icon(IconOf(card)));

        // clear mini badge showing career module or non it with its own aseprite icon
        bool isOther = card.course < 0;
        string typeLabel = isOther ? "NON-IT" : (card.career ? "CAREER" : "MODULE");
        Color typeColor = isOther ? Red : (card.career ? Amber : Aqua);
        Sprite typeIcon = isOther ? badgeOther : (card.career ? badgeCareer : badgeModule);

        // align badge name and skill chip cleanly to the exact same left edge
        var badgeRt = Panel("TypeBadge", rt, -46, 52, 136, 30, tagSprite);
        if (typeIcon != null) Pic("TypeIcon", badgeRt, -47, 0, 22, typeIcon);
        var typeTxt = T("TypeText", badgeRt, typeLabel, 17, typeColor, TextAlignmentOptions.Left, bodyFont);
        Box(typeTxt.rectTransform, 14, 0, 96, 26);
        typeTxt.fontStyle = FontStyles.Bold;

        var nm = T("Name", rt, card.name, 28, CardInk, TextAlignmentOptions.Left, bodyFont);
        Box(nm.rectTransform, 72, 12, 372, 52);
        nm.enableAutoSizing = true; nm.fontSizeMin = 19; nm.fontSizeMax = 29; nm.fontStyle = FontStyles.Bold;

        v.skillChip = Panel("Skill", rt, 72, -42, 372, 58, tagSprite);
        var sk = T("Text", v.skillChip, SkillOf(card), 23, Aqua, TextAlignmentOptions.Center, bodyFont);
        Box(sk.rectTransform, 0, 0, 352, 50);
        sk.enableAutoSizing = true; sk.fontSizeMin = 16; sk.fontSizeMax = 25; sk.fontStyle = FontStyles.Bold;
        return v;
    }

    void SetActive(View v, bool on)
    {
        if (v == null) return;
        v.on = on;
        v.glow.gameObject.SetActive(on);
        if (on) v.cg.alpha = 1f;
    }

    void ShowFeedback(string text, Color c, float duration)
    {
        var plate = Panel("FeedbackPill", root, RightColX, BeltY + 210f, 620f, 70f, feedbackPill);
        var g = plate.gameObject.AddComponent<CanvasGroup>();
        g.blocksRaycasts = false;
        var t = T("Text", plate, text, 28f, c, TextAlignmentOptions.Center, bodyFont);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-16, -4));
        t.enableAutoSizing = true; t.fontSizeMin = 18f; t.fontSizeMax = 28f; t.fontStyle = FontStyles.Bold;
        StartCoroutine(SlamIn(plate, 1.38f, 0.18f));
        StartCoroutine(FadeAndDestroy(plate, g, duration));
    }

    IEnumerator FadeAndDestroy(RectTransform rt, CanvasGroup g, float duration)
    {
        float fadeStart = Mathf.Max(0.2f, duration - 0.28f);
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            if (rt == null) yield break;
            if (time > fadeStart) g.alpha = 1f - Mathf.Clamp01((time - fadeStart) / 0.28f);
            yield return null;
        }
        if (rt != null) Destroy(rt.gameObject);
    }

    IEnumerator PopIn(RectTransform rt, float from = 0.88f)
    {
        for (float p = 0f; p < 1f; p += Mathf.Min(Time.unscaledDeltaTime, 0.04f) / 0.16f)
        {
            if (rt == null) yield break;
            float inv = 1f - p;
            rt.localScale = Vector3.one * Mathf.Lerp(1f, from, inv * inv * inv);
            yield return null;
        }
        if (rt != null) rt.localScale = Vector3.one;
    }

    void Overlay(string heading, string body, string button, Sprite panelSprite, System.Action onClick)
    {
        if (overlay != null) Destroy(overlay);
        var o = R("Overlay", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        overlay = o.gameObject;
        o.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.72f);

        var card = Panel("Card", o, 0, 0, 840, 400, panelSprite != null ? panelSprite : panelMain);
        StartCoroutine(PopIn(card, 0.90f));
        var h = T("Heading", card, heading, 36, Amber, TextAlignmentOptions.Center, headFont);
        Box(h.rectTransform, 0, 140, 740, 56);
        var t = T("Body", card, body, 30, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(t.rectTransform, 0, 12, 740, 180);
        t.enableAutoSizing = true; t.fontSizeMin = 22; t.fontSizeMax = 32; t.lineSpacing = -4;
        var b = Btn(card, button, new Vector2(0, -136), new Vector2(340, 74), btnRecommend, Ink);
        AttachHoverFeedback(b, btnRecommend, btnRecommendHover);
        b.onClick.AddListener(() => { Play(clickClip); Destroy(overlay); overlay = null; onClick?.Invoke(); });
    }

#if UNITY_EDITOR
    // storyqa test hooks kept intact
    public int TestLoseStudent = -1;
    public int StudentsLost => lost.Count;
    public int StudentsStarted => student + 1;
    public bool OnQuiz => false;
    public bool InTutorial => tutorial != null;
    public string TestScreen
    {
        get
        {
            if (tutorial != null) return practiceWant >= 0 ? "tut_" + practiceWant : "";
            if (overlay != null) return "card_" + overlay.GetComponentInChildren<TextMeshProUGUI>().text.ToLower().Replace(" ", "_").Replace("!", "").Replace("'", "");
            return playing && inZone != null ? "student_" + (student + 1) + "_" + Filled + "_filled" : "";
        }
    }
    public bool TestStep()
    {
        if (dialogueActive && DialogueManager.Instance != null) { DialogueManager.Instance.AdvanceDialogue(); return true; }
        if (tutorial != null)
        {
            if (practiceWant >= 0) { Decide(practiceWant == 1); return true; }
            return false;
        }
        if (overlay != null) { overlay.GetComponentInChildren<Button>().onClick.Invoke(); return true; }
        if (!playing || inZone == null) return false;
        Decide(Fits(inZone.card) != TestLoseStudent.Equals(student));
        return true;
    }
#endif

    Image Pic(string name, Transform parent, float x, float y, float size, Sprite sprite)
    {
        var i = R(name, parent, C, C, new Vector2(x, y), new Vector2(size, size)).gameObject.AddComponent<Image>();
        i.sprite = sprite; i.preserveAspect = true; i.raycastTarget = false;
        return i;
    }

    RectTransform Panel(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var rt = R(name, parent, C, C, new Vector2(x, y), new Vector2(w, h));
        var img = rt.gameObject.AddComponent<Image>();
        if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
        else img.color = DeepBlue;
        return rt;
    }

    Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, Sprite sprite, Color fg)
    {
        var r = R(label, parent, C, C, pos, size);
        var img = r.gameObject.AddComponent<Image>();
        if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; } else img.color = Aqua;
        var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img;
        var cb = b.colors; cb.highlightedColor = new Color(1, 1, 1, 0.95f); cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f); b.colors = cb;
        var t = T("Label", r, label, 30, fg, TextAlignmentOptions.Center, headFont);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(16, 6), new Vector2(-16, -6));
        t.enableAutoSizing = true; t.fontSizeMin = 13; t.fontSizeMax = 24; t.lineSpacing = 12;
        return b;
    }

    void GridBackdrop(RectTransform bg)
    {
        var tex = new Texture2D(32, 32) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var clear = new Color(0, 0, 0, 0);
        var line = new Color(0.32f, 0.42f, 0.68f, 0.15f);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                tex.SetPixel(x, y, (x == 0 || y == 0) ? line : clear);
        tex.Apply();
        var ri = R("Grid", bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>();
        ri.texture = tex;
        ri.uvRect = new Rect(0, 0, 1920f / 64f, 1080f / 64f);
        ri.raycastTarget = false;
    }

    static RectTransform R(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        => OHPopup.Rect(name, parent, aMin, aMax, pos, size);

    static void Box(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = C; rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
    }

    TextMeshProUGUI T(string name, Transform parent, string s, float size, Color c, TextAlignmentOptions a, TMP_FontAsset f)
    {
        var t = OHPopup.Text(name, parent, s ?? "", size * (f == headFont ? 0.68f : 1.05f), c, a);
        if (f != null) t.font = f;
        t.raycastTarget = false;
        return t;
    }

    void Play(AudioClip clip)
    {
        if (audioSource == null || clip == null) return;
        audioSource.pitch = 1f;
        float v = clip == correctClip ? correctVolume : clip == wrongClip ? wrongVolume : clip == completeClip ? completeVolume : 1f;
        audioSource.PlayOneShot(clip, v);
    }

    // plays a short pitched clip through the local sfx source
    void PlayPitched(AudioClip clip, float vol, float pitch)
    {
        if (audioSource == null || clip == null) return;
        audioSource.pitch = pitch;
        audioSource.PlayOneShot(clip, vol);
    }

    // plays a clean ui cue via game audio with local fallback
    void PlayUiCue(float vol, float pitch, bool useInteract)
    {
        var ga = GameAudio.Instance;
        if (ga != null)
        {
            var clip = useInteract && ga.interact != null ? ga.interact : (ga.dialogueBlip != null ? ga.dialogueBlip : ga.uiClick);
            if (clip != null) { ga.Play(clip, vol, pitch); return; }
        }
        PlayPitched(clickClip, vol, pitch);
    }

    // plays card swap whoosh via game audio teleport clip with local fallback
    void PlaySwapSfx(float pitch)
    {
        var ga = GameAudio.Instance;
        if (ga != null && ga.teleport != null) { ga.Play(ga.teleport, 0.24f, pitch); return; }
        PlayPitched(clickClip, 0.25f, pitch);
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
}
