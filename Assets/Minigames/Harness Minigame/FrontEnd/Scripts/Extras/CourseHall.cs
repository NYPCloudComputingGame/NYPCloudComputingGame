using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Tilemaps;

// The Hall of Fame as one simple gallery: the 4 School of IT diplomas along the back wall. Each display has
//   - the course poster            (E: about the course)
//   - a MODULES screen             (E: its specialisation modules, OHContent.Courses[].modules)
//   - its student and a carpet in the course colour.
// The old side rooms are walled up. Everything is moved when the map loads, so the scene file isn't changed
// (delete the CourseHall.Build() call in CourseBoards to get the old rooms back).
public static class CourseHall
{
    // index in OHContent.Courses, left to right: Computing, Applied AI, Cybersecurity, FinTech
    public static readonly int[] Order = { 2, 0, 3, 1 };
    static readonly float[] CentreX = { 3.5f, 9.5f, 16.5f, 22.5f };       // middle of each display, in hall cells
    // name under each display (the full name is on the cards); same order as Order
    static readonly string[] Names = { "Computing", "Applied AI & Analytics", "Cybersecurity & Forensics", "Business & FinTech" };
    static readonly Vector2 Arrive = new Vector2(13f, 9.3f);        // right in front of the displays
    static readonly Dictionary<int, Billboard> modules = new Dictionary<int, Billboard>();

    public static Billboard ModulesBoard(int course) => modules.TryGetValue(course, out var b) ? b : null;

