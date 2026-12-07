using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public struct AppointmentData
{
    public string time;
    public string name;
}

// 1人分のタイムスケジュールデータ
public class DailySchedule
{
    public VisitorInfo visitor;
    public int appointmentTimeMins; // アポイント時間（指定の時間）
    public int arrivalTimeMins;     // 実際に窓口に現れる時間（指定時間の10分前）
    public bool isAppointment;      // 予約客かどうか
    public bool isHiddenFromBook;   // アポイント帳から隠すフラグ
}

// 翌日以降に割り込む客を記憶しておくデータ
[System.Serializable]
public class PendingInterruptVisitor
{
    public string visitorName;
    public int targetDay; // 何日目に登場するか
}

//--------------------------------------------------------------------
// 来客を管理するマネージャー
//--------------------------------------------------------------------
public class VisitorManager : MonoBehaviour
{
    // アポイント枠の範囲（9:00 〜 16:00 の30分刻み）
    private const int FirstSlotHour = 9;
    private const int LastSlotHour = 16;
    // 予約客が窓口に現れるのは、アポイント時間の何分前か
    private const int EarlyArrivalMins = 10;
    // 当日の電話で予定が変わる客は、電話から何分以上あとに来るか
    private const int MinMinsAfterPhone = 30;

    private List<DailySchedule> todaysSchedule = new List<DailySchedule>();
    private List<PhoneEvent> pendingPhoneEvents = new List<PhoneEvent>();

    [Header("UI参照")]
    public Image visitorImage;

    [Header("今日の業務設定")]
    public int dailyVisitorLimit = 5;
    private int currentVisitorCount = 0;

    [Header("待機列UI")]
    public TextMeshProUGUI waitingCountText;
    [Tooltip("長く待たせている客がいる時の、待機人数の文字色")]
    public Color waitingWarningColor = new Color(1f, 0.3f, 0.3f);
    private Color waitingNormalColor; // 待機人数の元の文字色

    [Header("待ち時間")]
    [Tooltip("到着してから窓口に呼ばれるまでに、この時間（ゲーム内の分）以上待たせると給料が減る")]
    public int longWaitMins = 60;
    [Tooltip("到着してから、この時間（ゲーム内の分）以上待たせると怒って帰ってしまう")]
    public int leaveWaitMins = 120;

    public bool canCallSecurity = false;

    // 現在対応中の客のデータ（客が帰った後も、次の客が来るまでは直前の客が入っている）
    public VisitorInfo CurrentVisitor { get; private set; }
    public DailySchedule CurrentSchedule { get; private set; }
    // 窓口に客が立っているか
    public bool IsVisitorPresent { get; private set; }
    // 今の客が書類を机に出し終えたか（挨拶の間はまだ出していない）
    public bool HasPresentedDocuments { get; private set; }

    // 次の客の到着を待っている状態か？
    private bool isWaitingForVisitor = false;

    // 客を全員さばいた後、まだ鳴っていない電話を終業前にまとめて鳴らしている間か
    // ※早く終わった日に予定時刻前の電話が消えると、翌日の予約などのメモが届かなくなるため
    private bool isClosingCalls = false;

    // 今日来る客の順番を管理するリスト
    public List<string> todayVisitorQueue = new List<string>();

    // 今日の来客スケジュール（到着順。待ちきれずに帰った客は取り除かれる）
    public IReadOnlyList<DailySchedule> TodaysSchedule => todaysSchedule;
    // 今日これまでに窓口に呼んだ人数（TodaysSchedule のこの番号より前が呼び終わった客）
    public int CalledVisitorCount => currentVisitorCount;
    // 窓口が空いて、次の客の到着を待っているか
    public bool IsWaitingForVisitor => isWaitingForVisitor;

    void Awake()
    {
        if (waitingCountText != null)
        {
            waitingNormalColor = waitingCountText.color;
        }
    }

    // 次の客を呼ぶ関数
    public void WaitNextSchedule()
    {
        if (currentVisitorCount >= todaysSchedule.Count)
        {
            isWaitingForVisitor = false;

            // 残っている電話があれば、鳴らし終えてから業務を終える（UpdateClosingCalls が終業まで進める）
            if (HasCallsBeforeClosing())
            {
                if (!isClosingCalls)
                {
                    isClosingCalls = true;
                    Debug.Log($"【終業】来客は全員終わりました。残りの電話（{pendingPhoneEvents.Count} 件）を鳴らしてから業務を終えます。");
                }
                return;
            }

            // GameManagerに「業務終了」を伝える
            ServiceLocator.Instance.gameManager.EndDailyWork();
            return;
        }

        // すぐに客を出さず、「待機状態」に入る
        isWaitingForVisitor = true;

        // 窓口から人を消す（誰もいない状態）
        if (visitorImage != null)
        {
            visitorImage.enabled = false;
        }
        ServiceLocator.Instance.dialogueManager.HideDialogue();

        Debug.Log("窓口が空きました。次の来訪者の到着時間まで待機します...");
    }

