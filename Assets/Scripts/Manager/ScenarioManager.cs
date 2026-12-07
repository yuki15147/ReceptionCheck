using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine.InputSystem;

public class ScenarioManager : MonoBehaviour
{
    [Header("UI参照")]
    public GameObject scenarioCanvas;      // シナリオ画面全体の親
    public Image backgroundImage;          // 通常の背景
    [Tooltip("通常の背景（会社）の時だけ重ねるもの（ホールの窓）。自宅など別の場所の背景では隠す")]
    public GameObject defaultBackgroundOverlay;
    public Image eventCGImage;             // 1枚絵CG用（最前面）
    public Image characterImage;           // 立ち絵（中央）
    public TextMeshProUGUI nameText;       // 名前テキスト
    public TextMeshProUGUI messageText;    // セリフテキスト

    [Header("背景の色")]
    [Tooltip("窓の外（背景）に重ねる色のパネル。ホール（Window）より奥に置き、窓の外にだけ色をかける")]
    public Image backgroundTintImage;

    [Header("横長の画像（会話ウィンドウの上）")]
    [Tooltip("横長の画像の枠（表示・非表示を切り替える親。CanvasGroup でフェードする）")]
    public GameObject insetPanel;
    [Tooltip("横長の画像を出す Image")]
    public Image insetImage;
    [Tooltip("画像を枠いっぱいに広げる（はみ出た分は枠で切る）ための AspectRatioFitter")]
    public AspectRatioFitter insetFitter;
    [Tooltip("横長の画像が出る時のフェードの時間（秒）")]
    public float insetFadeDuration = 0.3f;

    [Header("演出設定")]
    public float textSpeed = 0.05f;        // 1文字表示される秒数

    // BackgroundTimeManager が見つからない時に使う夕方・夜の色（BackgroundTimeManager の初期値と同じ）
    private static readonly Color FallbackEveningColor = new Color(1f, 0.4f, 0f, 0.3f);
    private static readonly Color FallbackNightColor = new Color(0f, 0f, 0.3f, 0.6f);

    private ScenarioData currentScenario;
    private int currentLineIndex = 0;
    private Action onScenarioFinished;
    private bool isTyping = false;

    // 今のセリフを 3 行ごとに分けた区切りと、表示中の区切りの番号（クリックで次の区切り → 次のセリフの順に進む）
    private List<string> currentPages = new List<string>();
    private int currentPageIndex = 0;

    // シーンに置いた通常の背景（シナリオで背景を変えても、次のシナリオでこれに戻す）
    private Sprite defaultBackground;

    private Sprite currentInsetSprite;     // 今出している横長の画像（null なら出していない）
    private CanvasGroup insetCanvasGroup;
    private Coroutine insetFadeRoutine;

    private void Awake()
    {
        if (backgroundImage != null)
        {
            defaultBackground = backgroundImage.sprite;
        }

        if (insetPanel != null)
        {
            insetCanvasGroup = insetPanel.GetComponent<CanvasGroup>();
            insetPanel.SetActive(false);
        }
        SetTint(ScenarioBackgroundTint.None, Color.clear);

        // 最初は非表示にしておく
        // ※Start で行うと、GameManager.Start から先に PlayScenario された場合に表示を消してしまうので Awake で行う
        scenarioCanvas.SetActive(false);
    }

    // 外部（GameManagerなど）からシナリオ再生を開始する時に呼ぶ
    public void PlayScenario(ScenarioData scenarioData, Action onFinished)
    {
        currentScenario = scenarioData;
        onScenarioFinished = onFinished;
        currentLineIndex = 0;

        // 前のシナリオで切り替えた背景が残らないように、毎回シナリオの最初の背景に戻す
        SetBackground(scenarioData.background != null ? scenarioData.background : defaultBackground);
        SetTint(scenarioData.backgroundTint == ScenarioBackgroundTint.Keep ? ScenarioBackgroundTint.None : scenarioData.backgroundTint, scenarioData.customTintColor);
        currentInsetSprite = null;

        scenarioCanvas.SetActive(true);
        DisplayLine();
    }

    // シナリオを再生中か
    public bool IsPlaying => scenarioCanvas != null && scenarioCanvas.activeSelf;

    // 今のセリフを文字送り中か
    public bool IsTyping => isTyping;

