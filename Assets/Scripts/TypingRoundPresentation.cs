using TMPro;
using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
internal sealed class TypingRoundPresentation
{
    public static readonly Color Paper = new Color32(243, 242, 233, 255);
    private static readonly Color White = new Color32(255, 254, 250, 255);
    private static readonly Color Ink = new Color32(27, 49, 45, 255);
    private static readonly Color Muted = new Color32(75, 101, 91, 255);
    private static readonly Color Teal = new Color32(18, 107, 89, 255);
    private static readonly Color Mint = new Color32(229, 241, 233, 255);
    private static readonly Color Border = new Color32(219, 229, 219, 255);
    private static readonly Color Apricot = new Color32(255, 224, 199, 255);
    private static readonly Color Red = new Color32(155, 50, 41, 255);

    private readonly Sprite rounded = Resources.Load<Sprite>("TypingPanel");
    private readonly TMP_FontAsset font;
    private readonly RectTransform root;
    private readonly RectTransform oldFrame;
    private RectTransform board;
    [SerializeField] private RectTransform prompt;
    [SerializeField] private RectTransform guide;
    [SerializeField] private RectTransform countdown;
    [SerializeField] private RectTransform result;
    [SerializeField] private TextMeshProUGUI questionPosition;
    [SerializeField] private TextMeshProUGUI healthValue;
    [SerializeField] private TextMeshProUGUI streakValue;
    [SerializeField] private TextMeshProUGUI keyValue;
    [SerializeField] private Image healthFill;

    [SerializeField] private TextMeshProUGUI heading;
    [SerializeField] private TextMeshProUGUI returnHint;
    [SerializeField] private Image headerSurface;

    public bool IsBound => prompt != null && heading != null && returnHint != null && headerSurface != null
        && questionPosition != null && countdown != null && result != null && guide != null
        && healthValue != null && streakValue != null && keyValue != null && healthFill != null;

    public TypingRoundPresentation(Image backdrop, TMP_FontAsset font)
    {
        this.font = font;
        oldFrame = (RectTransform)backdrop.transform.parent;
        var canvas = backdrop.GetComponentInParent<Canvas>();
        canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform surface = backdrop.rectTransform;
        surface.SetParent(canvas.transform, false);
        surface.SetAsFirstSibling();
        Stretch(surface);
        backdrop.sprite = null;
        backdrop.type = Image.Type.Simple;
        backdrop.color = Paper;
        backdrop.raycastTarget = false;

        root = NewRect("Round layout", canvas.transform);
        Stretch(root);
        heading = LayoutLabel("Round title", root, "タイピング練習",
            -243, 491, 810, 55, 42, TextAlignmentOptions.MidlineLeft, Ink, FontStyles.Bold);
        heading.richText = false;
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 26;
        heading.fontSizeMax = 42;
        returnHint = LayoutLabel("Return hint", root, "Esc  タイトルへ", 476, 491, 284, 44, 27,
            TextAlignmentOptions.MidlineRight, Muted);
        headerSurface = AddShape("Header surface", root, 0, 491, 1290, 65, White);
        headerSurface.transform.SetAsFirstSibling();
    }

    public void Prepare(Image backdrop, CreatorProject project, bool returnsToCreator)
    {
        bool custom = project != null;
        backdrop.color = custom && ColorUtility.TryParseHtmlString(project.backgroundColor, out Color color) ? color : Paper;
        heading.text = custom ? project.title : "タイピング練習";
        heading.rectTransform.anchoredPosition = new Vector2(custom ? -225 : -243, 491);
        returnHint.text = returnsToCreator ? "Esc  作成画面へ" : "Esc  タイトルへ";
        headerSurface.gameObject.SetActive(custom);
        questionPosition.gameObject.SetActive(custom);
        prompt.gameObject.SetActive(false);
        guide.gameObject.SetActive(false);
        result.gameObject.SetActive(false);
        countdown.gameObject.SetActive(true);
    }