    public static void Build()
    {
        modules.Clear();
        var L = Object.FindFirstObjectByType<TrophyHallLayout>();
        if (L == null) return;
        Transform gen = null;
        var posters = new List<Billboard>();
        foreach (var b in Object.FindObjectsByType<Billboard>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (b.name.StartsWith("Hall Poster")) { posters.Add(b); gen = b.transform.parent; }
        if (gen == null) return;

        CloseSideRooms(L, gen);

        while (posters.Count < Order.Length) posters.Add(Object.Instantiate(posters[0], gen));
        for (int i = 0; i < Order.Length; i++)
        {
            int course = Order[i];
            var c = OHContent.Courses[course];
            string code = c.code.ToLower();
            float x = CentreX[i];

            var screen = Object.Instantiate(posters[i], gen);
            var about = posters[i];
            CourseBoards.Fill(about, course, "poster_" + code);
            about.name = "Hall Poster - " + c.name;
            Hang(about, L, x - 1.5f);
            about.GetComponent<Interactable>().SetPrompt("About this course");

            CourseBoards.Fill(screen, course, "modules_" + code);
            screen.name = "Hall Modules - " + c.name;
            screen.companyName = c.name + ": modules";
            screen.description = c.modulesIntro;
            screen.details = c.modules + "<color=#AEB8DA>Modules can change from year to year. See nyp.edu.sg for the latest list, or ask our student helpers!</color>";
            screen.GetComponent<Interactable>().SetPrompt("See the modules");
            Hang(screen, L, x + 1.5f);
            modules[course] = screen;

            var sign = gen.Find("Sign - " + c.code);
            if (sign != null)
            {
                sign.position = L.World(new Vector2(x, L.hall.yMax - 0.6f));       // just under the two boards
                var label = sign.GetComponent<TMP_Text>();
                if (label != null) label.text = Names[i];
                var back = sign.Find("Backdrop");
                if (back != null)
                {
                    back.localScale = new Vector3(0.22f * Names[i].Length + 0.3f, back.localScale.y, 1);
                    back.GetComponent<SpriteRenderer>().color = new Color32(20, 27, 46, 235);
                }
            }

            var student = gen.Find("Booth - " + c.name);
            if (student != null)
            {
                student.position = L.World(new Vector2(x, L.hall.yMax - 2.6f));
                var talk = student.GetComponent<DialogueTrigger>();
                var lines = talk != null ? talk.GetLines() : null;
                if (lines != null && lines.Count > 0)
                    lines[lines.Count - 1].sentence = "See the MODULES screen behind me? Press E there to find out what you could specialise in.";
            }
            Carpet(L, c.code, course, Mathf.FloorToInt(x) - 2);
        }

        // the rest of the room: Hall of Fame board and palms along the front wall, Bez between the trophies
        Move(gen, "Hall of Fame Board", L, 6f, 0f);
        Move(gen, "Palm L", L, 1f, 0f);
        Move(gen, "Palm R", L, 25f, 0f);
        Move(gen, "Hall of Fame Banner", L, 13f, L.hall.yMax + 4f);
        Move(gen, "Teleport Point - Winner Room", L, Arrive.x, Arrive.y);
        var globe = gen.Find("World Map"); if (globe != null) globe.gameObject.SetActive(false);

        var fame = gen.Find("Hall of Fame Board");
        var ip = fame != null ? fame.GetComponent<InfoPoint>() : null;
        if (ip != null) ip.customText = ip.customText.Replace("Walk through the doorways to see which School of IT diploma lets you do this for real.",
            "Look at the four course displays to see which School of IT diploma lets you do this for real.");

        var host = gen.Find("NPC - Winner Host");
        if (host != null)
        {
            var area = host.GetComponent<MapArea>();
            var land = area != null ? area.spawnPoint : null;
            host.position = L.World(new Vector2(13f, 6.3f));
            if (land != null) land.position = L.World(Arrive);
            var talk = host.GetComponent<DialogueTrigger>();
            if (talk != null)
                foreach (var line in talk.GetLines())
                    if (line.sentence != null && line.sentence.StartsWith("Each doorway"))
                        line.sentence = "The four displays along the wall are the diplomas at NYP's School of Information Technology. Check the MODULES screens to see what you could specialise in!";
        }
    }

    // ------------------------------------------------------------------ the room
    // wall up every doorway and side room, and hide whatever stood in them
    static void CloseSideRooms(TrophyHallLayout L, Transform gen)
    {
        var hall = L.hall;
        var region = new RectInt(hall.x - 14, hall.y - 12, hall.width + 28, hall.height + 26);
        bool Outside(Vector2 cell) => cell.x > region.xMin && cell.x < region.xMax && cell.y > region.yMin && cell.y < region.yMax
            && !(cell.x >= hall.xMin && cell.x <= hall.xMax && cell.y >= hall.yMin && cell.y <= hall.yMax);

        foreach (Transform t in gen)
        {
            if (!Outside(L.transform.InverseTransformPoint(t.position))) continue;
            if (t.name == "NPC - Winner Host" || t.name.StartsWith("Hall of Fame") || t.name.StartsWith("Teleport Point")) continue;
            bool main = false;
            foreach (int i in Order) main |= t.name == "Sign - " + OHContent.Courses[i].code || t.name == "Booth - " + OHContent.Courses[i].name;
            if (!main) t.gameObject.SetActive(false);
        }
        foreach (var c in OHContent.Courses)                    // door signs of the other courses hang inside the hall
        {
            var s = gen.Find("Sign - " + c.code);
            if (s != null && System.Array.IndexOf(Order, System.Array.IndexOf(OHContent.Courses, c)) < 0) s.gameObject.SetActive(false);
        }

        var wallsT = L.transform.Find("walls");
        var walls = wallsT != null ? wallsT.GetComponent<Tilemap>() : null;
        if (walls != null)
        {
            // copied from a piece of back wall that has no doorway, and from the solid wall in the corner
            int plainX = hall.x + 8;
            var solid = walls.GetTile(new Vector3Int(hall.x - 13, hall.y - 11, 0));
            if (solid != null && walls.GetTile(new Vector3Int(plainX, hall.yMax, 0)) != null)
                foreach (var p in region.allPositionsWithin)
                {
                    if (hall.Contains(p)) continue;
                    bool face = p.x >= hall.xMin && p.x < hall.xMax && p.y >= hall.yMax && p.y < hall.yMax + 3;
                    walls.SetTile((Vector3Int)p, face ? walls.GetTile(new Vector3Int(plainX, p.y, 0)) : solid);
                }
        }
    }

    static void Carpet(TrophyHallLayout L, string code, int course, int x0)
    {
        var t = L.transform.Find("carpet " + code);
        var map = t != null ? t.GetComponent<Tilemap>() : null;
        if (map == null || course >= L.courseRooms.Length) return;
        var tile = map.GetTile(new Vector3Int(L.courseRooms[course].x, L.courseRooms[course].y, 0));
        if (tile == null) return;
        for (int x = x0; x < x0 + 5; x++)
            for (int y = L.hall.yMax - 3; y < L.hall.yMax; y++) map.SetTile(new Vector3Int(x, y, 0), tile);
    }

    // the board hangs on the back wall; you stand on the carpet under it
    static void Hang(Billboard b, TrophyHallLayout L, float x)
    {
        b.gameObject.SetActive(true);
        b.transform.position = L.World(new Vector2(x, L.hall.yMax - 1f));
        foreach (Transform t in b.transform) t.gameObject.SetActive(t.name == "Poster");
        var p = b.transform.Find("Poster");
        if (p != null) { p.localPosition = new Vector3(0, 1.85f, 0); p.localScale = new Vector3(1.05f, 1.05f, 1); }
        var area = b.GetComponent<CircleCollider2D>();
        if (area != null) area.radius = 1.6f;
    }

    static void Move(Transform gen, string name, TrophyHallLayout L, float x, float y)
    {
        var t = gen.Find(name);
        if (t != null) t.position = L.World(new Vector2(x, y));
    }
}
