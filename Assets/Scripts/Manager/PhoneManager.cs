using UnityEngine;
using System.Collections;
using System;

public class PhoneManager : MonoBehaviour
{
    public enum PhoneState
    {
        Idle,
        Ringing,
        Talking
    }
    
    public PhoneState currentState = PhoneState.Idle;

    [Header("着信演出")]
    public float ringInterval = 1.0f; // ベルが鳴る間隔
    
    [Tooltip("電話が鳴り始めてから切れるまでの制限時間（秒）")]
    public float phoneTimeoutSeconds = 10f; 
    private Coroutine timeoutCoroutine; // タイマー管理用

    // 警備員を呼んでから連行の判定が終わるまでの間か（この間は書類返却による判定をしない）
    public bool IsCallingSecurity { get; private set; }

    [Header("内線確認")]
    [Tooltip("内線確認が使えるようになる日（この日以降に使える）")]
    [Min(1)]
    public int extensionUnlockDay = 5;

    [Tooltip("内線の会話で、1 つのセリフにかける最低の秒数。この間も時計は進むので、内線を使う手間になる")]
    public float extensionTalkSeconds = 2.0f;

    // 内線の会話のセリフ数（こちらの問い合わせと、相手の答え）
    private const int ExtensionLineCount = 2;

    // 今日は内線確認が使えるか
    public bool IsExtensionUnlocked
    {
        get { return ServiceLocator.Instance.gameManager.currentDay >= extensionUnlockDay; }
    }

    // 内線の相手の答えが空の時の決まり文句
    private const string DefaultExtensionClearedAnswer = "確認しました。こちらで把握しております。お通しして大丈夫です。";
    private const string DefaultExtensionNotClearedAnswer = "そのようなお話は伺っておりません。こちらでは確認が取れませんね。";

    // ==========================================
    // 発信：内線で相手部署に確認する
    // ==========================================
    // 今の客の矛盾（category）について確認する。掛けられなかった時は false
    public bool CallExtension(InspectCategory category)
    {
        if (!IsExtensionUnlocked)
        {
            return false;
        }

        var visitorManager = ServiceLocator.Instance.visitorManager;
        if (currentState != PhoneState.Idle || visitorManager == null || !visitorManager.IsVisitorPresent)
        {
            if (ServiceLocator.Instance.notificationManager != null)
            {
                ServiceLocator.Instance.notificationManager.ShowLog("今は内線を掛けられない", Color.yellow);
            }
            return false;
        }

        StartCoroutine(ExtensionSequence(visitorManager.CurrentVisitor, category));
        return true;
    }

    private IEnumerator ExtensionSequence(VisitorInfo visitor, InspectCategory category)
    {
        currentState = PhoneState.Talking;
        SoundManager.Play(SeType.PhonePickUp);

        // 答えと結果は、来訪者の会話データのうち、その矛盾に対する尋問データで決める
        // ※イベントの日はイベント用の会話を使っているので、尋問と同じく窓口で使っている会話データを見る
        var dialogueManager = ServiceLocator.Instance.dialogueManager;
        VisitorDialogueContainer dialogue = dialogueManager.CurrentVisitorDialogue ?? visitor.GetMyDialogueData();
        InterrogationData data = (dialogue != null) ? dialogue.GetInterrogation(category) : null;
        bool isCleared = data != null && data.isClearedByExtension;
        string answer = (data != null && !string.IsNullOrEmpty(data.extensionAnswer))
            ? data.extensionAnswer
            : (isCleared ? DefaultExtensionClearedAnswer : DefaultExtensionNotClearedAnswer);

        string label = JudgeManager.GetCategoryLabel(category);
        dialogueManager.BeginInterruption();
        dialogueManager.ShowInterruptDialogue("あなた", $"受付です。{visitor.name}様の{label}の件で確認させてください。");
        dialogueManager.ShowInterruptDialogue("📞内線", answer);

        // セリフを読み終わるまで待つ。短いセリフでも内線の手間として最低限の時間はかける
        float minEndTime = Time.time + extensionTalkSeconds * ExtensionLineCount;
        yield return new WaitUntil(() => !dialogueManager.IsPlaying && Time.time >= minEndTime);

        dialogueManager.EndInterruption();
        currentState = PhoneState.Idle;

        // 通話中に客が帰っていたら、次の客の結果にしない
        var visitorManager = ServiceLocator.Instance.visitorManager;
        if (!visitorManager.IsVisitorPresent || visitorManager.CurrentVisitor.name != visitor.name)
        {
            yield break;
        }

        Debug.Log($"【内線確認】{visitor.name} の {category}：{(isCleared ? "問題なし" : "確認取れず")}");
        if (ServiceLocator.Instance.judgeManager != null)
        {
            ServiceLocator.Instance.judgeManager.RecordExtensionResult(category, isCleared);
        }

        var notification = ServiceLocator.Instance.notificationManager;
        if (isCleared)
        {
            if (notification != null)
            {
                notification.ShowLog($"内線で確認：{label}の件は問題なし", Color.green, true);
            }
        }
        else
        {
            if (notification != null)
            {
                notification.ShowLog($"内線で確認：{label}の件は確認が取れなかった", Color.yellow, true);
            }
            // 確認が取れなかった客は怪しいので、警備員も呼べるようにする
            visitorManager.canCallSecurity = true;
        }
    }