    public void ArrangeStats(TextMeshProUGUI score, TextMeshProUGUI time, Slider health, Slider streak)
    {
        RectTransform scoreCard = AddCard("Score card", -495, "スコア", White);
        PlaceText(score, scoreCard, 0, -24, 248, 60, 54, TextAlignmentOptions.MidlineLeft, Ink, FontStyles.Bold);
        RectTransform timerCard = AddCard("Time card", -165, "残り時間", Mint);
        PlaceText(time, timerCard, 0, -24, 248, 60, 54, TextAlignmentOptions.MidlineLeft, Teal, FontStyles.Bold);
        RectTransform lifeCard = AddCard("Life card", 165, "ライフ", White);
        healthValue = LayoutLabel("Life value", lifeCard, "", 0, -11, 248, 48, 39, TextAlignmentOptions.MidlineLeft, Ink, FontStyles.Bold);
        healthFill = ArrangeSlider(health, lifeCard, Teal);
        RectTransform streakCard = AddCard("Streak card", 495, "連続正解", White);
        streakValue = LayoutLabel("Streak value", streakCard, "", 0, -11, 248, 48, 39, TextAlignmentOptions.MidlineLeft, Ink, FontStyles.Bold);
        ArrangeSlider(streak, streakCard, Teal);
    }

    public void ArrangePrompt(TextMeshProUGUI question, TextMeshProUGUI reading, TextMeshProUGUI romaji)
    {
        board = AddShape("Practice card", root, 0, 61, 1290, 439, White).rectTransform;
        prompt = NewRect("Prompt", board);
        Stretch(prompt);
        PlaceText(reading, prompt, 0, 150, 1118, 72, 38, TextAlignmentOptions.Midline, Muted, minimum: 24);
        PlaceText(question, prompt, 0, 65, 1120, 132, 82, TextAlignmentOptions.Midline, Ink, FontStyles.Bold, minimum: 28);
        AddShape("Prompt divider", prompt, 0, -24, 1080, 2, Border, roundedCorners: false);
        PlaceText(romaji, prompt, 0, -114, 1118, 150, 55, TextAlignmentOptions.Midline, Ink, FontStyles.Bold, minimum: 26);
        romaji.characterSpacing = 3;
        question.richText = false;
        reading.richText = false;
        questionPosition = LayoutLabel("Question number", prompt, "", 490, 193, 220, 31, 22, TextAlignmentOptions.MidlineRight, Muted);
        prompt.gameObject.SetActive(false);
    }

    public void ArrangeGuide(Image hand)
    {
        guide = AddShape("Key guide", root, 0, -347, 720, 254, White).rectTransform;
        Place(hand.rectTransform, guide, -91, 0, 474, 229);
        hand.raycastTarget = false;
        LayoutLabel("Next key caption", guide, "次のキー", 230, 53, 170, 36, 27, TextAlignmentOptions.Midline, Muted);
        RectTransform key = AddShape("Key cap", guide, 230, -31, 104, 103, Apricot).rectTransform;
        keyValue = LayoutLabel("Next key", key, "", 0, 0, 96, 93, 53, TextAlignmentOptions.Midline, Ink, FontStyles.Bold);
        guide.gameObject.SetActive(false);
        oldFrame.gameObject.SetActive(false);
    }

    public void ArrangeOverlays(TextMeshProUGUI count, TextMeshProUGUI status)
    {
        countdown = NewRect("Countdown content", board);
        Stretch(countdown);
        LayoutLabel("Countdown caption", countdown, "開始まで", 0, 87, 320, 55, 32, TextAlignmentOptions.Midline, Muted);
        var disc = AddShape("Countdown tile", countdown, 0, -31, 178, 158, Mint).rectTransform;
        PlaceText(count, disc, 0, 0, 160, 154, 104, TextAlignmentOptions.Midline, Teal, FontStyles.Bold);
        result = NewRect("Round result", board);
        Stretch(result);
        PlaceText(status, result, 0, 0, 1060, 290, 72, TextAlignmentOptions.Midline, Ink, FontStyles.Bold, minimum: 30);
        result.gameObject.SetActive(false);
    }

