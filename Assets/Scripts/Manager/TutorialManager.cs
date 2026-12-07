using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.InputSystem;

// 枠で囲む場所と、シーン上のオブジェクトの対応
[Serializable]
public struct TutorialHighlightMapping
{
    public TutorialHighlightTarget target;
    public RectTransform rect;
}

//--------------------------------------------------------------------
// 業務開始前に先輩が仕事を教えるチュートリアルを管理するマネージャー
//--------------------------------------------------------------------
public class TutorialManager : MonoBehaviour
{
    [Header("UI参照")]
    [Tooltip("チュートリアル画面全体の親（机の上に重ねて表示し、後ろを触れないようにする）")]
    public GameObject tutorialPanel;
    public TextMeshProUGUI nameText;
    public TextMeshProUGUI messageText;
    [Tooltip("先輩の立ち絵（なければ空）")]
    public Image characterImage;
    [Tooltip("一度チュートリアルを最後まで見た後だけ表示するスキップボタン")]
    public Button skipButton;
    [Tooltip("説明中の場所を囲む枠（tutorialPanel の子に置く。なければ空）")]
    public RectTransform highlightFrame;
    [Tooltip("セリフを表示する会話ウィンドウ（空ならセリフのテキストの親を使う）")]
    public RectTransform dialogueWindow;

    [Header("会話ウィンドウ")]
    [Tooltip("会話ウィンドウの下地の不透明度（後ろの机が透けて見えるようにする）")]
    [Range(0f, 1f)]
    public float windowBackgroundAlpha = 0.8f;
    [Tooltip("説明中の場所にどうしてもかぶる時の、下地の不透明度")]
    [Range(0f, 1f)]
    public float overlapWindowBackgroundAlpha = 0.4f;

    [Header("枠で囲む場所")]
    [Tooltip("アポイント帳とマニュアル本は毎日作り直されるので、ここに登録しなくてよい")]
    public List<TutorialHighlightMapping> highlightTargets = new List<TutorialHighlightMapping>();

    [Header("演出設定")]
    [Tooltip("1文字表示される秒数")]
    public float textSpeed = 0.03f;
    [Tooltip("枠を対象より外側に広げる幅（ピクセル）")]
    public float highlightPadding = 12f;

    // 一度でも最後まで見たか（新しくゲームを始め直しても残るように PlayerPrefs に持つ）
    private const string CompletedPrefsKey = "TutorialCompleted";

    // 枠を画面の端からこれだけ内側に収める（ピクセル）。線の太さの分、端に食い込んで見切れないようにする
    private const float HighlightScreenMargin = 4f;

    public bool IsPlaying { get; private set; }

    private TutorialData currentData;
    private int currentStepIndex;
    private Action onTutorialFinished;
    private bool isTyping;
    private RectTransform currentHighlightRect;

    // 会話ウィンドウの下地と、シーンで配置した元の位置（上に動かした後に戻すため）
    private Image dialogueWindowImage;
    private Vector2 windowAnchorMin;
    private Vector2 windowAnchorMax;
    private Vector2 windowPivot;
    private Vector2 windowAnchoredPosition;

    private void Awake()
    {
        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(false);
        }