    void Update()
    {
        var timeManager = ServiceLocator.Instance.backgroundTimeManager;
        if (timeManager == null)
        {
            return;
        }

        int currentMins = timeManager.GetCurrentGameMinutes();

        CheckLeavingVisitors(currentMins);
        UpdateWaitingCount(currentMins);
        CheckPhoneEvents(currentMins);

        if (isClosingCalls)
        {
            UpdateClosingCalls();
        }

        // 来客の到着監視（待機中で、かつ到着時間を過ぎたら現れる）
        if (isWaitingForVisitor)
        {
            DailySchedule nextSchedule = todaysSchedule[currentVisitorCount];
            if (currentMins >= nextSchedule.arrivalTimeMins)
            {
                isWaitingForVisitor = false;
                ShowVisitor(nextSchedule, currentMins);
            }
        }

        timeManager.SetCanFastForward(CanFastForward());
    }

    // 窓口にもロビーにも客がおらず、電話も鳴っていない（次の客を待つだけで、早送りしてよい）状態か
    private bool CanFastForward()
    {
        // 到着済みの客がいれば Update ですぐ窓口に呼ぶので、待機中なら次の客はまだ着いていない
        if (!isWaitingForVisitor)
        {
            return false;
        }

        // 電話の応対中に早送りすると、その間に客が着いて慌ただしくなるので止める
        var phoneManager = ServiceLocator.Instance.phoneManager;
        if (phoneManager != null && phoneManager.currentState != PhoneManager.PhoneState.Idle)
        {
            return false;
        }
        return true;
    }

    // 到着済みでまだ対応していない客の人数を表示する
    private void UpdateWaitingCount(int currentMins)
    {
        if (waitingCountText == null)
        {
            return;
        }

        int waitingCount = 0;
        int longestWaitMins = 0;
        for (int i = currentVisitorCount; i < todaysSchedule.Count; i++)
        {
            if (currentMins >= todaysSchedule[i].arrivalTimeMins)
            {
                waitingCount++;
                longestWaitMins = Mathf.Max(longestWaitMins, currentMins - todaysSchedule[i].arrivalTimeMins);
            }
        }
        waitingCountText.text = $"x{waitingCount}";

        // 減給になるほど待たせている客がいたら、文字色で知らせる
        waitingCountText.color = (waitingCount > 0 && longestWaitMins >= longWaitMins) ? waitingWarningColor : waitingNormalColor;
    }

    // 列に並んだまま待たせすぎた客を帰らせる（窓口に出ている客は対象外）
    private void CheckLeavingVisitors(int currentMins)
    {
        // 業務時間外（業務開始前・終了後）は時計が止まっているので数えない
        if (!ServiceLocator.Instance.backgroundTimeManager.IsWorking)
        {
            return;
        }

        var gameEventManager = ServiceLocator.Instance.gameEventManager;
        bool hasLeft = false;
        for (int i = todaysSchedule.Count - 1; i >= currentVisitorCount; i--)
        {
            DailySchedule schedule = todaysSchedule[i];
            int waitedMins = currentMins - schedule.arrivalTimeMins;
            if (waitedMins < leaveWaitMins)
            {
                continue;
            }

            // イベント専用の客は、来たことにならないとイベントが始まらないので帰らせない
            if (gameEventManager != null && !schedule.visitor.isImpostor && gameEventManager.IsEventVisitor(schedule.visitor.name))
            {
                continue;
            }

            Debug.Log($"【待ち時間】{schedule.visitor.name} が待ちきれずに帰りました（{waitedMins}分待ち）");
            todaysSchedule.RemoveAt(i);
            hasLeft = true;

            if (ServiceLocator.Instance.economyManager != null)
            {
                ServiceLocator.Instance.economyManager.AddLeftVisitor();
            }
        }

        // 窓口が空いている時に残りの客が全員帰ったら、そのまま業務を終える
        if (hasLeft && isWaitingForVisitor && currentVisitorCount >= todaysSchedule.Count)
        {
            isWaitingForVisitor = false;
            WaitNextSchedule();
        }
    }

