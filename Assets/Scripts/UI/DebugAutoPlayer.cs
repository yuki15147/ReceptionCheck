using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

//--------------------------------------------------------------------
// 開発用の自動プレイ（デバッグパネルから開始・停止する）
// シナリオとチュートリアルを飛ばし、業務を始め、電話に出て、客を設定した正解率で処理し、
// リザルトから次の日へ進む、を繰り返す
// 目標のイベントを選んでおくと、その達成に必要な買い物をリザルトで行い、イベントの客は必ず正しく処理する
//--------------------------------------------------------------------
public class DebugAutoPlayer : MonoBehaviour
{
    // 賄賂を差し出してくる客への対応
    public enum BribeChoice
    {
        NotInterrogate, // 尋問しない（賄賂の話にならない）
        Accept,         // 尋問して、賄賂を受け取る
        Decline,        // 尋問して、賄賂を断る
    }

    // 1 つの操作をしてから次の操作をするまでの待ち（ゲーム内の秒。時間の速さを上げると短くなる）
    private const float ActionInterval = 0.3f;
    // 窓口に客がいない・処理できない間の、状態を見直す間隔（ゲーム内の秒）
    private const float IdleInterval = 0.1f;

    [Header("設定")]
    [Tooltip("客を正しく処理する確率（0〜1）")]
    [Range(0f, 1f)]
    public float accuracy = 1f;
    [Tooltip("客が書類を出してから処理するまでの待ち（ゲーム内の秒）")]
    [Range(0f, 10f)]
    public float judgeDelaySeconds = 1f;
    [Tooltip("朝・夜のシナリオ（ストーリー）を飛ばすか。飛ばさない時は、シナリオの間だけ自動プレイが待つので、自分でクリックして読み進める")]
    public bool isSkippingScenarios = true;
    [Tooltip("シナリオを飛ばさない時に、セリフを表示し終えてから次のセリフへ進むまでの待ち（実際の秒。時間の速さに関係しない）。0 なら自動では進めない")]
    [Range(0f, 10f)]
    public float scenarioLineDelaySeconds = 1f;
    [Tooltip("賄賂を差し出す尋問がある客への対応。受け取る・断るの時は、書類を処理する前にその尋問をする")]
    public BribeChoice bribeChoice = BribeChoice.NotInterrogate;
    [Tooltip("窓口が空いたら、到着時刻まで時計を進めて次の客をすぐ呼ぶか")]
    public bool isCallingVisitorsImmediately = true;
    [Tooltip("この日のリザルトまで進んだら止める（0 = 止めない）")]
    [Min(0)]
    public int stopDay = 0;

    [Header("イベント")]
    [Tooltip("達成を目指すイベントの ID（GameEventDetail.eventId）")]
    public List<string> targetEventIds = new List<string>();
    [Tooltip("目標のイベント・抽選券に要る商品や所持金が足りない時（お金不足・販売期間外・購入上限）に、無料でもらう")]
    public bool isGrantingWhenShort = false;

    public bool IsRunning { get; private set; }
    // 止まった理由（パネルに表示する）
    public string StatusText { get; private set; } = "停止中";

    // 開始してからの成績
    public int CorrectCount { get; private set; }
    public int WrongCount { get; private set; }
    public int FinishedDayCount { get; private set; }
    public int AcceptedBribeCount { get; private set; }
    public int DeclinedBribeCount { get; private set; }

    // ライブ抽選の抽選券（ShopData の itemId）ごとの、持っておく枚数（0 = 買わない）
    private readonly Dictionary<string, int> lotteryTicketCounts = new Dictionary<string, int>();

