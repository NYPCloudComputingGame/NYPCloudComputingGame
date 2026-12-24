using TMPro;
using UnityEngine;
using UnityEngine.UI;

// "Please rotate your phone": covers the game while a PHONE is held upright (the game is landscape).
// Only on phones and tablets (BuildFlavor.PhoneControls), so a narrow desktop window never shows it.
public class RotatePhoneHint : MonoBehaviour
{
    GameObject cover;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (!BuildFlavor.PhoneControls) return;
        var go = new GameObject("[RotatePhoneHint]");
        DontDestroyOnLoad(go);
        go.AddComponent<RotatePhoneHint>();
    }

    void Update()
    {
        bool upright = Screen.height > Screen.width;
        if (upright && cover == null) Build();
        if (cover != null && cover.activeSelf != upright) cover.SetActive(upright);
    }

    void Build()
    {
        cover = new GameObject("Cover", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        cover.transform.SetParent(transform, false);
        var canvas = cover.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;
        var scaler = cover.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(720, 1280);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var back = OHPopup.Rect("Back", cover.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        back.gameObject.AddComponent<Image>().color = new Color32(20, 27, 46, 255);      // also stops taps reaching the game
        var mid = new Vector2(0.5f, 0.5f);
        var phone = OHPopup.Rect("Phone", back, mid, mid, new Vector2(0, 120), new Vector2(300, 170));
        phone.gameObject.AddComponent<Image>().color = new Color32(245, 192, 74, 255);
        var screen = OHPopup.Rect("Screen", phone, mid, mid, Vector2.zero, new Vector2(236, 138));
        screen.gameObject.AddComponent<Image>().color = new Color32(44, 53, 96, 255);
        var t = OHPopup.Text("Text", back, "Please rotate your phone", 58, new Color32(251, 246, 233, 255), TextAlignmentOptions.Center);
        OHPopup.Place(t.rectTransform, mid, mid, new Vector2(-340, -110), new Vector2(340, 0));
        t.fontStyle = FontStyles.Bold;
        var s = OHPopup.Text("Sub", back, "The game is played sideways.", 40, new Color32(174, 184, 218, 255), TextAlignmentOptions.Center);
        OHPopup.Place(s.rectTransform, mid, mid, new Vector2(-340, -190), new Vector2(340, -110));
    }
}
