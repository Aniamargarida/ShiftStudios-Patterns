using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// The goopy main menu under the Patterns logo. The logo video plays first; once its letters have come together the
/// options grow in, stacked under each other, joined by goo like the logo animation.
///  - Each row hangs from the one above by two goo bridges, at its start and its end; the top one hangs from a ball
///    by one bridge. Bridges stay attached at both ends, so when a row moves they stretch (and snap when pulled too far).
///  - Hovering an option swings it once to the right; it stays there while hovered and swings back after.
///  - Selecting an option inverts its colours (cream pill, teal text, underline) and keeps it swung out, then fires
///    its event and/or opens another page.
///  - Pages: the current rows fly away to the left, then the new ones fly in from the left. "Back" options return to
///    the page before. Besides options, a page can show the credits (from a Markdown file), a text card, the volume
///    sliders, or the controls (a text card plus the two VR hands showing grab and drop).
/// The goo is drawn by the ShiftStudio/GooMenu shader on the "Goo" quad; texts and clickable areas are made at start
/// on the world-space canvas, copied from the template text and click area. Positions are in this object's local units.
/// </summary>
public class GooMenu : MonoBehaviour
{
    public enum PageContent { None, Credits, Text, Audio, Controls }

    [System.Serializable]
    public class Option
    {
        public string label = "Option";
        [Tooltip("Name of the page this option opens (empty = none).")]
        public string opensPage = "";
        [Tooltip("Goes back to the page before.")]
        public bool goesBack;
        public UnityEvent onSelected = new UnityEvent();
        [System.NonSerialized] public TMP_Text text;
        [System.NonSerialized] public RectTransform hitArea;
        [System.NonSerialized] public float textWidth, shift, shiftVelocity;
        [System.NonSerialized] public bool hovered;
    }

    [System.Serializable]
    public class Page
    {
        public string name = "Main";
        [Tooltip("What the page shows above its options.")]
        public PageContent content;
        [Tooltip("For Text and Controls pages. \"## Heading\" lines become small headings; empty lines add space.")]
        [TextArea(3, 12)] public string text;
        public Option[] options;
    }

    enum RowKind { Pill, Card, Slider }

    // One row of a page: an option's pill, a card (credits, text) or a volume slider.
    class Row
    {
        public RowKind kind;
        public Option option;
        public int slider = -1;           // 0 = master, then the AudioChannels
        public bool credits;
        public float appear, appearVelocity, fly;
        public float restX, hw, hh, cy, corner;
        public Vector4 shape;             // drawn this frame: centre and half size
        public TMP_Text text;             // card text or slider label
        public RectTransform hitArea;     // sliders
        public bool hovered;
        public PointerEventData dragger;
        public float knob, knobVelocity;
    }

    enum State { In, Out }

    [Header("Pages")]
    [SerializeField] Page[] pages;
    [Tooltip("Text that the option texts are copied from (hidden itself).")]
    [SerializeField] TMP_Text textTemplate;
    [Tooltip("Invisible click area that the options' click areas are copied from (hidden itself).")]
    [SerializeField] RectTransform hitAreaTemplate;
    [Tooltip("Markdown file with the credits (## sections, \"- Role: Name\" lines).")]
    [SerializeField] TextAsset creditsFile;
    [Tooltip("The window this menu sits in: whatever flies out of it is cut off at its frame.")]
    [SerializeField] MenuWindow window;

    [Header("Parts")]
    [Tooltip("Quad with the ShiftStudio/GooMenu material that draws the goo.")]
    [SerializeField] MeshRenderer goo;
    [Tooltip("Plays first; the menu comes in once it reaches Menu Appears At.")]
    [SerializeField] VideoPlayer logoVideo;
    [Tooltip("The logo's screen, faded out when the menu hides.")]
    [SerializeField] MeshRenderer logo;
    [Tooltip("Seconds into the logo video when the menu starts growing in (the letters have come together by then).")]
    [SerializeField] float menuAppearsAt = 4f;

    [Header("Colours (from the logo video)")]
    [SerializeField] Color teal = new Color(0.157f, 0.627f, 0.596f);    // #28A098
    [SerializeField] Color cream = new Color(0.988f, 0.918f, 0.8f);     // #FCEACC

    [Header("Layout (local units)")]
    [Tooltip("Left edge of the rows (lined up with the logo's first letter).")]
    [SerializeField] float left = -1.5f;
    [Tooltip("Height of the middle of the top option.")]
    [SerializeField] float top = 0.05f;
    [SerializeField] float pillHeight = 0.24f;
    [Tooltip("Distance between option rows (a hair more than the pill height leaves a thin line between them).")]
    [SerializeField] float rowSpacing = 0.262f;
    [Tooltip("Room between the text and the left end of its pill (and at least that much on the right).")]
    [SerializeField] float padding = 0.17f;
    [Tooltip("Shortest pill, so short words still get a decent pill.")]
    [SerializeField] float minWidth = 0.9f;
    [Tooltip("How far an option swings to the right when hovered or selected.")]
    [SerializeField] float swing = 0.21f;
    [Tooltip("The ball the top row hangs from, relative to the top row's left end.")]
    [SerializeField] Vector2 ballOffset = new Vector2(0.1f, 0.24f);
    [SerializeField] float ballRadius = 0.1f;
    [Tooltip("Thickness of the goo bridges (they get thinner when stretched, and snap when stretched too far).")]
    [SerializeField] float bridgeRadius = 0.04f;
    [Tooltip("How far in from a row's ends its bridges attach.")]
    [SerializeField] float bridgeInset = 0.07f;
    [Tooltip("How goopy the necks are where bridges and the ball join a row.")]
    [SerializeField, Range(0.01f, 0.3f)] float gooeyness = 0.04f;
    [Tooltip("How much rows melt into each other directly (keep it below the gap between rows, so a thin line stays).")]
    [SerializeField, Range(0.0005f, 0.05f)] float pillGooeyness = 0.006f;

