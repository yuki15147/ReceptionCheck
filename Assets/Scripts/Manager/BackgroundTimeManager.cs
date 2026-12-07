using UnityEngine;
using UnityEngine.UI;

public class BackgroundTimeManager : MonoBehaviour
{
    [Header("背景の割り当て")]
    public Image backgroundOverlay; // 背景画像の上に重ねる、色を変える用のパネル(Image)

    [Header("時間帯の色設定")]
    public Color dayColor = new Color(0, 0, 0, 0);       // 昼：透明（元の画像そのまま）
    public Color eveningColor = new Color(1f, 0.4f, 0f, 0.3f); // 夕方：少しオレンジ
    public Color nightColor = new Color(0f, 0f, 0.3f, 0.6f);   // 夜：暗い紺色
    [Tooltip("業務時間のうち、どの割合（0.0～1.0）で完全に夕方になるか")]
    [Range(0.01f, 0.99f)] // 0や1にしてゼロ除算エラーが起きないように制限します
    public float eveningRatio = 0.7f;
    
    [Header("業務時間設定")]
    [Tooltip("9:00〜17:00（ゲーム内 8 時間）にかける実時間（秒）。480 秒ならゲーム内 1 分 = 実時間 1 秒")]
    public float workDuration = 480f;

    [Header("早送り")]
    [Tooltip("早送りボタンを押した時、時計を何倍の速さで進めるか")]
    [Range(1f, 20f)]
    public float fastForwardScale = 6f;
    [Tooltip("早送りの開始・停止を切り替えるボタン。早送りできる時だけ表示する（OnClick に ToggleFastForward を割り当てる）")]
    public GameObject fastForwardButton;
    [Tooltip("早送りボタンのアイコンを表示する Image（空なら画像は変えない）")]
    public Image fastForwardButtonIcon;
    [Tooltip("早送りしていない時のアイコン（icon_fastforward）")]
    public Sprite fastForwardStartSprite;
    [Tooltip("早送り中のアイコン（icon_stop）")]
    public Sprite fastForwardStopSprite;
    [Tooltip("早送り中だけ表示するもの（「⏩ 早送り中」の表示など）")]
    public GameObject fastForwardIndicator;

    private float currentTime = 0f;
    private bool isWorking = false;  // 時計が動いているか
    public bool IsWorking => isWorking;
    public bool isOvertime { get; private set; } = false; // 現在、残業中かどうか
    // プレイヤーの操作で時計を早送りしているか
    public bool IsFastForwarding { get; private set; } = false;
    // 今は早送りできる状態か（窓口が空いて次の客を待っている間。VisitorManager が毎フレーム知らせる）
    private bool canFastForward = false;

    private void Start()
    {
        if (backgroundOverlay != null)
        {
            backgroundOverlay.color = dayColor;
        }
        UpdateFastForwardUI();
    }

    // ==========================================
    // 時計のコントロール（GameManagerから呼ぶ）
    // ==========================================
    public void StartWorkClock()
    {
        currentTime = 0f;
        isWorking = true;
        isOvertime = false;
        ResetFastForward();

        if (backgroundOverlay != null) backgroundOverlay.color = dayColor;
        Debug.Log("業務開始！時計が動き始めました。");
    }

    // 時計を 9:00 に戻して止めておく（業務開始ボタンを押すまでの準備中に使う）
    public void ResetWorkClock()
    {
        currentTime = 0f;
        isWorking = false;
        isOvertime = false;
        ResetFastForward();

        if (backgroundOverlay != null)
        {
            backgroundOverlay.color = dayColor;
        }
    }

    public void StopWorkClock()
    {
        isWorking = false;
        ResetFastForward();
        Debug.Log($"業務終了。本日の労働時間: {currentTime:F1}秒");
    }

    // ==========================================
    // 早送り
    // ==========================================
    // 今が早送りできる状態かを受け取る。できなくなったら（客が着いた・電話が鳴ったなど）早送りを止める
    public void SetCanFastForward(bool can)
    {
        canFastForward = can && isWorking;
        if (!canFastForward)
        {
            StopFastForward();
        }
        UpdateFastForwardUI();
    }

    // 早送りボタンから呼ばれる。早送りしていなければ始め、早送り中なら止める
    public void ToggleFastForward()
    {
        if (IsFastForwarding)
        {
            StopFastForward();
        }
        else
        {
            StartFastForward();
        }
    }

    // 次の客が着くまで時計を速く進める
    public void StartFastForward()
    {
        if (!canFastForward || IsFastForwarding)
        {
            return;
        }
        IsFastForwarding = true;
        Debug.Log("次の来客まで時計を早送りします。");
        UpdateFastForwardUI();
    }

