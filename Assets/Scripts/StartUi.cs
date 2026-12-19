using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class StartUi : MonoBehaviour
{
    private static readonly Color Paper = new Color32(243, 242, 233, 255);
    private static readonly Color Surface = new Color32(255, 254, 249, 255);
    private static readonly Color Ink = new Color32(27, 49, 45, 255);
    private static readonly Color Quiet = new Color32(74, 96, 87, 255);
    private static readonly Color Teal = new Color32(18, 107, 89, 255);
    private static readonly Color Tint = new Color32(227, 239, 230, 255);
    private static readonly Color Apricot = new Color32(238, 139, 67, 255);

    [SerializeField] private Font creatorFont;
    [SerializeField] private Button creatorButton;
    [SerializeField] private Button englishPracticeButton;
    [SerializeField] private Button longPracticeButton;

    private Font displayFont;
    private Sprite roundedSprite;

    private void BuildLayout()
    {
        displayFont = creatorFont != null ? creatorFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var practice = GetComponent<Button>();
        Canvas canvas = GetComponentInParent<Canvas>();
        RectTransform backdrop = Rect("Title Screen", canvas.transform, Vector2.zero, Vector2.zero);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.gameObject.AddComponent<Image>().color = Paper;

        roundedSprite = Resources.Load<Sprite>("TypingPanel");
        Panel("Title Shadow", backdrop, new Vector2(0, -6), new Vector2(760, 402),
            new Color32(27, 49, 45, 15));
        RectTransform card = Panel("Title Card", backdrop, Vector2.zero, new Vector2(760, 402), Surface);
        Panel("Title Accent", card, new Vector2(-315, 132), new Vector2(36, 5), Apricot);
        Label("Title", card, "タイピングゲーム", 37, Ink, new Vector2(-179, 91), new Vector2(306, 55),
            TextAnchor.MiddleLeft);
        Text description = Label("Title Description", card, "ローマ字入力を練習したり、\n自分の問題集を作ったりできます。",
            17, Quiet, new Vector2(-179, 34), new Vector2(306, 54), TextAnchor.MiddleLeft, bold: false);
        description.lineSpacing = 1.18f;

        Transform originalLayout = transform.parent;
        transform.SetParent(card, false);
        ConfigureButton(practice, "練習する", new Vector2(-179, -42), Teal, Color.white);
        if (originalLayout != canvas.transform)
        {
            originalLayout.gameObject.SetActive(false);
        }

        RectTransform creatorRect = Rect("Creator Button", card, Vector2.zero, Vector2.zero);
        Image creatorSurface = creatorRect.gameObject.AddComponent<Image>();
        Button creator = creatorButton = creatorRect.gameObject.AddComponent<Button>();
        creator.targetGraphic = creatorSurface;
        ConfigureButton(creator, "作成する", new Vector2(-179, -107), Tint, Ink);
        BuildPracticePreview(card);

        ArrangePracticeChoices(card);
    }

    private void ArrangePracticeChoices(RectTransform card)
    {
        displayFont = creatorFont != null ? creatorFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        roundedSprite = Resources.Load<Sprite>("TypingPanel");
        Button practice = GetComponent<Button>();
        ResizePracticeButton(practice, "日本語の練習", -22);
        englishPracticeButton = MakePracticeButton("English Practice Button", "英単語の練習", card, -67);
        longPracticeButton = MakePracticeButton("Long Practice Button", "長文の練習", card, -112);
        ResizePracticeButton(creatorButton, "作成する", -162);
        var ordered = new[] { practice, englishPracticeButton, longPracticeButton, creatorButton };
        for (int i = 0; i < ordered.Length; i++)
        {
            Navigation navigation = ordered[i].navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnUp = i > 0 ? ordered[i - 1] : null;
            navigation.selectOnDown = i < ordered.Length - 1 ? ordered[i + 1] : null;
            ordered[i].navigation = navigation;
        }
    }

    private Button MakePracticeButton(string name, string title, RectTransform card, int y)
    {
        RectTransform rect = Rect(name, card, Vector2.zero, Vector2.zero);
        Image surface = rect.gameObject.AddComponent<Image>();
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        ConfigureButton(button, title, new Vector2(-179, y), Tint, Ink);
        ResizePracticeButton(button, title, y);
        return button;
    }

    private static void ResizePracticeButton(Button button, string title, int y)
    {
        var rect = (RectTransform)button.transform;
        Place(rect, new Vector2(-179, y), new Vector2(306, 38));
        Text label = button.GetComponentInChildren<Text>();
        label.text = title;
        Place(label.rectTransform, new Vector2(-10, 0), new Vector2(248, 38));
        if (rect.Find("Action Arrow") is RectTransform arrow)
            Place(arrow, new Vector2(120, 0), new Vector2(30, 38));
    }

#if UNITY_EDITOR
    private void BakePracticeChoicesForEditor()
    {
        if (creatorButton == null) BuildLayout();
        else if (englishPracticeButton == null || longPracticeButton == null)
            ArrangePracticeChoices((RectTransform)transform.parent);
    }
#endif

    private void Start()
    {
        Button practice = GetComponent<Button>();
        practice.onClick.AddListener(() => StartPractice(CreatorMode.Japanese));
        englishPracticeButton.onClick.AddListener(() => StartPractice(CreatorMode.EnglishWords));
        longPracticeButton.onClick.AddListener(() => StartPractice(CreatorMode.LongPassage));
        creatorButton.onClick.AddListener(OpenCreator);
        if (CreatorSession.ReturnToEditor)
        {
            OpenCreator();
        }
        else
        {
            EventSystem.current?.SetSelectedGameObject(practice.gameObject);
        }
    }

    private void BuildPracticePreview(RectTransform card)
    {
        RectTransform preview = Panel("Practice Preview", card, new Vector2(181, 0), new Vector2(334, 348), Tint);
        Label("Practice Reading", preview, "がっこう", 16, Quiet, new Vector2(0, 128), new Vector2(264, 24), bold: false);
        Label("Practice Example", preview, "学校", 42, Ink, new Vector2(0, 87), new Vector2(264, 55));

        const string example = "GAKKOU";
        const int nextKey = 1;
        const float keySpacing = 39f;
        for (int index = 0; index < example.Length; index++)
        {
            float x = (index - (example.Length - 1) * 0.5f) * keySpacing;
            Color keyColor = index == nextKey ? Apricot : Surface;
            RectTransform key = Panel("Example Key " + index, preview, new Vector2(x, 29), new Vector2(33, 36), keyColor);
            Label("Key", key, example[index].ToString(), 19, Ink, Vector2.zero, key.sizeDelta);
        }

        RectTransform hands = Rect("Practice Finger Guide", preview, new Vector2(0, -57), new Vector2(260, 116));
        Image guide = hands.gameObject.AddComponent<Image>();
        guide.sprite = Resources.Load<Sprite>("Sprite/leftPinky");
        guide.preserveAspect = true;
        guide.raycastTarget = false;

        Label("Practice Guide Caption", preview, "オレンジ色の指で次のキーを入力", 14, Quiet,
            new Vector2(0, -135), new Vector2(294, 25), bold: false);
    }

    private void ConfigureButton(Button button, string title, Vector2 position, Color background, Color foreground)
    {
        RectTransform rect = (RectTransform)button.transform;
        Place(rect, position, new Vector2(306, 52));
        var image = (Image)button.targetGraphic;
        UseRoundedShape(image);

        ColorBlock colors = button.colors;
        colors.normalColor = background;
        colors.highlightedColor = Color.Lerp(background, Color.white, 0.11f);
        colors.pressedColor = Color.Lerp(background, Ink, 0.22f);
        colors.selectedColor = Color.Lerp(background, Ink, 0.10f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.09f;
        button.colors = colors;

        Text text = button.GetComponentInChildren<Text>();
        if (text == null)
        {
            text = Label("Action Label", rect, title, 22, foreground, Vector2.zero, Vector2.zero);
        }
        SetLabel(text, title, 22, foreground, TextAnchor.MiddleLeft, bold: true);
        Place(text.rectTransform, new Vector2(-10, 0), new Vector2(248, 50));
        Label("Action Arrow", rect, "→", 22, foreground, new Vector2(120, 0), new Vector2(30, 50));
    }

    private void UseRoundedShape(Image image)
    {
        image.sprite = roundedSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1.64f;
    }

    private RectTransform Panel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = Rect(name, parent, position, size);
        Image image = rect.gameObject.AddComponent<Image>();
        UseRoundedShape(image);
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var item = new GameObject(name, typeof(RectTransform));
        item.layer = parent.gameObject.layer;
        var rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        Place(rect, position, size);
        return rect;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = rect.anchorMin;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private Text Label(string name, Transform parent, string value, int size, Color color, Vector2 position,
        Vector2 dimensions, TextAnchor alignment = TextAnchor.MiddleCenter, bool bold = true)
    {
        Text label = Rect(name, parent, position, dimensions).gameObject.AddComponent<Text>();
        SetLabel(label, value, size, color, alignment, bold);
        return label;
    }

    private void SetLabel(Text label, string value, int size, Color color, TextAnchor alignment, bool bold)
    {
        label.font = displayFont;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.color = color;
        label.alignment = alignment;
        label.supportRichText = false;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.text = value;
    }

    private void OpenCreator() => CreatorEditor.Open(creatorFont);

    private void StartPractice(CreatorMode mode)
    {
        CreatorSession.Selected = PracticeLibrary.Build(mode);
        CreatorSession.ReturnToEditor = false;
        SceneManager.LoadScene("Main");
    }
}