    [Header("Cards (local units)")]
    [SerializeField] float cardWidth = 2.7f;
    [Tooltip("Height of the credits card (its text rolls inside it).")]
    [SerializeField] float creditsHeight = 1.75f;
    [SerializeField] float cardCorner = 0.16f;
    [SerializeField] float cardPadding = 0.14f;
    [Tooltip("Font size of text cards (canvas units; the options are 110).")]
    [SerializeField] float cardFontSize = 84f;
    [Tooltip("How fast the credits roll up (local units per second).")]
    [SerializeField] float creditsSpeed = 0.13f;
    [Tooltip("Seconds before the credits start rolling.")]
    [SerializeField] float creditsWait = 1.5f;

    [Header("Volume sliders (local units)")]
    [SerializeField] float sliderHeight = 0.4f;
    [SerializeField] float trackRadius = 0.022f;
    [SerializeField] float knobRadius = 0.055f;
    [SerializeField] float sliderFontSize = 96f;

    [Header("Controls page")]
    [Tooltip("The blue VR hands (the Animated Hands models), shown grabbing and letting go.")]
    [SerializeField] GameObject leftHandModel;
    [SerializeField] GameObject rightHandModel;
    [Tooltip("Middle of the two hands, in local units (right of the menu).")]
    [SerializeField] Vector2 handsCentre = new Vector2(2.85f, -0.45f);
    [SerializeField] float handsApart = 1.35f;
    [Tooltip("Size of a hand (its longest side, wrist to fingertips), in local units.")]
    [SerializeField] float handSize = 1.5f;
    [Tooltip("Turns the hand models so the player sees the backs of their hands, fingers up.")]
    [SerializeField] Vector3 leftHandRotation = new Vector3(-90f, 0f, 0f);
    [SerializeField] Vector3 rightHandRotation = new Vector3(-90f, 0f, 0f);
    [Tooltip("Seconds for one grab-and-drop.")]
    [SerializeField] float gripCycle = 3f;
    [SerializeField] string grabCaption = "Squeeze the grip to grab";
    [SerializeField] string dropCaption = "Let go to drop";

    [Header("Motion")]
    [Tooltip("How fast an option swings (higher is snappier).")]
    [SerializeField] float swingSpeed = 11f;
    [Tooltip("Below 1 the swing overshoots a little, like goo.")]
    [SerializeField, Range(0.2f, 1f)] float swingDamping = 0.45f;
    [Tooltip("Seconds between options growing in, the first time.")]
    [SerializeField] float appearStagger = 0.2f;
    [Tooltip("How far rows fly to the left when changing page, how long one row takes, and the time between rows.")]
    [SerializeField] float flyDistance = 2.4f;
    [SerializeField] float flyTime = 0.55f;
    [SerializeField] float flyStagger = 0.07f;

    [Header("Selecting")]
    [Tooltip("Seconds between picking an option and what it does, so the change is seen.")]
    [SerializeField] float selectDelay = 0.5f;

    const int MaxBoxes = 10, MaxBalls = 4, MaxBridges = 16, MaxInks = 16;
    // Master, then one per AudioChannel in its order.
    static readonly string[] SliderNames = { "Master volume", "Music", "Voice lines", "Ambient sounds", "Sound effects" };

    readonly Vector4[] boxes = new Vector4[MaxBoxes];
    readonly Vector4[] boxInfo = new Vector4[MaxBoxes];
    readonly Vector4[] balls = new Vector4[MaxBalls];
    readonly Vector4[] bridges = new Vector4[MaxBridges];
    readonly Vector4[] bridgeInfo = new Vector4[MaxBridges];
    readonly Vector4[] inks = new Vector4[MaxInks];
    readonly Vector4[] inkInfo = new Vector4[MaxInks];
    int boxCount, bridgeCount, inkCount;
    List<Row>[] pageRows;
    readonly Stack<int> history = new Stack<int>();
    MaterialPropertyBlock block, logoBlock;
    float canvasScale = 1000f;   // canvas units per local unit
    Transform canvas;
    RectTransform clip, creditsViewport, creditsContent;
    TMP_Text creditsText, caption;
    Vector2 clipCentre, clipHalf = new Vector2(100f, 100f);

    Transform[] hands;
    Animator[] handAnimators;
    Vector3[] handScales, handCentres;
    float handsTime;

    int page, nextPage = -1, selected = -1;
    State state = State.In;
    bool flyIn;            // the first page grows in where it is; later pages fly in
    float clock;           // seconds since the current page started coming in or going out
    float menuTime = -1f;  // seconds since the menu started appearing (-1 = not yet)
    float startedAt, creditsTime;
    float ballAppear, ballVelocity;
    bool hiding;
    float fade = 1f;
    float fireAt = -1f;    // when the selected option does its thing (real time; -1 = nothing pending)

    /// <summary>True once the menu has finished hiding.</summary>
    public bool IsHidden => hiding && fade <= 0f;

