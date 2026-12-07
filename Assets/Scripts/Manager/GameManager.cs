using UnityEngine;
using System.Collections.Generic;
using TMPro;
using System;
using System.Collections;
using UnityEngine.SceneManagement;

//--------------------------------------------------------------------
// ゲームのサイクルを管理するマネージャー
// 日付の表示 → 朝シナリオ → 業務前の準備 → 業務 → リザルト → 夜シナリオ → 翌日 の順に進む
//--------------------------------------------------------------------
public class GameManager : MonoBehaviour
{
    [Header("書類生成設定")]
    public AppointmentBookUI appointmentBookPrefab;
    public ManualBookUI manualBookPrefab;
    public Transform deskTransform;

    [Header("デスク領域設定")]
    public List<RectTransform> deskAreas; // 机のパネル

    [Header("リザルト画面UI")]
    [Tooltip("リザルト画面の背景パネル全体")]
    public GameObject resultPanel;
    [Tooltip("結果を表示するテキスト")]
    public TextMeshProUGUI resultText;

    [Header("タイトル・セーブ画面UI")]
    [Tooltip("ゲーム起動時に表示するタイトル画面（未設定ならすぐにゲームを始める）")]
    public TitleScreenUI titleScreen;
    [Tooltip("リザルト画面から開くセーブ・ロード画面")]
    public SaveLoadScreenUI saveLoadScreen;

    [Header("エンディング画面UI")]
    [Tooltip("エンディングのシナリオが終わった後に表示するパネル（「おわり」の画面など）")]
    public GameObject endingPanel;
    [Tooltip("エンディング画面の中の文言（「~End~」など）。エンディングごとに設定した文言に書き換える")]
    public TextMeshProUGUI endingText;
    [Tooltip("エンディング画面がフェードインし終わるまでの秒数")]
    public float endingFadeDuration = 1.5f;
    [Tooltip("エンディング画面のタイトルへ戻るボタン（EndingPanel の子）。画面がフェードインし終わってから少し待って表示する")]
    public GameObject endingReturnButton;
    [Tooltip("エンディング画面がフェードインし終わってから、タイトルへ戻るボタンを出すまでの秒数")]
    public float endingReturnButtonDelay = 2f;

    [Header("一日の始まりの演出")]
    [Tooltip("日付を表示する黒い一枚絵（画面全体を覆うパネル。シナリオ画面より手前に置く）。未設定なら演出なしで始める")]
    public CanvasGroup dayIntroGroup;
    [Tooltip("一枚絵の上に表示する日付のテキスト")]
    public TextMeshProUGUI dayIntroText;
    [Tooltip("日付を表示したまま待つ時間（秒）")]
    public float dayIntroHoldDuration = 1.5f;
    [Tooltip("一枚絵がフェードアウトする時間（秒）")]
    public float dayIntroFadeDuration = 2.5f;

    [Header("業務開始ボタン")]
    [Tooltip("業務前の準備中に表示し、押すと時計が動き出して来客が始まるボタン")]
    public GameObject workStartButton;

    [HideInInspector]
    public int currentDay = 1;

    // 今日の日付（TimeUtil の通算日数）。日ごとの日付は ScenarioScheduleData の dayDates で決める
    public int TodayDateSerial
    {
        get
        {
            var scenarioSchedule = ServiceLocator.Instance.masterDataManager.scenarioScheduleData;
            if (scenarioSchedule == null)
            {
                return TimeUtil.GetDefaultDateSerial(currentDay);
            }
            return scenarioSchedule.GetDateSerial(currentDay);
        }
    }

    // 机の右下を基準にした、アポイント帳とマニュアル本の初期位置
    private static readonly Vector2 AppointmentBookPosition = new Vector2(-20f, 20f);
    private static readonly Vector2 ManualBookPosition = new Vector2(-120f, 20f);

    // 日付の一枚絵の描画順（シナリオ画面などの Canvas より手前にする）
    private const int DayIntroSortingOrder = 100;

    // 現在生成されているもの
    private AppointmentBookUI currentAppointmentBook;
    private ManualBookUI currentManualBook;

