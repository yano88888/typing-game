using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class CreatorEditor : MonoBehaviour
{
    private static readonly Color Ink = new Color32(27, 49, 45, 255);
    private static readonly Color Quiet = new Color32(77, 101, 91, 255);
    private static readonly Color Paper = new Color32(243, 242, 233, 255);
    private static readonly Color Card = new Color32(255, 254, 249, 255);
    private static readonly Color Field = new Color32(246, 247, 239, 255);
    private static readonly Color Neutral = new Color32(231, 238, 222, 255);
    private static readonly Color Line = new Color32(220, 227, 214, 255);
    private static readonly Color Accent = new Color32(18, 107, 89, 255);
    private static readonly Color Play = new Color32(255, 220, 181, 255);
    private static readonly Color Error = new Color32(151, 47, 39, 255);
    private static readonly string[] ColorNames = { "空", "若草", "すみれ", "雲", "アイボリー" };
    private static readonly string[] ColorValues = { "#C9DFF6", "#D2EAD7", "#E7DDF3", "#D3D3D3", "#F3F2E9" };
    private const int MaxQuestionLength = 80;
    private const int MaxReadingLength = 32;
    private const int MaxQuestions = 1000;
    private const int MaxLongTextLength = 160;
    private const int MaxLongReadingLength = 80;
    private const int MaxEnglishLength = 48;
    private static readonly string[] ModeNames = { "日本語", "長文", "英単語" };

    private sealed class Draft
    {
        public readonly CreatorProject Project;
        public readonly string Title;
        public readonly string Questions;
        public readonly string Seconds;
        public readonly bool IsEdited;

        public Draft(CreatorProject project, string title, string questions, string seconds, bool isEdited)
        {
            Project = project;
            Title = title;
            Questions = questions;
            Seconds = seconds;
            IsEdited = isEdited;
        }
    }

    private static CreatorEditor openEditor;
    private static Sprite roundedSurface;
    private static readonly Dictionary<string, Draft> drafts = new Dictionary<string, Draft>();
    private static CreatorProject lastOpened;
    private bool isEdited;
    private Text questionCount;
    private Text questionHint;
    private readonly Button[] modeButtons = new Button[ModeNames.Length];
    private Text draftState;
    private Button insertExample;
    private Coroutine focusRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession()
    {
        openEditor = null;
        roundedSurface = null;
        lastOpened = null;
        drafts.Clear();
    }
    private readonly Button[] colorButtons = new Button[ColorNames.Length];
    private readonly List<GameObject> listItems = new List<GameObject>();
    private Font font;
    private CreatorProject current;
    private IReadOnlyList<CreatorProject> projects = Array.Empty<CreatorProject>();
    private RectTransform savedList;
    private InputField titleInput;
    private InputField questionsInput;
    private InputField timeInput;
    private Text status;
    private Text backgroundFile;
    private Text soundFile;
    private Button removeBackground;
    private Button defaultSound;
    private Button muteSound;
    private Button chooseSound;

    public static void Open(Font font)
    {
        if (openEditor != null)
        {
            return;
        }

        CreatorProject returningDraft = CreatorSession.ReturnToEditor ? CreatorSession.Selected : null;
        CreatorSession.ReturnToEditor = false;
        CreatorSession.Selected = null;
        var overlay = new GameObject("CreatorOverlay", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        openEditor = overlay.AddComponent<CreatorEditor>();
        openEditor.Initialize(font, returningDraft);
    }

    private void Initialize(Font editorFont, CreatorProject returningDraft)
    {
        font = editorFont != null ? editorFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1120, 700);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.2f;
        EventSystem.current?.SetSelectedGameObject(null);

        RectTransform page = Rect("CreatorPage", transform);
        Stretch(page, 0, 0, 0, 0);
        page.gameObject.AddComponent<Image>().color = Paper;
        Vertical(page, new RectOffset(28, 28, 20, 20), 15);

        RectTransform heading = Rect("CreatorHeading", page);
        Size(heading, height: 42);
        Horizontal(heading, 14);
        Size(Label("CreatorHeadingTitle", heading, "タイピングゲームを作る", 32, Ink, bold: true).rectTransform,
            flexibleWidth: 1);
        MakeButton("CreatorBack", heading, "タイトルへ戻る", Card, Ink, Close, width: 161);

        RectTransform columns = Rect("CreatorColumns", page);
        Size(columns, flexibleHeight: 1);
        Horizontal(columns, 14);
        BuildSavedPanel(columns);
        BuildQuestionPanel(columns);
        BuildSettingsPanel(columns);

        RectTransform footer = Rect("CreatorFooter", page);
        Size(footer, height: 48);
        Surface(footer, Card, raycast: false);
        Horizontal(footer, 10, new RectOffset(16, 10, 8, 8));
        var feedback = Rect("CreatorFeedback", footer);
        Size(feedback, flexibleWidth: 1);
        Vertical(feedback, new RectOffset(0, 0, 0, 0), 0);
        draftState = Label("CreatorDraftState", feedback, "", 14, Quiet);
        draftState.verticalOverflow = VerticalWrapMode.Overflow;
        Size(draftState.rectTransform, height: 18);
        status = Label("CreatorStatus", feedback, "", 15, Quiet);
        status.verticalOverflow = VerticalWrapMode.Overflow;
        Size(status.rectTransform, height: 22);
        MakeButton("CreatorPlay", footer, "試遊する", Play, Ink, PlayDraft, width: 128);
        MakeButton("CreatorSave", footer, "保存する", Accent, Color.white, Save, width: 128);

        titleInput.onValueChanged.AddListener(_ => OnInputEdited());
        timeInput.onValueChanged.AddListener(_ => OnInputEdited());
        questionsInput.onValueChanged.AddListener(_ => OnInputEdited());
        RefreshProjects();
        LoadDraft(returningDraft ?? lastOpened ?? CreatorStorage.NewProject(), keepCurrent: false);
        if (returningDraft != null)
        {
            SetStatus("試遊前の編集内容を表示しています。");
        }
    }

    private void BuildSavedPanel(RectTransform parent)
    {
        RectTransform side = Rect("CreatorSidebar", parent);
        Size(side, width: 205);
        Surface(side, Card, raycast: false);
        Vertical(side, new RectOffset(14, 14, 16, 14), 10);
        Size(Label("CreatorSavedHeading", side, "保存したゲーム", 19, Ink, bold: true).rectTransform, height: 29);
        MakeButton("CreatorNew", side, "＋ 新規作成", Neutral, Ink, NewProject, height: 42);
        Separator(side);
        savedList = MakeScroll("CreatorSavedScroll", side, new RectOffset(0, 0, 0, 0), 7, card: false);
    }

    private void BuildQuestionPanel(RectTransform parent)
    {
        RectTransform editor = Rect("CreatorQuestionPanel", parent);
        Size(editor, flexibleWidth: 1);
        Surface(editor, Card, raycast: false);
        Vertical(editor, new RectOffset(20, 20, 17, 20), 9);
        AddHeading(editor, "CreatorTitleLabel", "ゲーム名");
        titleInput = MakeInput("CreatorTitleInput", editor, "例：身近なことば", height: 47);
        titleInput.characterLimit = 120;
        var modeRow = Rect("CreatorModeRow", editor);
        Size(modeRow, height: 33);
        Horizontal(modeRow, 7);
        Size(Label("CreatorModeLabel", modeRow, "出題形式", 16, Quiet).rectTransform, width: 80);
        for (int i = 0; i < modeButtons.Length; i++)
        {
            CreatorMode mode = (CreatorMode)i;
            modeButtons[i] = MakeButton("CreatorMode" + i, modeRow, ModeNames[i], Neutral, Ink,
                () => SetMode(mode), flexibleWidth: 1);
        }
        Separator(editor);
        var questionHeader = Rect("CreatorQuestionHeading", editor);
        Size(questionHeader, height: 32);
        Horizontal(questionHeader, 8);
        Size(Label("CreatorQuestionsLabel", questionHeader, "問題", 20, Ink, bold: true).rectTransform, flexibleWidth: 1);
        questionCount = Label("CreatorQuestionCount", questionHeader, "", 15, Quiet, TextAnchor.MiddleRight);
        Size(questionCount.rectTransform, width: 62);
        insertExample = MakeButton("CreatorExample", questionHeader, "例を入れる", Neutral, Ink, InsertExamples, width: 98);
        questionHint = Label("CreatorQuestionsHint", editor, "", 15, Quiet);
        Size(questionHint.rectTransform, height: 30);
        questionsInput = MakeInput("CreatorQuestionsInput", editor, "りんご｜りんご\n学校｜がっこう",
            height: 96, multiline: true, flexibleHeight: 1);
        questionsInput.characterLimit = MaxQuestions * (MaxLongTextLength + MaxLongReadingLength + 2);
    }

    private void BuildSettingsPanel(RectTransform parent)
    {
        RectTransform settings = MakeScroll("CreatorSettings", parent, new RectOffset(16, 11, 14, 14), 6,
            card: true, width: 322);
        RectTransform time = Rect("CreatorTimeColumn", settings);
        Size(time, height: 43);
        Horizontal(time, 8);
        Size(Label("CreatorTimeLabel", time, "制限時間（秒）", 18, Ink, bold: true).rectTransform,
            flexibleWidth: 1);
        timeInput = MakeInput("CreatorTimeInput", time, "60", height: 43, width: 83);
        timeInput.contentType = InputField.ContentType.IntegerNumber;
        timeInput.characterLimit = 4;

        Separator(settings);
        AddHeading(settings, "CreatorBackgroundLabel", "背景");
        AddHint(settings, "CreatorBackgroundHint", "画像を選ぶと背景色の代わりに表示します。", 23);
        RectTransform colors = Rect("CreatorColorPresets", settings);
        Size(colors, height: 63);
        GridLayoutGroup grid = colors.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(86, 29);
        grid.spacing = new Vector2(5, 5);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        for (int i = 0; i < colorButtons.Length; i++)
        {
            int colorIndex = i;
            colorButtons[i] = MakeButton("CreatorColor" + i, colors, ColorNames[i], Neutral, Ink,
                () => SetColor(colorIndex));
            if (ColorNames[i].Length > 4)
            {
                colorButtons[i].GetComponentInChildren<Text>().fontSize = 14;
            }
        }

        RectTransform image = Rect("CreatorImageOptions", settings);
        Size(image, height: 39);
        Horizontal(image, 8);
        MakeButton("CreatorBackgroundChoose", image, "画像を選ぶ", Neutral, Ink, PickBackground, flexibleWidth: 1);
        removeBackground = MakeButton("CreatorBackgroundRemove", image, "画像を外す", Neutral, Ink,
            RemoveBackground, flexibleWidth: 1);
        backgroundFile = Label("CreatorBackgroundFile", settings, "", 15, Quiet);
        Size(backgroundFile.rectTransform, height: 20);

        Separator(settings);
        AddHeading(settings, "CreatorSoundLabel", "ミスの効果音");
        RectTransform sound = Rect("CreatorSoundOptions", settings);
        Size(sound, height: 39);
        Horizontal(sound, 6);
        muteSound = MakeButton("CreatorSoundMute", sound, "なし", Neutral, Ink, MuteSound, width: 56);
        defaultSound = MakeButton("CreatorSoundDefault", sound, "電子音", Neutral, Ink, UseDefaultSound, width: 65);
        chooseSound = MakeButton("CreatorSoundChoose", sound, "音声を選ぶ", Neutral, Ink, PickSound, flexibleWidth: 1);
        soundFile = Label("CreatorSoundFile", settings, "", 15, Quiet);
        Size(soundFile.rectTransform, height: 20);
    }

    private void AddHeading(RectTransform parent, string name, string text)
    {
        Size(Label(name, parent, text, 20, Ink, bold: true).rectTransform, height: 28);
    }

    private void AddHint(RectTransform parent, string name, string text, float height)
    {
        Size(Label(name, parent, text, 15, Quiet).rectTransform, height: height);
    }

    private void NewProject()
    {
        LoadDraft(CreatorStorage.NewProject());
    }

    private void LoadDraft(CreatorProject project, bool keepCurrent = true)
    {
        if (keepCurrent) RememberDraft();
        if (focusRoutine != null)
        {
            StopCoroutine(focusRoutine);
            focusRoutine = null;
        }

        if (drafts.TryGetValue(project.id, out Draft draft))
        {
            current = draft.Project;
            isEdited = draft.IsEdited;
            titleInput.SetTextWithoutNotify(draft.Title);
            questionsInput.SetTextWithoutNotify(draft.Questions);
            timeInput.SetTextWithoutNotify(draft.Seconds);
        }
        else
        {
            current = project;
            isEdited = false;
            titleInput.SetTextWithoutNotify(project.title ?? "");
            var questionLines = new StringBuilder();
            foreach (Question question in project.questions)
            {
                if (question == null)
                {
                    continue;
                }
                if (questionLines.Length > 0)
                {
                    questionLines.Append('\n');
                }
                questionLines.Append(question.question);
                if (project.mode != CreatorMode.EnglishWords) questionLines.Append('｜').Append(question.furigana);
            }
            questionsInput.SetTextWithoutNotify(questionLines.ToString());
            timeInput.SetTextWithoutNotify(project.timeSeconds.ToString());
        }

        lastOpened = current;
        RedrawSavedList();
        RedrawMedia();
        RedrawMode();
        RefreshInputSummary();
        SetStatus(isEdited ? "前回の編集中の内容です。" : "");
    }

    private void RememberDraft()
    {
        if (current == null) return;
        lastOpened = current;
        if (isEdited) drafts[current.id] = new Draft(current, titleInput.text, questionsInput.text, timeInput.text, true);
    }

    private void OnInputEdited()
    {
        isEdited = true;
        RefreshInputSummary();
        SetStatus("");
    }

    private void RefreshInputSummary()
    {
        int count = 0;
        bool hasText = false;
        foreach (char character in questionsInput.text)
        {
            if (character == '\n')
            {
                if (hasText) count++;
                hasText = false;
            }
            else if (!char.IsWhiteSpace(character)) hasText = true;
        }
        if (hasText) count++;
        questionCount.text = count + " 行";
        insertExample.interactable = count == 0;
        draftState.text = isEdited ? "未保存｜終了前に保存してください" : "試遊だけなら保存は不要です";
    }

    private void SetMode(CreatorMode mode)
    {
        if (current.mode == mode) return;
        current.mode = mode;
        OnInputEdited();
        RedrawMode();
        if (!string.IsNullOrWhiteSpace(questionsInput.text)) SetStatus("入力は残しています。新しい形式に合わせて確認してください。");
    }

    private void RedrawMode()
    {
        for (int i = 0; i < modeButtons.Length; i++)
        {
            bool selected = i == (int)current.mode;
            MarkSelected(modeButtons[i], selected);
            modeButtons[i].interactable = !selected;
        }
        questionHint.text = current.mode switch
        {
            CreatorMode.LongPassage => "1行に一文ずつ「本文｜よみ」。登録した文をランダムに出題します。",
            CreatorMode.EnglishWords => "1行に英単語を1語。読みは不要です（例：keyboard）。",
            _ => "1行に1問。「表示文｜よみ」の形で入力してください。",
        };
        ((Text)questionsInput.placeholder).text = ExampleText(current.mode);
    }

    private static string ExampleText(CreatorMode mode) => mode switch
    {
        CreatorMode.LongPassage => "朝、窓を開けました。｜あさ、まどをあけました。\n庭に鳥が来ました。｜にわにとりがきました。\n今日は晴れです。｜きょうははれです。",
        CreatorMode.EnglishWords => "apple\nkeyboard\ncloud",
        _ => "りんご｜りんご\n学校｜がっこう\n写真｜しゃしん",
    };

    private void InsertExamples()
    {
        if (!string.IsNullOrWhiteSpace(questionsInput.text)) return;
        questionsInput.text = ExampleText(current.mode);
        FocusField(questionsInput);
        SetStatus("例を3問入れました。書き換えて使えます。");
    }

    private void FocusField(InputField field, int line = -1)
    {
        if (focusRoutine != null) StopCoroutine(focusRoutine);
        focusRoutine = StartCoroutine(SelectField(field, line));
    }

    private System.Collections.IEnumerator SelectField(InputField field, int line)
    {
        field.Select();
        field.ActivateInputField();
        yield return null;
        if (line >= 0)
        {
            string input = field.text;
            int start = 0;
            for (int i = 0; i < line; i++)
            {
                int newline = input.IndexOfAny(new[] { '\r', '\n' }, start);
                if (newline < 0) break;
                start = newline + (input[newline] == '\r' && newline + 1 < input.Length && input[newline + 1] == '\n' ? 2 : 1);
            }
            int end = input.IndexOfAny(new[] { '\r', '\n' }, start);
            field.selectionAnchorPosition = start;
            field.selectionFocusPosition = end < 0 ? input.Length : end;
            field.ForceLabelUpdate();
        }
        focusRoutine = null;
    }

    private void RefreshProjects()
    {
        try
        {
            projects = CreatorStorage.ListProjects();
        }
        catch (Exception exception) when (IsStorageError(exception))
        {
            projects = Array.Empty<CreatorProject>();
            SetStatus("保存したゲームを読み込めませんでした。" + exception.Message, true);
        }
    }

    private void RedrawSavedList()
    {
        foreach (GameObject item in listItems)
        {
            item.SetActive(false);
            Destroy(item);
        }
        listItems.Clear();

        foreach (Draft draft in drafts.Values)
        {
            if (draft.Project.id == current.id || HasSavedProject(draft.Project.id)) continue;
            string name = string.IsNullOrWhiteSpace(draft.Title) ? "無題" : draft.Title;
            AddListButton(draft.Project, "CreatorDraft_", name + "（下書き）", false);
        }
        if (projects.Count == 0 && listItems.Count == 0)
        {
            Text empty = Label("CreatorNoSavedGames", savedList, "保存したゲームはありません。", 15, Quiet);
            Size(empty.rectTransform, height: 54);
            listItems.Add(empty.gameObject);
            return;
        }

        foreach (CreatorProject project in projects)
        {
            string name = string.IsNullOrWhiteSpace(project.title) ? "無題" : project.title;
            bool selected = project.id == current.id;
            AddListButton(project, "CreatorSaved_", name, selected);
        }
    }

    private bool HasSavedProject(string id)
    {
        foreach (CreatorProject project in projects) if (project.id == id) return true;
        return false;
    }

    private void AddListButton(CreatorProject project, string prefix, string name, bool selected)
    {
        Button item = MakeButton(prefix + project.id, savedList, name,
            selected ? Accent : Neutral, selected ? Color.white : Ink, () => LoadDraft(project), height: 43);
        Text title = item.GetComponentInChildren<Text>();
        title.alignment = TextAnchor.MiddleLeft;
        Stretch(title.rectTransform, 10, 10, 1, 1);
        listItems.Add(item.gameObject);
    }

    private bool TryReadProject(out CreatorProject project)
    {
        project = null;
        string title = titleInput.text.Trim();
        if (title.Length == 0)
        {
            SetStatus("ゲーム名を入力してください。", true);
            FocusField(titleInput);
            return false;
        }
        if (!int.TryParse(timeInput.text, out int seconds) || seconds < 1 || seconds > 3600)
        {
            SetStatus("制限時間は1～3600秒で入力してください。", true);
            FocusField(timeInput);
            return false;
        }

        var questions = new List<Question>();
        string[] lines = questionsInput.text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        bool english = current.mode == CreatorMode.EnglishWords;
        bool longPassage = current.mode == CreatorMode.LongPassage;
        int maxText = longPassage ? MaxLongTextLength : MaxQuestionLength;
        int maxReading = longPassage ? MaxLongReadingLength : MaxReadingLength;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            int separator = line.LastIndexOfAny(new[] { '｜', '|' });
            string prompt = english ? line : separator < 0 ? "" : line.Substring(0, separator).Trim();
            string reading = english ? line : separator < 0 ? "" : line.Substring(separator + 1).Trim();
            if (english && !IsEnglishWord(line))
            {
                SetStatus($"{i + 1}行目は{MaxEnglishLength}文字以内の英単語を1語入力してください。", true);
                FocusField(questionsInput, i);
                return false;
            }
            if (prompt.Length == 0 || reading.Length == 0)
            {
                SetStatus($"{i + 1}行目を「表示文｜よみ」の形にしてください。", true);
                FocusField(questionsInput, i);
                return false;
            }
            if (!english && (prompt.Length > maxText || reading.Length > maxReading))
            {
                SetStatus($"{i + 1}行目は本文を{maxText}文字、よみを{maxReading}文字以内にしてください。", true);
                FocusField(questionsInput, i);
                return false;
            }
            if (RomajiMatcher.FindUnsupportedCharacter(reading, ChangeDictionary.Spellings).HasValue ||
                new RomajiMatcher(reading, ChangeDictionary.Spellings).IsComplete)
            {
                SetStatus($"{i + 1}行目のよみを、入力できるかな・英数字に直してください。", true);
                FocusField(questionsInput, i);
                return false;
            }

            questions.Add(new Question { question = prompt, furigana = reading });
            if (questions.Count > MaxQuestions)
            {
                SetStatus($"問題は{MaxQuestions}問以内で入力してください。", true);
                FocusField(questionsInput, i);
                return false;
            }
        }
        if (questions.Count == 0)
        {
            SetStatus("問題を1問以上入力してください。", true);
            FocusField(questionsInput);
            return false;
        }
        if (!string.IsNullOrEmpty(current.backgroundFile) &&
            CreatorStorage.GetAssetPath(current, current.backgroundFile) == null)
        {
            SetStatus("背景画像が見つかりません。画像を選び直すか外してください。", true);
            return false;
        }
        if (!current.muteMissSound && !string.IsNullOrEmpty(current.missSoundFile) &&
            CreatorStorage.GetAssetPath(current, current.missSoundFile) == null)
        {
            SetStatus("効果音が見つかりません。効果音を選び直してください。", true);
            return false;
        }

        project = new CreatorProject
        {
            id = current.id,
            title = title,
            timeSeconds = seconds,
            mode = current.mode,
            questions = questions,
            backgroundColor = current.backgroundColor,
            backgroundFile = current.backgroundFile,
            backgroundLabel = current.backgroundLabel,
            missSoundFile = current.missSoundFile,
            missSoundLabel = current.missSoundLabel,
            muteMissSound = current.muteMissSound,
        };
        return true;
    }

    private static bool IsEnglishWord(string word)
    {
        if (word.Length == 0 || word.Length > MaxEnglishLength) return false;
        bool previousWasLetter = false;
        foreach (char character in word)
        {
            bool letter = (character >= 'a' && character <= 'z') || (character >= 'A' && character <= 'Z');
            if (letter) previousWasLetter = true;
            else if ((character == (char)39 || character == '-') && previousWasLetter) previousWasLetter = false;
            else return false;
        }
        return previousWasLetter;
    }

    private void Save()
    {
        if (!TryReadProject(out CreatorProject project))
        {
            return;
        }
        try
        {
            CreatorStorage.Save(project);
            current = project;
            drafts.Remove(project.id);
            isEdited = false;
            lastOpened = project;
            RefreshInputSummary();
            RefreshProjects();
            RedrawSavedList();
            SetStatus($"{project.questions.Count}問のゲームを保存しました。");
        }
        catch (Exception exception) when (IsStorageError(exception))
        {
            SetStatus("保存できませんでした。" + exception.Message, true);
        }
    }

    private void PlayDraft()
    {
        if (!TryReadProject(out CreatorProject project))
        {
            return;
        }
        RememberDraft();
        CreatorSession.Selected = project;
        CreatorSession.ReturnToEditor = true;
        SceneManager.LoadScene("Main");
    }

    private void Close()
    {
        RememberDraft();
        EventSystem.current?.SetSelectedGameObject(null);
        openEditor = null;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void SetColor(int colorIndex)
    {
        current.backgroundColor = ColorValues[colorIndex];
        isEdited = true;
        RefreshInputSummary();
        RedrawMedia();
    }

    private void PickBackground()
    {
        try
        {
            ApplyBackgroundFile(CreatorStorage.BrowseBackground());
        }
        catch (Exception exception) when (IsStorageError(exception))
        {
            SetStatus("画像を読み込めませんでした。" + exception.Message, true);
        }
    }

    private void ApplyBackgroundFile(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }
        string previous = current.backgroundFile;
        current.backgroundFile = CreatorStorage.ImportBackground(current, path);
        current.backgroundLabel = Path.GetFileName(path);
        isEdited = true;
        RefreshInputSummary();
        CreatorStorage.DiscardImport(current, previous);
        RedrawMedia();
        SetStatus("背景画像を設定しました。");
    }

    private void RemoveBackground()
    {
        CreatorStorage.DiscardImport(current, current.backgroundFile);
        current.backgroundFile = "";
        current.backgroundLabel = "";
        isEdited = true;
        RefreshInputSummary();
        RedrawMedia();
        SetStatus("背景色で表示します。");
    }

    private void PickSound()
    {
        try
        {
            ApplySoundFile(CreatorStorage.BrowseSound());
        }
        catch (Exception exception) when (IsStorageError(exception))
        {
            SetStatus("効果音を読み込めませんでした。" + exception.Message, true);
        }
    }

    private void ApplySoundFile(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }
        string previous = current.missSoundFile;
        current.missSoundFile = CreatorStorage.ImportSound(current, path);
        current.missSoundLabel = Path.GetFileName(path);
        isEdited = true;
        RefreshInputSummary();
        current.muteMissSound = false;
        CreatorStorage.DiscardImport(current, previous);
        RedrawMedia();
        SetStatus("ミスの効果音を設定しました。");
    }

    private void UseDefaultSound()
    {
        SetDefaultSound(false);
    }

    private void MuteSound()
    {
        SetDefaultSound(true);
    }

    private void SetDefaultSound(bool muted)
    {
        CreatorStorage.DiscardImport(current, current.missSoundFile);
        current.missSoundFile = "";
        current.missSoundLabel = "";
        current.muteMissSound = muted;
        isEdited = true;
        RefreshInputSummary();
        RedrawMedia();
    }

    private void RedrawMedia()
    {
        for (int i = 0; i < colorButtons.Length; i++)
        {
            bool selected = string.Equals(current.backgroundColor, ColorValues[i], StringComparison.OrdinalIgnoreCase);
            Button button = colorButtons[i];
            ColorUtility.TryParseHtmlString(ColorValues[i], out Color color);
            ButtonColors(button, selected ? Accent : color);
            Text label = button.GetComponentInChildren<Text>();
            label.color = selected ? Color.white : Ink;
        }
        bool hasImage = !string.IsNullOrEmpty(current.backgroundFile);
        removeBackground.interactable = hasImage;
        backgroundFile.text = hasImage ? GetFileLabel(current.backgroundLabel) : "PNG / JPEG";

        bool hasCustomSound = !string.IsNullOrEmpty(current.missSoundFile) && !current.muteMissSound;
        MarkSelected(defaultSound, !hasCustomSound && !current.muteMissSound);
        MarkSelected(muteSound, current.muteMissSound);
        MarkSelected(chooseSound, hasCustomSound);
        soundFile.text = hasCustomSound ? GetFileLabel(current.missSoundLabel)
            : current.muteMissSound ? "ミス音は鳴りません" : "ゲーム内で合成した電子音";
    }

    private static string GetFileLabel(string label)
    {
        return string.IsNullOrWhiteSpace(label) ? "ファイル設定済み" : label;
    }

    private static void MarkSelected(Button button, bool selected)
    {
        ButtonColors(button, selected ? Accent : Neutral);
        button.GetComponentInChildren<Text>().color = selected ? Color.white : Ink;
    }

    private void SetStatus(string message, bool isError = false)
    {
        status.text = message;
        status.color = isError ? Error : Quiet;
    }

    private static bool IsStorageError(Exception exception)
    {
        return exception is IOException || exception is InvalidDataException || exception is UnauthorizedAccessException ||
            exception is ArgumentException || exception is InvalidOperationException || exception is NotSupportedException;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var target = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)target.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect, float left, float right, float top, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void Size(RectTransform rect, float width = -1, float height = -1,
        float flexibleWidth = -1, float flexibleHeight = -1)
    {
        LayoutElement layout = rect.gameObject.AddComponent<LayoutElement>();
        layout.preferredWidth = width;
        layout.preferredHeight = height;
        layout.flexibleWidth = flexibleWidth;
        layout.flexibleHeight = flexibleHeight;
    }

    private static void Vertical(RectTransform rect, RectOffset padding, float spacing)
    {
        VerticalLayoutGroup layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = padding;
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
    }

    private static void Horizontal(RectTransform rect, float spacing, RectOffset padding = null)
    {
        HorizontalLayoutGroup layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        if (padding != null)
        {
            layout.padding = padding;
        }
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;
        layout.childAlignment = TextAnchor.MiddleLeft;
    }

    private static void Separator(Transform parent)
    {
        RectTransform line = Rect("Separator", parent);
        Size(line, height: 1);
        Image image = line.gameObject.AddComponent<Image>();
        image.color = Line;
        image.raycastTarget = false;
    }

    private static Image Surface(RectTransform rect, Color color, bool raycast = true)
    {
        if (roundedSurface == null)
        {
            roundedSurface = Resources.Load<Sprite>("TypingPanel");
        }

        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = roundedSurface;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 2.09f;
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private Text Label(string name, Transform parent, string value, int size, Color color,
        TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
    {
        RectTransform rect = Rect(name, parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        text.color = color;
        text.alignment = alignment;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.text = value;
        return text;
    }

    private Button MakeButton(string name, Transform parent, string title, Color color, Color textColor,
        UnityEngine.Events.UnityAction onClick, float width = -1, float height = 42, float flexibleWidth = -1)
    {
        RectTransform rect = Rect(name, parent);
        Size(rect, width, height, flexibleWidth);
        Image image = Surface(rect, Color.white);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ButtonColors(button, color);
        button.onClick.AddListener(onClick);
        Text label = Label("Label", rect, title, 17, textColor, TextAnchor.MiddleCenter, bold: true);
        Stretch(label.rectTransform, 4, 4, 0, 0);
        return button;
    }

    private static void ButtonColors(Button button, Color color)
    {
        ColorBlock tint = button.colors;
        tint.normalColor = color;
        tint.highlightedColor = color.grayscale > 0.65f ? Color.Lerp(color, Ink, 0.08f) :
            Color.Lerp(color, Color.white, 0.13f);
        tint.pressedColor = Color.Lerp(color, Ink, 0.15f);
        tint.selectedColor = tint.highlightedColor;
        tint.disabledColor = Field;
        tint.colorMultiplier = 1;
        tint.fadeDuration = 0.08f;
        button.colors = tint;
    }

    private InputField MakeInput(string name, Transform parent, string hint, float height, bool multiline = false,
        float width = -1, float flexibleHeight = -1)
    {
        RectTransform rect = Rect(name, parent);
        Size(rect, width, height, flexibleHeight: flexibleHeight);
        Image image = Surface(rect, Color.white);
        InputField input = rect.gameObject.AddComponent<InputField>();
        input.targetGraphic = image;
        ColorBlock tint = input.colors;
        tint.normalColor = Field;
        tint.highlightedColor = Neutral;
        tint.selectedColor = new Color32(223, 240, 226, 255);
        tint.pressedColor = tint.selectedColor;
        input.colors = tint;
        input.lineType = multiline ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
        input.caretColor = Ink;
        input.customCaretColor = true;
        input.selectionColor = new Color32(164, 216, 191, 255);

        TextAnchor alignment = multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
        Text placeholder = Label("Placeholder", rect, hint, 18, Quiet, alignment);
        Text text = Label("Value", rect, "", 18, Ink, alignment);
        Stretch(placeholder.rectTransform, 13, 13, 9, 9);
        Stretch(text.rectTransform, 13, 13, 9, 9);
        if (!multiline)
        {
            placeholder.verticalOverflow = VerticalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }
        input.textComponent = text;
        input.placeholder = placeholder;
        return input;
    }

    private RectTransform MakeScroll(string name, Transform parent, RectOffset padding, float spacing, bool card,
        float width = -1)
    {
        RectTransform frame = Rect(name, parent);
        Size(frame, width: width, flexibleHeight: 1);
        Surface(frame, card ? Card : Color.clear);
        ScrollRect scroll = frame.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 27;

        RectTransform viewport = Rect("Viewport", frame);
        Stretch(viewport, 0, 12, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = Rect("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        Vertical(content, padding, spacing);
        ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform track = Rect("Scrollbar", frame);
        track.anchorMin = new Vector2(1, 0);
        track.anchorMax = new Vector2(1, 1);
        track.offsetMin = new Vector2(-12, 10);
        track.offsetMax = new Vector2(-6, -10);
        Surface(track, Field);
        RectTransform sliding = Rect("Sliding Area", track);
        Stretch(sliding, 0, 0, 0, 0);
        RectTransform handle = Rect("Handle", sliding);
        Stretch(handle, 0, 0, 0, 0);
        Image thumb = Surface(handle, new Color32(144, 167, 149, 255));
        Scrollbar scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.targetGraphic = thumb;
        scrollbar.handleRect = handle;

        scroll.viewport = viewport;
        scroll.content = content;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return content;
    }
}