    // 早送りを止めて通常の速さに戻す
    public void StopFastForward()
    {
        if (!IsFastForwarding)
        {
            return;
        }
        IsFastForwarding = false;
        Debug.Log("時計を通常の速さに戻しました。");
        UpdateFastForwardUI();
    }

    // 業務の開始・終了時に、早送りできない状態に戻す
    private void ResetFastForward()
    {
        canFastForward = false;
        IsFastForwarding = false;
        UpdateFastForwardUI();
    }

    // 早送りボタンと早送り中の表示を、今の状態に合わせて出し分ける
    private void UpdateFastForwardUI()
    {
        // ボタンは早送り中も出したままにして、もう一度押せば止められるようにする
        SetActiveIfChanged(fastForwardButton, canFastForward);
        SetActiveIfChanged(fastForwardIndicator, IsFastForwarding);

        if (fastForwardButtonIcon != null)
        {
            Sprite icon = IsFastForwarding ? fastForwardStopSprite : fastForwardStartSprite;
            if (icon != null && fastForwardButtonIcon.sprite != icon)
            {
                fastForwardButtonIcon.sprite = icon;
            }
        }
    }

    // 毎フレーム呼ばれるので、状態が変わる時だけ SetActive する
    private static void SetActiveIfChanged(GameObject target, bool isActive)
    {
        if (target != null && target.activeSelf != isActive)
        {
            target.SetActive(isActive);
        }
    }

    // ==========================================
    // 毎フレームの時間のカウントと色の更新
    // ==========================================
    void Update()
    {
        if (!isWorking)
        {
            return;
        }

        currentTime += Time.deltaTime * (IsFastForwarding ? fastForwardScale : 1f);

        // 定時（workDuration）を超えた瞬間の判定
        if (currentTime >= workDuration && !isOvertime)
        {
            isOvertime = true;
            Debug.LogWarning("定時を過ぎました！これより残業に入ります。");
            SoundManager.Play(SeType.WorkEndBell);
        }

        UpdateBackgroundColor();
    }

    // 経過時間に合わせて背景色を滑らかに変える
    private void UpdateBackgroundColor()
    {
        if (backgroundOverlay == null)
        {
            return;
        }

        // 定時までの進行度（0.0 ～ 1.0）
        float progressRatio = currentTime / workDuration;

        Color targetColor;

        if (progressRatio < eveningRatio)
        {
            // 業務の前半（昼〜夕方）
            float t = progressRatio / eveningRatio; 
            targetColor = Color.Lerp(dayColor, eveningColor, t);
        }
        else if (progressRatio <= 1.0f)
        {
            // 業務の後半（夕方〜定時の夜）
            float t = (progressRatio - eveningRatio) / (1.0f - eveningRatio);
            targetColor = Color.Lerp(eveningColor, nightColor, t);
        }
        else
        {
            // 定時以降（残業中）は夜の色のまま固定
            targetColor = nightColor; 
        }

        backgroundOverlay.color = targetColor;
    }
    
    public string GetGameTimeStr()
    {
        // 9:00からスタートし、workDuration 秒で 17:00(8時間経過) になる計算
        float elapsedHours = (currentTime / workDuration) * 8f; 
        float totalHours = 9f + elapsedHours;

        // 残業中などで24時を超えないようにする（最大23:59などにする場合はここで制限）
        if (totalHours >= 24f)
        {
            totalHours = 23.99f;
        } 

        int h = Mathf.FloorToInt(totalHours);
        int m = Mathf.FloorToInt((totalHours - h) * 60f);

        return $"{h:D2}:{m:D2}";
    }
    
    // ゲーム内時刻を指定した時刻（0 時からの分）まで進める。業務中だけ有効で、時計は戻さない（デバッグパネルから呼ばれる）
    // ※時刻を戻すと、すでに鳴った電話や来た客と時刻が食い違うため
    public void AdvanceToGameMinutes(int targetMins)
    {
        if (!isWorking)
        {
            return;
        }

        float targetTime = (targetMins - WorkStartMins) / WorkHours / 60f * workDuration;
        if (targetTime <= currentTime)
        {
            return;
        }
        currentTime = targetTime;
        Debug.Log($"【デバッグ】時計を {GetGameTimeStr()} まで進めました。");
    }

    // 業務の始まりの時刻（9:00、0 時からの分）と、定時までの時間（時間）
    private const int WorkStartMins = 9 * 60;
    private const float WorkHours = 8f;

    // 現在のゲーム内時刻を「分」で返す
    public int GetCurrentGameMinutes()
    {
        // 9時からスタートし、workDurationで8時間経過する計算
        float elapsedHours = (currentTime / workDuration) * 8f;
        int hours = 9 + Mathf.FloorToInt(elapsedHours);
        int minutes = Mathf.FloorToInt((elapsedHours - Mathf.FloorToInt(elapsedHours)) * 60f);
        
        return hours * 60 + minutes;
    }
}
