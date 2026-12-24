using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ALGORITHM CHEF - Course & Elective Matcher (replaces the Wire Game).
// The Traffic Storm scrambled the Open House course-matching algorithm, so the player becomes the algorithm.
//   LEFT    the student's 3 skills = 3 slots to fill. This is the goal, so players have to read them.
//   MIDDLE  a conveyor: random module / career cards ride DOWN. Every card shows its skill (icon + name).
//           While a card is in the aqua SELECT ZONE, press RECOMMEND (its skill is one of the 3) or REJECT (it isn't).
//   RIGHT   the student, who says what just happened.
// Fill the 3 slots and the next student steps up: 4 students, one per NYP IT diploma, in a random order.
// After the 4th there is a quick check question, then QuestNavigator.FinishQuest.
// Playtest lesson: visitors accepted every IT card. So cards from OTHER diplomas are the main wrong card,
// the tutorial makes everybody reject one, and the student explains "it's IT, but not one of my 3 skills".
// Everything is built in code with Wei Li's pixel UI sprites from Resources/PixelSkin and Resources/AlgorithmChef.
public class AlgorithmChef : MonoBehaviour
{
    [Tooltip("Quest id in QuestManager (kept as \"Wire Game\" so saves, map and story keep working; players see \"Algorithm Chef\")")]
    public string questName = "Wire Game";
    public float secondsPerStudent = 60f;
    [Tooltip("Conveyor speed for the first student, and how much faster each next student is (pixels per second)")]
    public float beltSpeed = 82f, beltSpeedStep = 8f;
    public int lives = 3;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip clickClip, correctClip, wrongClip, completeClip;
    [Range(0, 1)] public float correctVolume = 0.35f, wrongVolume = 0.35f, completeVolume = 0.5f;

    // ------------------------------------------------------------------ data
    class Course { public string full, shortTitle, portrait; public string[] skills, icons; }
    class Card
    {
        public string name;
        public int course, skill;     // which diploma and which of its 3 skills; course -1 = not IT at all
        public bool career;
        public string icon;           // only for non-IT cards (IT cards show their skill's icon)
    }

