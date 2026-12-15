using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

// The end of the game. When the eyes have closed for good (SleepSceneFlow's On Fell Asleep), the rain fades out and
// the loading screen's colour blobs fade in. The credits (the same Credits.md as the main menu, with the Shift Studios
// and IADE logos in place of those names) roll up over them while the song on the CD keeps playing, and when they're
// gone the game ends.
public class EndCredits : MonoBehaviour
{
    [SerializeField] SleepSceneFlow sleepFlow;
    [SerializeField] AudioSource rain;
    [SerializeField] TextAsset creditsFile;
    [SerializeField] TMP_FontAsset font;
    [SerializeField] TMP_SpriteAsset logos;        // CreditsLogos: the sprites "ShiftStudiosLogo" and "IADELogo"
    [SerializeField] float shiftLogoSize = 220f;   // text size; a name is 86
    [SerializeField] float iadeLogoSize = 130f;
    [SerializeField] float rainFadeSeconds = 5f;
    [SerializeField] float waitBeforeCredits = 2f;
    [SerializeField] float distance = 0.4f;        // metres from the eyes (closer than the eyelids)
    [SerializeField] float lineHeight = 0.022f;    // metres: height of a name line
    [SerializeField] float width = 0.32f;          // metres
    [SerializeField] float speed = 0.045f;         // metres per second the credits move up
    [SerializeField] float waitAfterCredits = 3f;

    void Start()
    {
        sleepFlow.onFellAsleep.AddListener(Roll);
    }

    [ContextMenu("Roll Credits")]
    public void Roll()
    {
        StartCoroutine(Credits());
    }

    IEnumerator Credits()
    {
        StartCoroutine(FadeOutRain());
        LoadingIntro.ShowBlobsOnly(rainFadeSeconds);
        yield return new WaitForSeconds(waitBeforeCredits);

        TextMeshPro text = MakeText();
        float textHeight = text.preferredHeight * text.transform.localScale.y;
        float viewHalf = distance * Mathf.Tan(Camera.main.fieldOfView * 0.5f * Mathf.Deg2Rad);

        // From just below the view until it has all gone out at the top. The text's pivot is its top edge.
        float y = -viewHalf;
        while (y < viewHalf + textHeight)
        {
            y += speed * Time.deltaTime;
            text.transform.localPosition = new Vector3(0f, y, distance);
            yield return null;
        }

        yield return new WaitForSeconds(waitAfterCredits);
        EndGame();
    }

    // White text that's a child of the camera, so it stays in front of the eyes.
    TextMeshPro MakeText()
    {
        GameObject go = new GameObject("End Credits Text");
        go.transform.SetParent(Camera.main.transform, false);
        TextMeshPro text = go.AddComponent<TextMeshPro>();
        text.font = font;
        text.fontSize = 70f;
        text.alignment = TextAlignmentOptions.Top;
        text.color = new Color(0.93f, 0.91f, 0.86f);

        // Scale it so a name line (size 86 in the credits text) is lineHeight metres tall.
        float nameLine = text.GetPreferredValues("<size=86>Name</size>").y;
        float scale = lineHeight / nameLine;
        go.transform.localScale = Vector3.one * scale;
        text.rectTransform.pivot = new Vector2(0.5f, 1f);
        text.rectTransform.sizeDelta = new Vector2(width / scale, 0f);
        text.spriteAsset = logos;
        text.text = GooMenu.FormatCredits(creditsFile.text)
            .Replace("<size=86>Shift Studios</size>", Logo("ShiftStudiosLogo", shiftLogoSize))
            .Replace("<size=86>IADE</size>", Logo("IADELogo", iadeLogoSize));
        text.rectTransform.sizeDelta = new Vector2(width / scale, text.preferredHeight);

        // Drawn after the eyelids and the blobs (which are drawn over everything), and over anything close to the head.
        // The logos' material (CreditsLogo shader) does the same, one step later.
        text.sortingOrder = 32002;   // after the blobs (32000), see LoadingIntro.DrawOnTop
        text.fontMaterial.renderQueue = 4001;
        text.fontMaterial.SetFloat("unity_GUIZTestMode", (float)CompareFunction.Always);
        return text;
    }

    // A logo from the sprite asset as big as text of this size. The spaces around it (that don't break the line) are
    // there so the line itself gets that tall, and the logo doesn't overlap the lines around it.
    string Logo(string sprite, float size)
    {
        return "<size=" + size + ">\u00A0<sprite name=\"" + sprite + "\">\u00A0</size>";
    }

    IEnumerator FadeOutRain()
    {
        float startVolume = rain.volume;
        for (float t = 0f; t < rainFadeSeconds; t += Time.deltaTime)
        {
            rain.volume = startVolume * (1f - t / rainFadeSeconds);
            yield return null;
        }
        rain.Stop();
    }

    void EndGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;   // in the editor: stop Play mode
#else
        Application.Quit();
#endif
    }
}