    private float nextActionTime;
    // シナリオを読ませる時の、表示し終えたセリフ（ScenarioManager.DisplayedLineCount）と、次へ進める時刻（実際の秒）
    private int readyLineCount = -1;
    private float lineAdvanceTime;
    // 処理を待っている客と、処理してよくなる時刻。客は GetVisitorKey で区別する
    private int waitingVisitorKey = -1;
    private float judgeTime;
    // 処理済みの客（窓口から下がるまでの間に、もう一度処理しないようにする）
    private int processedVisitorKey = -1;
    // 賄賂の尋問をするか調べ終えた客（同じ客に 2 回尋問しないようにする）
    private int bribeCheckedVisitorKey = -1;
    // 客を区別する番号の、日ごとの桁（1 日の来客がこの人数を超えない前提）
    private const int VisitorKeyDayMultiplier = 1000;

    // 自動プレイを始める
    public void StartAutoPlay()
    {
        IsRunning = true;
        CorrectCount = 0;
        WrongCount = 0;
        FinishedDayCount = 0;
        AcceptedBribeCount = 0;
        DeclinedBribeCount = 0;
        waitingVisitorKey = -1;
        processedVisitorKey = -1;
        bribeCheckedVisitorKey = -1;
        nextActionTime = 0f;
        StatusText = "実行中";
        Debug.Log($"【自動プレイ】開始します（正解率 {accuracy:P0}）。");
    }

    // 自動プレイを止める
    public void StopAutoPlay(string reason = "手動で停止")
    {
        if (!IsRunning)
        {
            return;
        }
        IsRunning = false;
        StatusText = $"停止中（{reason}）";
        Debug.Log($"【自動プレイ】停止しました：{reason}（正解 {CorrectCount} / 間違い {WrongCount} / {FinishedDayCount} 日）");
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // 日付ジャンプなどで同じ日をやり直すと、客を区別する番号が前と重なるので忘れておく
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        waitingVisitorKey = -1;
        processedVisitorKey = -1;
        bribeCheckedVisitorKey = -1;
        nextActionTime = 0f;
    }

    private void Update()
    {
        if (!IsRunning)
        {
            return;
        }

        // シーンの読み込み直し中（日付ジャンプ・ロード・タイトルへ戻る）は何もしない
        var services = ServiceLocator.Instance;
        if (services == null || services.gameManager == null)
        {
            return;
        }
        // ログ画面を開いている間は時間が止まっているので、操作しない
        if (services.dialogueLogManager != null && services.dialogueLogManager.IsOpen)
        {
            return;
        }
        if (Time.time < nextActionTime)
        {
            return;
        }

        bool hasActed = Step(services);
        nextActionTime = Time.time + (hasActed ? ActionInterval : IdleInterval);
    }

    // 今の場面に応じた操作を 1 つ行う。何か操作したら true
    private bool Step(ServiceLocator services)
    {
        var gameManager = services.gameManager;

        if (gameManager.endingPanel != null && gameManager.endingPanel.activeSelf)
        {
            StopAutoPlay("エンディングに到達");
            return false;
        }

        if (services.scenarioManager != null && services.scenarioManager.IsPlaying)
        {
            if (!isSkippingScenarios)
            {
                return StepScenarioReading(services.scenarioManager);
            }
            services.scenarioManager.SkipScenario();
            return true;
        }

        if (services.tutorialManager != null && services.tutorialManager.IsPlaying)
        {
            services.tutorialManager.SkipTutorial();
            return true;
        }

        if (gameManager.titleScreen != null && gameManager.titleScreen.panel != null && gameManager.titleScreen.panel.activeSelf)
        {
            gameManager.StartNewGame();
            return true;
        }

        if (gameManager.resultPanel != null && gameManager.resultPanel.activeSelf)
        {
            return StepResult(services);
        }

        if (gameManager.workStartButton != null && gameManager.workStartButton.activeSelf)
        {
            gameManager.BeginWork();
            return true;
        }

        if (services.backgroundTimeManager != null && services.backgroundTimeManager.IsWorking)
        {
            return StepWork(services);
        }
        return false;
    }