    // 時間が来た電話イベントを鳴らす
    private void CheckPhoneEvents(int currentMins)
    {
        // 業務開始前は 9:00 で止まっているので、9:00 の電話が準備中に鳴らないようにする
        if (!ServiceLocator.Instance.backgroundTimeManager.IsWorking)
        {
            return;
        }

        for (int i = pendingPhoneEvents.Count - 1; i >= 0; i--)
        {
            PhoneEvent pEvent = pendingPhoneEvents[i];
            if (currentMins < TimeUtil.ParseMinutes(pEvent.triggerTime))
            {
                continue;
            }

            // 通話中などで着信できなかった時は残しておき、電話が空いてから鳴らす
            if (ServiceLocator.Instance.phoneManager.TriggerIncomingCall(pEvent, null))
            {
                Debug.Log($"[{pEvent.triggerTime}] 時間になったので電話が鳴ります！");
                pendingPhoneEvents.RemoveAt(i);
            }
        }
    }

    // 終業前に鳴らすべき電話が残っているか（まだ鳴っていない電話か、鳴っている・通話中の電話がある）
    private bool HasCallsBeforeClosing()
    {
        var phoneManager = ServiceLocator.Instance.phoneManager;
        if (phoneManager == null)
        {
            return false;
        }
        return pendingPhoneEvents.Count > 0 || phoneManager.currentState != PhoneManager.PhoneState.Idle;
    }

    // 客を全員さばいた後、残りの電話を予定時刻を待たずに早い順に鳴らし、なくなったら業務を終える
    private void UpdateClosingCalls()
    {
        var phoneManager = ServiceLocator.Instance.phoneManager;

        // 鳴っている・通話中の間は、終わるまで待つ（メモは通話が終わった時に机に出る）
        if (phoneManager != null && phoneManager.currentState != PhoneManager.PhoneState.Idle)
        {
            return;
        }

        if (phoneManager == null || pendingPhoneEvents.Count == 0)
        {
            isClosingCalls = false;
            ServiceLocator.Instance.gameManager.EndDailyWork();
            return;
        }

        int nextIndex = 0;
        for (int i = 1; i < pendingPhoneEvents.Count; i++)
        {
            if (TimeUtil.ParseMinutes(pendingPhoneEvents[i].triggerTime) < TimeUtil.ParseMinutes(pendingPhoneEvents[nextIndex].triggerTime))
            {
                nextIndex = i;
            }
        }

        PhoneEvent pEvent = pendingPhoneEvents[nextIndex];
        if (phoneManager.TriggerIncomingCall(pEvent, null))
        {
            Debug.Log($"【終業】予定時刻（{pEvent.triggerTime}）前ですが、終業前なので電話が鳴ります！");
            pendingPhoneEvents.RemoveAt(nextIndex);
        }
    }

    // 客が実際に窓口に現れた時の処理
    private void ShowVisitor(DailySchedule schedule, int currentMins)
    {
        CurrentSchedule = schedule;
        CurrentVisitor = schedule.visitor;
        IsVisitorPresent = true;
        HasPresentedDocuments = false;
        currentVisitorCount++;

        // 内線で確認した結果や渡し忘れの罰金の記録は、その客の間だけ有効
        if (ServiceLocator.Instance.judgeManager != null)
        {
            ServiceLocator.Instance.judgeManager.ResetForNewVisitor();
        }

        if (CurrentVisitor.standingArt != null)
        {
            visitorImage.sprite = CurrentVisitor.standingArt;
            visitorImage.enabled = true;
        }

        Debug.Log($"{currentVisitorCount}人目の客が到着しました。（指定時間 {TimeUtil.FormatMinutes(schedule.appointmentTimeMins)}）");

        // 列で長く待たせていたら給料が減る
        int waitedMins = currentMins - schedule.arrivalTimeMins;
        if (waitedMins >= longWaitMins)
        {
            Debug.Log($"【待ち時間】{CurrentVisitor.name} を{waitedMins}分待たせました");
            if (ServiceLocator.Instance.economyManager != null)
            {
                ServiceLocator.Instance.economyManager.AddLongWait();
            }
        }

        // なりすましは本物と同じ名前なので、イベントの客が来たことにしない
        if (ServiceLocator.Instance.gameEventManager != null && !CurrentVisitor.isImpostor)
        {
            ServiceLocator.Instance.gameEventManager.NotifyVisitorAppeared(CurrentVisitor.name);
        }

        VisitorDialogueContainer dialogue = GetTodayDialogue(CurrentVisitor);

        // DialogueManagerに渡して、挨拶を開始させる。書類は挨拶を聞かせてから出す
        if (ServiceLocator.Instance.dialogueManager != null)
        {
            // 立ち絵の顔に会話ウィンドウがかぶらないよう、客ごとに高さを合わせてから話し始める
            ServiceLocator.Instance.dialogueManager.SetPanelOffsetY(CurrentVisitor.dialogueWindowOffsetY);
            ServiceLocator.Instance.dialogueManager.SetCurrentVisitorDialogue(dialogue, PresentDocuments);
        }
        else
        {
            PresentDocuments();
        }
    }