    // ==========================================
    // 発信：警備員を呼ぶ（拘束イベント）
    // ==========================================
    public void CallSecurity()
    {
        if (currentState != PhoneState.Idle)
        {
            return;
        }
        
        // 客がいない時は掛けられない
        if (!ServiceLocator.Instance.visitorManager.IsVisitorPresent)
        {
            return;
        }

        StartCoroutine(SecuritySequence());
        
        // 警備員を呼んだらフラグ下ろす
        if (ServiceLocator.Instance.visitorManager != null)
        {
            ServiceLocator.Instance.visitorManager.canCallSecurity = false;
        }
    }

    private IEnumerator SecuritySequence()
    {
        currentState = PhoneState.Talking;
        IsCallingSecurity = true;

        // 連行する客は呼んだ時点の客で確定させる
        VisitorInfo detainedVisitor = ServiceLocator.Instance.visitorManager.CurrentVisitor;

        // 1. 警備員との会話（読み終わるまで待つ）
        var dialogueManager = ServiceLocator.Instance.dialogueManager;
        dialogueManager.BeginInterruption();
        dialogueManager.ShowInterruptDialogue("📞警備員", "はい、警備室です。どうしましたか？");
        dialogueManager.ShowInterruptDialogue("あなた", "不審者がいます。連行をお願いします。");
        dialogueManager.ShowInterruptDialogue("📞警備員", "了解しました。すぐに向かいます。");
        yield return new WaitUntil(() => !dialogueManager.IsPlaying);

        // 2. 拘束して客を強制退場させる（JudgeManagerの拒否・クリア処理を呼ぶ）
        Debug.Log("警備員が来訪者を連行しました！");

        // TODO: 専用の連行アニメーションを入れる
        // ※中断中に客を帰すので、待たせていた客の会話はここで捨てられる
        ServiceLocator.Instance.documentManager.ClearDocument();
        ServiceLocator.Instance.visitorManager.ClearVisitor();

        // 電話を切る
        dialogueManager.EndInterruption();
        currentState = PhoneState.Idle;

        yield return new WaitForSeconds(1.0f);
        
        if (ServiceLocator.Instance.judgeManager != null)
        {
            ServiceLocator.Instance.judgeManager.EvaluateDetain(detainedVisitor);
        }
        IsCallingSecurity = false;
    }

    // ==========================================
    // 着信：上司などから電話がかかってくる
    // ==========================================
    private PhoneEvent currentPhoneEvent;
    
    // 通話が終わった時に実行したい処理
    private Action onCallFinishedCallback;

