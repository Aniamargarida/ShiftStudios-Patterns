using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.Video;

// The goopy menu under the Patterns logo (also used by the pause menu).
// The logo video plays first; when its letters have come together the options grow in, stacked under each other
// and hanging from each other by goo strings. Point at an option and it swings out to the right; pick it and it
// turns cream, then does what it says: run its event, open another page or go back.
// Pages are filled in in the Inspector. Next to its options, a page can show the credits, a text, the volume sliders
// or the controls (a text and two VR hands that grab and let go).
// The goo itself is drawn by the GooMenu shader on the "Goo" quad: every frame this script sends it the shapes
// (boxes, the ball, the strings and the lines). The texts and click areas are copies of the two templates on the canvas.
// All positions are in this object's own units.
public class GooMenu : MonoBehaviour
{
    public enum PageContent { None, Credits, Text, Audio, Controls }

    [System.Serializable]
    public class Option
    {
        public string label = "Option";
        public string opensPage = "";   // the name of the page it opens (empty = none)
        public bool goesBack;           // goes back to the page before
        public UnityEvent onSelected = new UnityEvent();
    }

    [System.Serializable]
    public class Page
    {
        public string name = "Main";
        public PageContent content;     // what the page shows above its options
        [TextArea(3, 12)] public string text;   // for Text and Controls pages: "## Heading" lines become small headings
        public Option[] options;
    }

    // One row on a page: an option, a text card (text, credits or controls) or a volume slider.
    class Row
    {
        public Option option;              // set for options
        public int slider = -1;            // set for sliders: 0 = master volume, 1 and up = an AudioChannel + 1
        public TMP_Text text;              // the option's label, the card's text or the slider's name
        public float textWidth;            // options: how wide the label is
        public MenuHitArea area;           // options and sliders: where you point at it
        public int shownPercent = -1;      // sliders: the percentage in the text right now
        public float halfWidth, halfHeight, corner;
        public float x, y;                 // the middle, when it's not moving
        public float fly;                  // how far it has flown to the left
        public float size, sizeSpeed;      // 0 = not there, 1 = fully grown
        public float swing, swingSpeed;    // options: how far it's swung out to the right
        public float knob, knobSpeed;      // sliders: the knob grows a bit while you point at it
        public Vector4 shape;              // what's drawn this frame: middle and half size
    }

    [Header("Pages")]
    [SerializeField] Page[] pages;
    [SerializeField] TMP_Text textTemplate;           // all texts are copies of this one
    [SerializeField] RectTransform hitAreaTemplate;   // all click areas are copies of this one
    [SerializeField] TextAsset creditsFile;           // "## Section" and "- Role: Name" lines
    [SerializeField] MenuWindow window;               // things that fly out of the window are cut off at its frame

    [Header("Parts")]
    [SerializeField] MeshRenderer goo;                // the quad with the GooMenu shader
    [SerializeField] VideoPlayer logoVideo;
    [SerializeField] MeshRenderer logo;               // the logo's screen (faded out when the menu hides)
    [SerializeField] float menuAppearsAt = 4f;        // seconds into the logo video when the options grow in

    [Header("Colours (from the logo video)")]
    [SerializeField] Color teal = new Color(0.157f, 0.627f, 0.596f);
    [SerializeField] Color cream = new Color(0.988f, 0.918f, 0.8f);

    [Header("Layout")]
    [SerializeField] float left = -1.5f;              // left edge of the rows (under the logo's first letter)
    [SerializeField] float top = 0.05f;               // middle of the top row
    [SerializeField] float pillHeight = 0.24f;
    [SerializeField] float rowSpacing = 0.262f;       // a hair more than the pill height leaves a thin line between rows
    [SerializeField] float padding = 0.17f;           // room between a text and the end of its pill
    [SerializeField] float minWidth = 0.9f;
    [SerializeField] float swing = 0.21f;             // how far an option swings out
    [SerializeField] Vector2 ballOffset = new Vector2(0.1f, 0.24f);   // the ball the top row hangs from
    [SerializeField] float ballRadius = 0.1f;
    [SerializeField] float bridgeRadius = 0.04f;      // thickness of the goo strings
    [SerializeField] float bridgeInset = 0.07f;       // how far in from a row's ends the strings are attached
    [SerializeField, Range(0.01f, 0.3f)] float gooeyness = 0.04f;
    [SerializeField, Range(0.0005f, 0.05f)] float pillGooeyness = 0.006f;

    [Header("Cards")]
    [SerializeField] float cardWidth = 2.7f;
    [SerializeField] float creditsHeight = 1.75f;
    [SerializeField] float cardCorner = 0.16f;
    [SerializeField] float cardPadding = 0.14f;
    [SerializeField] float cardFontSize = 84f;
    [SerializeField] float creditsSpeed = 0.13f;      // how fast the credits roll up
    [SerializeField] float creditsWait = 1.5f;        // seconds before they start rolling

    [Header("Volume sliders")]
    [SerializeField] float sliderHeight = 0.4f;
    [SerializeField] float trackRadius = 0.022f;
    [SerializeField] float knobRadius = 0.055f;
    [SerializeField] float sliderFontSize = 96f;