        if (dialogueWindow == null && messageText != null)
        {
            dialogueWindow = messageText.transform.parent as RectTransform;
        }
        if (dialogueWindow != null)
        {
            dialogueWindowImage = dialogueWindow.GetComponent<Image>();
            windowAnchorMin = dialogueWindow.anchorMin;
            windowAnchorMax = dialogueWindow.anchorMax;
            windowPivot = dialogueWindow.pivot;
            windowAnchoredPosition = dialogueWindow.anchoredPosition;
        }
        if (skipButton != null)
        {
            skipButton.onClick.AddListener(SkipTutorial);
        }
    }

    // 一度でもチュートリアルを最後まで見たか
    public bool HasCompletedOnce
    {
        get { return PlayerPrefs.GetInt(CompletedPrefsKey, 0) == 1; }
    }

    // 最後まで見た記録を消して、次回はスキップできない初回の状態に戻す（デバッグパネルから呼ばれる）
    public static void ResetCompletedRecord()
    {
        PlayerPrefs.DeleteKey(CompletedPrefsKey);
        PlayerPrefs.Save();
        Debug.Log("【デバッグ】チュートリアルを最後まで見た記録を消しました。");
    }

    // 指定した日の業務開始前にチュートリアルがあるか
    public bool HasTutorialOn(int day)
    {
        TutorialData data = ServiceLocator.Instance.masterDataManager.tutorialData;
        return data != null && tutorialPanel != null && data.IsPlayedOn(day);
    }

    // チュートリアルを始める。終わったら（スキップした時も）onFinished を呼ぶ
    public void PlayTutorial(Action onFinished)
    {
        currentData = ServiceLocator.Instance.masterDataManager.tutorialData;
        if (currentData == null || tutorialPanel == null)
        {
            onFinished?.Invoke();
            return;
        }

        onTutorialFinished = onFinished;
        currentStepIndex = 0;
        IsPlaying = true;

        // 初回は最後まで見てもらうため、スキップは2回目以降だけにする
        if (skipButton != null)
        {
            skipButton.gameObject.SetActive(HasCompletedOnce);
        }

        tutorialPanel.SetActive(true);
        DisplayStep();
    }

    // スキップボタンから呼ばれる
    public void SkipTutorial()
    {
        if (!IsPlaying)
        {
            return;
        }
        StopAllCoroutines();
        Debug.Log("【チュートリアル】スキップしました。");
        EndTutorial();
    }

    private void Update()
    {
        if (!IsPlaying)
        {
            return;
        }

        // 机の本はドラッグで動かせるので、説明中に動いても枠がついていくようにする
        UpdateHighlightFrame();

        bool isClicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        if (!isClicked)
        {
            return;
        }

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        // スキップボタンやログ画面の操作でセリフが進まないようにする
        if (IsOverSkipButton(mousePosition))
        {
            return;
        }
        var dialogueLog = ServiceLocator.Instance.dialogueLogManager;
        if (dialogueLog != null && dialogueLog.IsBlockingClick(mousePosition))
        {
            return;
        }
        if (DebugPanel.IsBlockingClick(mousePosition))
        {
            return;
        }

        if (isTyping)
        {
            // 文字送り中なら、一気に全文字を表示する
            isTyping = false;
        }
        else
        {
            currentStepIndex++;
            DisplayStep();
        }
    }

    private void DisplayStep()
    {
        if (currentStepIndex >= currentData.steps.Count)
        {
            PlayerPrefs.SetInt(CompletedPrefsKey, 1);
            PlayerPrefs.Save();
            Debug.Log("【チュートリアル】最後まで見ました。次回からスキップできます。");
            EndTutorial();
            return;
        }

        TutorialStep step = currentData.steps[currentStepIndex];
        string speakerName = string.IsNullOrEmpty(step.speakerName) ? currentData.defaultSpeakerName : step.speakerName;
        Sprite sprite = step.characterSprite != null ? step.characterSprite : currentData.defaultCharacterSprite;

        if (nameText != null)
        {
            nameText.text = speakerName;
        }

        if (characterImage != null)
        {
            characterImage.sprite = sprite;
            characterImage.gameObject.SetActive(sprite != null);
        }

        if (ServiceLocator.Instance.dialogueLogManager != null)
        {
            ServiceLocator.Instance.dialogueLogManager.AddEntry(speakerName, step.message);
        }

        currentHighlightRect = FindHighlightRect(step.highlightTarget);
        PlaceDialogueWindow();
        UpdateHighlightFrame();

        StartCoroutine(TypeText(step.message));
    }

    private IEnumerator TypeText(string textToType)
    {
        isTyping = true;
        if (messageText == null)
        {
            isTyping = false;
            yield break;
        }

        messageText.text = "";
        foreach (char c in textToType)
        {
            // クリックで全文表示にされた場合
            if (!isTyping)
            {
                break;
            }
            messageText.text += c;
            yield return new WaitForSeconds(textSpeed);
        }

        messageText.text = textToType;
        isTyping = false;
    }

    private void EndTutorial()
    {
        IsPlaying = false;
        isTyping = false;
        currentHighlightRect = null;
        tutorialPanel.SetActive(false);

        Action onFinished = onTutorialFinished;
        onTutorialFinished = null;
        onFinished?.Invoke();
    }

    // ==========================================
    // 枠での強調表示
    // ==========================================

    private RectTransform FindHighlightRect(TutorialHighlightTarget target)
    {
        if (target == TutorialHighlightTarget.None)
        {
            return null;
        }

        // 机の上の本は毎日作り直されるので、GameManager から今のものを受け取る
        var gameManager = ServiceLocator.Instance.gameManager;
        if (target == TutorialHighlightTarget.AppointmentBook && gameManager.CurrentAppointmentBook != null)
        {
            return gameManager.CurrentAppointmentBook.GetComponent<RectTransform>();
        }
        if (target == TutorialHighlightTarget.ManualBook && gameManager.CurrentManualBook != null)
        {
            return gameManager.CurrentManualBook.GetComponent<RectTransform>();
        }

        foreach (var mapping in highlightTargets)
        {
            if (mapping.target == target && mapping.rect != null)
            {
                return mapping.rect;
            }
        }

        Debug.LogWarning($"チュートリアルで囲む場所（{target}）が TutorialManager に登録されていません。");
        return null;
    }

    // 対象の画面上の範囲に合わせて、枠の位置と大きさを変える
    private void UpdateHighlightFrame()
    {
        if (highlightFrame == null)
        {
            return;
        }

        bool isVisible = currentHighlightRect != null && currentHighlightRect.gameObject.activeInHierarchy;
        highlightFrame.gameObject.SetActive(isVisible);
        if (!isVisible)
        {
            return;
        }

        // 対象と枠が別の Canvas にあってもよいように、いったん画面座標を経由して変換する
        Rect targetScreenRect = GetScreenRect(currentHighlightRect);

        RectTransform frameParent = (RectTransform)highlightFrame.parent;
        Camera frameCamera = GetCanvasCamera(highlightFrame);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(frameParent, targetScreenRect.min, frameCamera, out Vector2 localMin);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(frameParent, targetScreenRect.max, frameCamera, out Vector2 localMax);

        // 余白を足した範囲を、画面（親の範囲）の内側に収める
        // ※画面の端にある物や、ドラッグで端に寄せた本を囲むと、余白の分だけ枠が画面外にはみ出すため
        Vector2 padding = Vector2.one * highlightPadding;
        Vector2 frameMin = Vector2.Min(localMin, localMax) - padding;
        Vector2 frameMax = Vector2.Max(localMin, localMax) + padding;
        Rect screenRect = frameParent.rect;
        Vector2 screenMinLimit = screenRect.min + Vector2.one * HighlightScreenMargin;
        Vector2 screenMaxLimit = screenRect.max - Vector2.one * HighlightScreenMargin;
        frameMin = Vector2.Max(frameMin, screenMinLimit);
        frameMax = Vector2.Min(frameMax, screenMaxLimit);

        // 対象が丸ごと画面外にある時は、枠を出さない
        if (frameMin.x >= frameMax.x || frameMin.y >= frameMax.y)
        {
            highlightFrame.gameObject.SetActive(false);
            return;
        }

        // 親の中央を基準に、左下・右上の点から位置と大きさを決める
        highlightFrame.anchorMin = new Vector2(0.5f, 0.5f);
        highlightFrame.anchorMax = new Vector2(0.5f, 0.5f);
        highlightFrame.pivot = new Vector2(0.5f, 0.5f);
        highlightFrame.anchoredPosition = (frameMin + frameMax) * 0.5f - screenRect.center;
        highlightFrame.sizeDelta = frameMax - frameMin;
    }

    // ==========================================
    // 会話ウィンドウの位置と透明度
    // ==========================================

    // 説明中の場所にかぶらないよう、会話ウィンドウを画面の下（元の位置）か上に置く
    // どちらに置いてもかぶる時は、ウィンドウの下地を薄くして後ろが見えるようにする
    private void PlaceDialogueWindow()
    {
        if (dialogueWindow == null)
        {
            return;
        }

        SetDialogueWindowFlipped(false);
        SetDialogueWindowAlpha(windowBackgroundAlpha);

        if (currentHighlightRect == null || !currentHighlightRect.gameObject.activeInHierarchy)
        {
            return;
        }

        Rect targetScreenRect = GetScreenRect(currentHighlightRect);
        float normalOverlap = GetOverlapArea(GetScreenRect(dialogueWindow), targetScreenRect);
        if (normalOverlap <= 0f)
        {
            return;
        }

        SetDialogueWindowFlipped(true);
        float flippedOverlap = GetOverlapArea(GetScreenRect(dialogueWindow), targetScreenRect);
        if (flippedOverlap >= normalOverlap)
        {
            SetDialogueWindowFlipped(false);
            flippedOverlap = normalOverlap;
        }

        if (flippedOverlap > 0f)
        {
            SetDialogueWindowAlpha(overlapWindowBackgroundAlpha);
        }
    }

    // flipped が true なら、元の配置を画面の上下で反転させた位置に置く
    private void SetDialogueWindowFlipped(bool flipped)
    {
        if (!flipped)
        {
            dialogueWindow.anchorMin = windowAnchorMin;
            dialogueWindow.anchorMax = windowAnchorMax;
            dialogueWindow.pivot = windowPivot;
            dialogueWindow.anchoredPosition = windowAnchoredPosition;
            return;
        }

        // 下端に付いていたウィンドウは上端に付くように、アンカー・ピボット・位置の縦方向を反転する
        dialogueWindow.anchorMin = new Vector2(windowAnchorMin.x, 1f - windowAnchorMax.y);
        dialogueWindow.anchorMax = new Vector2(windowAnchorMax.x, 1f - windowAnchorMin.y);
        dialogueWindow.pivot = new Vector2(windowPivot.x, 1f - windowPivot.y);
        dialogueWindow.anchoredPosition = new Vector2(windowAnchoredPosition.x, -windowAnchoredPosition.y);
    }

    // ウィンドウの下地だけを薄くする（文字は薄くしない）
    private void SetDialogueWindowAlpha(float alpha)
    {
        if (dialogueWindowImage == null)
        {
            return;
        }
        Color color = dialogueWindowImage.color;
        color.a = alpha;
        dialogueWindowImage.color = color;
    }

    // 2 つの範囲が重なっている面積（重なっていなければ 0）
    private static float GetOverlapArea(Rect a, Rect b)
    {
        float width = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
        float height = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
        if (width <= 0f || height <= 0f)
        {
            return 0f;
        }
        return width * height;
    }

    // RectTransform が画面上で占める範囲（スクリーン座標）
    private static Rect GetScreenRect(RectTransform rect)
    {
        Vector3[] corners = new Vector3[4];
        rect.GetWorldCorners(corners);
        Camera camera = GetCanvasCamera(rect);
        Vector2 screenMin = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        Vector2 screenMax = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
        return Rect.MinMaxRect(
            Mathf.Min(screenMin.x, screenMax.x), Mathf.Min(screenMin.y, screenMax.y),
            Mathf.Max(screenMin.x, screenMax.x), Mathf.Max(screenMin.y, screenMax.y));
    }

    // Overlay の Canvas はカメラなしで座標変換する
    private static Camera GetCanvasCamera(Transform target)
    {
        Canvas canvas = target.GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            return null;
        }

        // 入れ子の Canvas はカメラを持たないので、一番外側の Canvas の設定を見る
        Canvas rootCanvas = canvas.rootCanvas;
        if (rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            return null;
        }
        return rootCanvas.worldCamera;
    }

    private bool IsOverSkipButton(Vector2 screenPosition)
    {
        if (skipButton == null || !skipButton.gameObject.activeInHierarchy)
        {
            return false;
        }
        RectTransform rect = (RectTransform)skipButton.transform;
        return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPosition, GetCanvasCamera(rect));
    }
}
