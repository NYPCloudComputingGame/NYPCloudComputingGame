using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// The boards on the map show NYP's specialised IT courses (school feedback, Dec 2026).
// Wei Li's map still has the four company boards; when the map loads this script
//   - turns AWS, Azure and Alibaba Cloud into course boards (own poster, own text from OHContent.Courses),
//   - keeps Google Cloud, on one page,
//   - hangs the lobby boards close together right next to where players start, Diploma in Computing first.
// The scene file isn't changed, so the map can still be edited freely.
public static class CourseBoards
{
    // board in the scene -> index in OHContent.Courses, and its poster (Resources/PixelHUD)
    static readonly Dictionary<string, (int course, string poster)> Swap = new Dictionary<string, (int, string)>
    {
        { "Amazon Web Services (AWS)", (2, "poster_c85") },     // Computing
        { "Alibaba Cloud", (0, "poster_c43") },                 // Applied AI & Analytics
        { "Microsoft Azure", (3, "poster_c54") },               // Cybersecurity & Digital Forensics
    };
    const int FinTech = 1;

    // lobby: distance between two boards along the wall, going right from the first one (the old AWS board)
    const float Gap = 6f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        LobbyBoards();
        CourseHall.Build();      // the Hall of Fame's course displays
    }

    static void LobbyBoards()
    {
        Billboard computing = null, ai = null, cyber = null, google = null;
        foreach (var b in Object.FindObjectsByType<Billboard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string was = b.companyName;
            bool lobby = b.name.StartsWith("Billboard - ");
            if (Swap.TryGetValue(was, out var to))
            {
                Fill(b, to.course, to.poster);
                if (lobby) { if (to.course == 2) computing = b; else if (to.course == 0) ai = b; else cyber = b; }
            }
            else if (was == "Google Cloud")
            {
                foreach (var c in OHContent.Companies) if (c.name == was) { b.description = c.blurb; b.details = c.details; }
                b.lockSeconds = 0f;
                if (lobby) google = b;
            }
        }
        if (computing == null) return;

        // the 4th diploma has no old board to take over, so it gets a copy
        var fin = Object.Instantiate(computing, computing.transform.parent);
        Fill(fin, FinTech, "poster_c35");

        var start = computing.transform.position;
        int i = 0;
        foreach (var b in new[] { computing, ai, cyber, fin, google })
            if (b != null) b.transform.position = start + Vector3.right * Gap * i++;
    }

    public static void Fill(Billboard b, int course, string poster)
    {
        var c = OHContent.Courses[course];
        b.companyName = "Diploma in " + c.name + " (" + c.code + ")";
        b.description = c.blurb;
        b.details = c.more + "<color=#AEB8DA>Find out more at nyp.edu.sg or ask our student helpers!</color>";
        b.color = c.color; b.logo = null; b.lockSeconds = 0f;
        b.name = (b.name.StartsWith("Hall") ? "Hall Poster - " : "Billboard - ") + c.name;
        var art = Resources.Load<Sprite>("PixelHUD/" + poster);
        var sr = b.GetComponent<SpriteRenderer>();                       // lobby: the poster is on the board itself
        if (sr == null) { var p = b.transform.Find("Poster"); if (p != null) sr = p.GetComponent<SpriteRenderer>(); }
        if (sr != null && art != null) sr.sprite = art;
        var it = b.GetComponent<Interactable>();
        if (it != null) it.SetPrompt("Read: Diploma in " + c.name);
    }
}
