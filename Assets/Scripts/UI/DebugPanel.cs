using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Text;

//--------------------------------------------------------------------
// 開発用のデバッグパネル（F1 で開閉する）
// エディタと Development Build でだけ起動時に自動で作られるので、シーンに置く必要はない
//--------------------------------------------------------------------
public class DebugPanel : MonoBehaviour
{
    // ==========================================
    // 定数
    // ==========================================
    private const string ObjectName = "[DebugPanel]";
    private const int WindowId = 9100;
    private const float WindowWidth = 480f;      // ウィンドウの幅（等倍の時のピクセル）
    private const float WindowMaxHeight = 760f;  // ウィンドウの高さの上限（等倍の時のピクセル）
    private const float WindowMargin = 10f;      // 画面の端からの余白（ピクセル）
    private const float TitleBarHeight = 20f;    // ドラッグで動かせるタイトル部分の高さ（ピクセル）
    private const float ReferenceScreenHeight = 1080f; // この高さの画面で文字が等倍になる。これより大きい画面では拡大する
    private const float SmallButtonWidth = 56f;  // 「+1」などの小さいボタンの幅（ピクセル）
    private const float FpsSmoothing = 0.1f;     // FPS 表示のなめらかさ（小さいほどゆっくり変わる）
    private const float SlotRefreshInterval = 1f; // セーブスロットの表示を読み直す間隔（実時間の秒）

    // uGUI のどの Canvas よりも手前に置き、パネルの裏の書類やボタンをクリックさせない
    private const int ClickBlockerSortingOrder = short.MaxValue;

    private const float NormalTimeScale = 1f;
    private static readonly float[] TimeScaleChoices = { 0f, 1f, 2f, 4f, 8f, 16f };
    private static readonly int[] ClockStepMins = { 10, 30, 60 };
    private static readonly int[] MoneySteps = { -1000, 1000, 10000, 100000 };
    private const int WorkEndMins = 17 * 60; // 定時（17:00、0 時からの分）

    private static readonly string[] BribeChoiceLabels = { "尋問しない", "受け取る", "断る" }; // DebugAutoPlayer.BribeChoice の順
    private static readonly string[] TabNames = { "状況", "進行", "来客", "お金", "フラグ", "その他", "自動" };
    private const int StatusTab = 0;
    private const int ProgressTab = 1;
    private const int VisitorTab = 2;
    private const int MoneyTab = 3;
    private const int FlagTab = 4;
    private const int OtherTab = 5;
    private const int AutoPlayTab = 6;
    private const int MaxStopDay = 999; // 自動プレイを止める日の入力の上限（最終日がない時）

    private static readonly Color WindowBackgroundColor = new Color(0.08f, 0.08f, 0.1f, 1f);
    private static readonly Color HeaderColor = new Color(1f, 0.85f, 0.4f);

    // ==========================================
    // 状態
    // ==========================================
    private static DebugPanel instance;

    private bool isOpen;
    private int currentTab;
    private Rect windowRect;
    private bool hasWindowRect;
    private Vector2Int lastScreenSize; // 画面の大きさが変わったら（Game ビューの最大化など）、ウィンドウを右上に置き直す
    private Vector2 scrollPosition;
    private int jumpTargetDay = 1;
    private bool hasJumpTargetDay; // 日付ジャンプの入力欄を、最初に開いた時だけ今日の日で埋める

    // Time.timeScale をデバッグで変えているか（変えていない時は、他の処理が timeScale を触るのを邪魔しない）
    private bool isTimeScaleOverridden;
    private float debugTimeScale = NormalTimeScale;

    private float fps;

    // セーブスロットの表示用（毎回ファイルを読まないように控えておく）
    private SaveData[] cachedSlots = new SaveData[SaveManager.SlotCount];
    private float lastSlotReadTime = float.NegativeInfinity;
    private int pendingDeleteSlot = -1; // 「消す」を 1 回押して確認中のスロット（-1 = なし）

    private DebugAutoPlayer autoPlayer;

    private GameObject clickBlockerCanvas;
    private RectTransform clickBlocker;

    private GUIStyle labelStyle;
    private GUIStyle headerStyle;
    private GUIStyle toggleStyle;
    private GUIStyle windowStyle;
    private Texture2D windowBackground;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 起動時に自動で作る（リリースビルドでは作らない）
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateOnStartup()
    {
        if (instance != null)
        {
            return;
        }

        GameObject panelObject = new GameObject(ObjectName);
        // ロードでシーンを読み込み直しても開いているタブなどを保つため、シーンをまたいで残す
        // ※マネージャーへの参照は持たず毎回 ServiceLocator.Instance から引くので、破棄された古いマネージャーを指すことはない
        DontDestroyOnLoad(panelObject);
        panelObject.AddComponent<DebugPanel>();
    }
#endif

    // 画面上のこの位置のクリックをデバッグパネルが受け止めているか（シナリオなどのクリック判定から呼ばれる）
    // 位置はスクリーン座標（左下が原点）
    public static bool IsBlockingClick(Vector2 screenPosition)
    {
        return instance != null && instance.isOpen && instance.GetScreenRect().Contains(screenPosition);
    }

    private void Awake()
    {
        instance = this;
        autoPlayer = gameObject.AddComponent<DebugAutoPlayer>();
        CreateClickBlocker();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
        if (windowBackground != null)
        {
            Destroy(windowBackground);
        }
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
        {
            isOpen = !isOpen;
            pendingDeleteSlot = -1;
        }

        ApplyTimeScale();
        UpdateClickBlocker();

        if (Time.unscaledDeltaTime > 0f)
        {
            fps = Mathf.Lerp(fps, 1f / Time.unscaledDeltaTime, FpsSmoothing);
        }
    }

    // ==========================================
    // 時間の速さ
    // ==========================================

    // デバッグで選んだ速さを毎フレーム反映する
    private void ApplyTimeScale()
    {
        if (!isTimeScaleOverridden)
        {
            return;
        }
        // ログ画面を開いている間はログ画面が時間を止めているので、上書きしない
        if (IsDialogueLogOpen())
        {
            return;
        }
        Time.timeScale = debugTimeScale;
    }

