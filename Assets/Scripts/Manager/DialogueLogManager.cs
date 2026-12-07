using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections.Generic;
using System.Text;

//--------------------------------------------------------------------
// 会話のログ（バックログ）を管理するマネージャー
// 業務中の会話とシナリオのセリフを記録し、ログ画面で読み返せるようにする
//--------------------------------------------------------------------
public class DialogueLogManager : MonoBehaviour
{
    [Header("ログ画面UI")]
    [Tooltip("ログ画面のパネル全体（画面全体を覆い、後ろのクリックを遮るもの）")]
    public GameObject logPanel;
    [Tooltip("ログをスクロールさせる Scroll Rect")]
    public ScrollRect scrollRect;
    [Tooltip("ログの本文を表示するテキスト（Scroll Rect の Content の中に置く）")]
    public TextMeshProUGUI logText;
    [Tooltip("ログ画面を閉じるボタン")]
    public Button closeButton;
    [Tooltip("ログ画面を開くボタン（業務画面用・シナリオ画面用など、複数登録できる）")]
    public Button[] openButtons;

    [Header("設定")]
    [Tooltip("記録しておく会話の最大件数（超えた分は古いものから消える）")]
    [Range(10, 300)]
    public int maxEntryCount = 100;
    [Tooltip("ログ画面を開いている間、ゲーム内の時間を止めるか")]
    public bool pauseWhileOpen = true;

    public bool IsOpen { get; private set; }

    private const string DayHeaderFormat = "<align=center><color=#AAAAAA>―― Day {0} ――</color></align>";
    private const string SpeakerFormat = "<color=#FFD966>{0}</color>";
    private const string EmptyLogText = "まだ会話はありません。";
    private const float PausedTimeScale = 0f;
    private const float NormalTimeScale = 1f;
    private const float ScrollBottomPosition = 0f; // Scroll Rect の一番下（最新の会話）

    // ログ1件分
    private class LogEntry
    {
        public int day;
        public string speakerName;
        public string message;
    }

    private List<LogEntry> entries = new List<LogEntry>();

    void Awake()
    {
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(CloseLog);
        }

        if (openButtons != null)
        {
            foreach (var button in openButtons)
            {
                if (button != null)
                {
                    button.onClick.AddListener(OpenLog);
                }
            }
        }

        if (logPanel != null)
        {
            logPanel.SetActive(false);
        }
    }

    void Update()
    {
        if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CloseLog();
        }
    }

    void OnDestroy()
    {
        // ログを開いたままシーンを読み込み直しても、時間が止まったままにならないようにする
        if (IsOpen && pauseWhileOpen)
        {
            Time.timeScale = NormalTimeScale;
        }
    }

    // ==========================================
    // 記録
    // ==========================================

    // 会話を1件記録する（会話ウィンドウやシナリオにセリフが表示された時に呼ばれる）
    public void AddEntry(string speakerName, string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return;
        }

        var gameManager = ServiceLocator.Instance.gameManager;
        entries.Add(new LogEntry()
        {
            day = (gameManager != null) ? gameManager.currentDay : 0,
            speakerName = speakerName,
            message = message,
        });

        if (entries.Count > maxEntryCount)
        {
            entries.RemoveRange(0, entries.Count - maxEntryCount);
        }

        // 開いている最中に増えた分もすぐ読めるようにする
        if (IsOpen)
        {
            RefreshView();
        }
    }

    // ==========================================
    // 開閉
    // ==========================================

    // ログ画面を開く（ログボタンから呼ばれる）
    public void OpenLog()
    {
        if (IsOpen)
        {
            return;
        }
        IsOpen = true;

        if (pauseWhileOpen)
        {
            Time.timeScale = PausedTimeScale;
        }

        if (logPanel != null)
        {
            logPanel.SetActive(true);
        }

        RefreshView();
    }

    // ログ画面を閉じる（閉じるボタン・Escキーから呼ばれる）
    public void CloseLog()
    {
        if (!IsOpen)
        {
            return;
        }
        IsOpen = false;

        if (pauseWhileOpen)
        {
            Time.timeScale = NormalTimeScale;
        }

        if (logPanel != null)
        {
            logPanel.SetActive(false);
        }
    }

    // その位置のクリックを、シナリオのセリフ送りに使わせたくないか
    // （ログ画面を開いている間と、ログを開くボタンの上を押した時）
    public bool IsBlockingClick(Vector2 screenPosition)
    {
        if (IsOpen)
        {
            return true;
        }

        if (openButtons == null)
        {
            return false;
        }

        foreach (var button in openButtons)
        {
            if (button == null || !button.gameObject.activeInHierarchy)
            {
                continue;
            }

            // Overlay のキャンバスはカメラなしで判定する
            Canvas canvas = button.GetComponentInParent<Canvas>();
            Camera uiCamera = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? canvas.worldCamera : null;

            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, screenPosition, uiCamera))
            {
                return true;
            }
        }
        return false;
    }

    // ==========================================
    // 表示
    // ==========================================

    // ログの本文を作り直し、一番下（最新の会話）までスクロールする
    private void RefreshView()
    {
        if (logText == null)
        {
            Debug.LogWarning("DialogueLogManager にログの本文テキストがセットされていません。");
            return;
        }

        logText.text = BuildLogText();

        if (scrollRect != null)
        {
            // テキストの高さが反映されてからでないと、一番下の位置がずれる
            Canvas.ForceUpdateCanvases();
            scrollRect.verticalNormalizedPosition = ScrollBottomPosition;
        }
    }

    private string BuildLogText()
    {
        if (entries.Count == 0)
        {
            return EmptyLogText;
        }

        StringBuilder builder = new StringBuilder();
        int lastDay = -1;
        foreach (var entry in entries)
        {
            // 日が変わった所に見出しを入れる
            if (entry.day != lastDay)
            {
                builder.AppendLine(string.Format(DayHeaderFormat, entry.day));
                builder.AppendLine();
                lastDay = entry.day;
            }

            // 話者名のない行（地の文）は本文だけにする
            if (!string.IsNullOrEmpty(entry.speakerName))
            {
                builder.AppendLine(string.Format(SpeakerFormat, entry.speakerName));
            }
            builder.AppendLine(entry.message);
            builder.AppendLine();
        }
        return builder.ToString().TrimEnd();
    }
}