    static readonly Course[] Courses =
    {
        new Course { full = "Diploma in Cybersecurity & Digital Forensics (C54)", shortTitle = "Cybersecurity", portrait = "DialoguePortraits/ray_0",
            skills = new[] { "ETHICAL HACKING", "NETWORK SECURITY", "DIGITAL FORENSICS" }, icons = new[] { "shield", "lock", "search" } },
        new Course { full = "Diploma in Applied AI & Analytics (C43)", shortTitle = "Applied AI", portrait = "DialoguePortraits/wire_game_girl_0",
            skills = new[] { "ARTIFICIAL INTELLIGENCE", "DATA ANALYTICS", "MACHINE LEARNING" }, icons = new[] { "chip", "chart", "net" } },
        new Course { full = "Diploma in Computing (C85)", shortTitle = "Computing", portrait = "DialoguePortraits/ray_0",
            skills = new[] { "CLOUD COMPUTING", "FULL STACK DEV", "UX & AGILE DESIGN" }, icons = new[] { "cloud", "code", "phone" } },
        new Course { full = "Diploma in Business & Financial Technology (C35)", shortTitle = "FinTech", portrait = "DialoguePortraits/wire_game_girl_0",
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

        // Cybersecurity & Digital Forensics (C54)
        M(0, 0, "Ethical Hacking", "Secure Software Development");
        J(0, 0, "Penetration Tester");
        M(0, 1, "Network Security & Firewalls", "Cryptography & Encryption", "Cloud Security Operations");
        J(0, 1, "Security Engineer");
        M(0, 2, "Digital Evidence Recovery", "Malware Analysis");
        J(0, 2, "Forensics Investigator", "Incident Response Specialist");
        // Applied AI & Analytics (C43)
        M(1, 0, "Generative AI & Prompting", "Computer Vision");
        J(1, 0, "AI Solutions Architect");
        M(1, 1, "Data Visualisation & Dashboards", "Big Data Analytics", "Python for Data Science");
        J(1, 1, "Data Analyst", "Business Intelligence Analyst");
        M(1, 2, "Machine Learning", "Deep Learning & Neural Nets");
        J(1, 2, "Data Scientist");
        // Computing (C85)
        M(2, 0, "Cloud Architecture", "Cloud Infrastructure & Networks", "Database Management Systems");
        J(2, 0, "Cloud Developer");
        M(2, 1, "Web Application Development", "Internet of Things (IoT)");
        J(2, 1, "Full Stack Developer", "Mobile App Developer");
        M(2, 2, "Agile Software Development");
        J(2, 2, "UI/UX Designer");
        // Business & Financial Technology (C35)
        M(3, 0, "Blockchain Technology", "Smart Contracts & Web3");
        M(3, 1, "Digital Payments & E-Wallets", "Digital Banking Systems");
        J(3, 1, "FinTech Specialist", "FinTech Application Developer");
        M(3, 2, "Financial Analytics", "Tech Innovation for Business");
        J(3, 2, "Digital Product Manager", "IT Business Consultant");
        // not IT at all
        X("Barista Latte Art", "cup", false); X("Bubble Tea Mixology", "cup", false); X("Pastry Baking Basics", "cup", false);
        X("Intro to Dental Care", "what", false); X("Origami Folding 101", "what", false); X("Scuba Diving Basics", "wave", false);
        X("Horseback Riding", "what", false); X("Pottery & Ceramics", "what", false); X("Ballroom Dancing", "star", false);
        X("Astronaut", "star", true); X("Florist", "flower", true); X("Lifeguard", "wave", true); X("Magician", "star", true); X("Zookeeper", "what", true);
        deckData = d;
        return d;
    }

    static string SkillOf(Card c) => c.course < 0 ? "NOT AN IT SKILL" : Courses[c.course].skills[c.skill];
    static string IconOf(Card c) => c.course < 0 ? c.icon : Courses[c.course].icons[c.skill];

    static readonly OHContent.Question[] Questions =
    {
        new OHContent.Question("What does a recommendation algorithm do?",
            new[] { "Deletes apps you don't use", "Compares what you like with each item and suggests the best matches", "Makes your phone battery last longer" }, 1,
            "Think about what you just did with each card.",
            "It matches your profile against every item's tags - just like you matched modules to the student."),
        new OHContent.Question("Where do apps like YouTube and Spotify run their recommendation algorithms?",
            new[] { "On cloud servers in data centres", "Inside your earphones", "On a paper list at the office" }, 0,
            "Millions of people get suggestions at the same time - that needs a LOT of computers.",
            "Cloud servers crunch millions of profiles at once, so everyone gets suggestions in a split second."),
        new OHContent.Question("Why did you REJECT cards like Bubble Tea Mixology?",
            new[] { "Bubble tea is bad for you", "The card was too long", "It didn't match the student's skills, so it was filtered out" }, 2,
            "What were you matching each card against?",
            "Algorithms filter out items that don't fit your profile, so you only see useful suggestions."),
        new OHContent.Question("What information does a recommendation algorithm need first?",
            new[] { "A profile of what the person likes", "The colour of their phone", "Their favourite food only" }, 0,
            "Look at the left panel of the game.",
            "No profile, no match - the algorithm compares items against what the person likes."),
        new OHContent.Question("A student loves cloud computing. Which suggestion fits best?",
            new[] { "Horseback Riding", "Cloud Infrastructure & Networks", "Pottery & Ceramics" }, 1,
            "Which one has cloud in it?",
            "Cloud Infrastructure & Networks matches the cloud skill - a perfect recommendation."),
    };
    static int lastQuestion = -1;

    // ------------------------------------------------------------------ look
    static readonly Color Navy = Hex("#141B2E"), Ink = Hex("#0B0F1C"), Cream = Hex("#FBF6E9"), Aqua = Hex("#6FD8FF"),
        Emerald = Hex("#3DDC97"), DeepBlue = Hex("#232A4D"), Slate = Hex("#2C3560"), Muted = Hex("#AEB8DA"), Red = Hex("#E8505B"),
        CardInk = Hex("#1B2440"),
        Violet = Hex("#6B3FD6");           // only the tutorial uses this one (with a cream card), so it never looks like the game
    static readonly Vector2 C = new Vector2(0.5f, 0.5f);
    const int Slots = 3;
    const float CardW = 580, CardH = 190, CardGap = 245,  // distance between two cards
        ZoneHalf = 115,                                   // a card can be picked while its middle is this close to the zone's middle
        BeltY = 72, BeltH = 676,                          // where the belt sits; the select zone is its middle
        SpawnY = 440, ExitY = -440;                       // just outside the belt

    Sprite modal, modalWin, modalDanger, tutPanel, btnViolet, btnCream, btnAqua, btnRed, btnGreen, btnSlate, cardSprite, glowSprite, tagSprite, heartOn, heartOff, clockIcon, checkIcon;
    TMP_FontAsset headFont, bodyFont;
    readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

    // ------------------------------------------------------------------ state
    class SkillSlot { public RectTransform rt; public Image back, icon, tick; public TextMeshProUGUI label; public bool filled; }
    class View { public RectTransform rt; public CanvasGroup cg; public Image glow; public Card card; public bool on; }

    Canvas canvas;
    RectTransform canvasRT, root, belt, rejectBtn, recommendBtn, topBar, leftPanel, beltPanel, rightPanel;
    RawImage beltStripes;
    TextMeshProUGUI timeText, sayTitle, sayText, courseText;
    Image portrait, skillsFrame;
    Button rejectButton, recommendButton;
    GameObject overlay;
    readonly List<Image> hearts = new List<Image>();
    readonly SkillSlot[] slots = new SkillSlot[Slots];
    readonly List<Image> studentPips = new List<Image>();
    readonly List<TextMeshProUGUI> studentPipTexts = new List<TextMeshProUGUI>();

    readonly List<View> cards = new List<View>();        // on the belt, not decided yet, lowest first
    View inZone;                                         // the card the buttons act on (null = none in the zone)
    readonly List<string> recent = new List<string>();
    readonly List<int> order = new List<int>();          // the 4 diplomas in this run's order
    int student, roundId, courseIdx, livesLeft, cardsSeen, sinceMatch;
    float timeLeft, slowLeft;
    bool playing, quizOpen;

    Course Me => Courses[courseIdx];
    int Filled { get { int n = 0; foreach (var k in slots) if (k.filled) n++; return n; } }
    bool Fits(Card c) => c.course == courseIdx;

    // ================================================================ start
    void Start()
    {
        LoadArt();
        BuildUI();
        EntersFrom(topBar, 0, 220); EntersFrom(leftPanel, -900, 0); EntersFrom(beltPanel, 0, -1100); EntersFrom(rightPanel, 900, 0);
        EntersFrom(rejectBtn, 0, -420); EntersFrom(recommendBtn, 0, -420);
        for (int i = 0; i < Courses.Length; i++) order.Insert(Random.Range(0, order.Count + 1), i);
        NewRound(0);
        StartCoroutine(tutorial = Tutorial());
    }

    // the next student steps up
    void NewRound(int index)
    {
        student = index; roundId++;
        courseIdx = order[student];
        livesLeft = lives; cardsSeen = 0; sinceMatch = 0; slowLeft = 0f;
        timeLeft = secondsPerStudent;
        recent.Clear();
        foreach (var v in cards) if (v.rt != null) Destroy(v.rt.gameObject);
        cards.Clear(); inZone = null;
        for (int i = 0; i < Slots; i++) { slots[i].filled = false; slots[i].label.text = Me.skills[i]; slots[i].icon.sprite = Icon(Me.icons[i]); PaintSlot(i); }
        PaintPips(student);
        courseText.text = Me.full;
        var p = Resources.Load<Sprite>(Me.portrait);
        if (index > 0) { StartCoroutine(SlideIn(portrait.rectTransform, new Vector2(260, 0))); StartCoroutine(PopIn((RectTransform)studentPips[index].transform, 1.5f)); }
        portrait.sprite = p; portrait.color = p != null ? Color.white : new Color(1, 1, 1, 0);

        cards.Add(Spawn(230f));                    // already on the belt, so nobody waits for the first card
        cards.Add(Spawn(230f + CardGap));
        Say("HI!", "Help me find <color=#6FD8FF>one card for each</color> of my 3 skills.");
        RefreshStats();
        ShowButtonsReady();
    }

    void PaintSlot(int i)
    {
        var k = slots[i];
        k.back.sprite = k.filled ? btnGreen : btnSlate;
        k.label.color = k.filled ? Ink : Cream;
        k.tick.gameObject.SetActive(k.filled);
    }

    void PaintPips(int current)
    {
        for (int i = 0; i < studentPips.Count; i++)
        {
            studentPips[i].sprite = i < current ? (lost.Contains(i) ? btnRed : btnGreen) : i == current ? btnAqua : btnSlate;
            studentPipTexts[i].color = i <= current ? Ink : Muted;
        }
    }

    // next card for the conveyor: a skill that is still empty, an IT card from another diploma, or (rarely) not IT at all
    Card Draw()
    {
        cardsSeen++;
        var open = new List<int>();                 // empty slots with no card on the belt for them yet
        for (int i = 0; i < Slots; i++) if (!slots[i].filled && !cards.Exists(v => Fits(v.card) && v.card.skill == i)) open.Add(i);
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

    // ================================================================ tutorial
    // Step by step with a spotlight: everything is dark except the thing to look at. Two real cards are practised
    // before the clock starts: one that fits, then the trap (an IT card that is NOT one of the 3 skills, see Draw).
    // Only the right button works, so nobody can fail it. SKIP jumps straight to the game.
    IEnumerator tutorial;
    RectTransform tipBox, arrow;
    RectTransform spot;                                 // the dark cover, the edges and the arrow of the current step
    Vector2 arrowAt, arrowDir;
    int practiceWant = -1;                              // the button to press now: 1 recommend, 0 reject, -1 neither
    bool nextTapped;

    IEnumerator Tutorial()
    {
        // the game slides in and settles first; only then does the tutorial slide in on top
        yield return Enter();
        yield return new WaitForSecondsRealtime(0.45f);

        // 1: the 3 skills
        Spotlight(new Rect(-938, -242, 556, 660));
        Tip(1, "THE 3 SKILLS", "This student only wants <color=#6B3FD6>THESE 3 SKILLS</color>.\n\nFind one card for each!", true);
        Point(-350, 90, -1, 0);
        for (int i = 0; !nextTapped; i = (i + 1) % Slots) yield return MinigameHint.Pulse(slots[i].rt, 1);

        // 2: the middle
        EndTip();
        yield return BringCard();
        Spotlight(new Rect(-342, BeltY - 150, 684, 280));
        Tip(2, "THE MIDDLE", "Cards ride down the belt.\n\nIn the <color=#6B3FD6>SELECT ZONE</color>, read the card's <color=#6B3FD6>skill</color>.", true);
        Point(-420, BeltY, 1, 0);
        while (!nextTapped) yield return null;

        // 3: decide - this one fits
        EndTip();
        yield return PracticeCard(1, "IS IT ONE OF THE 3?", "<color=#6B3FD6>" + SkillOf(inZone.card) + "</color>\n\nYes! It's on the list.\nPress <color=#137A4B>RECOMMEND</color>");
        // ... and the trap
        yield return BringCard();
        yield return PracticeCard(0, "WATCH OUT!", "<color=#6B3FD6>" + SkillOf(inZone.card) + "</color>\n\nIt's an IT card, but <color=#C02A3A>NOT one of the 3 skills</color>.\nPress <color=#C02A3A>REJECT</color>");

        tutorial = null;
        Overlay("YOUR TURN!",
            "Fill all <color=#6FD8FF>3 skills</color> for each of the <color=#6FD8FF>" + Courses.Length + " students</color>.\n\n" +
            "<color=#E8505B>Being an IT card is not enough.</color>\nIt must be one of the 3 skills!",
            "Start!", modal, StartPlaying);
    }

    // every panel comes in from its own side, one just after the other, with a small overshoot
    readonly List<(RectTransform rt, Vector2 home, Vector2 from)> entrance = new List<(RectTransform, Vector2, Vector2)>();
    void EntersFrom(RectTransform rt, float x, float y)
    {
        var home = rt.anchoredPosition;
        entrance.Add((rt, home, home + new Vector2(x, y)));
        rt.anchoredPosition = home + new Vector2(x, y);
    }

    IEnumerator Enter()
    {
        while (ScreenFader.IsTransitioning) yield return null;       // not while the loading screen still covers it
        const float each = 0.5f, gap = 0.09f;
        for (float time = 0f; time < each + gap * entrance.Count; time += Mathf.Min(Time.unscaledDeltaTime, 0.04f))
        {
            for (int i = 0; i < entrance.Count; i++)
            {
                float p = Mathf.Clamp01((time - i * gap) / each) - 1f;
                entrance[i].rt.anchoredPosition = Vector2.LerpUnclamped(entrance[i].from, entrance[i].home, 1f + p * p * (2.1f * p + 1.1f));
            }
            yield return null;
        }
        foreach (var e in entrance) e.rt.anchoredPosition = e.home;
    }

    // tutorial and result cards: slide / pop in instead of just appearing
    IEnumerator SlideIn(RectTransform rt, Vector2 offset)
    {
        var home = rt.anchoredPosition;
        for (float p = 0f; p < 1f; p += Mathf.Min(Time.unscaledDeltaTime, 0.04f) / 0.32f)
        {
            if (rt == null) yield break;
            float inv = 1f - p;
            rt.anchoredPosition = home + offset * (inv * inv * inv);
            yield return null;
        }
        if (rt != null) rt.anchoredPosition = home;
    }

    IEnumerator PopIn(RectTransform rt, float from = 0.86f)
    {
        for (float p = 0f; p < 1f; p += Mathf.Min(Time.unscaledDeltaTime, 0.04f) / 0.2f)
        {
            if (rt == null) yield break;
            float inv = 1f - p;
            rt.localScale = Vector3.one * Mathf.Lerp(1f, from, inv * inv * inv);
            yield return null;
        }
        if (rt != null) rt.localScale = Vector3.one;
    }

    IEnumerator FadeIn(CanvasGroup g)
    {
        for (float p = 0f; p < 1f; p += Mathf.Min(Time.unscaledDeltaTime, 0.04f) / 0.25f)
        {
            if (g == null) yield break;
            g.alpha = p;
            yield return null;
        }
        if (g != null) g.alpha = 1f;
    }

    IEnumerator PracticeCard(int want, string title, string body)
    {
        Spotlight(new Rect(-938, -242, 556, 660), new Rect(-342, BeltY - 150, 684, 280), want == 1 ? new Rect(6, -446, 440, 156) : new Rect(-446, -446, 440, 156));
        Tip(3, title, body, false);
        Point(want == 1 ? 226 : -226, -226, 0, -1);
        practiceWant = want;
        ShowButtonsReady();
        while (practiceWant >= 0) yield return null;
        yield return new WaitForSeconds(1.2f);
    }

    void StartPlaying()
    {
        if (tutorial != null) StopCoroutine(tutorial);
        tutorial = null; practiceWant = -1;
        EndTip();
        lost.Clear();
        NewRound(0);
        playing = true;
    }

    // run the belt until a card sits in the middle of the zone, then hold it there
    IEnumerator BringCard()
    {
        while (inZone == null || inZone.rt.anchoredPosition.y > 4f) { MoveBelt(Time.deltaTime * 2.4f); yield return null; }
    }

    void PracticePick(bool recommend)
    {
        if (practiceWant < 0 || inZone == null || (recommend ? 1 : 0) != practiceWant) return;
        practiceWant = -1;
        EndTip();
        Take(recommend, true);
    }

    // darkens the whole screen except the given boxes (in the 1920x1080 layout, x/y = bottom left corner)
    void Spotlight(params Rect[] holes)
    {
        EndTip();
        spot = R("Spotlight", root, C, C, Vector2.zero, new Vector2(1920, 1080));
        StartCoroutine(FadeIn(spot.gameObject.AddComponent<CanvasGroup>()));
        var xs = new List<float> { -4000, 4000 };
        var ys = new List<float> { -4000, 4000 };
        foreach (var h in holes) { xs.Add(h.xMin); xs.Add(h.xMax); ys.Add(h.yMin); ys.Add(h.yMax); }
        xs.Sort(); ys.Sort();
        for (int j = 0; j + 1 < ys.Count; j++)
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                var mid = new Vector2((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2);
                var size = new Vector2(xs[i + 1] - xs[i], ys[j + 1] - ys[j]);
                if (size.x < 0.5f || size.y < 0.5f || System.Array.Exists(holes, h => h.Contains(mid))) continue;
                var dark = R("Dark", spot, C, C, mid, size).gameObject.AddComponent<Image>();
                dark.color = new Color(0.02f, 0.03f, 0.07f, 0.88f);
            }
        foreach (var h in holes)
            foreach (var e in new[] { new Rect(h.xMin, h.yMax - 4, h.width, 8), new Rect(h.xMin, h.yMin - 4, h.width, 8), new Rect(h.xMin - 4, h.yMin, 8, h.height), new Rect(h.xMax - 4, h.yMin, 8, h.height) })
            {
                var edge = R("Edge", spot, C, C, e.center, e.size).gameObject.AddComponent<Image>();
                edge.color = Cream; edge.raycastTarget = false;
            }
    }

    // a big bouncing arrow; dir = where it points
    void Point(float x, float y, float dx, float dy)
    {
        arrowAt = new Vector2(x, y); arrowDir = new Vector2(dx, dy);
        arrow = R("Arrow", spot, C, C, arrowAt, new Vector2(80, 80));
        arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
        // pixel arrow made of bars, pointing right before it is rotated
        for (int i = 0; i < 5; i++)
        {
            var bar = R("Bar", arrow, C, C, new Vector2(-10 + i * 10, 0), new Vector2(11, 80 - i * 16)).gameObject.AddComponent<Image>();
            bar.color = Cream; bar.raycastTarget = false;
        }
        var tail = R("Tail", arrow, C, C, new Vector2(-32, 0), new Vector2(36, 32)).gameObject.AddComponent<Image>();
        tail.color = Cream; tail.raycastTarget = false;
    }

    // the instruction card on the right. Cream paper with a purple header: nothing in the game itself looks like this,
    // and it covers the student's panel completely, so the two can't be mixed up
    void Tip(int step, string title, string body, bool next)
    {
        nextTapped = false;
        tipBox = Panel("Tutorial", root, 646, 62, 588, 700, tutPanel);
        var head = R("Header", tipBox, C, C, new Vector2(0, 297), new Vector2(556, 74)).gameObject.AddComponent<Image>();
        head.color = Violet; head.raycastTarget = false;
        var s = T("Step", tipBox, "HOW TO PLAY  " + step + "/3", 34, Cream, TextAlignmentOptions.Center, headFont);
        Box(s.rectTransform, 0, 297, 540, 60);
        var h = T("Title", tipBox, title, 42, CardInk, TextAlignmentOptions.Center, headFont);
        Box(h.rectTransform, 0, 200, 510, 90);
        h.enableAutoSizing = true; h.fontSizeMin = 18; h.fontSizeMax = 32; h.lineSpacing = 12;
        var t = T("Text", tipBox, body, 42, CardInk, TextAlignmentOptions.Center, bodyFont);
        Box(t.rectTransform, 0, 8, 510, 286);
        t.enableAutoSizing = true; t.fontSizeMin = 34; t.fontSizeMax = 52;
        for (int i = 1; i <= 3; i++)      // step dots
        {
            var dot = R("Dot", tipBox, C, C, new Vector2((i - 2) * 34, -184), new Vector2(18, 18)).gameObject.AddComponent<Image>();
            dot.color = i <= step ? Violet : new Color(0.42f, 0.25f, 0.84f, 0.25f); dot.raycastTarget = false;
        }
        var skip = Btn(tipBox, "Skip", new Vector2(next ? -142 : 0, -254), new Vector2(210, 92), btnCream, CardInk);
        skip.onClick.AddListener(() => { Play(clickClip); StartPlaying(); });
        StartCoroutine(SlideIn(tipBox, new Vector2(760, 0)));
        if (!next) return;
        var b = Btn(tipBox, "Next  >", new Vector2(112, -254), new Vector2(272, 92), btnViolet, Cream);
        b.onClick.AddListener(() => { Play(clickClip); nextTapped = true; });
    }

    void EndTip()
    {
        if (tipBox != null) Destroy(tipBox.gameObject);
        tipBox = null; arrow = null;
        if (spot != null) Destroy(spot.gameObject);
        spot = null;
    }

    // ================================================================ loop
    void Update()
    {
        if (arrow != null) arrow.anchoredPosition = arrowAt + arrowDir * (Mathf.Abs(Mathf.Sin(Time.time * 4f)) * 26f);
        if (tutorial == null && (!playing || quizOpen || overlay != null)) return;
        if (KeyLeft()) Decide(false);
        else if (KeyRight()) Decide(true);
        if (tutorial != null || !playing) return;

        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f) { timeLeft = 0f; RefreshStats(); Fail("TIME'S UP!", "You filled " + Filled + " of 3 skills."); return; }
        MoveBelt(Time.deltaTime);
        RefreshStats();
    }

    // cards never stop: they come in at the top, pass through the select zone and leave at the bottom
    void MoveBelt(float dt)
    {
        slowLeft = Mathf.Max(0f, slowLeft - dt);
        float move = (beltSpeed + beltSpeedStep * student) * (slowLeft > 0f ? 0.3f : 1f) * Mathf.Min(dt, 0.2f);
        var uv = beltStripes.uvRect; uv.y = Mathf.Repeat(uv.y + move / 64f, 1f); beltStripes.uvRect = uv;

        for (int i = cards.Count - 1; i >= 0; i--)
        {
            var v = cards[i];
            v.rt.anchoredPosition += Vector2.down * move;
            v.rt.localScale = Vector3.one * Mathf.Lerp(v.rt.localScale.x, v.on ? 1.02f : 0.92f, 1f - Mathf.Exp(-14f * dt));
            if (v.rt.anchoredPosition.y < ExitY) { Destroy(v.rt.gameObject); cards.RemoveAt(i); }
        }
        float top = cards.Count > 0 ? cards[cards.Count - 1].rt.anchoredPosition.y : SpawnY - CardGap;
        if (top <= SpawnY - CardGap) cards.Add(Spawn(top + CardGap));

        View found = null;
        foreach (var v in cards) if (Mathf.Abs(v.rt.anchoredPosition.y) <= ZoneHalf) { found = v; break; }
        if (found == inZone) return;
        if (inZone != null)
        {
            // it left the zone without an answer: no heart lost, but say so if it was a match
            SetActive(inZone, false); inZone.cg.alpha = 0.4f;
            if (Fits(inZone.card)) Say("<color=#6FD8FF>MISSED ONE!</color>", "I wanted that " + SkillOf(inZone.card) + " card. Another one is coming!");
        }
        inZone = found;
        SetActive(inZone, true);
        ShowButtonsReady();
    }

    // the buttons are bright only while there is a card to decide on
    void ShowButtonsReady()
    {
        rejectButton.interactable = inZone != null && (tutorial == null || practiceWant == 0);
        recommendButton.interactable = inZone != null && (tutorial == null || practiceWant == 1);
    }

    void RefreshStats()
    {
        int s = Mathf.CeilToInt(timeLeft);
        timeText.text = (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        timeText.color = timeLeft <= 10f && playing ? Red : Cream;
        for (int i = 0; i < hearts.Count; i++) hearts[i].sprite = i < livesLeft ? heartOn : heartOff;
    }

    // ================================================================ decisions
    void Decide(bool recommend)
    {
        if (tutorial != null) { PracticePick(recommend); return; }
        if (!playing || quizOpen || inZone == null || overlay != null) return;
        var card = inZone.card;
        bool right = recommend == Fits(card);
        StartCoroutine(PopIn(recommend ? recommendBtn : rejectBtn, 0.9f));
        Take(recommend, right);
        if (!right)
        {
            livesLeft--;
            if (livesLeft >= 0 && livesLeft < hearts.Count) StartCoroutine(PopIn(hearts[livesLeft].rectTransform, 1.7f));
            slowLeft = 2.5f;                        // slow the belt so there is time to read why
            StartCoroutine(FlashSkills());
        }
        RefreshStats();

        if (Filled >= Slots) { playing = false; StartCoroutine(StudentDone("STUDENT " + (student + 1) + " SORTED!", "All 3 skills filled. Nice work!", true)); }
        else if (livesLeft <= 0) Fail("OUT OF HEARTS!", "Being an IT card isn't enough - it has to be one of the 3 skills.");
    }

    // takes the card off the belt and says why it was right or wrong
    void Take(bool recommend, bool right)
    {
        var v = inZone; var card = v.card;
        bool fits = Fits(card);
        string skill = "<color=#6FD8FF>" + SkillOf(card) + "</color>";
        cards.Remove(v); inZone = null;
        SetActive(v, false);
        ShowButtonsReady();
        Play(!right ? wrongClip : fits ? correctClip : clickClip);
        if (right && fits)
        {
            slots[card.skill].filled = true;
            Float("SKILL MATCHED!", Emerald);
            Say("<color=#3DDC97>YES!</color>", skill + " is one of my 3 skills.");
            StartCoroutine(FlyToSlot(v, card.skill));
            return;
        }
        if (right)
        {
            Float("GOOD REJECT!", Aqua);
            Say("<color=#3DDC97>RIGHT!</color>", card.course < 0 ? "That's not even IT!" : skill + " is IT, but not one of my 3 skills.");
        }
        else if (fits)
        {
            Float("THAT ONE FITS!", Red);
            Say("<color=#E8505B>OH NO!</color>", skill + " <b>is</b> one of my 3 skills. I wanted that!");
        }
        else
        {
            Float(card.course < 0 ? "NOT AN IT SKILL!" : "NOT ONE OF THE 3!", Red);
            Say("<color=#E8505B>NOT FOR ME!</color>", card.course < 0 ? "That's not even IT!" : skill + " is IT, but <b>not one of my 3 skills</b>.");
        }
        StartCoroutine(SlideOff(v, recommend ? 1 : -1));
    }

    // red flash around the 3 skills: "look here!"
    IEnumerator FlashSkills()
    {
        for (int i = 0; i < 8; i++) { skillsFrame.color = i % 2 == 0 ? Red : Aqua; yield return new WaitForSeconds(0.13f); }
        skillsFrame.color = Aqua;
    }

    // a rejected (or wrongly recommended) card is pushed off the side of the belt
    IEnumerator SlideOff(View v, int side)
    {
        Vector2 from = v.rt.anchoredPosition;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
        {
            v.rt.anchoredPosition = from + new Vector2(side * 640f * t * t, 0);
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
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            float k = Mathf.SmoothStep(0, 1, t);
            v.rt.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 60f * canvas.scaleFactor;
            v.rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.3f, k);
            v.cg.alpha = Mathf.Lerp(1f, 0.3f, k);
            yield return null;
        }
        Destroy(v.rt.gameObject);
        if (round != roundId) yield break;      // a new round started meanwhile
        PaintSlot(slot);
        StartCoroutine(MinigameHint.Pulse(slots[slot].rt, 2));
    }

    // ================================================================ end of a student
    // Nobody gets stuck: out of hearts or time just ends this student. Either way players see what the student
    // would learn on that diploma, then the next student steps up.
    readonly List<int> lost = new List<int>();          // positions in order that ran out of hearts or time

    void Fail(string title, string body)
    {
        if (!playing) return;
        playing = false;
        lost.Add(student);
        StartCoroutine(StudentDone(title, body, false));
    }

    // the 3 skills of a diploma, each with a module and a career from the cards
    string WhatYouLearn(int course)
    {
        var text = "";
        for (int i = 0; i < Slots; i++)
        {
            var all = AllCards().FindAll(k => k.course == course && k.skill == i);
            var module = all.Find(k => !k.career); var job = all.Find(k => k.career);
            text += "\n<color=#6FD8FF>" + Courses[course].skills[i] + "</color>\n" + (module != null ? module.name : "") +
                    (job != null ? (module != null ? "  >  " : "") + job.name : "");
        }
        return text;
    }

    IEnumerator StudentDone(string title, string body, bool won)
    {
        yield return new WaitForSeconds(1.1f);
        Play(won ? completeClip : wrongClip);
        PaintPips(student + 1);
        bool last = student + 1 >= order.Count;
        Overlay(title, body + "\n\nIn the <color=#3DDC97>" + Me.full + "</color> you'd learn:" + WhatYouLearn(courseIdx),
            last ? "Next  >" : "Next student  >", won ? modalWin : modal, () =>
            {
                if (last) { Ending(); return; }
                NewRound(student + 1);
                playing = true;
            });
    }

    void Ending()
    {
        int sorted = order.Count - lost.Count;
        Play(completeClip);
        Overlay("ALGORITHM FIXED!",
            "You sorted <color=#3DDC97>" + sorted + " of " + order.Count + " students</color>" + (sorted == order.Count ? " - perfect!" : ". The algorithm learned the rest from you!") + "\n\n" +
            "That's how a <color=#6FD8FF>recommendation algorithm</color> works: it compares a person's profile with every item, " +
            "recommends the matches and filters out the rest.\n\n" +
            "YouTube and Spotify run algorithms like this on <color=#6FD8FF>cloud servers</color> for millions of people.",
            "Next  >", modalWin, () => Quiz(NextQuestion()));
    }

    static OHContent.Question NextQuestion()
    {
        int i = Random.Range(0, Questions.Length);
        if (Questions.Length > 1 && i == lastQuestion) i = (i + 1) % Questions.Length;
        lastQuestion = i;
        return Questions[i];
    }

    void Quiz(OHContent.Question q)
    {
        quizOpen = true;
        if (overlay != null) Destroy(overlay);
        var o = R("Quiz", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        overlay = o.gameObject;
        o.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.72f);
        var card = Panel("Card", o, 0, 0, 1300, 720, modal);
        StartCoroutine(PopIn(card));
        var h = T("Heading", card, "QUICK CHECK", 40, Aqua, TextAlignmentOptions.Center, headFont);
        Box(h.rectTransform, 0, 295, 1100, 60);
        var prompt = T("Prompt", card, q.prompt, 40, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(prompt.rectTransform, 0, 205, 1200, 100);
        prompt.enableAutoSizing = true; prompt.fontSizeMin = 26; prompt.fontSizeMax = 40;
        var feedback = T("Feedback", card, "", 32, Aqua, TextAlignmentOptions.Center, bodyFont);
        Box(feedback.rectTransform, 0, -178, 1200, 76);
        feedback.enableAutoSizing = true; feedback.fontSizeMin = 22; feedback.fontSizeMax = 32;
        var opts = new List<Button>();
        Button cont = null;
        // shuffled, so the right answer isn't always in the same place
        var order = new int[q.options.Length];
        for (int i = 0; i < order.Length; i++)
        {
            int j = Random.Range(0, i + 1);
            order[i] = order[j]; order[j] = i;
        }
        for (int i = 0; i < order.Length; i++)
        {
            int idx = order[i];            // position in q.options; i is the button's row
            var b = Btn(card, (i + 1) + ".  " + q.options[idx], new Vector2(0, 95 - i * 88), new Vector2(1120, 76), btnSlate, Cream);
            opts.Add(b);
            var ot = b.GetComponentInChildren<TextMeshProUGUI>();
            ot.font = bodyFont; ot.fontSizeMin = 26; ot.fontSizeMax = 42; ot.lineSpacing = 0;      // full sentences: the easier font
            b.onClick.AddListener(() =>
            {
                if (idx == q.correct)
                {
                    Play(correctClip);
                    foreach (var other in opts) if (other != b) other.gameObject.SetActive(false);
                    var img = b.GetComponent<Image>(); img.sprite = btnGreen; b.interactable = false;
                    b.GetComponentInChildren<TextMeshProUGUI>().color = Ink;
                    feedback.color = Emerald; feedback.text = "<b>Correct!</b>  " + q.why;
                    cont.gameObject.SetActive(true);
                }
                else
                {
                    Play(wrongClip);
                    b.GetComponent<Image>().sprite = btnRed; b.interactable = false;
                    feedback.color = Aqua; feedback.text = "<b>Not quite - hint:</b>  " + q.hint;
                }
            });
            var cols = b.colors; cols.disabledColor = Color.white; b.colors = cols;
        }
        cont = Btn(card, "Finish  >", new Vector2(0, -282), new Vector2(440, 88), btnAqua, Ink);
        cont.onClick.AddListener(() => { Play(clickClip); QuestNavigator.FinishQuest(questName); });
        cont.gameObject.SetActive(false);
    }

    // ================================================================ input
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

    // phones: the blocky title font is too small for long skill names there, so they use the narrower game font, much bigger
    void PhoneText(TextMeshProUGUI t, float max)
    {
        if (!IsMobile() || bodyFont == null) return;
        t.font = bodyFont; t.fontStyle = FontStyles.Bold; t.lineSpacing = -14;
        t.fontSizeMin = 30; t.fontSizeMax = max;
    }

    static bool IsMobile()
    {
        try { return BuildFlavor.PhoneControls || MobileControls.IsMobileActive || Application.isMobilePlatform; } catch { return Application.isMobilePlatform; }
    }

    // ================================================================ UI
    void LoadArt()
    {
        modal = Resources.Load<Sprite>("AlgorithmChef/ac_panel") ?? Resources.Load<Sprite>("PixelSkin/pixel_modal_navy");
        tutPanel = Resources.Load<Sprite>("AlgorithmChef/ac_tut_panel") ?? modal;
        btnViolet = Resources.Load<Sprite>("AlgorithmChef/ac_btn_violet");
        btnCream = Resources.Load<Sprite>("AlgorithmChef/ac_btn_cream");
        modalWin = Resources.Load<Sprite>("PixelSkin/pixel_modal_win") ?? modal;
        modalDanger = Resources.Load<Sprite>("PixelSkin/pixel_modal_danger") ?? modal;
        btnAqua = Resources.Load<Sprite>("AlgorithmChef/ac_btn_aqua") ?? Resources.Load<Sprite>("PixelSkin/pixel_btn_amber");
        btnRed = Resources.Load<Sprite>("PixelSkin/pixel_btn_red");
        btnSlate = Resources.Load<Sprite>("PixelSkin/pixel_btn_slate");
        btnGreen = Resources.Load<Sprite>("AlgorithmChef/ac_btn_green") ?? btnAqua;
        cardSprite = Icon("card"); glowSprite = Icon("glow"); tagSprite = Icon("tag");
        heartOn = Icon("heart"); heartOff = Icon("heart_off"); clockIcon = Icon("clock"); checkIcon = Icon("check");
        // titles, skills and buttons: Press Start 2P (wide and blocky, reads well even on a phone); sentences: the game font
        bodyFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
        headFont = Resources.Load<TMP_FontAsset>("AlgorithmChef/ChefTitle SDF") ?? bodyFont;
        if (headFont != null && headFont.atlasTexture != null) headFont.atlasTexture.filterMode = FilterMode.Bilinear;   // Point made this SDF font jagged when scaled down
        if (modal == null || cardSprite == null) Debug.LogWarning("[AlgorithmChef] Missing sprites - run Tools > Algorithm Chef > Build Scene once.");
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
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasRT = canvasGO.GetComponent<RectTransform>();
        OHPopup.EnsureEventSystem();

        var bg = R("Background", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        bg.gameObject.AddComponent<Image>().color = Navy;
        CircuitBackdrop(bg);
        root = R("Layout", canvasRT, C, C, Vector2.zero, new Vector2(1920, 1080));

        // ---------- one slim top bar: time, students, hearts ----------
        var bar = topBar = Panel("Top Bar", root, 0, 478, 1300, 96, modal);
        Pic("Clock", bar, -590, 0, 46, clockIcon);
        timeText = T("Time", bar, "00:00", 46, Cream, TextAlignmentOptions.Left, headFont);
        Box(timeText.rectTransform, -460, 0, 190, 76);
        var st = T("Students", bar, "STUDENT", 30, Muted, TextAlignmentOptions.Right, headFont);
        Box(st.rectTransform, -200, 0, 200, 60);
        for (int i = 0; i < Courses.Length; i++)
        {
            var pip = Panel("Student " + (i + 1), bar, -50 + i * 76, 0, 66, 56, btnSlate);
            studentPips.Add(pip.GetComponent<Image>());
            var pt = T("Number", pip, (i + 1).ToString(), 32, Muted, TextAlignmentOptions.Center, headFont);
            OHPopup.Place(pt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, -6), new Vector2(0, 6));
            studentPipTexts.Add(pt);
        }
        for (int i = 0; i < lives; i++) hearts.Add(Pic("Heart " + i, bar, 440 + i * 70, 0, 56, heartOn));

        // ---------- left: the 3 skills, as big as possible ----------
        var frame = leftPanel = Panel("Skills Frame", root, -660, 88, 556, 660, null);
        skillsFrame = frame.GetComponent<Image>(); skillsFrame.color = Aqua;
        var left = Panel("Skills", frame, 0, 0, 540, 644, modal);
        var l1 = T("Heading", left, "FIND THESE", 32, Muted, TextAlignmentOptions.Center, headFont);
        Box(l1.rectTransform, 0, 280, 480, 50);
        var l2 = T("Heading 2", left, "3 SKILLS", 58, Aqua, TextAlignmentOptions.Center, headFont);
        Box(l2.rectTransform, 0, 228, 480, 84);
        for (int i = 0; i < Slots; i++)
        {
            var row = Panel("Skill " + (i + 1), left, 0, 104 - i * 158, 484, 142, btnSlate);
            var k = slots[i] = new SkillSlot { rt = row, back = row.GetComponent<Image>() };
            var box = Panel("Icon Box", row, -172, 0, 108, 108, tagSprite);
            k.icon = Pic("Icon", box, 0, 0, 80, null);
            k.label = T("Skill", row, "", 38, Cream, TextAlignmentOptions.Left, headFont);
            Box(k.label.rectTransform, 58, 0, 324, 116);
            k.label.enableAutoSizing = true; k.label.fontSizeMin = 16; k.label.fontSizeMax = 27; k.label.lineSpacing = 22;
            PhoneText(k.label, 58);
            k.tick = Pic("Tick", row, 210, 44, 62, checkIcon);
        }

        // ---------- middle: the conveyor ----------
        var rails = beltPanel = R("Conveyor", root, C, C, new Vector2(0, BeltY), new Vector2(680, BeltH));
        rails.gameObject.AddComponent<Image>().color = Ink;
        var beltArea = R("Belt", rails, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        OHPopup.Place(beltArea, Vector2.zero, Vector2.one, new Vector2(22, 0), new Vector2(-22, 0));
        beltStripes = beltArea.gameObject.AddComponent<RawImage>();
        beltStripes.texture = StripeTexture();
        beltStripes.uvRect = new Rect(0, 0, 1, BeltH / 64f);
        beltArea.gameObject.AddComponent<RectMask2D>();
        for (int side = -1; side <= 1; side += 2)
        {
            var rail = R("Rail", rails, new Vector2(side < 0 ? 0 : 1, 0), new Vector2(side < 0 ? 0 : 1, 1), new Vector2(side * -11, 0), new Vector2(22, 0));
            rail.gameObject.AddComponent<Image>().color = Slate;
        }
        var zoneTint = R("Zone Tint", beltArea, C, C, Vector2.zero, new Vector2(636, 226)).gameObject.AddComponent<Image>();
        zoneTint.color = new Color(Aqua.r, Aqua.g, Aqua.b, 0.16f); zoneTint.raycastTarget = false;
        belt = R("Cards", beltArea, C, C, Vector2.zero, new Vector2(636, BeltH));
        // the select zone's frame sits on top of the cards
        foreach (var e in new[] { new Vector4(0, 113, 636, 8), new Vector4(0, -113, 636, 8), new Vector4(-314, 0, 8, 226), new Vector4(314, 0, 8, 226) })
        {
            var line = R("Zone Edge", beltArea, C, C, new Vector2(e.x, e.y), new Vector2(e.z, e.w)).gameObject.AddComponent<Image>();
            line.color = Aqua; line.raycastTarget = false;
        }
        var zoneTab = R("Zone Label", beltArea, C, C, new Vector2(0, -128), new Vector2(230, 32));
        var zi = zoneTab.gameObject.AddComponent<Image>(); zi.color = Aqua; zi.raycastTarget = false;
        var zt = T("Text", zoneTab, "SELECT ZONE", 24, Ink, TextAlignmentOptions.Center, headFont);
        OHPopup.Place(zt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, -8), new Vector2(0, 8));

        // ---------- buttons, right under the belt ----------
        rejectBtn = BigButton("Reject", -226, "REJECT", "not one of the 3", btnRed, Cream, () => Decide(false), "LEFT");
        recommendBtn = BigButton("Recommend", 226, "RECOMMEND", "it's one of the 3!", btnGreen, Ink, () => Decide(true), "RIGHT");
        rejectButton = rejectBtn.GetComponent<Button>(); recommendButton = recommendBtn.GetComponent<Button>();

        // ---------- right: the student and what they say ----------
        var right = rightPanel = Panel("Student", root, 660, 88, 540, 644, modal);
        var pf = Panel("Portrait Frame", right, 0, 192, 220, 220, tagSprite);
        pf.gameObject.AddComponent<RectMask2D>();
        portrait = Pic("Portrait", pf, 0, 0, 204, null);
        courseText = T("Course", right, "", 32, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(courseText.rectTransform, 0, 28, 480, 96);
        courseText.enableAutoSizing = true; courseText.fontSizeMin = 26; courseText.fontSizeMax = 36;
        var bubble = Panel("Speech", right, 0, -166, 484, 266, btnSlate);
        sayTitle = T("Title", bubble, "", 38, Aqua, TextAlignmentOptions.Center, headFont);
        Box(sayTitle.rectTransform, 0, 86, 440, 64);
        sayText = T("Text", bubble, "", 36, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(sayText.rectTransform, 0, -30, 440, 170);
        sayText.enableAutoSizing = true; sayText.fontSizeMin = 28; sayText.fontSizeMax = 42;
    }

    RectTransform BigButton(string name, float x, string label, string sub, Sprite sprite, Color fg, System.Action click, string key)
    {
        var b = Btn(root, label, new Vector2(x, -368), new Vector2(424, 140), sprite, fg);
        b.name = name;
        var t = b.GetComponentInChildren<TextMeshProUGUI>();
        t.fontSizeMax = 36;
        OHPopup.Place(t.rectTransform, new Vector2(0, 0.34f), Vector2.one, new Vector2(16, 0), new Vector2(-16, -4));
        var k = T("Sub", b.transform, sub + (IsMobile() ? "" : "  [" + key + "]"), 28, fg, TextAlignmentOptions.Center, bodyFont);
        OHPopup.Place(k.rectTransform, Vector2.zero, new Vector2(1, 0.4f), new Vector2(10, 8), new Vector2(-10, 0));
        k.enableAutoSizing = true; k.fontSizeMin = 24; k.fontSizeMax = 34; k.fontStyle = FontStyles.Bold;
        var cb = b.colors; cb.disabledColor = new Color(0.5f, 0.5f, 0.55f, 1f); cb.fadeDuration = 0.05f; b.colors = cb;
        b.onClick.AddListener(() => click());
        return (RectTransform)b.transform;
    }

    // a card on the conveyor: what it is, and (biggest) which skill it teaches
    View Spawn(float y)
    {
        var card = Draw();
        var rt = R("Card - " + card.name, belt, C, C, new Vector2(0, y), new Vector2(CardW, CardH));
        var v = new View { rt = rt, card = card, cg = rt.gameObject.AddComponent<CanvasGroup>() };
        v.cg.alpha = 0.6f; rt.localScale = Vector3.one * 0.92f;

        var glow = R("Glow", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        OHPopup.Place(glow, Vector2.zero, Vector2.one, new Vector2(-14, -14), new Vector2(14, 14));
        v.glow = glow.gameObject.AddComponent<Image>(); v.glow.sprite = glowSprite; v.glow.type = Image.Type.Sliced; v.glow.raycastTarget = false;
        glow.gameObject.SetActive(false);

        var bgImg = rt.gameObject.AddComponent<Image>(); bgImg.sprite = cardSprite; bgImg.type = Image.Type.Sliced; bgImg.raycastTarget = false;
        if (cardSprite == null) bgImg.color = Cream;
        var iconBox = Panel("Icon Box", rt, -196, 0, 144, 144, tagSprite);
        Pic("Icon", iconBox, 0, 0, 106, Icon(IconOf(card)));

        var nm = T("Name", rt, card.name, 34, CardInk, TextAlignmentOptions.Left, bodyFont);
        Box(nm.rectTransform, 82, 46, 376, 86);
        nm.enableAutoSizing = true; nm.fontSizeMin = 28; nm.fontSizeMax = 40; nm.lineSpacing = -18; nm.fontStyle = FontStyles.Bold;
        var chip = Panel("Skill", rt, 82, -42, 376, 90, tagSprite);
        var sk = T("Text", chip, SkillOf(card), 32, Aqua, TextAlignmentOptions.Center, headFont);
        Box(sk.rectTransform, 0, 0, 350, 78);
        sk.enableAutoSizing = true; sk.fontSizeMin = 14; sk.fontSizeMax = 24; sk.lineSpacing = 14;
        PhoneText(sk, 50);
        return v;
    }

    void SetActive(View v, bool on)
    {
        if (v == null) return;
        v.on = on;                       // MoveBelt eases the size
        v.glow.gameObject.SetActive(on);
        if (on) v.cg.alpha = 1f;
    }

    void Say(string title, string body) { sayTitle.text = Strong(title); sayText.text = Strong(body); }

    // coloured words are the important ones: make them bold too
    static string Strong(string s) => (s ?? "").Replace("<color=", "<b><color=").Replace("</color>", "</color></b>");

    void Float(string text, Color c)
    {
        // on its own dark plate under the select zone, so it is readable over the belt and the cards
        var plate = Panel("Float", root, 0, BeltY - 200, 480, 76, modal);
        var g = plate.gameObject.AddComponent<CanvasGroup>(); g.blocksRaycasts = false;
        var t = T("Text", plate, text, 38, c, TextAlignmentOptions.Center, headFont);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 2), new Vector2(-14, -2));
        t.enableAutoSizing = true; t.fontSizeMin = 16; t.fontSizeMax = 26;
        StartCoroutine(PopIn(plate, 0.6f));
        StartCoroutine(FloatAway(plate, g));
    }

    IEnumerator FloatAway(RectTransform rt, CanvasGroup g)
    {
        for (float time = 0f; time < 1.1f; time += Time.deltaTime)
        {
            g.alpha = 1f - Mathf.Clamp01((time - 0.75f) / 0.35f);
            yield return null;
        }
        Destroy(rt.gameObject);
    }

    void Overlay(string heading, string body, string button, Sprite panelSprite, System.Action onClick)
    {
        if (overlay != null) Destroy(overlay);
        var o = R("Overlay", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        overlay = o.gameObject;
        o.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.72f);
        var card = Panel("Card", o, 0, 0, 1280, 720, panelSprite != null ? panelSprite : modal);
        StartCoroutine(PopIn(card));
        var h = T("Heading", card, heading, 46, Aqua, TextAlignmentOptions.Center, headFont);
        Box(h.rectTransform, 0, 285, 1100, 70);
        var t = T("Body", card, body, 36, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(t.rectTransform, 0, 22, 1160, 470);
        t.enableAutoSizing = true; t.fontSizeMin = 28; t.fontSizeMax = 46; t.lineSpacing = -8;
        var b = Btn(card, button, new Vector2(0, -268), new Vector2(460, 96), btnAqua, Ink);
        b.onClick.AddListener(() => { Play(clickClip); Destroy(overlay); overlay = null; onClick?.Invoke(); });
    }

#if UNITY_EDITOR
    // StoryQA plays the game with these: one correct step at a time (tutorial, cards, quiz)
    public int TestLoseStudent = -1;
    public int StudentsLost => lost.Count;
    public int StudentsStarted => student + 1;
    public bool OnQuiz => quizOpen;
    public bool InTutorial => tutorial != null;
    // which screen is showing now (one screenshot each); "" = nothing new to look at
    public string TestScreen
    {
        get
        {
            if (quizOpen) return "quiz";
            if (tutorial != null) return tipBox == null ? "" : tipBox.GetComponentsInChildren<TextMeshProUGUI>()[1].text.ToLower().Replace(" ", "_").Replace("?", "").Replace("!", "");
            if (overlay != null) return "card_" + overlay.GetComponentInChildren<TextMeshProUGUI>().text.ToLower().Replace(" ", "_").Replace("!", "").Replace("'", "");
            return playing && inZone != null ? "student_" + (student + 1) + "_" + Filled + "_filled" : "";
        }
    }
    public bool TestStep()
    {
        if (quizOpen)
        {
            var q = Questions[lastQuestion];
            foreach (var b in overlay.GetComponentsInChildren<Button>())
                if ((b.name == "Finish  >" || b.name.EndsWith(".  " + q.options[q.correct])) && b.interactable) { b.onClick.Invoke(); return true; }
            return false;
        }
        if (tutorial != null)
        {
            if (practiceWant >= 0) { Decide(practiceWant == 1); return true; }
            if (tipBox != null) foreach (var b in tipBox.GetComponentsInChildren<Button>()) if (b.name == "Next  >") { b.onClick.Invoke(); return true; }
            return false;
        }
        if (overlay != null) { overlay.GetComponentInChildren<Button>().onClick.Invoke(); return true; }
        if (!playing || inZone == null) return false;
        Decide(Fits(inZone.card) != TestLoseStudent.Equals(student));      // picks wrong on purpose for the student the test wants to lose
        return true;
    }
#endif

    Image Pic(string name, Transform parent, float x, float y, float size, Sprite sprite)
    {
        var i = R(name, parent, C, C, new Vector2(x, y), new Vector2(size, size)).gameObject.AddComponent<Image>();
        i.sprite = sprite; i.preserveAspect = true; i.raycastTarget = false;
        return i;
    }

    // ---------------- helpers ----------------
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
        var cb = b.colors; cb.highlightedColor = new Color(1, 1, 1, 0.92f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f); b.colors = cb;
        var t = T("Label", r, label, 32, fg, TextAlignmentOptions.Center, headFont);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(20, 6), new Vector2(-20, -6));
        t.enableAutoSizing = true; t.fontSizeMin = 13; t.fontSizeMax = 24; t.lineSpacing = 14;
        return b;
    }

    // faint circuit lines behind everything, like the mockup
    void CircuitBackdrop(RectTransform bg)
    {
        var tex = new Texture2D(64, 64) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var clear = new Color(0, 0, 0, 0); var line = new Color(0.35f, 0.45f, 0.75f, 0.16f); var dot = new Color(0.35f, 0.55f, 0.9f, 0.35f);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) tex.SetPixel(x, y, clear);
        for (int x = 4; x < 40; x++) tex.SetPixel(x, 12, line);
        for (int y = 12; y < 44; y++) tex.SetPixel(40, y, line);
        for (int x = 40; x < 60; x++) tex.SetPixel(x, 44, line);
        for (int y = 30; y < 60; y++) tex.SetPixel(14, y, line);
        foreach (var p in new[] { new Vector2Int(4, 12), new Vector2Int(60, 44), new Vector2Int(14, 60), new Vector2Int(14, 30) })
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) tex.SetPixel((p.x + dx + 64) % 64, (p.y + dy + 64) % 64, dot);
        tex.Apply();
        var ri = R("Circuit", bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>();
        ri.texture = tex; ri.uvRect = new Rect(0, 0, 1920f / 192f, 1080f / 192f); ri.raycastTarget = false;
    }

    static Texture2D StripeTexture()
    {
        var tex = new Texture2D(4, 64) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        Color a = Hex("#1B2440"), b = Hex("#222C4E"), edge = Hex("#2C3560");
        for (int y = 0; y < 64; y++) for (int x = 0; x < 4; x++) tex.SetPixel(x, y, y < 4 ? edge : y < 32 ? a : b);
        tex.Apply();
        return tex;
    }

    static RectTransform R(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        => OHPopup.Rect(name, parent, aMin, aMax, pos, size);

    static void Box(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = C; rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
    }

    TextMeshProUGUI T(string name, Transform parent, string s, float size, Color c, TextAlignmentOptions a, TMP_FontAsset f)
    {
        var t = OHPopup.Text(name, parent, Strong(s), size * (f == headFont ? 0.68f : 1.12f), c, a);   // the title font is much wider
        if (f != null) t.font = f;
        t.raycastTarget = false;
        return t;
    }

    void Play(AudioClip clip)
    {
        if (audioSource == null || clip == null) return;
        float v = clip == correctClip ? correctVolume : clip == wrongClip ? wrongVolume : clip == completeClip ? completeVolume : 1f;
        audioSource.PlayOneShot(clip, v);
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
}