    [Header("Controls page")]
    [SerializeField] GameObject leftHandModel;
    [SerializeField] GameObject rightHandModel;
    [SerializeField] Vector2 handsCentre = new Vector2(2.85f, -0.45f);
    [SerializeField] float handsApart = 1.35f;
    [SerializeField] float handSize = 1.5f;
    [SerializeField] Vector3 leftHandRotation = new Vector3(-90f, 0f, 0f);
    [SerializeField] Vector3 rightHandRotation = new Vector3(-90f, 0f, 0f);
    [SerializeField] float gripCycle = 3f;            // seconds for one grab and let go
    [SerializeField] string grabCaption = "Squeeze the grip to grab";
    [SerializeField] string dropCaption = "Let go to drop";

    [Header("Motion")]
    [SerializeField] float swingSpeed = 11f;
    [SerializeField, Range(0.2f, 1f)] float swingDamping = 0.45f;   // below 1 it overshoots a little, like goo
    [SerializeField] float appearStagger = 0.2f;      // seconds between rows growing in the first time
    [SerializeField] float flyDistance = 2.4f;        // how far rows fly when the page changes
    [SerializeField] float flyTime = 0.55f;
    [SerializeField] float flyStagger = 0.07f;
    [SerializeField] float selectDelay = 0.5f;        // seconds between picking an option and what it does

    static readonly string[] sliderNames = { "Master volume", "Music", "Voice lines", "Ambient sounds", "Sound effects" };

    // The shapes for the shader (these sizes are fixed in the shader).
    Vector4[] boxes = new Vector4[10];
    Vector4[] boxInfo = new Vector4[10];
    Vector4[] balls = new Vector4[4];
    Vector4[] bridges = new Vector4[16];
    Vector4[] bridgeInfo = new Vector4[16];
    Vector4[] inks = new Vector4[16];
    Vector4[] inkInfo = new Vector4[16];
    int boxCount, bridgeCount, inkCount;
    MaterialPropertyBlock gooBlock, logoBlock;

    List<Row>[] pageRows;                // the rows of every page
    Stack<int> history = new Stack<int>();   // the pages to go back to
    int page;
    int nextPage;
    int selected = -1;                   // the picked option's row (-1 = none)
    float doSelectedAt = -1f;            // when the picked option does its thing (-1 = nothing waiting)

    bool started;                        // the logo is done and the menu has started growing in
    bool leaving;                        // the rows are flying away to the left
    bool flyIn;                          // the first page grows in where it is; later pages fly in
    bool hiding;
    float timer;                         // seconds since the page started coming in (or flying away)
    float fade = 1f;                     // 1 = visible, 0 = hidden
    float videoStartedAt;
    float ball, ballSpeed;

    Transform canvas;
    float canvasScale;                   // canvas units per menu unit
    RectTransform clip;                  // texts outside this area are cut off
    Vector2 clipCentre;
    Vector2 clipHalf = new Vector2(100f, 100f);

    RectTransform creditsViewport;
    TMP_Text creditsText;
    float creditsTime;

    Transform[] hands;
    Animator[] handAnimators;
    Vector3[] handScales;
    Vector3[] handMiddles;
    TMP_Text caption;
    float grabCaptionWidth, dropCaptionWidth;   // measured once, the caption is only ever one of the two
    float handsTime;

    public bool IsHidden()
    {
        return hiding && fade <= 0f;
    }

    void Start()
    {
        gooBlock = new MaterialPropertyBlock();
        logoBlock = new MaterialPropertyBlock();
        canvas = textTemplate.canvas.transform;
        canvasScale = 1f / canvas.localScale.x;

        // In the main menu the goo can be drawn anywhere inside the window.
        if (window != null)
        {
            clipCentre = window.openingCentre;
            clipHalf = window.openingHalfSize + Vector2.one * window.border * 0.5f;
            goo.transform.localPosition = new Vector3(clipCentre.x, clipCentre.y, goo.transform.localPosition.z);
            goo.transform.localScale = new Vector3(clipHalf.x * 2f, clipHalf.y * 2f, 1f);
        }
        MakeClip();

        pageRows = new List<Row>[pages.Length];
        for (int p = 0; p < pages.Length; p++)
        {
            List<Row> rows = new List<Row>();
            PageContent content = pages[p].content;
            if (content == PageContent.Credits) rows.Add(MakeCredits());
            if (content == PageContent.Text) rows.Add(MakeTextCard(pages[p].text));
            if (content == PageContent.Controls)
            {
                rows.Add(MakeTextCard(pages[p].text));
                MakeHands();
            }
            if (content == PageContent.Audio)
                for (int s = 0; s < sliderNames.Length; s++) rows.Add(MakeSlider(s));
            foreach (Option option in pages[p].options) rows.Add(MakeOption(option));
            pageRows[p] = rows;
        }
        textTemplate.gameObject.SetActive(false);
        hitAreaTemplate.gameObject.SetActive(false);
        ShowPage(0);

        if (logoVideo != null)
        {
            logoVideo.isLooping = false;
            logoVideo.Play();
            videoStartedAt = Time.unscaledTime;
        }
        else started = true;
    }

