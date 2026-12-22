using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// shared bottom left exit button shown inside minigame scenes
public class BackToMapButton : MonoBehaviour
{
    public GameObject button;
    [Tooltip("Scenes that already have their own way back (or where the button would cover something)")]
    public string[] hideInScenes = { "Harness_Minigame" };

    void OnEnable() { SceneManager.sceneLoaded += OnLoaded; Refresh(); }
    void OnDisable() { SceneManager.sceneLoaded -= OnLoaded; }
    void OnLoaded(Scene s, LoadSceneMode m) => Refresh();

    void Refresh()
    {
        var nav = QuestNavigator.Instance;
        var scene = SceneManager.GetActiveScene().name;
        bool fromMenu = QuestNavigator.LaunchedFromMainMenu;
        bool inMinigame = nav != null && scene != nav.mapSceneName;
        bool hidden = !fromMenu && System.Array.IndexOf(hideInScenes, scene) >= 0;
        if (button != null)
        {
            button.SetActive(inMinigame && !hidden);
            var lbl = button.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null) lbl.text = fromMenu ? "< BACK TO MENU" : "< BACK TO MAP";
        }
    }

    // ask the player to confirm before leaving any minigame
    public void Click()
    {
        if (OHPopup.IsOpen) return;
        bool fromMenu = QuestNavigator.LaunchedFromMainMenu;
        string body = fromMenu
            ? "Leave this minigame and head back to the main menu?"
            : "Leave this minigame and head back to the map?\n\nAny unfinished progress in here won't be saved.";
        OHPopup.Ask(
            "ARE YOU SURE?",
            body,
            "Yes, go back",
            "Stay",
            () => QuestNavigator.ExitToMap(),
            null);
    }
}