    // 客の今日の会話データを返す（イベントの日はイベント用の会話を優先する）
    private VisitorDialogueContainer GetTodayDialogue(VisitorInfo visitor)
    {
        var services = ServiceLocator.Instance;
        // なりすましには、本物のイベント用の会話を使わせない
        if (services.gameEventManager != null && services.masterDataManager.dialogueData != null && !visitor.isImpostor)
        {
            string eventDialogueId = services.gameEventManager.GetEventDialogueId(visitor.name, services.gameManager.currentDay);
            if (!string.IsNullOrEmpty(eventDialogueId))
            {
                return services.masterDataManager.dialogueData.GetDialogueById(eventDialogueId);
            }
        }
        return visitor.GetMyDialogueData();
    }

    // 今の客の書類を机に出す（挨拶の文字送りが終わった時に呼ばれる）
    private void PresentDocuments()
    {
        // 挨拶が中断された時にも呼ばれるので、客が帰った後や、すでに出した後は何もしない
        if (!IsVisitorPresent || HasPresentedDocuments)
        {
            return;
        }
        HasPresentedDocuments = true;

        ServiceLocator.Instance.documentManager.SpawnInitialDocuments(CurrentVisitor);
    }

    public void ClearVisitor()
    {
        visitorImage.enabled = false;
        IsVisitorPresent = false;
        // 尋問した客が帰ったら、警備員を呼べる状態も解除する
        canCallSecurity = false;

        if (ServiceLocator.Instance.dialogueManager != null)
        {
            ServiceLocator.Instance.dialogueManager.HideDialogue();
            ServiceLocator.Instance.dialogueManager.HideInterrogateButton();
            ServiceLocator.Instance.dialogueManager.HideBribeChoice();
            // 客がいない間の会話（電話など）は元の位置に出す
            ServiceLocator.Instance.dialogueManager.SetPanelOffsetY(0f);
        }
    }

    // ==========================================
    // デバッグパネルから呼ばれる操作
    // ==========================================

    // 次の客の到着時刻まで時計を進めて、すぐに窓口に呼ぶ
    public void DebugCallNextVisitorNow()
    {
        var timeManager = ServiceLocator.Instance.backgroundTimeManager;
        if (!isWaitingForVisitor || currentVisitorCount >= todaysSchedule.Count || timeManager == null)
        {
            return;
        }
        timeManager.AdvanceToGameMinutes(todaysSchedule[currentVisitorCount].arrivalTimeMins);
    }

    // 窓口の客を判定せずに帰らせて、次の客を待つ
    public void DebugSkipCurrentVisitor()
    {
        if (!IsVisitorPresent || IsDebugBlockedBySecurity())
        {
            return;
        }

        Debug.Log($"【デバッグ】{CurrentVisitor.name} を判定せずに帰らせました。");
        ServiceLocator.Instance.documentManager.ClearDocument();
        ClearVisitor();
        WaitNextSchedule();
    }

    // 残りの客を待たずに、今日の業務を終えてリザルトへ進む
    public void DebugEndWork()
    {
        var timeManager = ServiceLocator.Instance.backgroundTimeManager;
        if (timeManager == null || !timeManager.IsWorking || IsDebugBlockedBySecurity())
        {
            return;
        }

        Debug.Log("【デバッグ】業務を途中で終了します。");
        // リザルト画面の裏で次の客が窓口に出てこないように、待機を解除してから終える
        // ※残りの電話も鳴らさずに終える（鳴っている電話は EndDailyWork が切る）
        isWaitingForVisitor = false;
        isClosingCalls = false;
        if (IsVisitorPresent)
        {
            ClearVisitor();
        }
        ServiceLocator.Instance.gameManager.EndDailyWork();
    }

