using System;
using System.Collections.Generic;

// Scripted Mr. Tan, used when the AI backend can't answer (allowance used up, no internet, server closed).
// Scores a reply with keywords, following the same rules as backend/src/system-prompt.txt, so the quest can
// still be finished in a few good answers. Plain C# with no scene references, so it is easy to test.
public static class LLM_Minigame_OfflineGuard
{
    static readonly string[] ClueWords = { "server pass", "pass note", "ray's note", "crash log", "printout", "err_traffic_storm", "spike chart", "traffic chart" };
    static readonly string[] StoryWords = { "ray", "byte", "traffic storm", "reboot", "restart", "crash", "crashed", "server", "servers", "cloud", "overload", "overloaded" };
    static readonly string[] RudeWords = { "stupid", "idiot", "shut up", "dumb", "hate you", "move aside", "get lost" };

    static readonly string[] ClueLines =
    {
        "Hm, that is real proof. So the storm did hit BYTE - what will you do once you are inside?",
        "That matches what I saw on the monitors. Tell me how you plan to help Ray.",
    };
    static readonly string[] StoryLines =
    {
        "Ray did run past me looking worried. What exactly happened to BYTE?",
        "So the Traffic Storm is behind this. And what will you do inside my server room?",
        "That adds up so far. Do you have any proof, or something Ray told you?",
    };
    static readonly string[] VagueLines =
    {
        "Polite, but that tells me little. Who sent you, and what broke?",
        "Many visitors say that. Tell me about BYTE and what the storm did.",
    };
    const string RepeatLine = "You told me that already. Give me something new - who sent you, or what happened to BYTE?";
    const string RudeLine = "Watch your tone, please. Tell me properly why you need to go in.";
    const string UnlockLine = "Alright, go help Ray reboot BYTE. Do not touch anything else.";

    // earlier: what the player already said this game (not including this reply)
    public static LLM_Minigame_ResponseData Reply(string playerText, float currentTrust, IList<string> earlier)
    {
        string text = Normalise(playerText);
        int turn = earlier != null ? earlier.Count : 0;
        bool repeated = false;
        for (int i = 0; i < turn; i++) if (Normalise(earlier[i]) == text) repeated = true;

        var r = new LLM_Minigame_ResponseData { emotionKey = "Thinking", reasonTag = "", isDeadEnd = false, deadEndReason = "" };
        int story = Count(text, StoryWords);
        if (Count(text, RudeWords) > 0) { r.trustChange = -8f; r.emotionKey = "Suspicious"; r.guardDialogue = RudeLine; }
        else if (repeated) { r.trustChange = 0f; r.guardDialogue = RepeatLine; }
        else if (Count(text, ClueWords) > 0)
        { r.trustChange = 45f; r.emotionKey = "Convinced"; r.reasonTag = "CAMPUS CLUE PROOF"; r.guardDialogue = ClueLines[turn % ClueLines.Length]; }
        else if (story > 0)
        { r.trustChange = story > 1 ? 35f : 25f; r.reasonTag = "HELP RAY REBOOT BYTE"; r.guardDialogue = StoryLines[turn % StoryLines.Length]; }
        else { r.trustChange = 10f; r.guardDialogue = VagueLines[turn % VagueLines.Length]; }

        // nearly there: open the door now, so the line always matches the meter
        if (r.trustChange > 0f && currentTrust + r.trustChange * 1.2f >= 95f)
        { r.trustChange = Math.Max(r.trustChange, 100f - currentTrust); r.emotionKey = "Convinced"; r.guardDialogue = UnlockLine; }
        return r;
    }

    // one honest quick reply plus two weaker ones; changes every turn so a tap is never a repeat
    public static LLM_Minigame_PresetOption[] Presets(int turn)
    {
        string[,] honest =
        {
            { "Help BYTE", "Ray the Server Admin sent me. BYTE crashed in the Traffic Storm and needs a reboot." },
            { "What Broke", "Too many Open House visitors overloaded the cloud servers, so BYTE crashed." },
            { "My Plan", "I will only press reboot on BYTE's rack, then come straight back out to Ray." },
            { "Ask Ray", "Ray got locked out while fixing BYTE. You can ask him, he is waiting outside the server room." },
        };
        string[,] weak =
        {
            { "Tour Guide", "Our tour guide said we could ask you for a quick look inside!" },
            { "Quick Visit", "I will be very fast, I promise." },
            { "Looks Cool", "The glowing lights just look really cool and I wanted to see them." },
            { "Please Sir", "Please, Sir, I really want to help today." },
        };
        int h = turn % 4, a = turn % 4, b = (turn + 2) % 4;
        var o = new[] { Option(honest, h), Option(weak, a), Option(weak, b) };
        // the honest answer is not always the first button
        int at = turn % 3; var t = o[0]; o[0] = o[at]; o[at] = t;
        return o;
    }

    static LLM_Minigame_PresetOption Option(string[,] from, int i) =>
        new LLM_Minigame_PresetOption { summaryText = from[i, 0], fullDialogue = from[i, 1] };

    static string Normalise(string s) => (s ?? "").Trim().ToLowerInvariant().Replace('\u2019', '\'');

    // whole words only, so "array" is not "ray"
    static int Count(string text, string[] words)
    {
        int n = 0;
        foreach (var w in words)
            for (int i = text.IndexOf(w, StringComparison.Ordinal); i >= 0; i = text.IndexOf(w, i + 1, StringComparison.Ordinal))
            {
                bool left = i == 0 || !char.IsLetterOrDigit(text[i - 1]);
                int end = i + w.Length;
                bool right = end == text.Length || !char.IsLetterOrDigit(text[end]);
                if (left && right) { n++; break; }
            }
        return n;
    }
}
