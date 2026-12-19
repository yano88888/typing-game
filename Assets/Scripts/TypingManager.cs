using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public class Question
{
    public string furigana;
    public string question;
}

[Serializable]
public class QuestionData
{
    public List<Question> questions;
}

[RequireComponent(typeof(ChangeDictionary), typeof(AudioSource))]
public class TypingManager : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI furiganaText;
    [SerializeField] private TextMeshProUGUI questionText;
    [SerializeField] private TextMeshProUGUI romajiText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI timerText;
    [SerializeField] private TextMeshProUGUI countdownText;
    [SerializeField] private TextMeshProUGUI timeup;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private Slider hp_bar;
    [SerializeField] private Image backdrop;
    [SerializeField] private Image handImage;

    public event Action<string> OnNextCharacter;

    private const int StartingHealth = 30;
    private const float StartingTime = 60f;

    private readonly List<Question> questions = new List<Question>();
    private readonly HashSet<(string Prompt, string Reading)> questionKeys = new HashSet<(string, string)>();
    private AudioSource missSoundSource;
    private ChangeDictionary changeDictionary;
    private RomajiMatcher matcher;
    private IMECompositionMode previousImeMode;
    private CreatorProject creatorProject;
    private AudioClip importedSound;
    private Texture2D importedBackground;
    [SerializeField] private TypingRoundPresentation presentation;

    private readonly List<int> questionOrder = new List<int>();
    private int nextQuestionPosition;
    private int lastQuestionIndex = -1;
    private int displayedSeconds = -1;
    private int score;
    private int consecutiveCorrect;
    private int hp = StartingHealth;
    private float timeRemaining = StartingTime;
    private float countdownTime = 3f;
    private float nextQuestionDelay;
    private bool isGameActive;
    private bool isCountingDown = true;

    private void OnEnable()
    {
        previousImeMode = Input.imeCompositionMode;
        Input.imeCompositionMode = IMECompositionMode.Off;
    }

    private void OnDisable()
    {
        Input.imeCompositionMode = previousImeMode;
    }

    private void OnDestroy()
    {
        Destroy(importedSound);
        Destroy(importedBackground);
    }

    private void Start()
    {
        missSoundSource = GetComponent<AudioSource>();
        changeDictionary = GetComponent<ChangeDictionary>();
        creatorProject = CreatorSession.Selected;
        if (creatorProject != null)
        {
            timeRemaining = Mathf.Clamp(creatorProject.timeSeconds, 1, 3600);
        }
        ConfigureAppearance();

        hp_bar.value = hp;
        hp_bar.interactable = false;
        progressSlider.value = 0;
        progressSlider.interactable = false;
        timeup.enabled = false;
        countdownText.enabled = true;
        countdownText.text = "3";
        UpdateScore();
        UpdateTimer();

        if (creatorProject == null)
        {
            LoadQuestions();
        }
        else
        {
            AddQuestions(creatorProject.questions);
        }
        if (questions.Count == 0)
        {
            Debug.LogError("出題できる問題がありません。Assets/Resources/mondai.json を確認してください。");
            EndGame("出題できる問題がありません");
            return;
        }

        ShuffleQuestionOrder();
        ShowNextQuestion();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            LoadTitleScene();
            return;
        }

        if (isCountingDown)
        {
            TickCountdown();
            return;
        }
        if (!isGameActive)
        {
            return;
        }

        timeRemaining = Mathf.Max(0, timeRemaining - Time.deltaTime);
        UpdateTimer();
        if (timeRemaining == 0)
        {
            EndGame("時間切れ");
            return;
        }

        if (matcher.IsComplete)
        {
            nextQuestionDelay -= Time.deltaTime;
            if (nextQuestionDelay <= 0)
            {
                ShowNextQuestion();
            }
            return;
        }


        foreach (char key in Input.inputString)
        {
            if (HandleKey(key)) break;
        }
    }

    // Returns true when this frame should stop reading input, such as at the end of a word.
    private bool HandleKey(char key)
    {
        if (key < ' ' || key > '~') return false;
        if (!matcher.TryAccept(key))
        {
            Miss();
            return !isGameActive;
        }

        UpdateRomaji();
        PublishNextCharacter();
        if (!matcher.IsComplete) return false;

        ScoreCompletedWord();
        nextQuestionDelay = 0.1f;
        return true;
    }


    private void TickCountdown()
    {
        countdownTime -= Time.deltaTime;
        if (countdownTime > 0)
        {
            countdownText.text = Mathf.CeilToInt(countdownTime).ToString();
            return;
        }

        countdownText.enabled = false;
        presentation.ShowPrompt();
        isCountingDown = false;
        isGameActive = true;
        PublishNextCharacter();
    }

    private void LoadQuestions()
    {
        TextAsset jsonFile = Resources.Load<TextAsset>("mondai");
        if (jsonFile == null)
        {
            return;
        }

        QuestionData data;
        try
        {
            data = JsonUtility.FromJson<QuestionData>(jsonFile.text);
        }
        catch (ArgumentException exception)
        {
            Debug.LogError(exception.Message);
            return;
        }
        AddQuestions(data?.questions);
    }

    private void AddQuestions(List<Question> source)
    {
        if (source == null)
        {
            return;
        }

        foreach (Question question in source)
        {
            if (string.IsNullOrWhiteSpace(question?.furigana) || string.IsNullOrWhiteSpace(question.question))
            {
                continue;
            }
            var key = (question.question.Trim(), question.furigana.Trim());
            if (!new RomajiMatcher(question.furigana, changeDictionary.dic).IsComplete && questionKeys.Add(key))
            {
                questions.Add(question);
            }
        }
    }

    private void ShuffleQuestionOrder()
    {
        questionOrder.Clear();
        for (int index = 0; index < questions.Count; index++)
        {
            questionOrder.Add(index);
        }

        for (int index = questionOrder.Count - 1; index > 0; index--)
        {
            int other = UnityEngine.Random.Range(0, index + 1);
            (questionOrder[index], questionOrder[other]) = (questionOrder[other], questionOrder[index]);
        }

        // Keep consecutive rounds from meeting at the same question.
        if (questionOrder.Count > 1 && questionOrder[0] == lastQuestionIndex)
        {
            int other = UnityEngine.Random.Range(1, questionOrder.Count);
            (questionOrder[0], questionOrder[other]) = (questionOrder[other], questionOrder[0]);
        }

        nextQuestionPosition = 0;
    }

    private void ShowNextQuestion()
    {
        int position = nextQuestionPosition + 1;
        int index = questionOrder[nextQuestionPosition++];
        lastQuestionIndex = index;
        if (nextQuestionPosition == questionOrder.Count)
        {
            ShuffleQuestionOrder();
        }

        Question question = questions[index];
        matcher = new RomajiMatcher(question.furigana, changeDictionary.dic);
        CreatorMode mode = creatorProject == null ? CreatorMode.Japanese : creatorProject.mode;
        if (mode == CreatorMode.LongPassage)
        {
            furiganaText.text = questions.Count > 1
                ? "次の文： " + questions[questionOrder[nextQuestionPosition]].question
                : "";
        }
        else furiganaText.text = mode == CreatorMode.EnglishWords ? "" : question.furigana;
        questionText.text = question.question;
        presentation.UpdatePosition(position, questions.Count, mode);
        UpdateRomaji();
        PublishNextCharacter();
    }

    private void UpdateRomaji()
    {
        string display = matcher.Display.ToUpperInvariant();
        if (matcher.IsComplete)
        {
            romajiText.text = "<color=#126B59>" + display + "</color>";
            return;
        }

        int next = matcher.Position;
        string completed = next == 0 ? "" : "<color=#126B59>" + display.Substring(0, next) + "</color>";
        romajiText.text = completed + "<color=#9E4E17><u>" + display[next] + "</u></color>" + display.Substring(next + 1);
    }

    private void Miss()
    {
        if (missSoundSource.clip != null && !missSoundSource.isPlaying)
        {
            missSoundSource.Play();
        }

        hp = Mathf.Max(0, hp - 2);
        hp_bar.value = hp;
        score -= 5;
        consecutiveCorrect = 0;
        progressSlider.value = 0;
        UpdateScore();

        if (hp == 0)
        {
            EndGame("ライフ切れ");
        }
    }

    private void ScoreCompletedWord()
    {
        score += 10;
        consecutiveCorrect++;
        if (consecutiveCorrect == 10)
        {
            score += 50;
            consecutiveCorrect = 0;
        }
        progressSlider.value = consecutiveCorrect;
        UpdateScore();
    }

    private void EndGame(string message)
    {
        isCountingDown = false;
        isGameActive = false;
        countdownText.enabled = false;
        string returnLabel = CreatorSession.ReturnToEditor ? "Esc で作成画面に戻る" : "Esc でタイトルに戻る";
        timeup.text = message + "\n<size=46%>" + returnLabel + "</size>";
        timeup.enabled = true;
        presentation.ShowResult();
        PublishNextCharacter();
    }

    private void UpdateScore()
    {
        scoreText.text = score.ToString();
        presentation.UpdateCounters(hp, StartingHealth, consecutiveCorrect, (int)progressSlider.maxValue);
    }

    private void UpdateTimer()
    {
        int seconds = Mathf.CeilToInt(timeRemaining);
        if (seconds != displayedSeconds)
        {
            displayedSeconds = seconds;
            presentation.UpdateTime(timerText, seconds);
        }
    }

    public void LoadTitleScene() => SceneManager.LoadScene("Start");

    public bool IsWordComplete() => matcher == null || matcher.IsComplete;

    public string Tm() => isGameActive && !IsWordComplete()
        ? matcher.Display[matcher.Position].ToString()
        : string.Empty;

    private void PublishNextCharacter()
    {
        string next = Tm();
        presentation.ShowKey(next);
        OnNextCharacter?.Invoke(next);
    }

    private void BuildPresentation()
    {
        presentation = new TypingRoundPresentation(backdrop, questionText.font);
        presentation.ArrangeStats(scoreText, timerText, hp_bar, progressSlider);
        presentation.ArrangePrompt(questionText, furiganaText, romajiText);
        presentation.ArrangeGuide(handImage);
        presentation.ArrangeOverlays(countdownText, timeup);
    }