    // シナリオを飛ばさずに読ませる：セリフを表示し終えてから、決めた秒数たったら次のセリフへ進める
    // ※待っている間にプレイヤーがクリックで進めてもよい（セリフが変われば待ち直す）
    private bool StepScenarioReading(ScenarioManager scenarioManager)
    {
        if (scenarioLineDelaySeconds <= 0f || scenarioManager.IsTyping)
        {
            return false;
        }

        int lineCount = scenarioManager.DisplayedLineCount;
        if (readyLineCount != lineCount)
        {
            readyLineCount = lineCount;
            lineAdvanceTime = Time.unscaledTime + scenarioLineDelaySeconds;
            return false;
        }
        if (Time.unscaledTime < lineAdvanceTime)
        {
            return false;
        }

        scenarioManager.AdvanceLine();
        return false;
    }

    // 賄賂を差し出す尋問をして、設定どおりに受け取る・断る。何か操作したら true
    private bool StepBribe(DialogueManager dialogueManager, int visitorKey)
    {
        if (dialogueManager == null || bribeChoice == BribeChoice.NotInterrogate)
        {
            return false;
        }

        if (dialogueManager.IsBribeChoiceShown)
        {
            bool isAccepting = bribeChoice == BribeChoice.Accept;
            dialogueManager.DebugChooseBribe(isAccepting);
            if (isAccepting)
            {
                AcceptedBribeCount++;
            }
            else
            {
                DeclinedBribeCount++;
            }
            return true;
        }

        if (bribeCheckedVisitorKey == visitorKey)
        {
            return false;
        }
        bribeCheckedVisitorKey = visitorKey;
        if (!dialogueManager.DebugInterrogateForBribe())
        {
            return false;
        }
        Debug.Log("【自動プレイ】賄賂を差し出す尋問をします。");
        return true;
    }

    // リザルト画面：止める日でなければ次の日へ進む
    private bool StepResult(ServiceLocator services)
    {
        var gameManager = services.gameManager;
        FinishedDayCount++;

        // 期限の判定はこの後の「次の日へ」で行われるので、止める日でも買い物は済ませておく
        PrepareTargetEvents(services);
        PrepareLotteryTickets(services);
        // 所持金のミッションは、買い物で減った後の額で見るので最後にそろえる
        PrepareTargetEventMoney(services);

        if (stopDay > 0 && gameManager.currentDay >= stopDay)
        {
            StopAutoPlay($"Day {gameManager.currentDay} のリザルトに到達");
            return false;
        }

        // ショップやセーブ画面を開いたままでも StartNextDay が閉じてくれる
        gameManager.StartNextDay();
        return true;
    }

    // 業務中：電話に出る・客を処理する・次の客を呼ぶ
    private bool StepWork(ServiceLocator services)
    {
        var phoneManager = services.phoneManager;
        var visitorManager = services.visitorManager;
        var judgeManager = services.judgeManager;

        // 電話に出ないとペナルティになり、メモも受け取れないので、鳴ったらすぐ出る
        if (phoneManager != null && phoneManager.currentState == PhoneManager.PhoneState.Ringing)
        {
            phoneManager.AnswerPhone();
            return true;
        }

        if (visitorManager.IsVisitorPresent)
        {
            if (judgeManager == null || !judgeManager.CanDebugProcessCurrentVisitor())
            {
                return false;
            }

            int visitorKey = services.gameManager.currentDay * VisitorKeyDayMultiplier + visitorManager.CalledVisitorCount;
            if (visitorKey == processedVisitorKey)
            {
                return false;
            }

            // 賄賂のやり取り（尋問・受け取るか断るか・断るセリフ）が終わってから処理する
            if (StepBribe(services.dialogueManager, visitorKey))
            {
                return true;
            }
            if (bribeCheckedVisitorKey == visitorKey && services.dialogueManager != null && services.dialogueManager.IsPlaying)
            {
                return false;
            }

            // 書類を出し終えてから少し待って処理する（客ごとに待ち直す）
            if (waitingVisitorKey != visitorKey)
            {
                waitingVisitorKey = visitorKey;
                judgeTime = Time.time + judgeDelaySeconds;
                return false;
            }
            if (Time.time < judgeTime)
            {
                return false;
            }

            // 目標のイベントの客は、正解率に関係なく正しく処理する
            bool isCorrect = IsTargetEventVisitor(services, visitorManager.CurrentVisitor) || Random.value < accuracy;
            if (judgeManager.DebugProcessCurrentVisitor(isCorrect))
            {
                processedVisitorKey = visitorKey;
                if (isCorrect)
                {
                    CorrectCount++;
                }
                else
                {
                    WrongCount++;
                }
            }
            return true;
        }

        if (isCallingVisitorsImmediately && visitorManager.IsWaitingForVisitor)
        {
            visitorManager.DebugCallNextVisitorNow();
            return true;
        }
        return false;
    }