    // 警備員の呼び出し中は、連行の判定と食い違わないようにデバッグ操作を受け付けない
    private bool IsDebugBlockedBySecurity()
    {
        var phoneManager = ServiceLocator.Instance.phoneManager;
        if (phoneManager != null && phoneManager.IsCallingSecurity)
        {
            Debug.LogWarning("【デバッグ】警備員の呼び出し中なので、この操作はできません。");
            return true;
        }
        return false;
    }

    // ==========================================
    // 1日分の来客スケジュールの生成
    // ==========================================
    public void PrepareTodayList()
    {
        currentVisitorCount = 0;
        canCallSecurity = false;
        isWaitingForVisitor = false;
        isClosingCalls = false;
        IsVisitorPresent = false;
        todaysSchedule.Clear();

        // 業務開始前は窓口に誰もいないので、立ち絵を消しておく（画像なしのまま出ると空白の枠が見える）
        if (visitorImage != null)
        {
            visitorImage.enabled = false;
        }

        int currentDay = ServiceLocator.Instance.gameManager.currentDay;

        // 1. 電話イベントの準備（来客の配置が電話の内容に依存するので先に行う）
        PreparePhoneEvents(currentDay);

        // 2. 今日の総来客数を決める
        DailyVisitorSchedule todaySchedule = null;
        var scheduleConfig = ServiceLocator.Instance.masterDataManager.visitorScheduleConfig;
        if (scheduleConfig != null)
        {
            todaySchedule = scheduleConfig.GetScheduleForDay(currentDay);
        }
        int totalCount = (todaySchedule != null) ? todaySchedule.totalVisitorCount : dailyVisitorLimit;

        // 3. 来客の顔ぶれを決める（固定客 → イベント客 → ランダム客）
        VisitorInfo[] dailyRoster = BuildDailyRoster(currentDay, totalCount, todaySchedule, out bool[] isFixedIndex);

        // 4. 実際に来る人数分だけ、アポイント時間の枠を抽選する
        int limit = Mathf.Min(totalCount, CountTimeSlots());
        int visitorCount = 0;
        for (int i = 0; i < limit; i++)
        {
            if (!dailyRoster[i].IsEmpty)
            {
                visitorCount++;
            }
        }
        List<int> selectedTimeSlots = PickTimeSlots(visitorCount);

        // 5. 客に時間を割り当ててスケジュールに登録する
        AssignTimeSlots(currentDay, dailyRoster, isFixedIndex, limit, selectedTimeSlots);

        // 6. 最後に全員を時間の早い順に並べ直す
        todaysSchedule.Sort((a, b) => a.appointmentTimeMins.CompareTo(b.appointmentTimeMins));
    }

    // その日の電話イベントを読み込む
    private void PreparePhoneEvents(int currentDay)
    {
        var ruleConfig = ServiceLocator.Instance.masterDataManager.ruleConfig;
        var todayData = ruleConfig.dailyRules.Find(d => d.day == currentDay);

        if (todayData != null)
        {
            pendingPhoneEvents = new List<PhoneEvent>(todayData.phoneEvents);
        }
        else
        {
            pendingPhoneEvents.Clear();
        }
    }

    // 内線で確認すれば解消できる矛盾（会話データの isClearedByExtension）を持つ客か
    private static bool HasExtensionClearableContradiction(VisitorInfo visitor)
    {
        // ※GetMyDialogueData は会話 ID がないと警告を出すので、毎日の抽選では直接探す
        var dialogueData = ServiceLocator.Instance.masterDataManager.dialogueData;
        if (dialogueData == null)
        {
            return false;
        }
        VisitorDialogueContainer dialogue = dialogueData.allDialogues.Find(d => d.id == visitor.dialogueId);
        return dialogue != null && dialogue.interrogationList.Exists(x => x.isClearedByExtension);
    }

    // いずれかの手配メモ（MemoEffectType.Wanted）の対象になっている名前か
    private static bool IsWantedMemoTarget(string visitorName)
    {
        var memoData = ServiceLocator.Instance.masterDataManager.memoData;
        return memoData != null && memoData.memos.Exists(m =>
            m.effectType == MemoEffectType.Wanted && m.targetVisitorName == visitorName);
    }