    // これまでに表示したセリフの数（長いセリフの 2 区切り目以降も 1 つと数える。自動プレイが、表示が変わったかを見分けるのに使う）
    public int DisplayedLineCount { get; private set; }

    // 表示し終えたセリフから次の区切り・次のセリフへ進める（自動プレイから呼ばれる。クリックで進めた時と同じ）
    public void AdvanceLine()
    {
        if (!IsPlaying || isTyping)
        {
            return;
        }
        Advance();
    }

    // 再生中のシナリオを最後まで飛ばして終える（デバッグパネルから呼ばれる）
    public void SkipScenario()
    {
        if (!IsPlaying)
        {
            return;
        }

        // 文字送りのコルーチンが残ると、次のシナリオのセリフに前の文字が混ざるので止めておく
        StopAllCoroutines();
        insetFadeRoutine = null;
        isTyping = false;
        Debug.Log($"【デバッグ】シナリオ「{(currentScenario != null ? currentScenario.name : "")}」をスキップしました。");
        EndScenario();
    }

    private void Update()
    {
        // マウスの左クリック判定
        bool isClicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        // ログ画面の操作（開くボタン・スクロール・閉じるボタン）でセリフが進まないようにする
        var dialogueLog = ServiceLocator.Instance.dialogueLogManager;
        if (isClicked && dialogueLog != null && dialogueLog.IsBlockingClick(Mouse.current.position.ReadValue()))
        {
            isClicked = false;
        }
        // デバッグパネルのボタンを押した時にもセリフが進まないようにする
        if (isClicked && DebugPanel.IsBlockingClick(Mouse.current.position.ReadValue()))
        {
            isClicked = false;
        }

        // シナリオ再生中かつ、画面がクリックされた時
        if (scenarioCanvas.activeSelf && isClicked)
        {
            if (isTyping)
            {
                // 文字送り中なら、一気に全文字を表示する（スキップ機能）
                isTyping = false;
            }
            else
            {
                // 表示完了しているなら、次の区切り（なければ次の行）へ進む
                Advance();
            }
        }
    }

    private void DisplayLine()
    {
        if (currentLineIndex >= currentScenario.lines.Count)
        {
            EndScenario();
            return;
        }

        ScenarioLine line = currentScenario.lines[currentLineIndex];
        DisplayedLineCount++;

        // 名前のセット
        nameText.text = line.speakerName;

        if (ServiceLocator.Instance.dialogueLogManager != null)
        {
            ServiceLocator.Instance.dialogueLogManager.AddEntry(line.speakerName, line.message);
        }

        // 背景は指定のある行だけ切り替え、指定がなければ直前の背景を続ける
        if (line.backgroundSprite != null)
        {
            SetBackground(line.backgroundSprite);
        }

        // 背景の色と横長の画像も、指定のある行だけ変え、指定がなければ直前のまま続ける
        if (line.backgroundTint != ScenarioBackgroundTint.Keep)
        {
            SetTint(line.backgroundTint, line.customTintColor);
        }
        if (line.insetSprite != null)
        {
            currentInsetSprite = line.insetSprite;
        }
        else if (line.isInsetHidden)
        {
            currentInsetSprite = null;
        }
        // イベントCGは画面全体を覆う 1 枚絵なので、出している間は横長の画像を隠す
        UpdateInset(line.eventCG != null);

        // 立ち絵のセット
        if (line.characterSprite != null)
        {
            characterImage.sprite = line.characterSprite;
            characterImage.gameObject.SetActive(true);
        }
        else
        {
            characterImage.gameObject.SetActive(false);
        }

        // イベントCGのセット（CGがあれば立ち絵や背景を隠して最前面に出す）
        if (line.eventCG != null)
        {
            eventCGImage.sprite = line.eventCG;
            eventCGImage.gameObject.SetActive(true);
        }
        else
        {
            eventCGImage.gameObject.SetActive(false);
        }

        // セリフ枠からはみ出さないよう 3 行ごとに区切り、1 区切り目から文字送りを始める
        currentPages = TextPageUtil.SplitIntoPages(messageText, line.message);
        currentPageIndex = 0;
        StartCoroutine(TypeText(currentPages[0]));
    }