    void Start()
    {
        block = new MaterialPropertyBlock();
        logoBlock = new MaterialPropertyBlock();
        if (textTemplate != null) canvas = textTemplate.canvas.transform;
        if (canvas != null) canvasScale = 1f / Mathf.Max(1e-6f, canvas.localScale.x);
        if (window != null)
        {
            clipCentre = window.OpeningCentre;
            clipHalf = window.OpeningHalfSize + Vector2.one * window.Border * 0.5f;
        }
        // The goo can be drawn anywhere inside the window.
        if (goo != null && window != null)
        {
            goo.transform.localPosition = new Vector3(clipCentre.x, clipCentre.y, goo.transform.localPosition.z);
            goo.transform.localScale = new Vector3(clipHalf.x * 2f, clipHalf.y * 2f, 1f);
        }
        MakeClip();

        pageRows = new List<Row>[pages.Length];
        for (int p = 0; p < pages.Length; p++)
        {
            var page = pages[p];
            var list = new List<Row>();
            switch (page.content)
            {
                case PageContent.Credits:
                    MakeCredits();
                    list.Add(new Row { kind = RowKind.Card, credits = true, hw = cardWidth * 0.5f, hh = creditsHeight * 0.5f, corner = cardCorner });
                    break;
                case PageContent.Text:
                case PageContent.Controls:
                    list.Add(MakeTextCard(page.text));
                    if (page.content == PageContent.Controls) MakeHands();
                    break;
                case PageContent.Audio:
                    for (int s = 0; s < SliderNames.Length; s++) list.Add(MakeSlider(s, list.Count));
                    break;
            }
            foreach (var o in page.options)
            {
                MakeOption(o, list.Count);
                list.Add(new Row { kind = RowKind.Pill, option = o, hh = pillHeight * 0.5f, corner = pillHeight * 0.5f });
            }
            pageRows[p] = list;
        }
        if (textTemplate != null) textTemplate.gameObject.SetActive(false);
        if (hitAreaTemplate != null) hitAreaTemplate.gameObject.SetActive(false);
        ShowPage(0);

        startedAt = Time.unscaledTime;
        if (logoVideo != null)
        {
            logoVideo.isLooping = false;
            logoVideo.Play();
        }
        else menuTime = 0f;
    }

    void OnDisable() => PatternsAudio.Save();

    // Shown again (the pause menu): start over on the first page, growing in.
    void OnEnable()
    {
        if (pageRows == null) return;   // not built yet (Start does that)
        hiding = false;
        fade = 1f;
        flyIn = false;
        menuTime = 0f;
        fireAt = -1f;
        ballAppear = ballVelocity = 0f;
        history.Clear();
        ShowPage(0);
    }

    // ---------- Making the parts ----------

    // A masked area the size of the window's opening: texts flying out of the window are cut off there.
    void MakeClip()
    {
        if (canvas == null) return;
        var go = new GameObject("Clip", typeof(RectTransform), typeof(RectMask2D));
        go.layer = canvas.gameObject.layer;
        clip = go.GetComponent<RectTransform>();
        clip.SetParent(canvas, false);
        var local = canvas.InverseTransformPoint(transform.TransformPoint(clipCentre));
        clip.localPosition = new Vector3(local.x, local.y, 0f);
        clip.sizeDelta = clipHalf * 2f * canvasScale;
    }

    Vector3 ToClip(Vector2 p) => (p - clipCentre) * canvasScale;

    Transform TextParent => clip != null ? clip : (textTemplate != null ? textTemplate.transform.parent : transform);

    TMP_Text MakeText(string label, Transform parent)
    {
        var text = Instantiate(textTemplate, parent);
        text.name = label;
        text.raycastTarget = false;
        text.richText = true;
        return text;
    }

    RectTransform MakeHitArea(string label)
    {
        var hit = Instantiate(hitAreaTemplate, clip != null ? clip : hitAreaTemplate.parent);
        hit.name = label + " (click area)";
        hit.SetAsFirstSibling();   // under the texts
        var old = hit.GetComponent<GooMenuOption>();
        if (old != null) DestroyImmediate(old);
        return hit;
    }

    void MakeOption(Option o, int row)
    {
        if (textTemplate != null)
        {
            o.text = MakeText(o.label, TextParent);
            o.text.text = o.label;
            o.text.ForceMeshUpdate();
            o.textWidth = o.text.GetPreferredValues(o.label).x / canvasScale;
        }
        if (hitAreaTemplate != null)
        {
            o.hitArea = MakeHitArea(o.label);
            var hit = o.hitArea.gameObject.AddComponent<GooMenuOption>();
            hit.menu = this;
            hit.index = row;
        }
    }

    Row MakeTextCard(string content)
    {
        var row = new Row { kind = RowKind.Card, hw = cardWidth * 0.5f, hh = 0.5f, corner = cardCorner };
        if (textTemplate == null) return row;
        row.text = MakeText("Card Text", TextParent);
        var rt = row.text.rectTransform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        row.text.textWrappingMode = TextWrappingModes.Normal;
        row.text.alignment = TextAlignmentOptions.TopLeft;
        row.text.fontSize = cardFontSize;
        row.text.text = FormatText(content);
        float width = (cardWidth - cardPadding * 2f) * canvasScale;
        float height = row.text.GetPreferredValues(row.text.text, width, 0f).y;
        rt.sizeDelta = new Vector2(width, height);
        row.hh = (height / canvasScale + cardPadding * 2f) * 0.5f;
        return row;
    }

    // "## Heading" lines become small spaced-out headings; the rest stays as it is.
    string FormatText(string content)
    {
        if (string.IsNullOrEmpty(content)) return "";
        var sb = new StringBuilder();
        foreach (var raw in content.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("## "))
                sb.Append("<size=").Append(Mathf.RoundToInt(cardFontSize * 0.82f)).Append("><alpha=#B3><cspace=0.12em>")
                  .Append(line.Substring(3).Trim().ToUpperInvariant()).Append("</cspace></size><alpha=#FF>\n");
            else if (line.Length == 0) sb.Append("<size=").Append(Mathf.RoundToInt(cardFontSize * 0.5f)).Append("> </size>\n");
            else sb.Append(line).Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }

    Row MakeSlider(int index, int rowIndex)
    {
        var row = new Row { kind = RowKind.Slider, slider = index, hw = cardWidth * 0.5f, hh = sliderHeight * 0.5f, corner = cardCorner };
        if (textTemplate != null)
        {
            row.text = MakeText(SliderNames[index], TextParent);
            row.text.fontSize = sliderFontSize;
            row.text.alignment = TextAlignmentOptions.TopLeft;
            row.text.rectTransform.pivot = new Vector2(0f, 1f);
            row.text.rectTransform.sizeDelta = new Vector2((cardWidth - padding * 2f) * canvasScale, sliderFontSize * 1.4f);
        }
        if (hitAreaTemplate != null)
        {
            row.hitArea = MakeHitArea(SliderNames[index]);
            var hit = row.hitArea.gameObject.AddComponent<GooMenuSlider>();
            hit.menu = this;
            hit.index = rowIndex;
        }
        return row;
    }

    void MakeCredits()
    {
        if (creditsText != null || textTemplate == null) return;
        var go = new GameObject("Credits Viewport", typeof(RectTransform), typeof(RectMask2D));
        creditsViewport = go.GetComponent<RectTransform>();
        creditsViewport.SetParent(TextParent, false);
        go.layer = creditsViewport.parent.gameObject.layer;

        creditsText = MakeText("Credits Text", creditsViewport);
        creditsContent = creditsText.rectTransform;
        creditsContent.anchorMin = creditsContent.anchorMax = new Vector2(0.5f, 1f);
        creditsContent.pivot = new Vector2(0.5f, 1f);
        creditsContent.localRotation = Quaternion.identity;
        float width = (cardWidth - cardPadding * 2f) * canvasScale;
        creditsText.textWrappingMode = TextWrappingModes.Normal;
        creditsText.alignment = TextAlignmentOptions.Top;
        creditsText.fontSize = 70f;
        creditsText.text = BuildCredits(creditsFile != null ? creditsFile.text : "## Credits\nCredits file missing");
        creditsContent.sizeDelta = new Vector2(width, creditsText.GetPreferredValues(creditsText.text, width, 0f).y);
    }