    // Shown again (the pause menu): start over on the first page.
    void OnEnable()
    {
        if (pageRows == null) return;   // the first time, Start does this
        hiding = false;
        fade = 1f;
        flyIn = false;
        started = true;
        ball = ballSpeed = 0f;
        history.Clear();
        ShowPage(0);
    }

    void OnDisable()
    {
        PatternsAudio.Save();
    }

    // ---------- Making the parts ----------

    // An area as big as the window's opening that cuts off texts flying out of it.
    void MakeClip()
    {
        GameObject go = new GameObject("Clip", typeof(RectTransform), typeof(RectMask2D));
        go.layer = canvas.gameObject.layer;
        clip = go.GetComponent<RectTransform>();
        clip.SetParent(canvas, false);
        Vector3 middle = canvas.InverseTransformPoint(transform.TransformPoint(clipCentre));
        clip.localPosition = new Vector3(middle.x, middle.y, 0f);
        clip.sizeDelta = clipHalf * 2f * canvasScale;
    }

    // From menu units to a position on the canvas (inside the clip area).
    Vector3 OnCanvas(float x, float y)
    {
        return new Vector3(x - clipCentre.x, y - clipCentre.y, 0f) * canvasScale;
    }

    TMP_Text MakeText(string name, Transform parent)
    {
        TMP_Text text = Instantiate(textTemplate, parent);
        text.name = name;
        text.raycastTarget = false;
        text.richText = true;
        return text;
    }

    MenuHitArea MakeHitArea(string name)
    {
        RectTransform area = Instantiate(hitAreaTemplate, clip);
        area.name = name + " (click area)";
        area.SetAsFirstSibling();   // under the texts
        return area.gameObject.AddComponent<MenuHitArea>();
    }

    Row MakeOption(Option option)
    {
        Row row = new Row();
        row.option = option;
        row.text = MakeText(option.label, clip);
        row.text.text = option.label;
        row.text.ForceMeshUpdate();
        row.textWidth = row.text.GetPreferredValues(option.label).x / canvasScale;
        row.halfWidth = Mathf.Max(minWidth, row.textWidth + padding * 2f) * 0.5f;
        row.halfHeight = pillHeight * 0.5f;
        row.corner = pillHeight * 0.5f;
        row.area = MakeHitArea(option.label);
        return row;
    }

    Row MakeTextCard(string content)
    {
        Row row = new Row();
        row.text = MakeText("Card Text", clip);
        row.text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        row.text.textWrappingMode = TextWrappingModes.Normal;
        row.text.alignment = TextAlignmentOptions.TopLeft;
        row.text.fontSize = cardFontSize;
        row.text.text = FormatText(content);
        float width = (cardWidth - cardPadding * 2f) * canvasScale;
        float height = row.text.GetPreferredValues(row.text.text, width, 0f).y;
        row.text.rectTransform.sizeDelta = new Vector2(width, height);
        row.halfWidth = cardWidth * 0.5f;
        row.halfHeight = (height / canvasScale + cardPadding * 2f) * 0.5f;
        row.corner = cardCorner;
        return row;
    }