    // チュートリアルで机の上の本を指し示すために公開する
    public AppointmentBookUI CurrentAppointmentBook => currentAppointmentBook;
    public ManualBookUI CurrentManualBook => currentManualBook;

    // 今日の基本給（ショップから戻った時にリザルトを書き直すために控える）
    private int todaySalary;

    // 今日のライブ抽選に落選したか（夜のシナリオを落選用に差し替えるために控える）
    private bool isLotteryLostToday;

    void Start()
    {
        if (saveLoadScreen != null)
        {
            saveLoadScreen.Close();
        }
        if (dayIntroGroup != null)
        {
            dayIntroGroup.gameObject.SetActive(false);
        }
        if (workStartButton != null)
        {
            workStartButton.SetActive(false);
        }

        // ロードでシーンを読み込み直した直後なら、タイトルを出さずにそのデータで再開する
        var saveManager = ServiceLocator.Instance.saveManager;
        if (saveManager != null && saveManager.TryTakePendingLoad(out SaveData data, out bool isStartFromMorning))
        {
            if (isStartFromMorning)
            {
                StartFromMorning(data);
                return;
            }
            ResumeFromSaveData(data);
            return;
        }

        if (titleScreen != null)
        {
            titleScreen.Show();
            return;
        }

        // タイトル画面が未設定の間は、すぐにゲームを始める
        StartNewGame();
    }

    // ==========================================
    // ゲームの開始・再開
    // ==========================================

    // 最初からゲームを始める（タイトル画面の「はじめから」から呼ばれる）
    public void StartNewGame()
    {
        if (titleScreen != null)
        {
            titleScreen.Hide();
        }
        StartDay();
    }

    // セーブデータの状態からゲームを再開する
    private void ResumeFromSaveData(SaveData data)
    {
        if (titleScreen != null)
        {
            titleScreen.Hide();
        }

        ServiceLocator.Instance.saveManager.ApplyToGame(data);

        // セーブデータはすべて「リザルト画面が終わった所」なので、「次の日へ」を押した直後と同じ所から続ける
        // ※リザルト画面の手動セーブはミッションの判定より前なので、ここで判定し直す（判定済みのものは何もしない）
        EvaluateMissionDeadlines();
        PlayEveningScenario(PrepareNextDay);
    }

    // セーブデータの状態で、data.currentDay の朝から始める（デバッグパネルの日付ジャンプ用）
    // ※途中の日の夜のシナリオやミッションの期限判定は通らない
    private void StartFromMorning(SaveData data)
    {
        if (titleScreen != null)
        {
            titleScreen.Hide();
        }

        ServiceLocator.Instance.saveManager.ApplyToGame(data);
        Debug.Log($"【デバッグ】Day {currentDay} の朝から始めます。");
        StartDay();
    }

    // 今日の進行の状態をセーブデータに書き込む
    public void SaveTo(SaveData data)
    {
        data.isLotteryLost = isLotteryLostToday;
    }

    // セーブデータから今日の進行の状態を戻す
    public void LoadFrom(SaveData data)
    {
        isLotteryLostToday = data.isLotteryLost;
    }

    // セーブ画面を開く（リザルト画面のボタンから呼ばれる）
    public void OpenSaveScreen()
    {
        if (saveLoadScreen == null)
        {
            Debug.LogWarning("GameManager にセーブ・ロード画面がセットされていません。");
            return;
        }
        saveLoadScreen.Open(SaveLoadMode.Save);
    }