    private void SetTimeScale(float scale)
    {
        if (Mathf.Approximately(scale, NormalTimeScale))
        {
            isTimeScaleOverridden = false;
            debugTimeScale = NormalTimeScale;
            if (!IsDialogueLogOpen())
            {
                Time.timeScale = NormalTimeScale;
            }
            return;
        }
        isTimeScaleOverridden = true;
        debugTimeScale = scale;
    }

    private static bool IsDialogueLogOpen()
    {
        var services = ServiceLocator.Instance;
        return services != null && services.dialogueLogManager != null && services.dialogueLogManager.IsOpen;
    }

    // ==========================================
    // パネルの裏のクリックを止める
    // ==========================================

    // IMGUI のクリックは uGUI に伝わってしまうので、パネルと同じ位置に透明な uGUI の板を置いて受け止める
    private void CreateClickBlocker()
    {
        clickBlockerCanvas = new GameObject("ClickBlocker", typeof(RectTransform));
        clickBlockerCanvas.transform.SetParent(transform, false);

        Canvas canvas = clickBlockerCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = ClickBlockerSortingOrder;
        clickBlockerCanvas.AddComponent<GraphicRaycaster>();

        GameObject blockerObject = new GameObject("Blocker", typeof(RectTransform));
        blockerObject.transform.SetParent(clickBlockerCanvas.transform, false);
        Image image = blockerObject.AddComponent<Image>();
        image.color = Color.clear;

        // CanvasScaler を付けていないので、1 単位 = 1 ピクセル。左下を基準にスクリーン座標のまま置ける
        clickBlocker = image.rectTransform;
        clickBlocker.anchorMin = Vector2.zero;
        clickBlocker.anchorMax = Vector2.zero;
        clickBlocker.pivot = Vector2.zero;

        clickBlockerCanvas.SetActive(false);
    }

    private void UpdateClickBlocker()
    {
        if (clickBlockerCanvas.activeSelf != isOpen)
        {
            clickBlockerCanvas.SetActive(isOpen);
        }
        if (!isOpen)
        {
            return;
        }

        Rect screenRect = GetScreenRect();
        clickBlocker.anchoredPosition = screenRect.position;
        clickBlocker.sizeDelta = screenRect.size;
    }

    // ウィンドウの位置をスクリーン座標（左下が原点・ピクセル）で返す
    private Rect GetScreenRect()
    {
        float scale = GetGuiScale();
        return new Rect(
            windowRect.x * scale,
            Screen.height - (windowRect.y + windowRect.height) * scale,
            windowRect.width * scale,
            windowRect.height * scale);
    }

    private static float GetGuiScale()
    {
        return Mathf.Max(1f, Screen.height / ReferenceScreenHeight);
    }

    // ==========================================
    // 描画
    // ==========================================
    private void OnGUI()
    {
        if (!isOpen)
        {
            return;
        }

        float scale = GetGuiScale();
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        EnsureStyles();

        float screenWidth = Screen.width / scale;
        float screenHeight = Screen.height / scale;
        float height = Mathf.Min(WindowMaxHeight, screenHeight - WindowMargin * 2f);
        Vector2Int screenSize = new Vector2Int(Screen.width, Screen.height);
        if (screenSize != lastScreenSize)
        {
            lastScreenSize = screenSize;
            hasWindowRect = false;
        }
        if (!hasWindowRect)
        {
            // 最初は画面の右上に出す
            windowRect = new Rect(screenWidth - WindowWidth - WindowMargin, WindowMargin, WindowWidth, height);
            hasWindowRect = true;
        }
        windowRect.width = WindowWidth;
        windowRect.height = height;

        windowRect = GUI.Window(WindowId, windowRect, DrawWindow, "デバッグパネル（F1 で閉じる）", windowStyle);

        // ドラッグで画面の外に出て戻せなくならないようにする
        windowRect.x = Mathf.Clamp(windowRect.x, 0f, Mathf.Max(0f, screenWidth - windowRect.width));
        windowRect.y = Mathf.Clamp(windowRect.y, 0f, Mathf.Max(0f, screenHeight - windowRect.height));
    }

    private void EnsureStyles()
    {
        if (labelStyle != null)
        {
            return;
        }

        labelStyle = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };
        headerStyle = new GUIStyle(labelStyle) { fontStyle = FontStyle.Bold };
        headerStyle.normal.textColor = HeaderColor;
        toggleStyle = new GUIStyle(GUI.skin.toggle) { richText = true, wordWrap = true };