    // "## Heading" lines become small spaced-out capitals, empty lines a bit of space.
    string FormatText(string content)
    {
        string result = "";
        foreach (string rawLine in content.Replace("\r", "").Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.StartsWith("## "))
                result += "<size=" + Mathf.RoundToInt(cardFontSize * 0.82f) + "><alpha=#B3><cspace=0.12em>" + line.Substring(3).ToUpper() + "</cspace></size><alpha=#FF>\n";
            else if (line == "")
                result += "<size=" + Mathf.RoundToInt(cardFontSize * 0.5f) + "> </size>\n";
            else
                result += line + "\n";
        }
        return result.TrimEnd('\n');
    }

    Row MakeSlider(int slider)
    {
        Row row = new Row();
        row.slider = slider;
        row.text = MakeText(sliderNames[slider], clip);
        row.text.fontSize = sliderFontSize;
        row.text.alignment = TextAlignmentOptions.TopLeft;
        row.text.rectTransform.pivot = new Vector2(0f, 1f);
        row.text.rectTransform.sizeDelta = new Vector2((cardWidth - padding * 2f) * canvasScale, sliderFontSize * 1.4f);
        row.halfWidth = cardWidth * 0.5f;
        row.halfHeight = sliderHeight * 0.5f;
        row.corner = cardCorner;
        row.area = MakeHitArea(sliderNames[slider]);
        return row;
    }

    // The credits: a card with a window in it that the credits text rolls through.
    Row MakeCredits()
    {
        GameObject go = new GameObject("Credits Viewport", typeof(RectTransform), typeof(RectMask2D));
        go.layer = clip.gameObject.layer;
        creditsViewport = go.GetComponent<RectTransform>();
        creditsViewport.SetParent(clip, false);

        creditsText = MakeText("Credits Text", creditsViewport);
        RectTransform rect = creditsText.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        creditsText.textWrappingMode = TextWrappingModes.Normal;
        creditsText.alignment = TextAlignmentOptions.Top;
        creditsText.fontSize = 70f;
        creditsText.text = FormatCredits(creditsFile.text);
        float width = (cardWidth - cardPadding * 2f) * canvasScale;
        rect.sizeDelta = new Vector2(width, creditsText.GetPreferredValues(creditsText.text, width, 0f).y);

        Row row = new Row();
        row.text = creditsText;
        row.halfWidth = cardWidth * 0.5f;
        row.halfHeight = creditsHeight * 0.5f;
        row.corner = cardCorner;
        return row;
    }

    // The credits file to text: "## Section" headings, "- Role: Names" credits and small plain lines.
    // Everything between <!-- and --> is a note for whoever fills it in, and is skipped.
    public static string FormatCredits(string file)
    {
        string result = "";
        bool inNote = false;
        bool firstSection = true;
        foreach (string rawLine in file.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.StartsWith("<!--")) inNote = true;
            if (inNote)
            {
                if (line.EndsWith("-->")) inNote = false;
                continue;
            }
            if (line == "" || line.StartsWith("# ")) continue;

            if (line.StartsWith("## "))
            {
                if (!firstSection) result += "<size=50> </size>\n";
                firstSection = false;
                result += "<size=60><alpha=#99><cspace=0.12em>" + line.Substring(3).ToUpper() + "</cspace></size><alpha=#FF>\n<size=16> </size>\n";
            }
            else if (line.StartsWith("- "))
            {
                string credit = line.Substring(2);
                int colon = credit.IndexOf(": ");   // the first one, so titles can have colons in them
                if (colon > 0)
                {
                    result += "<size=58><alpha=#CC>" + credit.Substring(0, colon) + "</size><alpha=#FF>\n";
                    credit = credit.Substring(colon + 2);
                }
                result += "<size=86>" + credit + "</size>\n<size=26> </size>\n";
            }
            else result += "<size=56><alpha=#B3>" + line + "</size><alpha=#FF>\n";
        }
        return result;
    }

    // Copies of the two blue VR hands for the Controls page: they only play their grab animation.
    void MakeHands()
    {
        if (hands != null) return;   // the pause menu and the main menu each have one Controls page, but just in case
        GameObject[] models = { leftHandModel, rightHandModel };
        Vector3[] rotations = { leftHandRotation, rightHandRotation };
        hands = new Transform[2];
        handAnimators = new Animator[2];
        handScales = new Vector3[2];
        handMiddles = new Vector3[2];

        for (int i = 0; i < 2; i++)
        {
            GameObject hand = Instantiate(models[i], transform);
            hand.name = (i == 0 ? "Left" : "Right") + " Hand (controls)";
            foreach (MonoBehaviour script in hand.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(script);   // no controller input
            foreach (Transform part in hand.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = LayerMask.NameToLayer("UI");

            // Measure the hand while it's not turned or scaled: its middle (its pivot is at the wrist) and its longest side.
            hand.transform.localRotation = Quaternion.identity;
            hand.transform.localScale = Vector3.one;
            Bounds bounds = new Bounds();
            bool first = true;
            foreach (Renderer r in hand.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.sortingOrder = 1;
                Vector3 middle = hand.transform.InverseTransformPoint(r.bounds.center);
                Vector3 size = transform.InverseTransformVector(r.bounds.size);
                Bounds part = new Bounds(middle, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)));
                if (first) bounds = part;
                else bounds.Encapsulate(part);
                first = false;
            }
            float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            handScales[i] = Vector3.one * handSize / longest;
            handMiddles[i] = bounds.center;

            hand.transform.localRotation = Quaternion.Euler(rotations[i]);
            hands[i] = hand.transform;
            handAnimators[i] = hand.GetComponentInChildren<Animator>();
            handAnimators[i].updateMode = AnimatorUpdateMode.UnscaledTime;   // keeps moving in the pause menu
            hand.SetActive(false);
        }

        caption = MakeText("Controls Caption", clip);
        caption.fontSize = 84f;
        caption.alignment = TextAlignmentOptions.Center;
        caption.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        caption.rectTransform.sizeDelta = new Vector2(2000f, 120f);
        caption.gameObject.SetActive(false);
        grabCaptionWidth = caption.GetPreferredValues(grabCaption).x;
        dropCaptionWidth = caption.GetPreferredValues(dropCaption).x;
    }

    // ---------- Pages ----------

    void ShowPage(int index)
    {
        page = index;
        selected = -1;
        doSelectedAt = -1f;
        leaving = false;
        timer = 0f;
        creditsTime = 0f;
        handsTime = 0f;

        for (int p = 0; p < pages.Length; p++)
        {
            foreach (Row row in pageRows[p])
            {
                row.size = row.sizeSpeed = 0f;
                row.swing = row.swingSpeed = 0f;
                row.fly = flyIn ? -flyDistance : 0f;
                row.text.color = cream;
                row.text.gameObject.SetActive(p == page);
                if (row.area != null) row.area.gameObject.SetActive(false);   // switched on once it has grown in
            }
        }

        PageContent content = pages[page].content;
        if (creditsViewport != null) creditsViewport.gameObject.SetActive(content == PageContent.Credits);
        if (hands != null)
        {
            hands[0].gameObject.SetActive(content == PageContent.Controls);
            hands[1].gameObject.SetActive(content == PageContent.Controls);
            caption.gameObject.SetActive(content == PageContent.Controls);
        }
    }

    // An option was clicked: it turns cream with teal text, and a moment later it does its thing.
    void Select(int row)
    {
        if (!started || hiding || leaving || doSelectedAt >= 0f) return;
        selected = row;
        pageRows[page][row].text.color = teal;
        doSelectedAt = Time.unscaledTime + selectDelay;
    }

    void DoSelected()
    {
        doSelectedAt = -1f;
        Option option = pageRows[page][selected].option;
        option.onSelected.Invoke();
        if (option.goesBack && history.Count > 0) GoTo(history.Pop(), false);
        else if (option.opensPage != "") OpenPage(option.opensPage);
    }

    // The rows fly away to the left, then the page with this name flies in.
    public void OpenPage(string pageName)
    {
        for (int p = 0; p < pages.Length; p++)
            if (pages[p].name == pageName) GoTo(p, true);
    }

    void GoTo(int target, bool remember)
    {
        if (target == page || leaving || hiding) return;
        if (remember) history.Push(page);
        nextPage = target;
        leaving = true;
        timer = 0f;
        PatternsAudio.Save();
    }

    // Shrinks the rows away and fades out the logo (when the experience starts or the game is resumed).
    public void Hide()
    {
        hiding = true;
        PatternsAudio.Save();
    }

    // ---------- Every frame ----------

    void Update()
    {
        float dt = Time.unscaledDeltaTime;   // real time, so it also moves in the pause menu (where time is stopped)

        if (!started && LogoIsReady())
        {
            started = true;
            timer = 0f;
        }
        if (started) timer += dt;
        if (hiding) fade = Mathf.MoveTowards(fade, 0f, dt * 2.5f);
        if (doSelectedAt >= 0f && Time.unscaledTime >= doSelectedAt && !hiding) DoSelected();

        List<Row> rows = pageRows[page];
        if (leaving && timer > (rows.Count - 1) * flyStagger + flyTime)
        {
            flyIn = true;
            ShowPage(nextPage);
        }

        boxCount = 0;
        bridgeCount = 0;
        inkCount = 0;
        PlaceRows(dt);
        PlaceBallAndBridges(dt);
        DrawUnderline();
        SendToShader();
    }

    bool LogoIsReady()
    {
        if (logoVideo.isPlaying) return logoVideo.time >= menuAppearsAt;
        return Time.unscaledTime - videoStartedAt > menuAppearsAt + 2f;   // the video doesn't play: don't wait for it forever
    }

    void PlaceRows(float dt)
    {
        List<Row> rows = pageRows[page];
        int count = rows.Count;
        PageContent content = pages[page].content;
        float rowTop = top + pillHeight * 0.5f;

        for (int i = 0; i < count; i++)
        {
            Row row = rows[i];

            // Grow in one after the other, shrink away when the page leaves or the menu hides (bottom row first).
            bool there;
            if (hiding) there = fade > 0.1f + i * 0.6f / Mathf.Max(1, count - 1);
            else if (leaving) there = timer < i * flyStagger + flyTime * 0.5f;
            else there = started && timer >= i * (flyIn ? flyStagger : appearStagger);
            Spring(ref row.size, ref row.sizeSpeed, there ? 1f : 0f, 9f, 0.45f, dt);
            float size = Mathf.Max(0f, row.size);

            // Fly away to the left (slow, then fast), or in from the left with a little goopy overshoot.
            float t = Mathf.Clamp01((timer - i * flyStagger) / flyTime);
            if (leaving) row.fly = -flyDistance * t * t * t;
            else if (flyIn && started) row.fly = -flyDistance * (1f - EaseOutBack(t));
            else row.fly = 0f;

            // Options swing out to the right while you point at them, and stay out once picked.
            if (row.option != null)
            {
                bool swingOut = (row.area.hovered || i == selected) && !hiding && !leaving;
                Spring(ref row.swing, ref row.swingSpeed, swingOut ? swing : 0f, swingSpeed, swingDamping, dt);
            }

            // Stack the rows under each other, with a thin line between them.
            row.x = left + row.halfWidth;
            row.y = rowTop - row.halfHeight;
            rowTop = row.y - row.halfHeight - (rowSpacing - pillHeight);
            row.shape = new Vector4(row.x + row.fly + row.swing, row.y, row.halfWidth * size, row.halfHeight * size);
            AddBox(row.shape, row.corner * size, row.option != null && i == selected);   // the picked option is cream

            if (row.option != null) PlaceOption(row, i, size);
            else if (row.slider >= 0) PlaceSlider(row, size, dt);
            else if (content == PageContent.Credits) PlaceCredits(row, size, dt);
            else PlaceTextCard(row, size);
            if (content == PageContent.Controls && i == 0) PlaceHands(row, size, dt);
        }
    }

    void PlaceOption(Row row, int index, float size)
    {
        row.text.rectTransform.localPosition = OnCanvas(row.shape.x - row.halfWidth + padding, row.y);
        row.text.alpha = Mathf.Clamp01(size * 1.5f - 0.5f) * fade;

        row.area.transform.localPosition = OnCanvas(row.shape.x, row.y);
        ((RectTransform)row.area.transform).sizeDelta = new Vector2(row.halfWidth * 2f + swing, pillHeight) * canvasScale;   // a bit wider, so it stays hovered while it swings
        SetClickable(row.area, size);
        if (row.area.clicked)
        {
            row.area.clicked = false;
            Select(index);
        }
    }

    // You can only point at a row once it has grown in, and not while the page is leaving.
    void SetClickable(MenuHitArea area, float size)
    {
        bool clickable = !leaving && !hiding && size > 0.6f;
        if (area.gameObject.activeSelf != clickable) area.gameObject.SetActive(clickable);
    }

    void PlaceTextCard(Row row, float size)
    {
        row.text.rectTransform.localPosition = OnCanvas(row.shape.x, row.shape.y);
        row.text.alpha = Mathf.Clamp01(size * 2f - 1f) * fade;
    }

    // A volume slider: its name and percentage, a track, the filled part and a knob. Point at it and hold the trigger to drag.
    void PlaceSlider(Row row, float size, float dt)
    {
        float trackLeft = row.shape.x - row.halfWidth + padding;
        float trackRight = row.shape.x + row.halfWidth - padding;
        float trackY = row.y - row.halfHeight + 0.12f;

        // Held: the knob goes where the pointer's ray hits the menu.
        if (row.area.GetRay(out Vector3 from, out Vector3 direction))
        {
            Plane menuPlane = new Plane(transform.forward, transform.position);
            if (menuPlane.Raycast(new Ray(from, direction), out float distance))
            {
                Vector3 point = transform.InverseTransformPoint(from + direction * distance);
                SetVolume(row.slider, Mathf.InverseLerp(trackLeft, trackRight, point.x));
            }
        }
        float value = GetVolume(row.slider);

        int percent = Mathf.RoundToInt(value * 100f);
        if (percent != row.shownPercent)   // only make a new text when the number changes
        {
            row.shownPercent = percent;
            row.text.text = sliderNames[row.slider] + ": " + percent + "%";
        }
        row.text.rectTransform.localPosition = OnCanvas(trackLeft, row.y + row.halfHeight - 0.07f);
        row.text.alpha = Mathf.Clamp01(size * 2f - 1f) * fade;

        row.area.transform.localPosition = OnCanvas(row.shape.x, row.y);
        ((RectTransform)row.area.transform).sizeDelta = new Vector2(row.halfWidth * 2f, row.halfHeight * 2f) * canvasScale;
        SetClickable(row.area, size);

        bool pointedAt = row.area.hovered || row.area.holder != null;
        Spring(ref row.knob, ref row.knobSpeed, pointedAt ? 1f : 0f, 14f, 0.5f, dt);
        float shown = Mathf.Clamp01(size * 2f - 1f);
        float knobX = Mathf.Lerp(trackLeft, trackRight, value);
        AddInk(new Vector2(trackLeft, trackY), new Vector2(trackRight, trackY), trackRadius, true, 0.3f * shown);   // the track
        AddInk(new Vector2(trackLeft, trackY), new Vector2(knobX, trackY), trackRadius, true, shown);               // the filled part
        AddInk(new Vector2(knobX, trackY), new Vector2(knobX, trackY), knobRadius * (1f + 0.3f * row.knob) * shown, true, shown);
    }

    float GetVolume(int slider)
    {
        if (slider == 0) return PatternsAudio.GetMaster();
        return PatternsAudio.Get((AudioChannel)(slider - 1));
    }

    void SetVolume(int slider, float value)
    {
        value = Mathf.Round(value * 100f) / 100f;   // whole percentages
        if (value == GetVolume(slider)) return;
        if (slider == 0) PatternsAudio.SetMaster(value);
        else PatternsAudio.Set((AudioChannel)(slider - 1), value);
    }

    // The credits text rolls up slowly inside its card, and starts over once it has all gone by.
    void PlaceCredits(Row row, float size, float dt)
    {
        creditsViewport.localPosition = OnCanvas(row.shape.x, row.shape.y);
        creditsViewport.sizeDelta = new Vector2(Mathf.Max(0f, row.shape.z - cardPadding), Mathf.Max(0f, row.shape.w - cardPadding * 0.6f)) * 2f * canvasScale;
        creditsText.alpha = Mathf.Clamp01(size * 2f - 1f) * fade;

        creditsTime += dt;
        float viewHeight = (creditsHeight - cardPadding * 1.2f) * canvasScale;
        float textHeight = creditsText.rectTransform.sizeDelta.y;
        float rolled = Mathf.Max(0f, creditsTime - creditsWait) * creditsSpeed * canvasScale;
        float offset = rolled;
        // After the first time, the credits come in again from the bottom.
        if (rolled > textHeight) offset = (rolled - textHeight) % (textHeight + viewHeight) - viewHeight;
        if (textHeight <= viewHeight) offset = 0f;
        creditsText.rectTransform.anchoredPosition = new Vector2(0f, offset);
    }

    // The two hands next to the controls text: they squeeze (grab), hold, and let go (drop), over and over.
    void PlaceHands(Row card, float size, float dt)
    {
        handsTime += dt;
        float t = (handsTime % gripCycle) / gripCycle;   // 0 to 1 through one grab
        float grip;
        if (t < 0.25f) grip = 0f;                                              // open
        else if (t < 0.35f) grip = Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.1f);   // squeezing
        else if (t < 0.75f) grip = 1f;                                         // holding
        else if (t < 0.85f) grip = Mathf.SmoothStep(1f, 0f, (t - 0.75f) / 0.1f);   // letting go
        else grip = 0f;
        bool grabbing = t >= 0.25f && t < 0.75f;

        for (int i = 0; i < 2; i++)
        {
            float x = handsCentre.x + (i == 0 ? -0.5f : 0.5f) * handsApart + card.fly;
            Vector3 scale = handScales[i] * Mathf.Max(0.001f, size);
            hands[i].localScale = scale;
            // Put the hand down by its middle, not by its wrist.
            hands[i].localPosition = new Vector3(x, handsCentre.y, -0.3f) - hands[i].localRotation * Vector3.Scale(handMiddles[i], scale);
            handAnimators[i].SetFloat("Grip", grip);
            handAnimators[i].SetFloat("Trigger", 0f);
        }

        // The caption under the hands: cream on teal, and the other way round while grabbing (like a picked option).
        float y = handsCentre.y - handSize * 0.58f;
        caption.text = grabbing ? grabCaption : dropCaption;
        caption.color = grabbing ? teal : cream;
        caption.alpha = Mathf.Clamp01(size * 2f - 1f) * fade;
        caption.rectTransform.localPosition = OnCanvas(handsCentre.x + card.fly, y);
        float halfWidth = (grabbing ? grabCaptionWidth : dropCaptionWidth) / canvasScale * 0.5f + padding;
        AddBox(new Vector4(handsCentre.x + card.fly, y, halfWidth * size, pillHeight * 0.5f * size), pillHeight * 0.5f * size, grabbing);
    }

    // The ball the top row hangs from, and the goo strings between the rows.
    // Each end of a string is stuck to its row, so when a row moves its strings stretch (and snap if pulled too far).
    void PlaceBallAndBridges(float dt)
    {
        List<Row> rows = pageRows[page];
        bool ballThere = started && !(hiding && fade < 0.2f);
        Spring(ref ball, ref ballSpeed, ballThere ? 1f : 0f, 9f, 0.45f, dt);
        Vector2 ballCentre = new Vector2(left + ballOffset.x, top + ballOffset.y);
        bool topPicked = selected == 0;   // then the ball is cream too
        balls[0] = new Vector4(ballCentre.x, ballCentre.y, ballRadius * Mathf.Max(0f, ball), topPicked ? 1f : 0f);
        if (rows.Count == 0) return;

        // The ball to the top-left of the first row.
        Row first = rows[0];
        float corner = Mathf.Min(first.corner, first.halfHeight);
        Vector2 end = new Vector2(first.shape.x - first.shape.z + corner + bridgeInset, first.shape.y + first.shape.w - corner);
        Vector2 restEnd = new Vector2(first.x - first.halfWidth + corner + bridgeInset, first.y + first.halfHeight - corner);
        AddBridge(ballCentre, end, Vector2.Distance(ballCentre, restEnd), Mathf.Min(1f, first.size), topPicked);

        // Two strings from every row to the row above it: one near each end.
        for (int i = 1; i < rows.Count; i++)
        {
            Row lower = rows[i];
            Row upper = rows[i - 1];
            float lowerCorner = Mathf.Min(lower.corner, lower.halfHeight);
            float upperCorner = Mathf.Min(upper.corner, upper.halfHeight);
            for (int side = -1; side <= 1; side += 2)
            {
                float along = side * (lower.halfWidth - bridgeInset - lowerCorner * 0.6f);
                Vector2 bottomEnd = new Vector2(lower.shape.x + along, lower.shape.y + lower.shape.w - lowerCorner);
                Vector2 bottomRest = new Vector2(lower.x + along, lower.y + lower.halfHeight - lowerCorner);
                // Straight above it on the upper row (but not past its ends).
                float onUpper = Mathf.Clamp(lower.x + along - upper.x, -upper.halfWidth + upperCorner, upper.halfWidth - upperCorner);
                Vector2 topEnd = new Vector2(upper.shape.x + onUpper, upper.shape.y - upper.shape.w + upperCorner);
                Vector2 topRest = new Vector2(upper.x + onUpper, upper.y - upper.halfHeight + upperCorner);
                AddBridge(bottomEnd, topEnd, Vector2.Distance(bottomRest, topRest), Mathf.Min(lower.size, upper.size), false);
            }
        }
    }

    // A line under the end of the picked option's text, growing as it swings out.
    void DrawUnderline()
    {
        if (selected < 0) return;
        Row row = pageRows[page][selected];
        float textLeft = row.shape.x - row.halfWidth + padding;
        float textRight = textLeft + row.textWidth;
        float grow = Mathf.Clamp01(row.swing / swing) * Mathf.Clamp01(row.size);
        float y = row.shape.y - pillHeight * 0.27f;
        float lineStart = Mathf.Lerp(textRight, textRight - row.textWidth * 0.42f, grow);
        AddInk(new Vector2(lineStart, y), new Vector2(textRight, y), pillHeight * 0.05f * grow, false, 1f);
    }

    // ---------- The shapes for the shader ----------

    void AddBox(Vector4 shape, float corner, bool cream)
    {
        if (boxCount == boxes.Length) return;
        boxes[boxCount] = shape;
        boxInfo[boxCount] = new Vector4(corner, cream ? 1f : 0f, 0f, 0f);
        boxCount++;
    }

    // A line drawn on top (the slider and the underline): light = cream, otherwise teal.
    void AddInk(Vector2 from, Vector2 to, float radius, bool light, float opacity)
    {
        if (inkCount == inks.Length) return;
        inks[inkCount] = new Vector4(from.x, from.y, to.x, to.y);
        inkInfo[inkCount] = new Vector4(radius, light ? 1f : 0f, opacity, 0f);
        inkCount++;
    }

    // A goo string: it gets thinner when stretched, and snaps when it's much longer than it was.
    void AddBridge(Vector2 from, Vector2 to, float restLength, float shown, bool cream)
    {
        if (bridgeCount == bridges.Length) return;
        float length = Vector2.Distance(from, to);
        restLength = Mathf.Max(0.05f, restLength);
        float thin = Mathf.Clamp(Mathf.Sqrt(restLength / Mathf.Max(restLength, length)), 0.45f, 1f);
        float snap = 1f - Mathf.Clamp01((length / restLength - 2.6f) / 0.8f);
        bridges[bridgeCount] = new Vector4(from.x, from.y, to.x, to.y);
        bridgeInfo[bridgeCount] = new Vector4(bridgeRadius * thin * snap * Mathf.Clamp01(shown), cream ? 1f : 0f, 0f, 0f);
        bridgeCount++;
    }

    void SendToShader()
    {
        Transform quad = goo.transform;
        gooBlock.SetVector("_Rect", new Vector4(quad.localPosition.x, quad.localPosition.y, quad.localScale.x, quad.localScale.y));
        gooBlock.SetVectorArray("_Boxes", boxes);
        gooBlock.SetVectorArray("_BoxInfo", boxInfo);
        gooBlock.SetFloat("_BoxCount", boxCount);
        gooBlock.SetVectorArray("_Balls", balls);
        gooBlock.SetFloat("_BallCount", 1f);
        gooBlock.SetVectorArray("_Bridges", bridges);
        gooBlock.SetVectorArray("_BridgeInfo", bridgeInfo);
        gooBlock.SetFloat("_BridgeCount", bridgeCount);
        gooBlock.SetVectorArray("_Inks", inks);
        gooBlock.SetVectorArray("_InkInfo", inkInfo);
        gooBlock.SetFloat("_InkCount", inkCount);
        gooBlock.SetVector("_Clip", new Vector4(clipCentre.x, clipCentre.y, clipHalf.x, clipHalf.y));
        gooBlock.SetColor("_BackColor", teal);
        gooBlock.SetColor("_FrontColor", cream);
        gooBlock.SetColor("_InkColor", teal);
        gooBlock.SetFloat("_Goo", gooeyness);
        gooBlock.SetFloat("_PillGoo", pillGooeyness);
        gooBlock.SetFloat("_Alpha", fade);
        goo.SetPropertyBlock(gooBlock);

        if (logo != null)
        {
            logo.GetPropertyBlock(logoBlock);
            logoBlock.SetColor("_BaseColor", new Color(1f, 1f, 1f, fade));
            logo.SetPropertyBlock(logoBlock);
        }
    }

    // ---------- Motion ----------

    // Goes past 1 a little and comes back (for flying in).
    static float EaseOutBack(float t)
    {
        float v = t - 1f;
        return 1f + 2.4f * v * v * v + 1.4f * v * v;
    }

    // Moves a value towards a target like a spring: 'speed' is how fast, a 'damping' below 1 overshoots a bit.
    static void Spring(ref float value, ref float velocity, float target, float speed, float damping, float dt)
    {
        dt = Mathf.Min(dt, 1f / 30f);   // a long frame (a hitch) can't make it fly off
        velocity += (speed * speed * (target - value) - 2f * damping * speed * velocity) * dt;
        value += velocity * dt;
    }
}