    // タイトル画面へ戻る（エンディング画面などのボタンから呼ばれる）
    public void ReturnToTitle()
    {
        // 机の上や各マネージャーの状態を確実に初期化するため、シーンを読み込み直す
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ==========================================
    // 一日の始まり（日付の表示 → 朝シナリオ → 業務前の準備 → 業務開始）
    // ==========================================

    // 一日を始める（初日・2日目以降・ロード後で共通）
    private void StartDay()
    {
        isLotteryLostToday = false;
        StartCoroutine(DayIntroSequence());
    }

    // 黒い一枚絵に日付を出し、フェードアウトしながら朝のシナリオ（なければその後の処理）に入る
    private IEnumerator DayIntroSequence()
    {
        if (dayIntroGroup == null)
        {
            PlayMorningScenario(OnMorningScenarioFinished);
            yield break;
        }

        if (dayIntroText != null)
        {
            dayIntroText.text = $"Day {currentDay}\n<size=150%>{TimeUtil.FormatDateJapanese(TodayDateSerial)}</size>";
        }

        // 演出中に後ろの机やボタンを触れないようにする
        dayIntroGroup.alpha = 1f;
        dayIntroGroup.blocksRaycasts = true;
        dayIntroGroup.gameObject.SetActive(true);

        // ※Canvas の描画順は、オブジェクトが表示されている時に設定しないと反映されないことがあるので、表示した直後に行う
        BringDayIntroToFront();

        yield return new WaitForSeconds(dayIntroHoldDuration);

        // 一枚絵の裏でシナリオ画面を先に出しておき、フェードアウトで前日の机が見えないようにする
        PlayMorningScenario(OnMorningScenarioFinished);

        float elapsed = 0f;
        while (elapsed < dayIntroFadeDuration)
        {
            elapsed += Time.deltaTime;
            dayIntroGroup.alpha = 1f - Mathf.Clamp01(elapsed / dayIntroFadeDuration);
            yield return null;
        }

        dayIntroGroup.alpha = 0f;
        dayIntroGroup.blocksRaycasts = false;
        dayIntroGroup.gameObject.SetActive(false);
    }

    // 日付の一枚絵を、シナリオ画面など他の Canvas より手前に描くようにする
    // （裏でシナリオ画面を出しながらフェードするので、同じ並び順だとシナリオ画面が上にかぶって一瞬で消えて見える）
    private void BringDayIntroToFront()
    {
        GameObject introObject = dayIntroGroup.gameObject;

        Canvas canvas = introObject.GetComponent<Canvas>();
        if (canvas == null)
        {
            canvas = introObject.AddComponent<Canvas>();
        }
        canvas.overrideSorting = true;
        canvas.sortingOrder = DayIntroSortingOrder;

        // 独立した Canvas になるとクリックの判定も別になるので、演出中に後ろを触れないように受け止める
        if (introObject.GetComponent<UnityEngine.UI.GraphicRaycaster>() == null)
        {
            introObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        }
    }

    // 朝のシナリオが終わった後、ライブ抽選・業務なしの日を振り分けて、業務前の準備に進む
    private void OnMorningScenarioFinished()
    {
        DailyScenario today = GetTodayScenario();
        bool isHoliday = today != null && today.isHoliday;

        if (today == null || !today.HasLottery)
        {
            StartBusinessOrSkip(isHoliday);
            return;
        }

        int entryCount = GetPurchaseCount(today.lotteryItemId);
        if (entryCount <= 0)
        {
            Debug.Log($"【ライブ抽選】抽選券「{today.lotteryItemId}」を持っていないため、抽選しません。");
            PlayScenarioOrSkip(today.lotteryNoEntryScenario, () => StartBusinessOrSkip(isHoliday));
            return;
        }

        bool isWin = DrawLottery(entryCount, today.lotteryWinRate);
        isLotteryLostToday = !isWin;
        Debug.Log($"【ライブ抽選】{entryCount} 回抽選して{(isWin ? "当選" : "落選")}しました。");

        // 当選したらライブに行くので、その日の業務はなし
        ScenarioData resultScenario = isWin ? today.lotteryWinScenario : today.lotteryLoseScenario;
        PlayScenarioOrSkip(resultScenario, () => StartBusinessOrSkip(isHoliday || isWin));
    }

    // 1回あたり winRate の抽選を entryCount 回行い、1回でも当たれば true を返す
    private bool DrawLottery(int entryCount, float winRate)
    {
        for (int i = 0; i < entryCount; i++)
        {
            if (UnityEngine.Random.value < winRate)
            {
                return true;
            }
        }
        return false;
    }

    private int GetPurchaseCount(string itemId)
    {
        var shop = ServiceLocator.Instance.shopManager;
        return shop != null ? shop.GetPurchaseCount(itemId) : 0;
    }

    // 業務前の準備に進む。業務なしの日は業務・リザルトを飛ばして一日を終える
    private void StartBusinessOrSkip(bool isHoliday)
    {
        if (!isHoliday)
        {
            PrepareDayBusiness();
            return;
        }

        Debug.Log($"【業務なし】Day {currentDay} は業務がないため、夜のシナリオへ進みます。");

        // 客が来ないイベントは業務開始時に始まるので、業務なしの日も始めておく
        if (ServiceLocator.Instance.gameEventManager != null)
        {
            ServiceLocator.Instance.gameEventManager.NotifyDayStarted(currentDay);
        }

        FinishDay();
    }

    // 業務前の準備（ルール・来客リスト・机の上の本を用意し、業務開始ボタンを待つ）
    private void PrepareDayBusiness()
    {
        var services = ServiceLocator.Instance;

        // その日のルールをマスターデータから読み込む
        if (services.ruleManager != null && services.masterDataManager != null)
        {
            services.ruleManager.LoadRules(services.masterDataManager.ruleConfig, currentDay);
        }

        // 客が来ないイベントは、業務開始と同時に始める
        if (services.gameEventManager != null)
        {
            services.gameEventManager.NotifyDayStarted(currentDay);
        }

        // その日の来客スケジュールを準備する
        if (services.visitorManager != null)
        {
            services.visitorManager.PrepareTodayList();
        }

        // 更新された情報をもとに、机の上に本を出し直す
        GenerateDailyList();
        GenerateManualBook();

        // 業務開始までは時計を 9:00 で止めておく（前日の時刻のままだと電話や来客の判定が進んでしまう）
        if (services.backgroundTimeManager != null)
        {
            services.backgroundTimeManager.ResetWorkClock();
        }

        Debug.Log($"Day {currentDay} のルールと来客リストを準備しました。業務開始ボタンを待ちます。");

        // 机の上の本を出し終えてから説明したいので、チュートリアルは準備の最後に再生する
        var tutorialManager = services.tutorialManager;
        if (tutorialManager != null && tutorialManager.HasTutorialOn(currentDay))
        {
            tutorialManager.PlayTutorial(ShowWorkStartButton);
            return;
        }
        ShowWorkStartButton();
    }

    // 業務開始ボタンを出して、プレイヤーが押すのを待つ
    private void ShowWorkStartButton()
    {
        // ボタンが未設定の間は、すぐに業務を始める
        if (workStartButton == null)
        {
            Debug.LogWarning("GameManager に業務開始ボタン（workStartButton）がセットされていないため、すぐに業務を開始します。");
            BeginWork();
            return;
        }
        workStartButton.SetActive(true);
    }

    // 業務を開始する（業務開始ボタンから呼ばれる）
    public void BeginWork()
    {
        var services = ServiceLocator.Instance;

        // ボタンの連打で時計がやり直しにならないようにする
        if (services.backgroundTimeManager != null && services.backgroundTimeManager.IsWorking)
        {
            return;
        }

        if (workStartButton != null)
        {
            workStartButton.SetActive(false);
        }

        Debug.Log($"===== Day {currentDay} の業務を開始します =====");

        // 時計を朝の9時からスタートする
        if (services.backgroundTimeManager != null)
        {
            services.backgroundTimeManager.StartWorkClock();
        }

        // 最初の客（またはイベント）を待機する状態に入る
        if (services.visitorManager != null)
        {
            services.visitorManager.WaitNextSchedule();
        }
    }

    public void EndDailyWork()
    {
        // 時計をストップさせる
        ServiceLocator.Instance.backgroundTimeManager.StopWorkClock();

        if (ServiceLocator.Instance.phoneManager != null)
        {
            ServiceLocator.Instance.phoneManager.CancelRinging();
        }

        if (ServiceLocator.Instance.documentManager != null)
        {
            ServiceLocator.Instance.documentManager.ClearDocumentImmediate();
        }

        Debug.Log("シャッターを閉めます。本日の業務終了！");

        // TODO: リザルト画面と合わせてBGMを止めるなどの処理を入れる
        ShowDailyResult();
    }

    // 次の日へ進む処理（リザルト画面のボタンから呼ばれる）
    public void StartNextDay()
    {
        // ショップを開いたまま翌日に進まないようにする
        var shop = ServiceLocator.Instance.shopManager;
        if (shop != null && shop.IsOpen)
        {
            shop.CloseShop();
        }

        if (saveLoadScreen != null)
        {
            saveLoadScreen.Close();
        }

        // リザルト画面を閉じる
        if (resultPanel != null)
        {
            resultPanel.SetActive(false);
        }

        FinishDay();
    }

    // 一日を終える（リザルトの「次の日へ」の後と、業務なしの日の朝のシナリオの後で共通）
    private void FinishDay()
    {
        // 夜のシナリオがミッション達成のフラグで変わることがあるので、再生より前に判定する
        EvaluateMissionDeadlines();

        // 買い物まで済んだ状態を残す。ロードすると、この直後（夜のシナリオ）から再開する
        if (ServiceLocator.Instance.saveManager != null)
        {
            ServiceLocator.Instance.saveManager.AutoSave();
        }

        // すぐに次の日の業務を始めず、まずは「今日の夜のシナリオ」を再生する。
        // 再生が終わったら、PrepareNextDay が呼ばれる。
        PlayEveningScenario(PrepareNextDay);
    }

    // 今日が期限のミッションの達成・失敗を確定する（期限は「その日の買い物まで」）
    private void EvaluateMissionDeadlines()
    {
        if (ServiceLocator.Instance.gameEventManager != null)
        {
            ServiceLocator.Instance.gameEventManager.EvaluateMissionDeadlines(currentDay);
        }
    }

    // 夜のシナリオが終わった後の、日数を進める処理
    private void PrepareNextDay()
    {
        var services = ServiceLocator.Instance;

        // 最終日なら翌日には進まず、エンディングに入る
        var scenarioSchedule = services.masterDataManager.scenarioScheduleData;
        if (scenarioSchedule != null && scenarioSchedule.IsFinalDay(currentDay))
        {
            PlayEnding(scenarioSchedule);
            return;
        }

        currentDay++;

        // 今日の記録（経済データ）をリセットする
        if (ServiceLocator.Instance.economyManager != null)
        {
            ServiceLocator.Instance.economyManager.ResetDailyData();
        }

        // 日数を進めたので、日付を表示して次の日を始める
        StartDay();
    }

    // ==========================================
    // シナリオ再生用のヘルパーメソッド
    // ==========================================
    private void PlayMorningScenario(Action onFinished)
    {
        // 監査で賄賂が発覚したら、その日の業務はせずに解雇（ゲームオーバー）
        if (IsCaughtByAudit())
        {
            PlayDismissal();
            return;
        }

        // 通常の朝シナリオの後に、前日までに達成したミッションのシナリオを続けて再生する
        List<ScenarioData> eventScenarios = new List<ScenarioData>();
        var gameEventManager = ServiceLocator.Instance.gameEventManager;
        if (gameEventManager != null)
        {
            eventScenarios = gameEventManager.GetSuccessScenarios(currentDay);
        }

        // 賄賂を受け取ったのに監査をすり抜けた日は、通常の朝（何も後ろめたくない前提）ではなく専用のシナリオにする
        ScenarioData morningScenario = GetTodayScenario(ScenarioTiming.BeforeBusiness);
        var scenarioSchedule = ServiceLocator.Instance.masterDataManager.scenarioScheduleData;
        if (IsEscapedFromAudit() && scenarioSchedule.auditEscapedScenario != null)
        {
            morningScenario = scenarioSchedule.auditEscapedScenario;
        }

        PlayScenarioOrSkip(morningScenario, () => PlayScenarioQueue(eventScenarios, 0, onFinished));
    }

    // 複数のシナリオを順番に再生し、すべて終わったら onFinished を呼ぶ
    private void PlayScenarioQueue(List<ScenarioData> scenarios, int index, Action onFinished)
    {
        if (index >= scenarios.Count)
        {
            onFinished?.Invoke();
            return;
        }
        PlayScenarioOrSkip(scenarios[index], () => PlayScenarioQueue(scenarios, index + 1, onFinished));
    }

    // 立っているフラグに応じたエンディングを再生し、ゲームを終了状態にする
    private void PlayEnding(ScenarioScheduleData scenarioSchedule)
    {
        var flagManager = ServiceLocator.Instance.systemFlagManager;
        if (flagManager == null)
        {
            Debug.LogWarning("SystemFlagManager が ServiceLocator にセットされていないため、フラグによるエンディングの分岐ができません。");
        }

        Func<string, bool> hasFlag = flagId => flagManager != null && flagManager.HasFlag(flagId);
        ScenarioData ending = scenarioSchedule.GetEndingScenario(hasFlag);
        string endingTitle = scenarioSchedule.GetEndingTitle(hasFlag);
        string endingId = scenarioSchedule.GetEndingId(hasFlag);

        Debug.Log($"【エンディング】Day {currentDay} で最終日を迎えました。シナリオ: {(ending != null ? ending.name : "なし")}");
        PlayScenarioOrSkip(ending, () => ShowEndingScreen(endingId, endingTitle));
    }

    // 今日が監査の日で、これまでに受け取った賄賂のどれかが記録に残っていたか
    private bool IsCaughtByAudit()
    {
        var scenarioSchedule = ServiceLocator.Instance.masterDataManager.scenarioScheduleData;
        var economy = ServiceLocator.Instance.economyManager;
        return scenarioSchedule != null && economy != null
            && scenarioSchedule.IsAuditDay(currentDay) && economy.TracedBribeCount > 0;
    }

    // 今日が監査の日で、賄賂を受け取っていたが、どれも記録に残っていなかったか
    private bool IsEscapedFromAudit()
    {
        var scenarioSchedule = ServiceLocator.Instance.masterDataManager.scenarioScheduleData;
        var economy = ServiceLocator.Instance.economyManager;
        return scenarioSchedule != null && economy != null
            && scenarioSchedule.IsAuditDay(currentDay) && economy.TotalBribeCount > 0 && economy.TracedBribeCount == 0;
    }

    // 監査で発覚した時のシナリオと解雇のエンディングを続けて再生し、ゲームを終了状態にする
    private void PlayDismissal()
    {
        var scenarioSchedule = ServiceLocator.Instance.masterDataManager.scenarioScheduleData;
        var economy = ServiceLocator.Instance.economyManager;
        Debug.Log($"【監査】Day {currentDay} の監査で賄賂（受け取り {economy.TotalBribeCount} 回のうち {economy.TracedBribeCount} 回が記録に残っていた）が発覚し、解雇になりました。");
        PlayScenarioOrSkip(scenarioSchedule.auditCaughtScenario,
            () => PlayScenarioOrSkip(scenarioSchedule.dismissalEnding, () => ShowEndingScreen(EndingRecord.DismissalEndingId, scenarioSchedule.dismissalEndingTitle)));
    }

    // エンディング画面を出す。title が空なら、画面に書いてある文言のまま出す
    private void ShowEndingScreen(string endingId, string title)
    {
        // シナリオを最後まで見た所で記録する（次にタイトル画面を出した時に、見たエンディングに応じて画像が変わる）
        EndingRecord.MarkSeen(endingId);

        if (endingText != null && !string.IsNullOrEmpty(title))
        {
            endingText.text = title;
        }

        // TODO: ここでエンディング用のBGMを鳴らす
        if (endingReturnButton != null)
        {
            endingReturnButton.SetActive(false);
        }
        if (endingPanel != null)
        {
            StartCoroutine(EndingScreenSequence());
        }
    }

    // エンディング画面をフェードインし、出し切ってから少し待ってタイトルへ戻るボタンを出す
    private IEnumerator EndingScreenSequence()
    {
        CanvasGroup group = endingPanel.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = endingPanel.AddComponent<CanvasGroup>();
        }

        // フェード中は後ろの画面を触れないように、最初からクリックを受け止める
        group.alpha = 0f;
        group.blocksRaycasts = true;
        endingPanel.SetActive(true);

        float elapsed = 0f;
        while (elapsed < endingFadeDuration)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Clamp01(elapsed / endingFadeDuration);
            yield return null;
        }
        group.alpha = 1f;