        windowBackground = new Texture2D(1, 1);
        windowBackground.SetPixel(0, 0, WindowBackgroundColor);
        windowBackground.Apply();
        windowStyle = new GUIStyle(GUI.skin.window);
        windowStyle.normal.background = windowBackground;
        windowStyle.onNormal.background = windowBackground;
    }

    private void DrawWindow(int id)
    {
        // ウィンドウのスタイルの背景だけでは後ろの画面が透けて読みにくいので、不透明な背景を敷く
        // ※タイトルはウィンドウのスタイルが先に描いているので、隠さないようにタイトルの下から敷く
        GUI.DrawTexture(new Rect(0f, TitleBarHeight, windowRect.width, windowRect.height - TitleBarHeight), windowBackground);

        int newTab = GUILayout.Toolbar(currentTab, TabNames);
        if (newTab != currentTab)
        {
            currentTab = newTab;
            scrollPosition = Vector2.zero;
            pendingDeleteSlot = -1;
        }

        scrollPosition = GUILayout.BeginScrollView(scrollPosition);

        var services = ServiceLocator.Instance;
        if (services == null || services.gameManager == null)
        {
            Label("ServiceLocator がありません（シーンの読み込み中）。");
        }
        else
        {
            switch (currentTab)
            {
                case StatusTab:
                    DrawStatusTab(services);
                    break;
                case ProgressTab:
                    DrawProgressTab(services);
                    break;
                case VisitorTab:
                    DrawVisitorTab(services);
                    break;
                case MoneyTab:
                    DrawMoneyTab(services);
                    break;
                case FlagTab:
                    DrawFlagTab(services);
                    break;
                case OtherTab:
                    DrawOtherTab(services);
                    break;
                case AutoPlayTab:
                    DrawAutoPlayTab(services);
                    break;
            }
        }

        GUILayout.EndScrollView();
        GUI.DragWindow(new Rect(0f, 0f, WindowWidth, TitleBarHeight));
    }

    // ------------------------------------------
    // 状況タブ（今の状態の一覧）
    // ------------------------------------------
    private void DrawStatusTab(ServiceLocator services)
    {
        var gameManager = services.gameManager;
        var timeManager = services.backgroundTimeManager;

        Header("進行");
        Label($"Day {gameManager.currentDay}（{TimeUtil.FormatDateJapanese(gameManager.TodayDateSerial)}）　場面：{GetPhaseText(services)}");
        if (timeManager != null)
        {
            string state = timeManager.IsWorking ? (timeManager.isOvertime ? "<color=orange>残業中</color>" : "動いている") : "止まっている";
            Label($"時刻：{timeManager.GetGameTimeStr()}（{state}）");
        }
        Label($"時間の速さ：x{Time.timeScale:0.##}　FPS：{fps:0}");

        var scenarioSchedule = services.masterDataManager != null ? services.masterDataManager.scenarioScheduleData : null;
        if (scenarioSchedule != null)
        {
            string finalDayText = scenarioSchedule.finalDay > 0 ? $"Day {scenarioSchedule.finalDay}" : "なし";
            string auditText = scenarioSchedule.IsAuditDay(gameManager.currentDay) ? "<color=orange>今日は監査の日</color>" : "";
            Label($"最終日：{finalDayText}　{auditText}");
        }

        var economy = services.economyManager;
        if (economy != null)
        {
            Header("お金");
            Label($"所持金：{economy.currentMoney} 円");
            Label($"今日：対応 {economy.todayProcessedVisitors} 人 / ペナルティ {economy.todayPenaltyCount} 回（-{economy.TodayPenaltyTotal} 円）");
            Label($"　　　待ち減給 -{economy.TodayWaitDeductionTotal} 円 / ボーナス +{economy.TodayBonusAmount} 円 / 賄賂 +{economy.todayBribeAmount} 円");
            Label($"給料 {economy.CurrentSalaryPerVisitor} 円/人　罰金 {economy.CurrentPenaltyAmount} 円/回");
            Label($"賄賂の記録：受け取り {economy.TotalBribeCount} 回（うち記録に残った {economy.TracedBribeCount} 回）");
            foreach (string reason in economy.TodayPenaltyReasons)
            {
                Label($"<color=#FF8888>・{reason}</color>");
            }
        }

        var ruleManager = services.ruleManager;
        if (ruleManager != null)
        {
            Header("今日のルール");
            List<RuleType> rules = ruleManager.GetActiveRules();
            if (rules.Count == 0)
            {
                Label("なし");
            }
            foreach (RuleType rule in rules)
            {
                Label($"・{GetRuleLabel(rule)}");
            }
            if (ruleManager.BannedCompanies.Count > 0)
            {
                Label($"取引停止：{string.Join("、", ruleManager.BannedCompanies)}");
            }
            Label($"遅刻の許容：{ruleManager.lateToleranceMins} 分");
        }

        if (services.gameEventManager != null)
        {
            Header("ミッション");
            string missionText = services.gameEventManager.GetActiveMissionText();
            Label(string.IsNullOrEmpty(missionText) ? "なし" : missionText.TrimEnd());
        }
    }

    // 今どの場面かの説明
    private static string GetPhaseText(ServiceLocator services)
    {
        var gameManager = services.gameManager;
        if (services.scenarioManager != null && services.scenarioManager.IsPlaying)
        {
            return "シナリオ";
        }
        if (services.tutorialManager != null && services.tutorialManager.IsPlaying)
        {
            return "チュートリアル";
        }
        if (services.backgroundTimeManager != null && services.backgroundTimeManager.IsWorking)
        {
            return "業務中";
        }
        if (gameManager.resultPanel != null && gameManager.resultPanel.activeSelf)
        {
            return "リザルト";
        }
        if (gameManager.workStartButton != null && gameManager.workStartButton.activeSelf)
        {
            return "業務前の準備";
        }
        return "その他（タイトル・演出など）";
    }

    // ------------------------------------------
    // 進行タブ（日付・シナリオ・業務・時計）
    // ------------------------------------------
    private void DrawProgressTab(ServiceLocator services)
    {
        var gameManager = services.gameManager;
        var timeManager = services.backgroundTimeManager;
        var visitorManager = services.visitorManager;
        bool isWorking = timeManager != null && timeManager.IsWorking;

        Header("日付ジャンプ");
        Label("<size=11>所持金・フラグ・購入履歴・ミッションの状態はそのまま引き継ぎ、指定した日の朝から始めます。途中の日のシナリオやミッションの期限判定は通りません。</size>");
        if (!hasJumpTargetDay)
        {
            jumpTargetDay = gameManager.currentDay;
            hasJumpTargetDay = true;
        }
        int maxDay = GetMaxJumpDay(services);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("-10", GUILayout.Width(SmallButtonWidth)))
        {
            jumpTargetDay -= 10;
        }
        if (GUILayout.Button("-1", GUILayout.Width(SmallButtonWidth)))
        {
            jumpTargetDay--;
        }
        jumpTargetDay = Mathf.Clamp(jumpTargetDay, 1, maxDay);
        GUILayout.Label($"Day {jumpTargetDay}", labelStyle, GUILayout.Width(70f));
        if (GUILayout.Button("+1", GUILayout.Width(SmallButtonWidth)))
        {
            jumpTargetDay++;
        }
        if (GUILayout.Button("+10", GUILayout.Width(SmallButtonWidth)))
        {
            jumpTargetDay += 10;
        }
        jumpTargetDay = Mathf.Clamp(jumpTargetDay, 1, maxDay);
        if (DrawButton("この日へ", services.saveManager != null))
        {
            JumpToDay(services, jumpTargetDay);
        }
        GUILayout.EndHorizontal();
        if (DrawButton("今日の朝からやり直す", services.saveManager != null))
        {
            JumpToDay(services, gameManager.currentDay);
        }

        Header("シナリオ・チュートリアル");
        if (DrawButton("再生中のシナリオをスキップ", services.scenarioManager != null && services.scenarioManager.IsPlaying))
        {
            services.scenarioManager.SkipScenario();
        }
        if (DrawButton("チュートリアルをスキップ", services.tutorialManager != null && services.tutorialManager.IsPlaying))
        {
            services.tutorialManager.SkipTutorial();
        }
        if (GUILayout.Button("チュートリアルを最後まで見た記録を消す"))
        {
            TutorialManager.ResetCompletedRecord();
        }

        Header("業務");
        if (DrawButton("業務を開始する", gameManager.workStartButton != null && gameManager.workStartButton.activeSelf))
        {
            gameManager.BeginWork();
        }
        if (DrawButton("次の客をすぐ呼ぶ", isWorking && visitorManager != null && visitorManager.IsWaitingForVisitor))
        {
            visitorManager.DebugCallNextVisitorNow();
        }
        if (DrawButton("業務を終了してリザルトへ", isWorking && visitorManager != null))
        {
            visitorManager.DebugEndWork();
        }

        Header("時計（業務中のみ・進めるだけで戻せない）");
        GUILayout.BeginHorizontal();
        foreach (int stepMins in ClockStepMins)
        {
            if (DrawButton(stepMins >= 60 ? $"+{stepMins / 60}時間" : $"+{stepMins}分", isWorking))
            {
                timeManager.AdvanceToGameMinutes(timeManager.GetCurrentGameMinutes() + stepMins);
            }
        }
        if (DrawButton("17:00 へ", isWorking))
        {
            timeManager.AdvanceToGameMinutes(WorkEndMins);
        }
        GUILayout.EndHorizontal();

        DrawTimeScaleButtons();
    }

    // 時間の速さ（Time.timeScale）を選ぶボタンの列
    private void DrawTimeScaleButtons()
    {
        Header("時間の速さ（文字送りや演出も含めてすべて速くなる）");
        GUILayout.BeginHorizontal();
        foreach (float choice in TimeScaleChoices)
        {
            bool isSelected = isTimeScaleOverridden ? Mathf.Approximately(debugTimeScale, choice) : Mathf.Approximately(choice, NormalTimeScale);
            string label = Mathf.Approximately(choice, 0f) ? "停止" : $"x{choice:0}";
            if (GUILayout.Toggle(isSelected, label, GUI.skin.button) && !isSelected)
            {
                SetTimeScale(choice);
            }
        }
        GUILayout.EndHorizontal();
    }

    // 日付ジャンプで選べる最後の日（最終日がなければ上限なし）
    private static int GetMaxJumpDay(ServiceLocator services)
    {
        var scenarioSchedule = services.masterDataManager != null ? services.masterDataManager.scenarioScheduleData : null;
        if (scenarioSchedule != null && scenarioSchedule.finalDay > 0)
        {
            return scenarioSchedule.finalDay;
        }
        return int.MaxValue;
    }

    // 今の状態のまま、指定した日の朝からやり直す（シーンを読み込み直す）
    private void JumpToDay(ServiceLocator services, int day)
    {
        SaveData data = services.saveManager.CreateSaveData();
        data.currentDay = day;
        data.isLotteryLost = false;
        Debug.Log($"【デバッグ】Day {day} の朝へジャンプします。");
        services.saveManager.LoadFromMorning(data);
    }

    // ------------------------------------------
    // 来客タブ（窓口の客の正解と、今日の来客スケジュール）
    // ------------------------------------------
    private void DrawVisitorTab(ServiceLocator services)
    {
        var visitorManager = services.visitorManager;
        if (visitorManager == null)
        {
            Label("VisitorManager がありません。");
            return;
        }

        Header("窓口の客");
        if (!visitorManager.IsVisitorPresent)
        {
            Label("窓口に客はいません。");
        }
        else
        {
            DrawCurrentVisitor(services, visitorManager);
        }

        var judgeManager = services.judgeManager;
        bool canProcess = judgeManager != null && judgeManager.CanDebugProcessCurrentVisitor();
        GUILayout.BeginHorizontal();
        if (DrawButton("正解で処理", canProcess))
        {
            judgeManager.DebugProcessCurrentVisitor(true);
        }
        if (DrawButton("間違いで処理", canProcess))
        {
            judgeManager.DebugProcessCurrentVisitor(false);
        }
        GUILayout.EndHorizontal();
        if (DrawButton("判定せずに帰らせる（次の客へ）", visitorManager.IsVisitorPresent))
        {
            visitorManager.DebugSkipCurrentVisitor();
        }

        var schedules = visitorManager.TodaysSchedule;
        Header($"今日の来客（{visitorManager.CalledVisitorCount} / {schedules.Count} 人 呼んだ）");
        if (schedules.Count == 0)
        {
            Label("まだスケジュールがありません。");
        }
        for (int i = 0; i < schedules.Count; i++)
        {
            DailySchedule schedule = schedules[i];
            string mark;
            if (i < visitorManager.CalledVisitorCount - 1 || (i == visitorManager.CalledVisitorCount - 1 && !visitorManager.IsVisitorPresent))
            {
                mark = "<color=grey>済</color>";
            }
            else if (i == visitorManager.CalledVisitorCount - 1)
            {
                mark = "<color=lime>▶</color>";
            }
            else
            {
                mark = "　";
            }
            string appointment = schedule.isAppointment ? TimeUtil.FormatMinutes(schedule.appointmentTimeMins) : "予約なし";
            string hidden = schedule.isHiddenFromBook ? "（帳簿に載らない）" : "";
            Label($"{mark} 着 {TimeUtil.FormatMinutes(schedule.arrivalTimeMins)}　アポ {appointment}{hidden}　<b>{schedule.visitor.name}</b>　{GetVisitorTags(schedule.visitor)}");
        }
    }

    // 窓口の客の情報と、今の時点での正解を表示する
    private void DrawCurrentVisitor(ServiceLocator services, VisitorManager visitorManager)
    {
        VisitorInfo visitor = visitorManager.CurrentVisitor;
        var documentManager = services.documentManager;

        Label($"<b>{visitor.name}</b>　{GetVisitorTags(visitor)}");
        Label($"目的：{visitor.visitPurpose}　予約：{(visitor.isAllowed ? "あり" : "なし")}　正しい入館証：{JudgeManager.GetBadgeColorLabel(visitor.GetCorrectBadgeColor())}");

        bool hasUnsubmittedHidden = false;
        if (visitor.documents != null && visitor.documents.Count > 0)
        {
            StringBuilder builder = new StringBuilder("書類：");
            foreach (DocumentReference docRef in visitor.documents)
            {
                bool isSubmitted = documentManager != null && documentManager.submittedDocumentTypes.Contains(docRef.docType);
                if (docRef.isHidden && !isSubmitted)
                {
                    hasUnsubmittedHidden = true;
                }
                builder.Append(docRef.docType);
                if (docRef.isHidden)
                {
                    builder.Append(isSubmitted ? "（後出し・提出済み）" : "（後出し・未提出）");
                }
                builder.Append(" ");
            }
            Label(builder.ToString());
        }
        else
        {
            Label("書類：なし");
        }

        if (!visitorManager.HasPresentedDocuments)
        {
            Label("<color=grey>まだ書類を出していません（挨拶中）。</color>");
            return;
        }

        var judgeManager = services.judgeManager;
        if (judgeManager == null)
        {
            return;
        }
        string contradictionText = judgeManager.PeekContradictionText();
        string violationText = judgeManager.PeekViolationText(visitor);
        Label($"矛盾：{contradictionText ?? "なし"}");
        Label($"ルール違反：{violationText ?? "なし"}");
        string detainText = judgeManager.PeekDetainText(visitor);
        Label($"連行基準：{detainText ?? "なし"}");
        // 連行させたい客（isCriminal）なのに、プレイヤーから見える連行基準に当てはまらない（またはその逆の）データの不備を知らせる
        if (visitor.isCriminal != (detainText != null))
        {
            string mismatchText = visitor.isCriminal
                ? "isCriminal ですが、今日の連行基準に当てはまりません（手配メモ・連行基準の設定を確認）"
                : "isCriminal ではないのに、連行基準に当てはまります";
            Label($"<size=11><color=yellow>※{mismatchText}</color></size>");
        }

        JudgeManager.VisitorAction correctAction = judgeManager.GetCorrectAction(visitor);
        string answerColor = correctAction == JudgeManager.VisitorAction.Pass ? "lime" : (correctAction == JudgeManager.VisitorAction.Reject ? "orange" : "red");
        Label($"<b>正解：<color={answerColor}>{JudgeManager.GetActionLabel(correctAction, visitor.GetCorrectBadgeColor())}</color></b>");
        if (hasUnsubmittedHidden)
        {
            Label("<size=11>※未提出の後出し書類があるので、尋問で出させると正解が変わることがあります。</size>");
        }
    }

    // 来訪者の特徴を短い文字列で並べる
    private static string GetVisitorTags(VisitorInfo visitor)
    {
        StringBuilder builder = new StringBuilder();
        if (visitor.isVIP)
        {
            builder.Append("<color=yellow>[VIP]</color>");
        }
        if (visitor.isImpostor)
        {
            builder.Append("<color=orange>[なりすまし]</color>");
        }
        if (visitor.isCriminal)
        {
            builder.Append("<color=red>[不審者]</color>");
        }
        if (visitor.lateMins > 0)
        {
            builder.Append($"[遅刻{visitor.lateMins}分]");
        }
        return builder.ToString();
    }

    // ------------------------------------------
    // お金タブ（所持金・賄賂の記録・ショップの商品）
    // ------------------------------------------
    private void DrawMoneyTab(ServiceLocator services)
    {
        var economy = services.economyManager;
        if (economy != null)
        {
            Header("所持金");
            Label($"{economy.currentMoney} 円");
            GUILayout.BeginHorizontal();
            foreach (int step in MoneySteps)
            {
                if (GUILayout.Button(step > 0 ? $"+{step}" : step.ToString()))
                {
                    economy.currentMoney = Mathf.Max(0, economy.currentMoney + step);
                    Debug.Log($"【デバッグ】所持金を {economy.currentMoney} 円にしました。");
                }
            }
            if (GUILayout.Button("0 円"))
            {
                economy.currentMoney = 0;
                Debug.Log("【デバッグ】所持金を 0 円にしました。");
            }
            GUILayout.EndHorizontal();
            Label("<size=11>※リザルト画面の所持金の表示は、ショップを開け閉めすると書き直されます。</size>");

            Header("賄賂の記録（監査の判定に使う）");
            Label($"受け取り {economy.TotalBribeCount} 回（うち記録に残った {economy.TracedBribeCount} 回）");
            if (DrawButton("賄賂の記録を消す", economy.TotalBribeCount > 0))
            {
                economy.DebugClearBribeRecords();
            }
        }

        var shop = services.shopManager;
        var shopData = services.masterDataManager != null ? services.masterDataManager.shopData : null;
        Header("ショップの商品（無料で 1 つ入手。販売期間・上限は無視）");
        if (shop == null || shopData == null)
        {
            Label("ShopManager または ShopData がありません。");
            return;
        }
        foreach (ShopItemDetail item in shopData.items)
        {
            GUILayout.BeginHorizontal();
            Label($"{item.itemName}　<color=grey>{item.itemId}</color>　× {shop.GetPurchaseCount(item.itemId)}");
            if (GUILayout.Button("+1", GUILayout.Width(SmallButtonWidth)))
            {
                shop.DebugGrantItem(item);
            }
            GUILayout.EndHorizontal();
        }
    }

    // ------------------------------------------
    // フラグタブ（システムフラグの切り替え）
    // ------------------------------------------
    private void DrawFlagTab(ServiceLocator services)
    {
        var flagManager = services.systemFlagManager;
        var flagData = services.masterDataManager != null ? services.masterDataManager.systemFlagData : null;
        if (flagManager == null || flagData == null)
        {
            Label("SystemFlagManager または SystemFlagData がありません。");
            return;
        }

        Header("システムフラグ（チェックで立てる・外すと下ろす）");
        if (flagData.flags.Count == 0)
        {
            Label("登録されたフラグがありません。");
        }
        foreach (SystemFlagDetail flag in flagData.flags)
        {
            if (string.IsNullOrEmpty(flag.flagId))
            {
                continue;
            }
            bool hasFlag = flagManager.HasFlag(flag.flagId);
            string note = string.IsNullOrEmpty(flag.note) ? "" : $"　<color=grey>{flag.note}</color>";
            bool isOn = GUILayout.Toggle(hasFlag, $"{flag.flagId}{note}", toggleStyle);
            if (isOn == hasFlag)
            {
                continue;
            }
            if (isOn)
            {
                flagManager.SetFlag(flag.flagId);
            }
            else
            {
                flagManager.ClearFlag(flag.flagId);
            }
        }
    }

    // ------------------------------------------
    // その他タブ（セーブデータ・タイトルへ戻る）
    // ------------------------------------------
    private void DrawOtherTab(ServiceLocator services)
    {
        var saveManager = services.saveManager;
        if (saveManager != null)
        {
            Header("セーブデータ");
            Label($"<size=11>{SaveManager.SaveFolderPath}</size>");
            if (GUILayout.Button("フォルダを開く"))
            {
                Application.OpenURL("file:///" + SaveManager.SaveFolderPath);
            }

            RefreshSlotsIfNeeded(saveManager);
            for (int slot = 0; slot < SaveManager.SlotCount; slot++)
            {
                SaveData data = cachedSlots[slot];
                string slotName = slot == SaveManager.AutoSaveSlot ? $"スロット {slot}（オート）" : $"スロット {slot}";
                string summary = data == null ? "<color=grey>なし</color>" : $"Day {data.currentDay} / {data.money} 円 / {data.savedAt}";

                GUILayout.BeginHorizontal();
                Label($"{slotName}：{summary}");
                if (DrawButton("ロード", data != null, GUILayout.Width(SmallButtonWidth)))
                {
                    saveManager.Load(slot);
                }
                string deleteLabel = pendingDeleteSlot == slot ? "本当に?" : "消す";
                if (DrawButton(deleteLabel, data != null, GUILayout.Width(SmallButtonWidth)))
                {
                    if (pendingDeleteSlot == slot)
                    {
                        saveManager.DeleteSlot(slot);
                        pendingDeleteSlot = -1;
                        lastSlotReadTime = float.NegativeInfinity;
                    }
                    else
                    {
                        pendingDeleteSlot = slot;
                    }
                }
                GUILayout.EndHorizontal();
            }
        }

        DrawEndingRecordSection(services);
        DrawScenarioRecordSection(services);

        Header("その他");
        if (GUILayout.Button("タイトルへ戻る"))
        {
            services.gameManager.ReturnToTitle();
        }
    }

    // 見たエンディングの記録（端末全体で持つ記録。セーブスロットとは別）を 1 件ずつ切り替える
    private void DrawEndingRecordSection(ServiceLocator services)
    {
        var scheduleData = services.masterDataManager != null ? services.masterDataManager.scenarioScheduleData : null;
        if (scheduleData == null)
        {
            return;
        }

        Header("見たエンディングの記録（チェックで見たことにする）");
        List<EndingListItem> endings = scheduleData.GetAllEndings();
        if (endings.Count == 0)
        {
            Label("エンディングが設定されていません。");
            return;
        }

        bool hasChanged = false;
        foreach (EndingListItem ending in endings)
        {
            bool isSeen = EndingRecord.HasSeen(ending.endingId);
            string name = string.IsNullOrEmpty(ending.displayName) ? "（名前なし）" : ending.displayName;
            bool isOn = GUILayout.Toggle(isSeen, $"{name}　<color=grey>{ending.endingId}</color>", toggleStyle);
            if (isOn == isSeen)
            {
                continue;
            }
            if (isOn)
            {
                EndingRecord.MarkSeen(ending.endingId);
            }
            else
            {
                EndingRecord.Unmark(ending.endingId);
            }
            hasChanged = true;
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("すべて見たことにする"))
        {
            foreach (EndingListItem ending in endings)
            {
                EndingRecord.MarkSeen(ending.endingId);
            }
            hasChanged = true;
        }
        if (GUILayout.Button("記録をすべて消す"))
        {
            EndingRecord.ResetAll();
            hasChanged = true;
        }
        GUILayout.EndHorizontal();

        if (hasChanged)
        {
            RefreshTitleScreen(services);
        }
    }

    // 見たイベントの記録（タイトル画面を変えるシナリオを最後まで見たか。端末全体で持つ）を 1 件ずつ切り替える
    // ※記録はどのシナリオでも残るが、使われるのは ScenarioScheduleData.scenarioTitleArts に載せたものだけなので、それを並べる
    private void DrawScenarioRecordSection(ServiceLocator services)
    {
        var scheduleData = services.masterDataManager != null ? services.masterDataManager.scenarioScheduleData : null;
        if (scheduleData == null)
        {
            return;
        }

        Header("見たイベントの記録（タイトル画面を変えるシナリオ）");
        bool hasChanged = false;
        bool hasEntry = false;
        foreach (ScenarioTitleArtEntry entry in scheduleData.scenarioTitleArts)
        {
            if (entry.scenario == null)
            {
                continue;
            }
            hasEntry = true;
            bool isSeen = ScenarioRecord.HasSeen(entry.scenario);
            string artNote = entry.titleArt != null && entry.titleArt.backgroundSprite != null ? $"優先度 {entry.titleArt.priority}" : "背景なし";
            bool isOn = GUILayout.Toggle(isSeen, $"{entry.scenario.name}　<color=grey>{artNote}</color>", toggleStyle);
            if (isOn == isSeen)
            {
                continue;
            }
            if (isOn)
            {
                ScenarioRecord.MarkSeen(entry.scenario);
                Debug.Log($"【デバッグ】シナリオ「{entry.scenario.name}」を見たことにしました。");
            }
            else
            {
                ScenarioRecord.Unmark(entry.scenario);
            }
            hasChanged = true;
        }
        if (!hasEntry)
        {
            Label("タイトル画面を変えるシナリオが設定されていません。");
        }

        GUILayout.BeginHorizontal();
        if (DrawButton("すべて見たことにする", hasEntry))
        {
            foreach (ScenarioTitleArtEntry entry in scheduleData.scenarioTitleArts)
            {
                ScenarioRecord.MarkSeen(entry.scenario);
            }
            Debug.Log("【デバッグ】タイトル画面を変えるシナリオを、すべて見たことにしました。");
            hasChanged = true;
        }
        // 一覧に載っていないシナリオの記録も含めて消す
        if (GUILayout.Button("記録をすべて消す"))
        {
            ScenarioRecord.ResetAll();
            hasChanged = true;
        }
        GUILayout.EndHorizontal();

        if (hasChanged)
        {
            RefreshTitleScreen(services);
        }
    }

    // タイトル画面の背景とエンディング一覧ボタンは表示した時に決まるので、出ているなら出し直して反映する
    private static void RefreshTitleScreen(ServiceLocator services)
    {
        var titleScreen = services.gameManager != null ? services.gameManager.titleScreen : null;
        if (titleScreen != null && titleScreen.panel != null && titleScreen.panel.activeSelf)
        {
            titleScreen.Show();
        }
    }

    // ------------------------------------------
    // 自動タブ（自動プレイの設定・開始・停止）
    // ------------------------------------------
    private void DrawAutoPlayTab(ServiceLocator services)
    {
        Header("自動プレイ");
        Label("<size=11>シナリオ（設定で飛ばさないこともできる）とチュートリアルを飛ばし、業務を始め、電話に出て、客を正解率に応じて処理し、リザルトから次の日へ進みます。内線は使わず、尋問は賄賂の設定がある時だけ行い、ショップは目標のイベントに要る商品だけ買います。</size>");
        Label($"状態：{(autoPlayer.IsRunning ? "<color=lime>実行中</color>" : autoPlayer.StatusText)}");
        Label($"成績：正解 {autoPlayer.CorrectCount} / 間違い {autoPlayer.WrongCount}　終えた日 {autoPlayer.FinishedDayCount}　賄賂 受け取り {autoPlayer.AcceptedBribeCount} / 断り {autoPlayer.DeclinedBribeCount}");
        if (autoPlayer.IsRunning)
        {
            if (GUILayout.Button("停止する"))
            {
                autoPlayer.StopAutoPlay();
            }
        }
        else if (GUILayout.Button("開始する"))
        {
            autoPlayer.StartAutoPlay();
        }

        Header("設定");
        Label($"正解率：{autoPlayer.accuracy:P0}");
        autoPlayer.accuracy = Mathf.Round(GUILayout.HorizontalSlider(autoPlayer.accuracy, 0f, 1f) * 20f) / 20f; // 5% 刻み
        Label($"書類が出てから処理するまで：{autoPlayer.judgeDelaySeconds:0.0} 秒");
        autoPlayer.judgeDelaySeconds = Mathf.Round(GUILayout.HorizontalSlider(autoPlayer.judgeDelaySeconds, 0f, 10f) * 2f) / 2f; // 0.5 秒刻み
        autoPlayer.isSkippingScenarios = GUILayout.Toggle(autoPlayer.isSkippingScenarios, "ストーリー（朝・夜のシナリオ）を飛ばす（外すと読みながら進める）", toggleStyle);
        if (!autoPlayer.isSkippingScenarios)
        {
            string delayLabel = autoPlayer.scenarioLineDelaySeconds > 0f ? $"{autoPlayer.scenarioLineDelaySeconds:0.0} 秒で次のセリフへ" : "自動では進めない（クリックで進める）";
            Label($"　セリフを表示し終えてから：{delayLabel}");
            autoPlayer.scenarioLineDelaySeconds = Mathf.Round(GUILayout.HorizontalSlider(autoPlayer.scenarioLineDelaySeconds, 0f, 5f) * 2f) / 2f; // 0.5 秒刻み
        }
        Label("賄賂を差し出す尋問がある客：");
        autoPlayer.bribeChoice = (DebugAutoPlayer.BribeChoice)GUILayout.Toolbar((int)autoPlayer.bribeChoice, BribeChoiceLabels);
        autoPlayer.isCallingVisitorsImmediately = GUILayout.Toggle(autoPlayer.isCallingVisitorsImmediately, "窓口が空いたら次の客をすぐ呼ぶ（時計を進める）", toggleStyle);

        int maxStopDay = Mathf.Min(GetMaxJumpDay(services), MaxStopDay);
        GUILayout.BeginHorizontal();
        Label(autoPlayer.stopDay > 0 ? $"Day {autoPlayer.stopDay} のリザルトで止める" : "止める日：なし（エンディングまで）");
        if (GUILayout.Button("-1", GUILayout.Width(SmallButtonWidth)))
        {
            autoPlayer.stopDay--;
        }
        if (GUILayout.Button("+1", GUILayout.Width(SmallButtonWidth)))
        {
            autoPlayer.stopDay = autoPlayer.stopDay == 0 ? services.gameManager.currentDay : autoPlayer.stopDay + 1;
        }
        if (GUILayout.Button("なし", GUILayout.Width(SmallButtonWidth)))
        {
            autoPlayer.stopDay = 0;
        }
        autoPlayer.stopDay = Mathf.Clamp(autoPlayer.stopDay, 0, maxStopDay);
        GUILayout.EndHorizontal();

        DrawTimeScaleButtons();
        DrawAutoPlayEventSection(services);
        DrawAutoPlayLotterySection(services);
    }

    // 自動プレイで買っておくライブ抽選の抽選券の枚数（抽選日ごとに並べる）
    private void DrawAutoPlayLotterySection(ServiceLocator services)
    {
        var scheduleData = services.masterDataManager != null ? services.masterDataManager.scenarioScheduleData : null;
        if (scheduleData == null)
        {
            return;
        }

        Header("ライブ抽選の抽選券（持っておく枚数）");
        Label("<size=11>抽選日より前のリザルトで、設定した枚数になるまで買います（買った枚数はこれまでの合計で数えます）。同じ抽選券を使う日は枚数も共通です。</size>");

        var shop = services.shopManager;
        int today = services.gameManager.currentDay;
        bool hasLottery = false;
        foreach (DailyScenario daily in scheduleData.dailyScenarios)
        {
            if (!daily.HasLottery)
            {
                continue;
            }
            hasLottery = true;

            string itemId = daily.lotteryItemId;
            int ownedCount = shop != null ? shop.GetPurchaseCount(itemId) : 0;
            int targetCount = autoPlayer.GetLotteryTicketCount(itemId);
            string dayLabel = daily.day <= today ? $"<color=grey>Day {daily.day}（済）</color>" : $"Day {daily.day}";

            GUILayout.BeginHorizontal();
            Label($"{dayLabel}　{itemId}　当選率 {daily.lotteryWinRate:P0}　持っている {ownedCount} 枚　→ <b>{targetCount}</b> 枚");
            if (GUILayout.Button("-1", GUILayout.Width(SmallButtonWidth)))
            {
                autoPlayer.SetLotteryTicketCount(itemId, targetCount - 1);
            }
            if (GUILayout.Button("+1", GUILayout.Width(SmallButtonWidth)))
            {
                autoPlayer.SetLotteryTicketCount(itemId, targetCount + 1);
            }
            GUILayout.EndHorizontal();
        }
        if (!hasLottery)
        {
            Label("ライブ抽選のある日が設定されていません。");
        }
    }

    // 自動プレイで達成を目指すイベントの選択と、各イベントの今の状態
    private void DrawAutoPlayEventSection(ServiceLocator services)
    {
        var eventManager = services.gameEventManager;
        if (eventManager == null)
        {
            return;
        }

        Header("達成を目指すイベント（チェックしたもの）");
        Label("<size=11>発生条件の商品は発生日より前に、ミッションの商品は発生してから期限日までのリザルトで買います。イベントの客は正解率に関係なく正しく処理します。フラグが条件のイベントは、前提のイベントもチェックしてください。</size>");
        autoPlayer.isGrantingWhenShort = GUILayout.Toggle(autoPlayer.isGrantingWhenShort, "買えない時（お金不足・販売期間外など）は無料でもらう／所持金を足す（抽選券にも効く）", toggleStyle);

        if (eventManager.Events.Count == 0)
        {
            Label("イベントが登録されていません。");
            return;
        }
        foreach (GameEventDetail detail in eventManager.Events)
        {
            if (string.IsNullOrEmpty(detail.eventId))
            {
                continue;
            }
            bool isTarget = autoPlayer.IsTargetEvent(detail.eventId);
            bool isOn = GUILayout.Toggle(isTarget, $"{detail.eventId}　{GetEventStateLabel(eventManager, detail)}", toggleStyle);
            if (isOn != isTarget)
            {
                autoPlayer.SetTargetEvent(detail.eventId, isOn);
            }
            Label($"<size=11><color=grey>　Day {detail.eventDay}〜{detail.deadlineDay}　条件：{GetEventTriggerLabel(detail)}　ミッション：{GetEventMissionLabel(detail)}</color></size>");
        }
    }

    private static string GetEventStateLabel(GameEventManager eventManager, GameEventDetail detail)
    {
        if (eventManager.IsEventSucceeded(detail.eventId))
        {
            return "<color=lime>達成</color>";
        }
        if (eventManager.IsEventResolved(detail.eventId))
        {
            return "<color=red>失敗</color>";
        }
        if (eventManager.IsEventStarted(detail.eventId))
        {
            return "<color=yellow>進行中</color>";
        }
        return "<color=grey>未発生</color>";
    }

    private static string GetEventTriggerLabel(GameEventDetail detail)
    {
        switch (detail.triggerType)
        {
            case GameEventTriggerType.ItemPurchased:
                return $"「{detail.triggerItemId}」を購入";
            case GameEventTriggerType.FlagOn:
                return $"フラグ「{detail.triggerFlagId}」";
            default:
                return "なし";
        }
    }

    private static string GetEventMissionLabel(GameEventDetail detail)
    {
        switch (detail.missionType)
        {
            case GameEventMissionType.PurchaseItemCount:
                return $"「{detail.missionTargetId}」を {detail.missionRequiredValue} 個";
            case GameEventMissionType.HoldMoney:
                return $"所持金 {detail.missionRequiredValue} 円";
            case GameEventMissionType.PurchaseAllItems:
                return $"{string.Join("・", detail.missionTargetIdList)} をすべて";
            case GameEventMissionType.PassVisitor:
                return $"{detail.visitorName} を通す";
            default:
                return "なし";
        }
    }

    // セーブスロットを一定間隔で読み直す（OnGUI は 1 フレームに何度も呼ばれるので、毎回ファイルを読まない）
    private void RefreshSlotsIfNeeded(SaveManager saveManager)
    {
        if (Time.unscaledTime - lastSlotReadTime < SlotRefreshInterval)
        {
            return;
        }
        lastSlotReadTime = Time.unscaledTime;
        for (int slot = 0; slot < SaveManager.SlotCount; slot++)
        {
            cachedSlots[slot] = saveManager.ReadSlot(slot);
        }
    }

    // ==========================================
    // 描画の部品
    // ==========================================
    private void Label(string text)
    {
        GUILayout.Label(text, labelStyle);
    }

    private void Header(string text)
    {
        GUILayout.Space(6f);
        GUILayout.Label(text, headerStyle);
    }

    // 押せない時は灰色にするボタン
    private static bool DrawButton(string label, bool isEnabled, params GUILayoutOption[] options)
    {
        bool wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && isEnabled;
        bool isClicked = GUILayout.Button(label, options);
        GUI.enabled = wasEnabled;
        return isClicked;
    }

    // マニュアルにあるルールの、短い呼び名
    private static string GetRuleLabel(RuleType rule)
    {
        switch (rule)
        {
            case RuleType.BusinessCardRequired:
                return "名刺必須";
            case RuleType.Badge:
                return "入館証必須";
            case RuleType.AppointmentRequired:
                return "予約必須";
            case RuleType.VIPReception:
                return "VIP の本人確認";
            case RuleType.WorkOrderRequired:
                return "業者は作業依頼書必須";
            case RuleType.LateArrivalLimit:
                return "遅刻の許容時間を超えたら通さない";
            case RuleType.CompanyBan:
                return "取引停止中の会社は通さない";
            default:
                return rule.ToString();
        }
    }
}