    // 来客の顔ぶれを決める。空き枠は name が空の VisitorInfo のまま残る
    // isFixedIndex には、固定客（何人目に来るか指定された客）の位置が true で入る
    private VisitorInfo[] BuildDailyRoster(int currentDay, int totalCount, DailyVisitorSchedule todaySchedule, out bool[] isFixedIndex)
    {
        VisitorInfo[] dailyRoster = new VisitorInfo[totalCount];
        List<VisitorInfo> candidates = new List<VisitorInfo>(ServiceLocator.Instance.masterDataManager.visitorMaster.visitors);

        // イベント専用の客は、VIPルールや抽選に関係なくイベントの日だけ来るので、先に候補から抜き出しておく
        List<VisitorInfo> todayEventVisitors = new List<VisitorInfo>();
        var gameEventManager = ServiceLocator.Instance.gameEventManager;
        if (gameEventManager != null)
        {
            // ※イベントは名前で客を指すので、同じ名前のなりすまし（isImpostor）はイベントの客として扱わない
            List<string> todayEventNames = gameEventManager.GetEventVisitorNames(currentDay);
            todayEventVisitors = candidates.FindAll(v => !v.isImpostor && todayEventNames.Contains(v.name));
            candidates.RemoveAll(v => !v.isImpostor && gameEventManager.IsEventVisitor(v.name));

            // 本物がイベントで来る日（発生条件を満たさず来なかった日も含む）は、なりすましを出さない
            candidates.RemoveAll(v => v.isImpostor && gameEventManager.HasEventOn(v.name, currentDay));
        }

        // VIPルールが有効でない日は、抽選候補からVIPをすべて外す
        bool isVipRuleActive = ServiceLocator.Instance.ruleManager != null &&
                               ServiceLocator.Instance.ruleManager.IsRuleActive(RuleType.VIPReception);
        if (!isVipRuleActive)
        {
            candidates.RemoveAll(v => v.isVIP);
        }

        // 内線で矛盾を解消できる客は、内線確認が使えるようになるまで出さない（来ても内線で確かめる手段がないため）
        var phoneManager = ServiceLocator.Instance.phoneManager;
        if (phoneManager != null && !phoneManager.IsExtensionUnlocked)
        {
            candidates.RemoveAll(HasExtensionClearableContradiction);
        }

        // 固定客を指定の順番に配置する
        isFixedIndex = new bool[totalCount];
        if (todaySchedule != null)
        {
            foreach (var fixedVisitor in todaySchedule.fixedVisitors)
            {
                int index = fixedVisitor.order - 1; // 1人目なら0番目
                if (index >= 0 && index < totalCount)
                {
                    int targetIndex = candidates.FindIndex(v => v.name == fixedVisitor.visitorName);
                    if (targetIndex != -1)
                    {
                        dailyRoster[index] = candidates[targetIndex];
                        candidates.RemoveAt(targetIndex);
                        isFixedIndex[index] = true;
                    }
                }
            }
        }

        // 手配メモの対象の客は、固定客として手配の日に来る時だけ出す
        // （ほかの日に抽選で来ると、手配メモがなく連行基準に当てはまらないため）
        candidates.RemoveAll(v => IsWantedMemoTarget(v.name));

        // イベント専用の客を空き枠に入れる
        foreach (var eventVisitor in todayEventVisitors)
        {
            int emptyIndex = System.Array.FindIndex(dailyRoster, v => v.IsEmpty);
            if (emptyIndex == -1)
            {
                Debug.LogWarning($"来客の空き枠がないため、イベントの客「{eventVisitor.name}」を配置できません。");
                break;
            }
            dailyRoster[emptyIndex] = eventVisitor;
        }

        // イベント客（今日の電話客 ＋ 昨日までに「今日行く」と電話してきた客）を優先して空き枠に入れる
        HashSet<string> mustIncludeVisitors = new HashSet<string>(GetTodayMemoTargets(currentDay));
        mustIncludeVisitors.UnionWith(GetPastAddAppointments(currentDay));

        foreach (var targetName in mustIncludeVisitors)
        {
            int emptyIndex = System.Array.FindIndex(dailyRoster, v => v.IsEmpty);
            if (emptyIndex != -1)
            {
                int masterIndex = candidates.FindIndex(v => v.name == targetName);
                if (masterIndex != -1)
                {
                    dailyRoster[emptyIndex] = candidates[masterIndex];
                    candidates.RemoveAt(masterIndex);
                }
            }
        }

        // 過去の電話で「今日のキャンセル」や「今日の予約」が確定している客は、ランダム抽選から外す
        var documentManager = ServiceLocator.Instance.documentManager;
        if (documentManager != null)
        {
            candidates.RemoveAll(v => documentManager.HasActiveMemo(v.name, currentDay));
        }

        // なりすましの客は本人と同じ名前なので、同じ日に同じ名前の客が2人来ないようにする
        foreach (var placed in dailyRoster)
        {
            if (!placed.IsEmpty)
            {
                candidates.RemoveAll(v => v.name == placed.name);
            }
        }

        // 残りの空き枠にランダムな客を入れる
        for (int i = 0; i < totalCount; i++)
        {
            if (!dailyRoster[i].IsEmpty)
            {
                continue;
            }
            if (candidates.Count == 0)
            {
                break;
            }
            int randIndex = Random.Range(0, candidates.Count);
            VisitorInfo picked = candidates[randIndex];
            dailyRoster[i] = picked;
            candidates.RemoveAll(v => v.name == picked.name);
        }

        return dailyRoster;
    }