    // ==========================================
    // 目標のイベント
    // ==========================================

    public bool IsTargetEvent(string eventId)
    {
        return targetEventIds.Contains(eventId);
    }

    public void SetTargetEvent(string eventId, bool isTarget)
    {
        if (isTarget && !targetEventIds.Contains(eventId))
        {
            targetEventIds.Add(eventId);
        }
        else if (!isTarget)
        {
            targetEventIds.Remove(eventId);
        }
    }

    // 窓口の客が、今日起きている目標のイベントの客か
    // ※なりすましは本物と同じ名前なので除く（通してもミッションは進まない）
    private bool IsTargetEventVisitor(ServiceLocator services, VisitorInfo visitor)
    {
        var eventManager = services.gameEventManager;
        if (eventManager == null || visitor.IsEmpty || visitor.isImpostor)
        {
            return false;
        }

        int today = services.gameManager.currentDay;
        foreach (GameEventDetail detail in eventManager.Events)
        {
            if (!IsTargetEvent(detail.eventId) || detail.eventDay != today || detail.visitorName != visitor.name || !eventManager.IsEventTriggered(detail))
            {
                continue;
            }

            if (detail.missionType == GameEventMissionType.PassVisitor && services.judgeManager.GetCorrectAction(visitor) != JudgeManager.VisitorAction.Pass)
            {
                Debug.LogWarning($"【自動プレイ】イベント「{detail.eventId}」の客 {visitor.name} は通してはいけない客なので、「客を通す」ミッションは達成できません。");
            }
            return true;
        }
        return false;
    }

    // リザルト画面で、目標のイベントの発生条件とミッションに要る商品を買う
    private void PrepareTargetEvents(ServiceLocator services)
    {
        var eventManager = services.gameEventManager;
        if (eventManager == null || targetEventIds.Count == 0)
        {
            return;
        }

        int today = services.gameManager.currentDay;
        foreach (GameEventDetail detail in eventManager.Events)
        {
            if (!IsTargetEvent(detail.eventId) || eventManager.IsEventResolved(detail.eventId))
            {
                continue;
            }

            // 発生条件の商品は、発生日より前のリザルトで買っていないと間に合わない
            if (!eventManager.IsEventStarted(detail.eventId) && detail.triggerType == GameEventTriggerType.ItemPurchased && today < detail.eventDay)
            {
                EnsurePurchased(services, detail.triggerItemId, 1, $"イベント「{detail.eventId}」");
            }

            // ミッションの商品は、イベントが始まってから期限日のリザルトまでに買う（起きなかったイベントのためにお金を使わない）
            if (!eventManager.IsEventStarted(detail.eventId) || today > detail.deadlineDay)
            {
                continue;
            }
            switch (detail.missionType)
            {
                case GameEventMissionType.PurchaseItemCount:
                    EnsurePurchased(services, detail.missionTargetId, detail.missionRequiredValue, $"イベント「{detail.eventId}」");
                    break;
                case GameEventMissionType.PurchaseAllItems:
                    foreach (string itemId in detail.missionTargetIdList)
                    {
                        EnsurePurchased(services, itemId, 1, $"イベント「{detail.eventId}」");
                    }
                    break;
            }
        }
    }