#if UNITY_EDITOR
    private void BakeLayoutForEditor()
    {
        BuildPresentation();
        presentation.Prepare(backdrop, null, false);
        furiganaText.text = "がっこう";
        questionText.text = "学校";
        romajiText.text = "<color=#9E4E17><u>G</u></color>AKKOU";
        scoreText.text = "0";
        presentation.UpdateTime(timerText, (int)StartingTime);
        hp_bar.value = StartingHealth;
        progressSlider.value = 0;
        presentation.UpdateCounters(StartingHealth, StartingHealth, 0, (int)progressSlider.maxValue);
        hp_bar.interactable = false;
        progressSlider.interactable = false;
        timeup.enabled = false;
        countdownText.enabled = false;
        presentation.ShowPrompt();
        presentation.ShowKey("g");
        if (handImage != null && handImage.GetComponentInParent<Canvas>() != null)
        {
            Sprite sample = Resources.Load<Sprite>("Sprite/leftIndex");
            if (sample != null) handImage.sprite = sample;
        }
    }
#endif

    private void ConfigureAppearance()
    {
        if (presentation == null || !presentation.IsBound) BuildPresentation();
        presentation.Prepare(backdrop, creatorProject, CreatorSession.ReturnToEditor);
        if (creatorProject?.mode == CreatorMode.LongPassage)
        {
            questionText.fontSizeMin = 24;
            questionText.fontSizeMax = 55;
            romajiText.fontSizeMin = 20;
            romajiText.fontSizeMax = 41;
            romajiText.characterSpacing = 1;
            furiganaText.fontSizeMin = 18;
            furiganaText.fontSizeMax = 28;
        }
        missSoundSource.clip = null;

        if (creatorProject == null)
        {
            return;
        }

        string imagePath = CreatorStorage.GetAssetPath(creatorProject, creatorProject.backgroundFile);
        if (imagePath != null)
        {
            LoadBackground(imagePath, backdrop.rectTransform);
        }

        if (!creatorProject.muteMissSound)
        {
            string soundPath = CreatorStorage.GetAssetPath(creatorProject, creatorProject.missSoundFile);
            if (soundPath == null)
            {
                importedSound = CreateMissTone();
                missSoundSource.clip = importedSound;
            }
            else
            {
                StartCoroutine(LoadMissSound(soundPath));
            }
        }
    }

    private void LoadBackground(string path, RectTransform surface)
    {
        try
        {
            importedBackground = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(importedBackground, File.ReadAllBytes(path), true))
            {
                Debug.LogWarning("背景画像を読み込めませんでした。");
                return;
            }

            var image = new GameObject("Custom background", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            var rect = (RectTransform)image.transform;
            rect.SetParent(surface, false);
            Stretch(rect);
            var graphic = image.GetComponent<RawImage>();
            graphic.texture = importedBackground;
            graphic.raycastTarget = false;
            var fitter = image.GetComponent<AspectRatioFitter>();
            fitter.aspectRatio = (float)importedBackground.width / importedBackground.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }
        catch (IOException exception)
        {
            Debug.LogWarning("背景画像を読み込めませんでした。" + exception.Message);
        }
        catch (UnauthorizedAccessException exception)
        {
            Debug.LogWarning("背景画像を読み込めませんでした。" + exception.Message);
        }
    }

    private IEnumerator LoadMissSound(string path)
    {
        AudioType audioType = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".wav" => AudioType.WAV,
            ".ogg" => AudioType.OGGVORBIS,
            ".mp3" => AudioType.MPEG,
            _ => AudioType.UNKNOWN
        };
        using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, audioType);
        yield return request.SendWebRequest();
        if (request.result == UnityWebRequest.Result.Success)
        {
            importedSound = DownloadHandlerAudioClip.GetContent(request);
            missSoundSource.clip = importedSound;
        }
        else
        {
            Debug.LogWarning("効果音を読み込めませんでした。" + request.error);
        }
    }

    private static AudioClip CreateMissTone()
    {
        const int rate = 22050;
        var samples = new float[rate / 12];
        for (int i = 0; i < samples.Length; i++)
        {
            float envelope = Mathf.Min(i / 100f, 1f) * (1f - (float)i / samples.Length);
            samples[i] = Mathf.Sin(2f * Mathf.PI * 300f * i / rate) * envelope * 0.18f;
        }
        var tone = AudioClip.Create("Miss tone", samples.Length, 1, rate, false);
        tone.SetData(samples, 0);
        return tone;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
