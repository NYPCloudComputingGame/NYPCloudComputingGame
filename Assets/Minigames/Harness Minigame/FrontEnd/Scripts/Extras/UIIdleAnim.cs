using UnityEngine;
using UnityEngine.UI;

// plays a short idle loop on a ui image such as ashley portrait in the harness game
// Tools > Open House > Decorate Harness screens.
public class UIIdleAnim : MonoBehaviour
{
    public Image target;
    public Sprite[] frames;
    public float framesPerSecond = 4f;

    void Update()
    {
        if (target == null || frames == null || frames.Length == 0) return;
        var f = frames[Mathf.FloorToInt(Time.unscaledTime * framesPerSecond) % frames.Length];
        if (f != null && target.sprite != f) target.sprite = f;
    }
}