        // 余韻を残すため、ボタンは少し待ってから出す
        if (endingReturnButton != null)
        {
            yield return new WaitForSeconds(endingReturnButtonDelay);
            endingReturnButton.SetActive(true);
        }
    }

    private void PlayEveningScenario(Action onFinished)
    {
        // 抽選に落選した日は、落選用の夜のシナリオ（ライブビューイングなど）を優先する
        DailyScenario today = GetTodayScenario();
        if (isLotteryLostToday && today != null && today.lotteryLoseEveningScenario != null)
        {
            PlayScenarioOrSkip(today.lotteryLoseEveningScenario, onFinished);
            return;
        }
        PlayScenarioOrSkip(GetTodayScenario(ScenarioTiming.AfterBusiness), onFinished);
    }

    // 今日の指定したタイミングに再生するシナリオを取得する（フラグによる差し替えも含む。なければ null）
    private ScenarioData GetTodayScenario(ScenarioTiming timing)
    {
        DailyScenario today = GetTodayScenario();
        if (today == null)
        {
            return null;
        }

        var flagManager = ServiceLocator.Instance.systemFlagManager;
        return today.GetScenario(timing, flagId => flagManager != null && flagManager.HasFlag(flagId));
    }

    // 今日のシナリオ設定を取得する（なければ null）
    private DailyScenario GetTodayScenario()
    {
        var scenarioSchedule = ServiceLocator.Instance.masterDataManager.scenarioScheduleData;
        if (scenarioSchedule == null)
        {
            return null;
        }
        return scenarioSchedule.GetScenarioForDay(currentDay);
    }

    // シナリオがあれば再生し、終わったら onFinished を呼ぶ。なければすぐに onFinished を呼ぶ
    private void PlayScenarioOrSkip(ScenarioData scenario, Action onFinished)
    {
        var scenarioManager = ServiceLocator.Instance.scenarioManager;
        if (scenario != null && scenarioManager != null)
        {
            scenarioManager.PlayScenario(scenario, onFinished);
            return;
        }
        onFinished?.Invoke();
    }

    // ==========================================
    // 机の上の本の生成
    // ==========================================
    private void GenerateDailyList()
    {
        if (appointmentBookPrefab == null || deskTransform == null)
        {
            Debug.LogWarning("許可者リストのプレハブ、または生成場所がセットされていません。");
            return;
        }

        // 古いアポイント帳が残っていたら消す
        if (currentAppointmentBook != null)
        {
            Destroy(currentAppointmentBook.gameObject);
        }

        // VisitorManagerからアポイントデータを取得
        var appointments = ServiceLocator.Instance.visitorManager.GetTodayAppointments();

        // リストを生成してデータをセットする
        currentAppointmentBook = Instantiate(appointmentBookPrefab, deskTransform);
        currentAppointmentBook.SetupBook(appointments);

        PlaceOnDeskBottomRight(currentAppointmentBook, AppointmentBookPosition);
    }

    private void GenerateManualBook()
    {
        if (manualBookPrefab == null || deskTransform == null)
        {
            Debug.LogWarning("マニュアル本のプレハブ、または生成場所がセットされていません。");
            return;
        }

        // 古いマニュアル本が残っていたら消す
        if (currentManualBook != null)
        {
            Destroy(currentManualBook.gameObject);
        }

        // 今日有効なルールを取得する
        var activeRules = ServiceLocator.Instance.ruleManager.GetActiveRules();

        // マニュアル本を生成してデータをセットする
        currentManualBook = Instantiate(manualBookPrefab, deskTransform);
        currentManualBook.SetupManual(activeRules);

        // アポイント帳より左に置いて横並びにする
        PlaceOnDeskBottomRight(currentManualBook, ManualBookPosition);
    }

    // 机の右下を基準に配置し、ドラッグ後に戻る定位置としても記憶させる
    private void PlaceOnDeskBottomRight(Component book, Vector2 position)
    {
        RectTransform rect = book.GetComponent<RectTransform>();
        if (rect == null)
        {
            return;
        }

        // アンカー（親のどの位置を基準にするか）とピボット（自身の原点）を右下にする
        rect.anchorMin = new Vector2(1, 0);
        rect.anchorMax = new Vector2(1, 0);
        rect.pivot = new Vector2(1, 0);
        rect.anchoredPosition = position;

        DragDoc drag = book.GetComponent<DragDoc>();
        if (drag != null)
        {
            drag.snapBackPosition = position;
        }
    }

    // ==========================================
    // リザルト画面
    // ==========================================
    public void ShowDailyResult()
    {
        var economy = ServiceLocator.Instance.economyManager;
        if (economy == null)
        {
            return;
        }

        // 今日の基本給を計算して所持金に加算
        todaySalary = economy.CalculateAndApplyDailySalary();

        RefreshResultText();

        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
        }
    }

    // ショップを開く（リザルト画面のボタンから呼ばれる）
    public void OpenShop()
    {
        var shop = ServiceLocator.Instance.shopManager;
        if (shop == null)
        {
            Debug.LogWarning("ShopManager が ServiceLocator にセットされていません。");
            return;
        }

        // 買い物で所持金が変わるので、閉じた時にリザルトの表示を書き直す
        shop.OpenShop(RefreshResultText);
    }

    // リザルト画面のテキストを現在の所持金で書き直す
    private void RefreshResultText()
    {
        var economy = ServiceLocator.Instance.economyManager;
        if (economy == null)
        {
            return;
        }

        // テキストを組み立てる
        string resultStr = "<size=120%>【 本日の業務報告 】</size>\n\n";

        // 基本給の表示
        resultStr += $"対応人数 : {economy.todayProcessedVisitors} 人\n";
        resultStr += $"基本給与 : +{todaySalary} 円\n\n";

        // 待ち時間による減給の表示
        if (economy.TodayWaitDeductionTotal > 0)
        {
            resultStr += $"<color=orange>待たせた客 : {economy.TodayLongWaitCount} 人 / 帰った客 : {economy.TodayLeftVisitorCount} 人 (-{economy.TodayWaitDeductionTotal} 円)</color>\n\n";
        }

        // ペナルティの表示
        if (economy.todayPenaltyCount > 0)
        {
            resultStr += $"<color=red>ペナルティ : {economy.todayPenaltyCount} 回 (-{economy.TodayPenaltyTotal} 円)</color>\n";
            // 何が悪かったかを振り返れるように、ミスの理由を並べる
            foreach (string reason in economy.TodayPenaltyReasons)
            {
                resultStr += $"<size=85%><color=#FF8888>・{reason}</color></size>\n";
            }
            resultStr += "\n";
        }
        else
        {
            resultStr += "<color=#55FF55>ペナルティ : なし！完璧な仕事です！</color>\n\n";
        }

        // 拘束などのボーナスの表示（もらった時だけ表示）
        if (economy.TodayBonusAmount > 0)
        {
            resultStr += $"<color=#55FF55>ボーナス : +{economy.TodayBonusAmount} 円</color>\n\n";
        }

        // 賄賂の表示（もらった時だけこっそり表示）
        if (economy.todayBribeAmount > 0)
        {
            resultStr += $"<color=yellow>非公式収入 : +{economy.todayBribeAmount} 円</color>\n\n";
        }

        // 進行中のミッション（買い物で進み具合が変わるので、ショップを閉じるたびに書き直される）
        var gameEventManager = ServiceLocator.Instance.gameEventManager;
        if (gameEventManager != null)
        {
            string missionText = gameEventManager.GetActiveMissionText();
            if (!string.IsNullOrEmpty(missionText))
            {
                resultStr += $"<color=#66CCFF>{missionText}</color>\n";
            }
        }

        resultStr += "--------------------------------\n";
        resultStr += $"<size=110%>現在の所持金 : {economy.currentMoney} 円</size>";

        if (resultText != null)
        {
            resultText.text = resultStr;
        }
    }
}