    // 着信を開始する。通話中などで着信できなかった場合は false を返す
    public bool TriggerIncomingCall(PhoneEvent phoneEvent, Action onFinished = null)
    {
        if (currentState != PhoneState.Idle)
        {
            return false;
        }

        currentPhoneEvent = phoneEvent;
        currentState = PhoneState.Ringing;
        onCallFinishedCallback = onFinished;
        
        StartCoroutine(RingRoutine());
        
        if (timeoutCoroutine != null)
        {
            StopCoroutine(timeoutCoroutine);
        }
        timeoutCoroutine = StartCoroutine(PhoneTimeoutRoutine());
        return true;
    }

    private IEnumerator RingRoutine()
    {
        // プレイヤーが電話に出るまでベルを鳴らし続ける
        while (currentState == PhoneState.Ringing)
        {
            Debug.Log("ジリリリリ！ (着信音)");
            SoundManager.Play(SeType.PhoneRing);
            // TODO: ここで PhoneUI を揺らすアニメーションを再生
            yield return new WaitForSeconds(ringInterval);
        }
    }

    // プレイヤーが鳴っている電話をクリックした時
    public void AnswerPhone()
    {
        if (currentState != PhoneState.Ringing)
        {
            return;
        }
        
        // 電話を取ったのでペナルティ用のタイマーを停止する
        if (timeoutCoroutine != null)
        {
            StopCoroutine(timeoutCoroutine);
            timeoutCoroutine = null;
        }

        SoundManager.Play(SeType.PhonePickUp);

        StartCoroutine(IncomingCallSequence());
    }

    private IEnumerator IncomingCallSequence()
    {
        currentState = PhoneState.Talking;

        // 客の会話を止めて電話に出る。止めた客の会話は、電話が終わってから流し直す
        var dialogueManager = ServiceLocator.Instance.dialogueManager;
        dialogueManager.BeginInterruption();
        dialogueManager.ShowInterruptDialogue($"📞{currentPhoneEvent.callerName}", currentPhoneEvent.message);

        // 長いセリフでも途中で切れないよう、読み終わってウィンドウが閉じるまで待つ
        yield return new WaitUntil(() => !dialogueManager.IsPlaying);

        dialogueManager.EndInterruption();
        currentState = PhoneState.Idle;
        
        // 通話が終了した直後に、メモを生成する！
        if (ServiceLocator.Instance.documentManager != null)
        {
            ServiceLocator.Instance.documentManager.CreateMemo(currentPhoneEvent.callerName, currentPhoneEvent.memoId);
        }
        
        if (onCallFinishedCallback != null)
        {
            onCallFinishedCallback.Invoke();
            onCallFinishedCallback = null;
        }
    }
    
    // 鳴っている電話を、ペナルティなしで切る（業務終了時に GameManager から呼ばれる）
    // ※リザルト画面の裏で鳴り続けると、出られないまま「電話に出なかった」ペナルティが付いてしまうため
    public void CancelRinging()
    {
        if (currentState != PhoneState.Ringing)
        {
            return;
        }

        if (timeoutCoroutine != null)
        {
            StopCoroutine(timeoutCoroutine);
            timeoutCoroutine = null;
        }
        currentState = PhoneState.Idle;
        onCallFinishedCallback = null;
        Debug.Log($"業務が終わったので、鳴っていた電話（{currentPhoneEvent.callerName}）を切りました。");
    }

    // 放置によるタイムアウト処理（ペナルティ）
    private IEnumerator PhoneTimeoutRoutine()
    {
        // 設定された秒数だけ待機する（この間に AnswerPhone() が呼ばれれば止まる）
        yield return new WaitForSeconds(phoneTimeoutSeconds);

        Debug.LogWarning("時間切れ！本部からの電話を無視しました。");

        // ペナルティとお知らせログの表示
        if (ServiceLocator.Instance.economyManager != null)
        {
            ServiceLocator.Instance.economyManager.AddPenalty("電話に出なかった");
        }

        // 着信状態を強制解除する
        currentState = PhoneState.Idle;
        
        if (onCallFinishedCallback != null)
        {
            onCallFinishedCallback.Invoke();
            onCallFinishedCallback = null;
        }
    }
}