    // The blue VR hands for the Controls page, copies of the hand models that only play their grab animation.
    void MakeHands()
    {
        if (hands != null || leftHandModel == null || rightHandModel == null) return;
        var models = new[] { leftHandModel, rightHandModel };
        hands = new Transform[2];
        handAnimators = new Animator[2];
        handScales = new Vector3[2];
        handCentres = new Vector3[2];
        int uiLayer = LayerMask.NameToLayer("UI");
        for (int i = 0; i < 2; i++)
        {
            var hand = Instantiate(models[i], transform);
            hand.name = (i == 0 ? "Left" : "Right") + " Hand (controls)";
            foreach (var script in hand.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(script);   // no controller input
            foreach (var t in hand.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = uiLayer;
            foreach (var r in hand.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.sortingOrder = 1;
            }
            // Measure the model unturned and unscaled: its middle (the pivot is off at the wrist) and its longest side.
            hand.transform.localRotation = Quaternion.identity;
            hand.transform.localScale = Vector3.one;
            var bounds = new Bounds();
            bool first = true;
            foreach (var r in hand.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                var c = hand.transform.InverseTransformPoint(b.center);
                var s = transform.InverseTransformVector(b.size);
                var local = new Bounds(c, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
                if (first) { bounds = local; first = false; } else bounds.Encapsulate(local);
            }
            float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            handScales[i] = Vector3.one * (handSize / Mathf.Max(0.0001f, longest));
            handCentres[i] = bounds.center;
            hand.transform.localRotation = Quaternion.Euler(i == 0 ? leftHandRotation : rightHandRotation);
            hands[i] = hand.transform;
            handAnimators[i] = hand.GetComponentInChildren<Animator>();
            if (handAnimators[i] != null) handAnimators[i].updateMode = AnimatorUpdateMode.UnscaledTime;
            hand.SetActive(false);
        }
        caption = MakeText("Controls Caption", TextParent);
        caption.fontSize = 84f;
        caption.alignment = TextAlignmentOptions.Center;
        caption.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        caption.rectTransform.sizeDelta = new Vector2(2000f, 120f);
        caption.gameObject.SetActive(false);
    }

    // Turns the Markdown credits into rich text: "## Section", "- Role: Names", plain lines. Comments are skipped.
    static string BuildCredits(string markdown)
    {
        markdown = Regex.Replace(markdown, "<!--.*?-->", "", RegexOptions.Singleline);
        var sb = new StringBuilder();
        bool firstSection = true;
        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("# ")) continue;
            if (line.StartsWith("## "))
            {
                if (!firstSection) sb.Append("<size=50> </size>\n");
                firstSection = false;
                sb.Append("<size=60><alpha=#99><cspace=0.12em>")
                  .Append(Escape(line.Substring(3).Trim().ToUpperInvariant()))
                  .Append("</cspace></size><alpha=#FF>\n<size=16> </size>\n");
            }
            else if (line.StartsWith("- "))
            {
                var item = line.Substring(2).Trim();
                int colon = item.IndexOf(": ", System.StringComparison.Ordinal);   // the first one, so titles can have colons
                if (colon > 0)
                    sb.Append("<size=58><alpha=#CC>").Append(Escape(item.Substring(0, colon).Trim())).Append("</size><alpha=#FF>\n")
                      .Append("<size=86>").Append(Escape(item.Substring(colon + 2).Trim())).Append("</size>\n<size=26> </size>\n");
                else
                    sb.Append("<size=86>").Append(Escape(item)).Append("</size>\n<size=26> </size>\n");
            }
            else sb.Append("<size=56><alpha=#B3>").Append(Escape(line)).Append("</size><alpha=#FF>\n");
        }
        return sb.ToString();
    }

    static string Escape(string s) => s.Replace("<", "<noparse><</noparse>");

    // ---------- Pages and input ----------

    void ShowPage(int index)
    {
        page = index;
        selected = -1;
        for (int p = 0; p < pages.Length; p++)
        {
            bool on = p == page;
            foreach (var row in pageRows[p])
            {
                row.appear = row.appearVelocity = 0f;
                row.fly = flyIn ? -flyDistance : 0f;
                row.hovered = false;
                row.dragger = null;
                if (row.credits && creditsViewport != null) creditsViewport.gameObject.SetActive(on);
                if (row.text != null) row.text.gameObject.SetActive(on);
                if (row.hitArea != null) row.hitArea.gameObject.SetActive(false);   // switched on once grown in
                if (row.option == null) continue;
                var o = row.option;
                o.hovered = false;
                o.shift = o.shiftVelocity = 0f;
                if (o.text != null) o.text.gameObject.SetActive(on);
                if (o.hitArea != null) o.hitArea.gameObject.SetActive(false);
            }
        }
        bool controls = pages[page].content == PageContent.Controls;
        if (hands != null) foreach (var h in hands) h.gameObject.SetActive(controls);
        if (caption != null) caption.gameObject.SetActive(controls);
        handsTime = 0f;
        creditsTime = 0f;
        clock = 0f;
        state = State.In;
        ApplyTexts();
    }

    /// <summary>Called by the clickable areas (index = row on the current page).</summary>
    public void SetHovered(int index, bool on)
    {
        var row = RowAt(index);
        if (row == null) return;
        bool hover = on && !hiding && state == State.In;
        if (row.option != null) row.option.hovered = hover;
        else row.hovered = hover;
    }

    Row RowAt(int index)
    {
        if (pageRows == null || page >= pageRows.Length) return null;
        var list = pageRows[page];
        return index >= 0 && index < list.Count ? list[index] : null;
    }

    /// <summary>A slider's area was pressed: its knob follows the pointer until it lets go.</summary>
    public void SliderPressed(int index, PointerEventData data)
    {
        var row = RowAt(index);
        if (row == null || row.kind != RowKind.Slider || hiding || state != State.In) return;
        row.dragger = data;
    }

    public void SliderReleased(int index, PointerEventData data)
    {
        if (pageRows == null) return;
        foreach (var list in pageRows)
            foreach (var row in list)
                if (row.kind == RowKind.Slider && row.dragger != null && (data == null || row.dragger == data))
                {
                    row.dragger = null;
                    PatternsAudio.Save();
                }
    }

    static float GetVolume(int slider) => slider == 0 ? PatternsAudio.Master : PatternsAudio.Get((AudioChannel)(slider - 1));

    static void SetVolume(int slider, float value)
    {
        value = Mathf.Round(value * 100f) / 100f;
        if (Mathf.Approximately(value, GetVolume(slider))) return;
        if (slider == 0) PatternsAudio.Master = value;
        else PatternsAudio.Set((AudioChannel)(slider - 1), value);
    }

    /// <summary>Selects an option of the current page: it inverts and stays swung out; then it does its thing.</summary>
    public void Select(int index)
    {
        var row = RowAt(index);
        if (row == null || row.option == null || menuTime < 0f || hiding || state != State.In) return;
        selected = index;
        ApplyTexts();
        fireAt = Time.unscaledTime + selectDelay;
    }

    void FireSelected()
    {
        var row = RowAt(selected);
        if (row == null || row.option == null || hiding || state != State.In) return;
        var o = row.option;
        o.onSelected.Invoke();
        if (o.goesBack && history.Count > 0) GoTo(history.Pop(), false);
        else if (!string.IsNullOrEmpty(o.opensPage)) OpenPage(o.opensPage);
    }

    /// <summary>Flies the current page away to the left, then flies the page with this name in from the left.</summary>
    public void OpenPage(string pageName)
    {
        for (int p = 0; p < pages.Length; p++)
            if (pages[p].name == pageName) { GoTo(p, true); return; }
        Debug.LogWarning("GooMenu: no page called " + pageName, this);
    }

    void GoTo(int target, bool remember)
    {
        if (target == page || state == State.Out || hiding) return;
        if (remember) history.Push(page);
        nextPage = target;
        state = State.Out;
        clock = 0f;
        DisableInput(pageRows[page]);
    }

    void DisableInput(List<Row> list)
    {
        foreach (var row in list)
        {
            row.hovered = false;
            row.dragger = null;
            if (row.hitArea != null) row.hitArea.gameObject.SetActive(false);
            if (row.option == null) continue;
            row.option.hovered = false;
            if (row.option.hitArea != null) row.option.hitArea.gameObject.SetActive(false);
        }
    }

    /// <summary>Shrinks the rows away and fades the logo out (used when the experience starts).</summary>
    public void Hide()
    {
        hiding = true;
        if (pageRows != null)   // not built yet when hidden in the same frame it was shown
            foreach (var list in pageRows) DisableInput(list);
        PatternsAudio.Save();
    }

    void ApplyTexts()
    {
        if (pageRows == null) return;
        var list = pageRows[page];
        for (int i = 0; i < list.Count; i++)
        {
            var row = list[i];
            if (row.option != null && row.option.text != null) row.option.text.color = i == selected ? teal : cream;
            if (row.text != null) row.text.color = cream;
        }
        if (creditsText != null) creditsText.color = cream;
        if (caption != null) caption.color = cream;
    }

    // ---------- Every frame ----------

    void Update()
    {
        if (pageRows == null) return;
        float dt = Time.unscaledDeltaTime;   // real time, so it also works in the pause menu

        // Wait for the logo's letters to come together, then grow the menu in.
        if (menuTime < 0f)
        {
            bool videoThere = logoVideo != null && logoVideo.isPlaying && logoVideo.time >= menuAppearsAt;
            bool videoMissing = logoVideo == null || (!logoVideo.isPlaying && Time.unscaledTime - startedAt > menuAppearsAt + 2f);
            if (videoThere || videoMissing) { menuTime = 0f; clock = 0f; }
        }
        else
        {
            menuTime += dt;
            clock += dt;
        }
        if (hiding) fade = Mathf.MoveTowards(fade, 0f, dt * 2.5f);
        if (fireAt >= 0f && Time.unscaledTime >= fireAt)
        {
            fireAt = -1f;
            FireSelected();
        }

        // The page has flown away: the next one comes in.
        if (state == State.Out && clock > (pageRows[page].Count - 1) * flyStagger + flyTime)
        {
            flyIn = true;
            ShowPage(nextPage);
        }

        var list = pageRows[page];
        int n = list.Count;
        float radius = pillHeight * 0.5f;
        float gap = rowSpacing - pillHeight;
        boxCount = bridgeCount = inkCount = 0;

        float cursor = top + radius;   // top of the next row
        for (int i = 0; i < n; i++)
        {
            var row = list[i];
            // Grow in one after the other (and out, bottom first, when hiding), with a little wobble.
            bool grow;
            if (hiding) grow = fade > 0.1f + i * 0.6f / Mathf.Max(1, n - 1);
            else if (state == State.Out) grow = clock < i * flyStagger + flyTime * 0.5f;
            else grow = menuTime >= 0f && clock >= i * (flyIn ? flyStagger : appearStagger);
            Spring(ref row.appear, ref row.appearVelocity, grow ? 1f : 0f, 9f, 0.45f, dt);
            float a = Mathf.Max(0f, row.appear);

            // Flying: away to the left, slow then fast; in from the left with a little goopy overshoot.
            float u = Mathf.Clamp01((clock - i * flyStagger) / flyTime);
            if (state == State.Out) row.fly = -flyDistance * u * u * u;
            else if (flyIn && menuTime >= 0f) row.fly = -flyDistance * (1f - EaseOutBack(u));
            else row.fly = 0f;

            if (row.kind == RowKind.Pill)
            {
                var o = row.option;
                bool swungOut = (o.hovered || i == selected) && !hiding && state == State.In;
                Spring(ref o.shift, ref o.shiftVelocity, swungOut ? swing : 0f, swingSpeed, swingDamping, dt);
                float width = Mathf.Max(minWidth, o.textWidth + padding * 2f);
                row.hw = width * 0.5f;
            }
            row.restX = left + row.hw;
            row.cy = cursor - row.hh;
            cursor = row.cy - row.hh - gap;
            float x = row.restX + row.fly + (row.option != null ? row.option.shift : 0f);
            row.shape = new Vector4(x, row.cy, row.hw * a, row.hh * a);
            AddBox(row.shape, row.corner * a, row.option != null && i == selected);

            switch (row.kind)
            {
                case RowKind.Pill: LayoutOption(row, a); break;
                case RowKind.Slider: LayoutSlider(row, a, dt); break;
                default:
                    if (row.credits) LayoutCredits(row, a, dt);
                    else LayoutTextCard(row, a);
                    break;
            }
            if (row.option == null && row.kind == RowKind.Card && pages[page].content == PageContent.Controls) LayoutHands(row, a, dt);
        }

        // The ball the top row hangs from: stays put through page changes; cream when the top option is selected.
        bool ballThere = menuTime >= 0f && !(hiding && fade < 0.2f);
        Spring(ref ballAppear, ref ballVelocity, ballThere ? 1f : 0f, 9f, 0.45f, dt);
        var ball = new Vector2(left + ballOffset.x, top + ballOffset.y);
        bool topSelected = selected == 0 && n > 0 && list[0].option != null;
        balls[0] = new Vector4(ball.x, ball.y, ballRadius * Mathf.Max(0f, ballAppear), topSelected ? 1f : 0f);
        for (int i = 1; i < MaxBalls; i++) balls[i] = Vector4.zero;

        // Bridges. Each end is attached to a fixed spot of its row (or the ball), so moving rows stretch them.
        if (n > 0)
        {
            var first = list[0];
            float c = Mathf.Min(first.corner, first.hh);
            var end = new Vector2(first.shape.x - first.shape.z + c + bridgeInset, first.shape.y + first.shape.w - c);
            var restEnd = new Vector2(first.restX - first.hw + c + bridgeInset, first.cy + first.hh - c);
            AddBridge(ball, end, Vector2.Distance(ball, restEnd), Mathf.Min(1f, first.appear), topSelected);
        }
        for (int i = 1; i < n; i++)
        {
            var lower = list[i]; var upper = list[i - 1];
            float cl = Mathf.Min(lower.corner, lower.hh), cu = Mathf.Min(upper.corner, upper.hh);
            for (int side = -1; side <= 1; side += 2)
            {
                // This end of the lower row, and the spot straight above it on the row above.
                float along = side * (lower.hw - bridgeInset - cl * 0.6f);
                var a = new Vector2(lower.shape.x + along, lower.shape.y + lower.shape.w - cl);
                var restA = new Vector2(lower.restX + along, lower.cy + lower.hh - cl);
                float onUpper = Mathf.Clamp(lower.restX + along - upper.restX, -upper.hw + cu, upper.hw - cu);
                var b = new Vector2(upper.shape.x + onUpper, upper.shape.y - upper.shape.w + cu);
                var restB = new Vector2(upper.restX + onUpper, upper.cy - upper.hh + cu);
                AddBridge(a, b, Vector2.Distance(restA, restB), Mathf.Min(lower.appear, upper.appear), false);
            }
        }

        // Underline under the end of the selected option's text.
        var sel = RowAt(selected);
        if (sel != null && sel.option != null)
        {
            var p = sel.shape;
            float textLeft = p.x - sel.hw + padding;
            float textRight = textLeft + sel.option.textWidth;
            float grow = Mathf.Clamp01(sel.option.shift / Mathf.Max(0.01f, swing)) * Mathf.Clamp01(sel.appear);
            float y = p.y - pillHeight * 0.27f;
            AddInk(new Vector2(Mathf.Lerp(textRight, textRight - sel.option.textWidth * 0.42f, grow), y), new Vector2(textRight, y),
                   pillHeight * 0.05f * grow, false, 1f);
        }

        SendToShader();
    }

    void LayoutOption(Row row, float a)
    {
        var o = row.option;
        var s = row.shape;
        if (o.text != null)
        {
            o.text.rectTransform.localPosition = ToClip(new Vector2(s.x - row.hw + padding, row.cy));
            o.text.alpha = Mathf.Clamp01(a * 1.5f - 0.5f) * fade;
        }
        if (o.hitArea != null)
        {
            o.hitArea.localPosition = ToClip(new Vector2(s.x, row.cy));
            o.hitArea.sizeDelta = new Vector2(row.hw * 2f + swing, pillHeight) * canvasScale;   // a bit wider, so the swing doesn't lose the hover
            SetClickable(o.hitArea, a);
        }
    }

    void SetClickable(RectTransform hit, float a)
    {
        bool clickable = state == State.In && !hiding && a > 0.6f;
        if (hit.gameObject.activeSelf != clickable) hit.gameObject.SetActive(clickable);
    }

    void LayoutTextCard(Row row, float a)
    {
        if (row.text == null) return;
        row.text.rectTransform.localPosition = ToClip(new Vector2(row.shape.x, row.shape.y));
        row.text.alpha = Mathf.Clamp01(a * 2f - 1f) * fade;
    }

    // A volume slider: its name and percentage, a track, the filled part and a knob. Dragged with the pointer.
    void LayoutSlider(Row row, float a, float dt)
    {
        var s = row.shape;
        float trackLeft = s.x - row.hw + padding, trackRight = s.x + row.hw - padding;
        float trackY = row.cy - row.hh + 0.12f;

        if (row.dragger != null && TryPointerOnMenu(row.dragger, out var point))
            SetVolume(row.slider, Mathf.InverseLerp(trackLeft, trackRight, point.x));
        float value = GetVolume(row.slider);

        if (row.text != null)
        {
            row.text.text = SliderNames[row.slider] + ": " + Mathf.RoundToInt(value * 100f) + "%";
            row.text.rectTransform.localPosition = ToClip(new Vector2(s.x - row.hw + padding, row.cy + row.hh - 0.07f));
            row.text.alpha = Mathf.Clamp01(a * 2f - 1f) * fade;
        }
        if (row.hitArea != null)
        {
            row.hitArea.localPosition = ToClip(new Vector2(s.x, row.cy));
            row.hitArea.sizeDelta = new Vector2(row.hw * 2f, row.hh * 2f) * canvasScale;
            SetClickable(row.hitArea, a);
        }

        bool active = row.hovered || row.dragger != null;
        Spring(ref row.knob, ref row.knobVelocity, active ? 1f : 0f, 14f, 0.5f, dt);
        float shown = Mathf.Clamp01(a * 2f - 1f);
        float knobX = Mathf.Lerp(trackLeft, trackRight, value);
        AddInk(new Vector2(trackLeft, trackY), new Vector2(trackRight, trackY), trackRadius, true, 0.3f * shown);
        AddInk(new Vector2(trackLeft, trackY), new Vector2(knobX, trackY), trackRadius, true, shown);
        AddInk(new Vector2(knobX, trackY), new Vector2(knobX, trackY), knobRadius * (1f + 0.3f * row.knob) * shown, true, shown);
    }

    // Places the credits text inside the card and rolls it up slowly, starting over once it has all gone by.
    void LayoutCredits(Row row, float a, float dt)
    {
        if (creditsViewport == null) return;
        var s = row.shape;
        creditsViewport.localPosition = ToClip(new Vector2(s.x, s.y));
        creditsViewport.sizeDelta = new Vector2(Mathf.Max(0f, s.z - cardPadding), Mathf.Max(0f, s.w - cardPadding * 0.6f)) * 2f * canvasScale;
        creditsText.alpha = Mathf.Clamp01(a * 2f - 1f) * fade;

        creditsTime += dt;
        float viewHeight = (creditsHeight - cardPadding * 1.2f) * canvasScale;
        float textHeight = creditsContent.sizeDelta.y;
        float rolled = Mathf.Max(0f, creditsTime - creditsWait) * creditsSpeed * canvasScale;
        // The first time it starts at the top; after that the credits come in again from the bottom.
        float offset = rolled < textHeight ? rolled : ((rolled - textHeight) % (textHeight + viewHeight)) - viewHeight;
        if (textHeight <= viewHeight) offset = 0f;
        creditsContent.anchoredPosition = new Vector2(0f, offset);
    }

    // The two blue hands next to the controls card: they squeeze (grab), hold, and let go (drop), over and over.
    void LayoutHands(Row card, float a, float dt)
    {
        if (hands == null) return;
        handsTime += dt;
        float t = (handsTime % gripCycle) / gripCycle;
        // Open, squeeze, hold, let go.
        float grip = t < 0.25f ? 0f : t < 0.35f ? Smooth((t - 0.25f) / 0.1f) : t < 0.75f ? 1f : t < 0.85f ? 1f - Smooth((t - 0.75f) / 0.1f) : 0f;
        bool grabbing = t >= 0.25f && t < 0.75f;

        for (int i = 0; i < 2; i++)
        {
            var hand = hands[i];
            float x = handsCentre.x + (i == 0 ? -0.5f : 0.5f) * handsApart + card.fly;
            var scale = handScales[i] * Mathf.Max(0.001f, a);
            hand.localScale = scale;
            // Placed by its middle, not its pivot.
            hand.localPosition = new Vector3(x, handsCentre.y, -0.3f) - hand.localRotation * Vector3.Scale(handCentres[i], scale);
            if (handAnimators[i] != null)
            {
                handAnimators[i].SetFloat("Grip", grip);
                handAnimators[i].SetFloat("Trigger", 0f);
            }
        }

        if (caption != null)
        {
            caption.text = grabbing ? grabCaption : dropCaption;
            float y = handsCentre.y - handSize * 0.58f;
            caption.rectTransform.localPosition = ToClip(new Vector2(handsCentre.x + card.fly, y));
            caption.color = grabbing ? teal : cream;
            caption.alpha = Mathf.Clamp01(a * 2f - 1f) * fade;
            // A pill behind it: teal while letting go, cream while grabbing (like a selected option).
            caption.ForceMeshUpdate();
            float halfWidth = caption.GetPreferredValues(caption.text).x / canvasScale * 0.5f + padding;
            var box = new Vector4(handsCentre.x + card.fly, y, halfWidth * a, pillHeight * 0.5f * a);
            AddBox(box, pillHeight * 0.5f * a, grabbing);
        }
    }

    static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

    // Where a pointer's ray meets the menu's plane, in local units.
    bool TryPointerOnMenu(PointerEventData data, out Vector2 point)
    {
        point = Vector2.zero;
        if (!MenuWindow.TryGetRay(data, out var origin, out var direction)) return false;
        var plane = new Plane(transform.forward, transform.position);
        if (!plane.Raycast(new Ray(origin, direction), out float distance)) return false;
        point = transform.InverseTransformPoint(origin + direction * distance);
        return true;
    }

    // ---------- Shapes for the shader ----------

    void AddBox(Vector4 shape, float corner, bool front)
    {
        if (boxCount >= MaxBoxes) return;
        boxes[boxCount] = shape;
        boxInfo[boxCount] = new Vector4(corner, front ? 1f : 0f, 0f, 0f);
        boxCount++;
    }

    void AddInk(Vector2 a, Vector2 b, float radius, bool light, float opacity)
    {
        if (inkCount >= MaxInks) return;
        inks[inkCount] = new Vector4(a.x, a.y, b.x, b.y);
        inkInfo[inkCount] = new Vector4(radius, light ? 1f : 0f, opacity, 0f);
        inkCount++;
    }

    // A goo strand between two points; it thins out when stretched and snaps when pulled much longer than it was.
    void AddBridge(Vector2 a, Vector2 b, float rest, float shown, bool front)
    {
        if (bridgeCount >= MaxBridges) return;
        float length = Vector2.Distance(a, b);
        rest = Mathf.Max(0.05f, rest);
        float thin = Mathf.Clamp(Mathf.Sqrt(rest / Mathf.Max(rest, length)), 0.45f, 1f);
        float snap = 1f - Mathf.Clamp01((length / rest - 2.6f) / 0.8f);
        bridges[bridgeCount] = new Vector4(a.x, a.y, b.x, b.y);
        bridgeInfo[bridgeCount] = new Vector4(bridgeRadius * thin * snap * Mathf.Clamp01(shown), front ? 1f : 0f, 0f, 0f);
        bridgeCount++;
    }

    void SendToShader()
    {
        for (int i = boxCount; i < MaxBoxes; i++) { boxes[i] = Vector4.zero; boxInfo[i] = Vector4.zero; }
        for (int i = bridgeCount; i < MaxBridges; i++) { bridges[i] = Vector4.zero; bridgeInfo[i] = Vector4.zero; }
        for (int i = inkCount; i < MaxInks; i++) { inks[i] = Vector4.zero; inkInfo[i] = Vector4.zero; }
        if (goo != null)
        {
            var t = goo.transform;
            goo.GetPropertyBlock(block);
            block.SetVector("_Rect", new Vector4(t.localPosition.x, t.localPosition.y, t.localScale.x, t.localScale.y));
            block.SetVectorArray("_Boxes", boxes);
            block.SetVectorArray("_BoxInfo", boxInfo);
            block.SetFloat("_BoxCount", boxCount);
            block.SetVectorArray("_Balls", balls);
            block.SetFloat("_BallCount", 1f);
            block.SetVectorArray("_Bridges", bridges);
            block.SetVectorArray("_BridgeInfo", bridgeInfo);
            block.SetFloat("_BridgeCount", bridgeCount);
            block.SetVectorArray("_Inks", inks);
            block.SetVectorArray("_InkInfo", inkInfo);
            block.SetFloat("_InkCount", inkCount);
            block.SetVector("_Clip", new Vector4(clipCentre.x, clipCentre.y, clipHalf.x, clipHalf.y));
            block.SetColor("_BackColor", teal);
            block.SetColor("_FrontColor", cream);
            block.SetColor("_InkColor", teal);
            block.SetFloat("_Goo", gooeyness);
            block.SetFloat("_PillGoo", pillGooeyness);
            block.SetFloat("_Alpha", fade);
            goo.SetPropertyBlock(block);
        }
        if (logo != null)
        {
            logo.GetPropertyBlock(logoBlock);
            logoBlock.SetColor("_BaseColor", new Color(1f, 1f, 1f, fade));
            logo.SetPropertyBlock(logoBlock);
        }
    }

    static float EaseOutBack(float u)
    {
        const float c = 1.4f;
        float v = u - 1f;
        return 1f + (c + 1f) * v * v * v + c * v * v;
    }

    // A damped spring: 'frequency' is how fast it moves, 'damping' below 1 lets it overshoot a little.
    // Stepped in small pieces so a long frame (a hitch) can't make it fly off.
    static void Spring(ref float value, ref float velocity, float target, float frequency, float damping, float dt)
    {
        dt = Mathf.Min(dt, 0.1f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.005f));
        float step = dt / steps, w = frequency;
        for (int i = 0; i < steps; i++)
        {
            velocity += (w * w * (target - value) - 2f * damping * w * velocity) * step;
            value += velocity * step;
        }
    }
}