    private void SetBackground(Sprite sprite)
    {
        if (backgroundImage == null)
        {
            return;
        }
        backgroundImage.sprite = sprite;

        // 別の場所の背景（1 枚で完結した絵）にホールの窓が重ならないようにする
        if (defaultBackgroundOverlay != null)
        {
            defaultBackgroundOverlay.SetActive(sprite == defaultBackground);
        }
    }

    // 窓の外に重ねる色を変える（Keep は呼び出し側で除く）
    private void SetTint(ScenarioBackgroundTint tint, Color customColor)
    {
        if (backgroundTintImage == null)
        {
            return;
        }
        backgroundTintImage.color = GetTintColor(tint, customColor);
    }

    private Color GetTintColor(ScenarioBackgroundTint tint, Color customColor)
    {
        var timeManager = ServiceLocator.Instance != null ? ServiceLocator.Instance.backgroundTimeManager : null;
        switch (tint)
        {
            case ScenarioBackgroundTint.Evening:
                return timeManager != null ? timeManager.eveningColor : FallbackEveningColor;
            case ScenarioBackgroundTint.Night:
                return timeManager != null ? timeManager.nightColor : FallbackNightColor;
            case ScenarioBackgroundTint.Custom:
                return customColor;
            default:
                return Color.clear;
        }
    }

    // ==========================================
    // 横長の画像（会話ウィンドウの上）
    // ==========================================

    // 今の横長の画像に合わせて、枠の表示・非表示と画像を切り替える
    private void UpdateInset(bool isHiddenByEventCG)
    {
        if (insetPanel == null || insetImage == null)
        {
            return;
        }

        bool shouldShow = currentInsetSprite != null && !isHiddenByEventCG;
        if (!shouldShow)
        {
            StopInsetFade();
            insetPanel.SetActive(false);
            return;
        }

        insetImage.sprite = currentInsetSprite;
        if (insetFitter != null)
        {
            // 画像の縦横比のまま枠いっぱいに広げる（はみ出た分は枠のマスクで切る）
            insetFitter.aspectRatio = currentInsetSprite.rect.width / currentInsetSprite.rect.height;
        }

        // 出ていなかった時だけフェードで出す（同じ枠のまま画像を替える時はそのまま切り替える）
        if (!insetPanel.activeSelf)
        {
            insetPanel.SetActive(true);
            StopInsetFade();
            insetFadeRoutine = StartCoroutine(AnimateInsetIn());
        }
    }

    private IEnumerator AnimateInsetIn()
    {
        if (insetCanvasGroup == null)
        {
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < insetFadeDuration)
        {
            elapsed += Time.deltaTime;
            insetCanvasGroup.alpha = Mathf.Clamp01(elapsed / insetFadeDuration);
            yield return null;
        }
        insetCanvasGroup.alpha = 1f;
        insetFadeRoutine = null;
    }

    private void StopInsetFade()
    {
        if (insetFadeRoutine != null)
        {
            StopCoroutine(insetFadeRoutine);
            insetFadeRoutine = null;
        }
        if (insetCanvasGroup != null)
        {
            insetCanvasGroup.alpha = 1f;
        }
    }

    private IEnumerator TypeText(string textToType)
    {
        isTyping = true;
        messageText.text = "";

        foreach (char c in textToType.ToCharArray())
        {
            if (!isTyping) // クリックでスキップされた場合
            {
                messageText.text = textToType;
                break;
            }

            messageText.text += c;
            yield return new WaitForSeconds(textSpeed);
        }

        isTyping = false;
    }

    // 今のセリフに残りの区切りがあればそれを出し、なければ次のセリフへ進む
    private void Advance()
    {
        if (currentPageIndex + 1 < currentPages.Count)
        {
            currentPageIndex++;
            DisplayedLineCount++;
            StartCoroutine(TypeText(currentPages[currentPageIndex]));
            return;
        }
        NextLine();
    }

    private void NextLine()
    {
        currentLineIndex++;
        DisplayLine();
    }

    private void EndScenario()
    {
        scenarioCanvas.SetActive(false);

        // タイトル画面を見たイベントに応じて変えられるように、最後まで見たシナリオを端末に残す
        ScenarioRecord.MarkSeen(currentScenario);

        // 終わったことを呼び出し元（GameManagerなど）に伝える
        if (onScenarioFinished != null)
        {
            onScenarioFinished.Invoke();
        }
    }
}