    // アポイント枠の総数（9:00, 9:30, ..., 15:30, 16:00）
    private int CountTimeSlots()
    {
        return (LastSlotHour - FirstSlotHour) * 2 + 1;
    }

    // アポイント枠から count 個をランダムに選び、早い順に並べて返す
    private List<int> PickTimeSlots(int count)
    {
        List<int> availableTimeSlots = new List<int>();
        for (int h = FirstSlotHour; h <= LastSlotHour; h++)
        {
            availableTimeSlots.Add(h * 60);
            if (h != LastSlotHour)
            {
                availableTimeSlots.Add(h * 60 + 30);
            }
        }

        List<int> selectedTimeSlots = new List<int>();
        for (int i = 0; i < count; i++)
        {
            int slotIndex = Random.Range(0, availableTimeSlots.Count);
            selectedTimeSlots.Add(availableTimeSlots[slotIndex]);
            availableTimeSlots.RemoveAt(slotIndex);
        }
        selectedTimeSlots.Sort();
        return selectedTimeSlots;
    }

    // 客にアポイント時間を割り当てて todaysSchedule に登録する
    // selectedTimeSlots は来る人数と同じ数だけあり、早い順に並んでいる（N番目に早い枠 = N人目）
    private void AssignTimeSlots(int currentDay, VisitorInfo[] dailyRoster, bool[] isFixedIndex, int limit, List<int> selectedTimeSlots)
    {
        // 当日の電話で予定が変わる客は、電話より後に来るよう制限する（客の名前 → 最も早い来店時刻）
        Dictionary<string, int> afterPhoneTimeConstraints = new Dictionary<string, int>();
        foreach (var (pEvent, memoDetail) in GetTodayPhoneMemos(currentDay))
        {
            afterPhoneTimeConstraints[memoDetail.targetVisitorName] = TimeUtil.ParseMinutes(pEvent.triggerTime) + MinMinsAfterPhone;
        }

        // まだ誰にも割り当てていない枠（の selectedTimeSlots 上の番号）
        List<int> freeSlotIndices = new List<int>();
        for (int s = 0; s < selectedTimeSlots.Count; s++)
        {
            freeSlotIndices.Add(s);
        }

        bool[] processedIndices = new bool[limit];

        // ① 固定客には「N番目に早い枠」を最優先で確保する（何人目に来るかを確実に守るため）
        for (int i = 0; i < limit; i++)
        {
            if (!isFixedIndex[i] || dailyRoster[i].IsEmpty)
            {
                continue;
            }

            int slotIndex = i; // order - 1
            if (!freeSlotIndices.Contains(slotIndex))
            {
                continue; // 来客数より後ろの順番が指定されている場合は、通常の客として扱う
            }

            freeSlotIndices.Remove(slotIndex);
            todaysSchedule.Add(CreateSchedule(currentDay, dailyRoster[i], selectedTimeSlots[slotIndex]));
            processedIndices[i] = true;
        }

        // ② 「電話より後に来なければならない客」に、残りの枠から時間を割り当てる
        for (int i = 0; i < limit; i++)
        {
            VisitorInfo info = dailyRoster[i];
            if (processedIndices[i] || info.IsEmpty || !afterPhoneTimeConstraints.TryGetValue(info.name, out int minTime))
            {
                continue;
            }

            List<int> validSlotIndices = freeSlotIndices.FindAll(s => selectedTimeSlots[s] >= minTime);
            int slotIndex = (validSlotIndices.Count > 0)
                ? validSlotIndices[Random.Range(0, validSlotIndices.Count)]
                : freeSlotIndices[freeSlotIndices.Count - 1]; // 間に合う枠がなければ残りの最後の枠

            freeSlotIndices.Remove(slotIndex);
            todaysSchedule.Add(CreateSchedule(currentDay, info, selectedTimeSlots[slotIndex]));
            processedIndices[i] = true;
        }

        // ③ 残りの客（昨日までの電話客やランダム客）に、残りの枠をランダムに割り当てる
        for (int i = 0; i < limit; i++)
        {
            VisitorInfo info = dailyRoster[i];
            if (processedIndices[i] || info.IsEmpty)
            {
                continue;
            }

            int pick = Random.Range(0, freeSlotIndices.Count);
            int slotIndex = freeSlotIndices[pick];
            freeSlotIndices.RemoveAt(pick);

            todaysSchedule.Add(CreateSchedule(currentDay, info, selectedTimeSlots[slotIndex]));
        }
    }