    // リザルト画面で、期限日を迎える目標のイベントの「所持金」ミッションに足りるようにそろえる
    private void PrepareTargetEventMoney(ServiceLocator services)
    {
        var eventManager = services.gameEventManager;
        if (eventManager == null || targetEventIds.Count == 0)
        {
            return;
        }

        int today = services.gameManager.currentDay;
        foreach (GameEventDetail detail in eventManager.Events)
        {
            if (IsTargetEvent(detail.eventId) && detail.missionType == GameEventMissionType.HoldMoney && detail.deadlineDay == today
                && eventManager.IsEventStarted(detail.eventId) && !eventManager.IsEventResolved(detail.eventId))
            {
                EnsureMoney(services, detail.missionRequiredValue, detail.eventId);
            }
        }
    }

    // 指定した商品を、指定した個数になるまで買う（買えなければ、設定に応じて無料でもらう）。purpose はログに出す買う目的
    private void EnsurePurchased(ServiceLocator services, string itemId, int requiredCount, string purpose)
    {
        var shop = services.shopManager;
        var shopData = services.masterDataManager != null ? services.masterDataManager.shopData : null;
        if (shop == null || shopData == null)
        {
            return;
        }
        ShopItemDetail item = shopData.items.Find(i => i.itemId == itemId);
        if (item == null)
        {
            Debug.LogWarning($"【自動プレイ】{purpose}に要る商品「{itemId}」が ShopData にありません。");
            return;
        }

        int today = services.gameManager.currentDay;
        while (shop.GetPurchaseCount(itemId) < requiredCount)
        {
            if (item.IsAvailableOn(today) && shop.TryPurchase(item))
            {
                Debug.Log($"【自動プレイ】{purpose}のために「{item.itemName}」を買いました。");
                continue;
            }
            if (isGrantingWhenShort)
            {
                shop.DebugGrantItem(item);
                continue;
            }
            Debug.Log($"【自動プレイ】{purpose}に要る「{item.itemName}」を今日は買えません（{shop.GetPurchaseCount(itemId)} / {requiredCount} 個）。");
            break;
        }
    }

    // 所持金が指定した額に足りなければ、設定に応じて足す
    private void EnsureMoney(ServiceLocator services, int requiredMoney, string eventId)
    {
        var economy = services.economyManager;
        if (economy == null || economy.currentMoney >= requiredMoney)
        {
            return;
        }
        if (!isGrantingWhenShort)
        {
            Debug.Log($"【自動プレイ】イベント「{eventId}」に要る所持金が足りません（{economy.currentMoney} / {requiredMoney} 円）。");
            return;
        }
        Debug.Log($"【自動プレイ】イベント「{eventId}」のために所持金を {economy.currentMoney} 円 → {requiredMoney} 円にしました。");
        economy.currentMoney = requiredMoney;
    }

    // ==========================================
    // ライブ抽選の抽選券
    // ==========================================

    public int GetLotteryTicketCount(string itemId)
    {
        return lotteryTicketCounts.TryGetValue(itemId, out int count) ? count : 0;
    }

    public void SetLotteryTicketCount(string itemId, int count)
    {
        lotteryTicketCounts[itemId] = Mathf.Max(0, count);
    }

    // リザルト画面で、これから来る抽選日の抽選券を設定した枚数まで買う
    // ※抽選は朝に行われ、それまでに買った枚数（これまでの合計）だけ引けるので、抽選日の前日のリザルトまでに買えばよい
    private void PrepareLotteryTickets(ServiceLocator services)
    {
        var masterData = services.masterDataManager;
        if (lotteryTicketCounts.Count == 0 || masterData == null || masterData.scenarioScheduleData == null)
        {
            return;
        }

        int today = services.gameManager.currentDay;
        foreach (DailyScenario daily in masterData.scenarioScheduleData.dailyScenarios)
        {
            if (!daily.HasLottery || daily.day <= today)
            {
                continue;
            }
            int count = GetLotteryTicketCount(daily.lotteryItemId);
            if (count > 0)
            {
                EnsurePurchased(services, daily.lotteryItemId, count, $"Day {daily.day} のライブ抽選");
            }
        }
    }
}