    public void ShowPrompt()
    {
        countdown.gameObject.SetActive(false);
        prompt.gameObject.SetActive(true);
    }

    public void ShowResult()
    {
        countdown.gameObject.SetActive(false);
        prompt.gameObject.SetActive(false);
        result.gameObject.SetActive(true);
    }

    public void UpdateCounters(int hp, int healthLimit, int streak, int streakLimit)
    {
        healthValue.text = hp + " / " + healthLimit;
        streakValue.text = streak + " / " + streakLimit;
        healthFill.color = hp <= healthLimit / 3 ? Red : Teal;
    }

    public void UpdateTime(TextMeshProUGUI label, int seconds)
    {
        label.text = seconds + "<size=52%> 秒</size>";
        label.color = seconds <= 10 ? Red : Teal;
    }

    public void UpdatePosition(int index, int count, CreatorMode mode)
    {
        if (questionPosition != null)
        {
            string unit = mode == CreatorMode.LongPassage ? " 文" : mode == CreatorMode.EnglishWords ? " 語" : " 問";
            questionPosition.text = index + " / " + count + unit;
        }
    }

    public void ShowKey(string next)
    {
        guide.gameObject.SetActive(next.Length != 0);
        keyValue.text = next.ToUpperInvariant();
    }

    private RectTransform AddCard(string name, float x, string caption, Color color)
    {
        RectTransform card = AddShape(name, root, x, 388, 300, 128, color).rectTransform;
        LayoutLabel(caption, card, caption, 0, 37, 248, 31, 25, TextAlignmentOptions.MidlineLeft, Muted);
        return card;
    }

    private Image ArrangeSlider(Slider slider, RectTransform card, Color color)
    {
        var track = (RectTransform)slider.transform;
        Place(track, card, 0, -45, 248, 11);
        foreach (Transform child in track)
        {
            child.gameObject.SetActive(false);
        }
        var rail = AddShape("Track", track, 0, 0, 248, 11, Border);
        rail.pixelsPerUnitMultiplier = 4.5f;
        // The slider sets the fill anchors relative to a track-sized container.
        var fill = AddShape("Fill", rail.rectTransform, 0, 0, 248, 11, color);
        Stretch(fill.rectTransform);
        fill.pixelsPerUnitMultiplier = 4.5f;
        slider.fillRect = fill.rectTransform;
        return fill;
    }

    private Image AddShape(string name, Transform parent, float x, float y, float width, float height, Color color, bool roundedCorners = true)
    {
        var shape = NewRect(name, parent);
        Place(shape, parent, x, y, width, height);
        var image = shape.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (roundedCorners && rounded != null)
        {
            image.sprite = rounded;
            image.type = Image.Type.Sliced;
        }
        return image;
    }

    private TextMeshProUGUI LayoutLabel(string name, Transform parent, string text, float x, float y,
        float width, float height, int size, TextAlignmentOptions alignment, Color color, FontStyles style = FontStyles.Normal)
    {
        var label = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        PlaceText(label, parent, x, y, width, height, size, alignment, color, style);
        return label;
    }

    private static void PlaceText(TextMeshProUGUI label, Transform parent, float x, float y, float width, float height,
        int size, TextAlignmentOptions alignment, Color color, FontStyles style = FontStyles.Normal, int minimum = 0)
    {
        Place(label.rectTransform, parent, x, y, width, height);
        label.alignment = alignment;
        label.color = color;
        label.fontSize = size;
        label.fontStyle = style;
        label.enableAutoSizing = minimum > 0;
        label.fontSizeMin = minimum > 0 ? minimum : size;
        label.fontSizeMax = size;
        label.textWrappingMode = minimum > 0 ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        label.overflowMode = minimum > 0 ? TextOverflowModes.Truncate : TextOverflowModes.Overflow;
        label.raycastTarget = false;
        label.margin = Vector4.zero;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Place(RectTransform rect, Transform parent, float x, float y, float width, float height)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