    // 1人分のスケジュールを作る
    private DailySchedule CreateSchedule(int currentDay, VisitorInfo info, int appointmentTimeMins)
    {
        DailySchedule schedule = new DailySchedule();
        schedule.visitor = info;
        schedule.appointmentTimeMins = appointmentTimeMins;

        // 遅刻する客はアポイント時間を過ぎてから、それ以外は少し早めに来る
        schedule.arrivalTimeMins = info.lateMins > 0
            ? appointmentTimeMins + info.lateMins
            : appointmentTimeMins - EarlyArrivalMins;

        schedule.isAppointment = info.isAllowed;
        schedule.isHiddenFromBook = IsHiddenFromAppointmentBook(currentDay, info.name);
        return schedule;
    }

    public List<AppointmentData> GetTodayAppointments()
    {
        List<AppointmentData> appointments = new List<AppointmentData>();
        foreach (var schedule in todaysSchedule)
        {
            if (schedule.isAppointment && !schedule.isHiddenFromBook)
            {
                AppointmentData data = new AppointmentData();
                data.time = TimeUtil.FormatMinutes(schedule.appointmentTimeMins);
                data.name = schedule.visitor.name;
                appointments.Add(data);
            }
        }
        return appointments;
    }

    // ==========================================
    // 電話・メモの照会
    // ==========================================

    // 今日の電話イベントのうち、今日有効で対象の客がいるメモを、電話とセットで列挙する
    private IEnumerable<(PhoneEvent phoneEvent, MemoDetail memoDetail)> GetTodayPhoneMemos(int currentDay)
    {
        var memoDataMaster = ServiceLocator.Instance.masterDataManager.memoData;
        if (memoDataMaster == null)
        {
            yield break;
        }

        foreach (var pEvent in pendingPhoneEvents)
        {
            if (string.IsNullOrEmpty(pEvent.memoId))
            {
                continue;
            }

            var memoDetail = memoDataMaster.GetMemo(pEvent.memoId);
            if (memoDetail != null && !string.IsNullOrEmpty(memoDetail.targetVisitorName) && memoDetail.IsActiveOn(currentDay))
            {
                yield return (pEvent, memoDetail);
            }
        }
    }

    // 当日の電話によって「今日」予定が変わる客を取得
    private List<string> GetTodayMemoTargets(int currentDay)
    {
        List<string> targetNames = new List<string>();
        foreach (var (_, memoDetail) in GetTodayPhoneMemos(currentDay))
        {
            targetNames.Add(memoDetail.targetVisitorName);
        }
        return targetNames;
    }

    // 昨日までに受け取った「今日の追加予約」の客を取得
    private List<string> GetPastAddAppointments(int currentDay)
    {
        List<string> targetNames = new List<string>();
        var documentManager = ServiceLocator.Instance.documentManager;
        if (documentManager == null)
        {
            return targetNames;
        }

        foreach (var m in documentManager.permanentMemoList)
        {
            if (m.memoDetail.effectType == MemoEffectType.AddAppointment && m.memoDetail.IsActiveOn(currentDay))
            {
                targetNames.Add(m.memoDetail.targetVisitorName);
            }
        }
        return targetNames;
    }

    // その客が「アポイント帳から隠すべき追加予約客」か判定
    private bool IsHiddenFromAppointmentBook(int currentDay, string visitorName)
    {
        // 1. 今日の電話で追加予約された客か？
        foreach (var (_, memoDetail) in GetTodayPhoneMemos(currentDay))
        {
            if (memoDetail.targetVisitorName == visitorName && memoDetail.effectType == MemoEffectType.AddAppointment)
            {
                return true;
            }
        }

        // 2. 過去のメモですでに追加予約されているか？
        var documentManager = ServiceLocator.Instance.documentManager;
        return documentManager != null &&
               documentManager.HasActiveMemo(visitorName, currentDay, MemoEffectType.AddAppointment);
    }
}
