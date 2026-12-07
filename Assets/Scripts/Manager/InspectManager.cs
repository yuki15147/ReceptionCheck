using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Collections;
using UnityEngine.InputSystem;

public class InspectManager : MonoBehaviour
{
    private List<InspectableItem> selectedItems = new List<InspectableItem>();

    // 2つの項目を照合した結果
    private enum CompareResult
    {
        Unrelated,     // 関係のない組み合わせ（グレーの線）
        Match,         // 問題なし（緑の線）
        Contradiction  // 矛盾あり（赤の線、尋問ボタンを出す）
    }

    // 判定用のデリゲート（関数を変数として扱う）
    private delegate CompareResult CompareAction(InspectableItem item1, InspectableItem item2, out InspectCategory discrepancy);
    // 照合パターンを登録する辞書
    private Dictionary<(InspectCategory, InspectCategory), CompareAction> compareStrategies;
     
    [Header("設定")]
    [Tooltip("同時に選択・比較できる最大数")]
    public int maxSelectionCount = 2;
     
    [Header("演出用設定")]
    [Tooltip("LinePrefab")]
    public GameObject linePrefab; 
    public Transform lineContainer; 
    [Tooltip("線が繋がってから結果が出るまでの時間（秒）")]
    public float resultDelay = 0.8f; 
    [Tooltip("ハイライトが消えるまでの時間（秒）")]
    public float removeHighlightDelay = 1.5f;
     
    [Header("照合モードの視覚効果")]
    [Tooltip("照合モード中に表示する半透明パネル")]
    public GameObject inspectOverlay; 
    [Tooltip("照合モード中の専用カーソル画像")]
    public Texture2D inspectCursor;

    private GameObject currentLine; // 現在引かれている線
    private bool isComparing = false;
     
    public bool isInspectMode { get; private set; } = false;
     
    void Awake()
    {
        // 辞書の初期化とルールの登録
        compareStrategies = new Dictionary<(InspectCategory, InspectCategory), CompareAction>();
         
        // 【重要】登録する時は、必ずカテゴリーの Enum の順番が「小さい方, 大きい方」になるように登録します
        RegisterStrategy(InspectCategory.Name, InspectCategory.AppointmentBook, CheckNameAndAppointment);
        // ※遅刻は時計（今の時刻）ではなく受付票（ロビーに着いた時刻）で見る。時計とアポ時間は照合しない
        RegisterStrategy(InspectCategory.AppointmentTime, InspectCategory.ArrivalTime, CheckAppointmentTime);
        RegisterStrategy(InspectCategory.Rule, InspectCategory.Desk, CheckRuleMatch);
        RegisterStrategy(InspectCategory.Rule, InspectCategory.AppointmentBook, CheckRuleMatch);
        RegisterStrategy(InspectCategory.Name, InspectCategory.Memo, CheckNameAndMemo);
        RegisterStrategy(InspectCategory.Company, InspectCategory.Rule, CheckCompanyAndRule);
        RegisterStrategy(InspectCategory.CurrentDate, InspectCategory.WorkDate, CheckDate);
        RegisterStrategy(InspectCategory.CurrentDate, InspectCategory.ExpiryDate, CheckDate);
        
        // 半透明パネルをoffする
        inspectOverlay.SetActive(isInspectMode);
    }
     
    void Update()
    {
        // 右クリックでいつでも照合モードをキャンセルできるようにする
        if (isInspectMode && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            SetInspectMode(false);
            ForceCancel();
        }
         
        // 破壊されて null になった書類があるかチェック
        bool hasDestroyedItem = false;
        for (int i = 0; i < selectedItems.Count; i++)
        {
            if (selectedItems[i] == null)
            {
                hasDestroyedItem = true;
                break;
            }
        }

        // 書類が破壊されていたら、即座に照合を強制キャンセルして線を消す
        if (hasDestroyedItem)
        {
            ForceCancel();
        }
    }
     
    private void RegisterStrategy(InspectCategory cat1, InspectCategory cat2, CompareAction action)
    {
        var key = (cat1 < cat2) ? (cat1, cat2) : (cat2, cat1);
        compareStrategies[key] = action;
    }
     
    // ボタンから呼ばれる「モード切り替え」処理
    public void ToggleInspectMode()
    {
        SetInspectMode(!isInspectMode);
    }
     
    private void SetInspectMode(bool isOn)
    {
        isInspectMode = isOn;

        // 赤いフィルターの ON/OFF
        if (inspectOverlay != null)
        {
            inspectOverlay.SetActive(isInspectMode);
        }

        // マウスカーソルの変更
        if (isInspectMode && inspectCursor != null)
        {
            // カーソルの中心を基準にする
            Vector2 hotspot = new Vector2(inspectCursor.width / 2f, inspectCursor.height / 2f);
            Cursor.SetCursor(inspectCursor, hotspot, CursorMode.Auto);
        }
        else
        {
            // 元のカーソルに戻す
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }

        // モードをOFFにした時は、選択状態をリセットする
        if (!isInspectMode)
        {
            ForceCancel();
        }
    }
     
    // 項目がクリックされた時に呼ばれる
    public void OnItemClicked(InspectableItem clickedItem)
    {
        if (isComparing)
        {
            return;
        }
         
        // すでに選ばれているアイテムをクリックした場合は「選択解除」
        if (selectedItems.Contains(clickedItem))
        {
            clickedItem.SetHighlight(false);
            selectedItems.Remove(clickedItem);
            return;
        }

        // リストの空きがあれば追加してハイライト
        if (selectedItems.Count < maxSelectionCount)
        {
            selectedItems.Add(clickedItem);
            clickedItem.SetHighlight(true);
        }
         
        // 最大数に達したら比較処理を実行
        if (selectedItems.Count == maxSelectionCount)
        {
            // 比較を一瞬で行わず、コルーチン（演出）を開始する
            StartCoroutine(CompareItemsRoutine());
        }
    }

    // 演出を制御するコルーチン
    private IEnumerator CompareItemsRoutine()
    {
        isComparing = true;
         
        InspectableItem itemA = selectedItems[0];
        InspectableItem itemB = selectedItems[1];

        // 2つのアイテム間に線を引く
        DrawLine(itemA, itemB);
        SoundManager.Play(SeType.InspectLine);

        yield return new WaitForSeconds(resultDelay);
         
        CompareResult result = CompareResult.Unrelated;
        InspectCategory discrepancyCategory = InspectCategory.None;

        var cat1 = itemA.category;
        var cat2 = itemB.category;

        // ==========================================
        // 判定①：同一カテゴリーの比較（基本ルール）
        // ==========================================
        if (cat1 == cat2 && IsSameCategoryComparable(cat1))
        {
            discrepancyCategory = cat1;

            // 値が異なっていれば矛盾（例：ヤマダ vs スズキ）
            result = (itemA.value != itemB.value) ? CompareResult.Contradiction : CompareResult.Match;
        }
        // ==========================================
        // 判定②：異なるカテゴリーの比較（辞書を使った特別ルール）
        // ==========================================
        else
        {
            // 順番（A→Bか、B→Aか）を気にしなくていいように、カテゴリーの定義順でソートする
            InspectableItem orderedA = (cat1 < cat2) ? itemA : itemB;
            InspectableItem orderedB = (cat1 < cat2) ? itemB : itemA;
            var key = (orderedA.category, orderedB.category);

            // 辞書に登録されている組み合わせなら、専用メソッドで判定する
            if (compareStrategies.TryGetValue(key, out CompareAction action))
            {
                result = action(orderedA, orderedB, out discrepancyCategory);
            }
        }

        // 内線で問題なしと確認できた項目は、もう矛盾として見せない
        var judgeManager = ServiceLocator.Instance.judgeManager;
        if (result == CompareResult.Contradiction && judgeManager != null && judgeManager.IsClearedByExtension(discrepancyCategory))
        {
            result = CompareResult.Match;
        }

        Graphic lineGraphic = currentLine.GetComponent<Graphic>();

        switch (result)
        {
            case CompareResult.Contradiction:
                Debug.Log("【矛盾発見！】");
                lineGraphic.color = Color.red;

                // 矛盾を発見したら、尋問ボタンを出す
                if (ServiceLocator.Instance.dialogueManager != null)
                {
                    // 内線で確認できるのは書類どうし・日付の矛盾だけ（ルールの表と照らした矛盾は、ルール違反なので確認しても変わらない）
                    bool canUseExtension = JudgeManager.IsExtensionCheckable(discrepancyCategory)
                        && cat1 != InspectCategory.Rule && cat2 != InspectCategory.Rule;
                    ServiceLocator.Instance.dialogueManager.ShowInterrogateButton(discrepancyCategory, canUseExtension);
                }
                SoundManager.Play(SeType.Contradiction);
                break;

            case CompareResult.Match:
                Debug.Log("【問題なし】");
                lineGraphic.color = Color.green;
                SoundManager.Play(SeType.Match);
                break;

            default:
                Debug.Log("関係のない情報です");
                lineGraphic.color = new Color(0.5f, 0.5f, 0.5f, 0.5f); // 半透明のグレーで無効を示す
                break;
        }

        yield return new WaitForSeconds(removeHighlightDelay);

        // 選択と線をリセット
        ClearSelection();
         
        isComparing = false;
    }
     
    private void ClearSelection()
    {
        foreach (var item in selectedItems)
        {
            item.SetHighlight(false);
        }
        selectedItems.Clear();
         
        if (currentLine != null)
        {
            Destroy(currentLine);
            currentLine = null;
        }
    }
     
    // 2点間にUIの線を引く数学的処理
    private void DrawLine(InspectableItem itemA, InspectableItem itemB)
    {
        if (currentLine != null)
        {
            Destroy(currentLine);
        }

        // 線プレハブを生成
        currentLine = Instantiate(linePrefab, lineContainer);

        // 生成した線にアタッチされている専用の追従スクリプトを取得
        DocumentComparisonLine compLine = currentLine.GetComponent<DocumentComparisonLine>();

        if (compLine != null)
        {
            // 2つのUIの RectTransform を渡して、あとは線自身に毎フレーム追従させる
            compLine.Connect(itemA.GetComponent<RectTransform>(), itemB.GetComponent<RectTransform>());
        }
        else
        {
            Debug.LogWarning("LinePrefab に DocumentComparisonLine スクリプトがアタッチされていません！");
        }
    }
     
    // 強制キャンセルの処理
    private void ForceCancel()
    {
        StopAllCoroutines(); // 進行中の時間を強制ストップ
        
        foreach (var item in selectedItems)
        {
            // まだ残っている方の書類があれば、ハイライトを消す
            if (item != null)
            {
                item.SetHighlight(false);
            }
        }
        selectedItems.Clear();
        
        // 残っている線を即座に破壊する
        if (currentLine != null)
        {
            Destroy(currentLine);
            currentLine = null;
        }
        
        isComparing = false; // ロック解除
         
        // 照合をキャンセルしたら尋問ボタンも隠す
        if (ServiceLocator.Instance.dialogueManager != null)
        {
            ServiceLocator.Instance.dialogueManager.HideInterrogateButton();
        }
    }
     
    // ==========================================
    // 個別の判定メソッド群
    // ==========================================

    // 同じカテゴリーどうしで値を比べてよいか（客の書類の項目だけ）
    // ※アポイント帳の別の行・マニュアルの別のルール・別のメモどうしは値が違って当然なので、矛盾にしない
    private static bool IsSameCategoryComparable(InspectCategory category)
    {
        switch (category)
        {
            case InspectCategory.Name:
            case InspectCategory.Company:
            case InspectCategory.PhoneNumber:
            case InspectCategory.Photo:
            case InspectCategory.Department:
            case InspectCategory.EmployeeNumber:
            case InspectCategory.WorkDate:
            case InspectCategory.ExpiryDate:
                return true;
            default:
                return false;
        }
    }

    // ※矛盾の有無を bool で返すだけのパターン用
    private static CompareResult ToResult(bool isContradiction)
    {
        return isContradiction ? CompareResult.Contradiction : CompareResult.Match;
    }

    // パターン1：名前 vs アポイント帳
    private CompareResult CheckNameAndAppointment(InspectableItem itemA, InspectableItem itemB, out InspectCategory discrepancy)
    {
        discrepancy = InspectCategory.AppointmentBook;

        // （引数は必ず RegisterStrategy で登録した順 [Name, AppointmentBook] で入ってきます）
        string nameValue = itemA.value;
        string bookValue = itemB.value;

        // アポイント帳（カンマ区切りの名前）に同じ名前がなければ矛盾
        // ※部分一致で見ると、名前の一部が他の人の名前に含まれているだけで載っていることになってしまう
        bool isListed = !string.IsNullOrEmpty(nameValue) && System.Array.IndexOf(bookValue.Split(','), nameValue) >= 0;
        return ToResult(!isListed);
    }

    // パターン2：ルールマッチしているか
    private CompareResult CheckRuleMatch(InspectableItem itemA, InspectableItem itemB, out InspectCategory discrepancy)
    {
        discrepancy = InspectCategory.Rule;

        // どちらがルールのアイテムかを判別
        InspectableItem ruleItem = (itemA.category == InspectCategory.Rule) ? itemA : itemB;

        // RuleItem の 文字列を RuleTypeに変換する
        if (System.Enum.TryParse(ruleItem.value, out RuleType parsedRule))
        {
            VisitorInfo currentVisitor = ServiceLocator.Instance.visitorManager.CurrentVisitor;

            // ルールを満たしていなければ矛盾
            bool isSatisfied = RuleEvaluator.IsRuleSatisfied(parsedRule, currentVisitor, RuleEvaluator.CheckMode.InspectDesk);
            return ToResult(!isSatisfied);
        }

        return CompareResult.Match;
    }

    // パターン3：現在時刻 vs アポイント時間
    // （引数は必ず RegisterStrategy で登録した順 [AppointmentTime, ArrivalTime] で入ってきます）
    private CompareResult CheckAppointmentTime(InspectableItem itemA, InspectableItem itemB, out InspectCategory discrepancy)
    {
        discrepancy = InspectCategory.AppointmentTime;

        DailySchedule currentSchedule = ServiceLocator.Instance.visitorManager.CurrentSchedule;
        if (currentSchedule == null)
        {
            return CompareResult.Unrelated;
        }

        int appointmentMins = TimeUtil.ParseMinutes(itemA.value);

        // 選んだ行が今の客のアポイント時間でなければ、別の人の行なので関係なし
        // （アポイント時間は1人1枠で重ならないので、時間が一致すれば今の客の行）
        if (appointmentMins != currentSchedule.appointmentTimeMins)
        {
            return CompareResult.Unrelated;
        }

        // 遅刻の許容時間のルールが有効な日だけ、許容時間を超えた遅れを矛盾にする（最終判定と同じ RuleEvaluator で見る）
        bool isSatisfied = RuleEvaluator.IsRuleSatisfied(RuleType.LateArrivalLimit, currentSchedule.visitor, RuleEvaluator.CheckMode.InspectDesk);
        return ToResult(!isSatisfied);
    }

    // パターン4：客の名前 と メモ を照合する処理
    private CompareResult CheckNameAndMemo(InspectableItem itemA, InspectableItem itemB, out InspectCategory discrepancy)
    {
        discrepancy = InspectCategory.Memo;

        InspectableItem nameItem = (itemA.category == InspectCategory.Name) ? itemA : itemB;
        InspectableItem memoItem = (itemA.category == InspectCategory.Memo) ? itemA : itemB;

        MemoUI memo = memoItem.GetComponent<MemoUI>();
        if (memo != null && memo.memoDetail != null)
        {
            // 客の名前がキャンセルメモの対象者なら矛盾
            if (nameItem.value == memo.memoDetail.targetVisitorName &&
                memo.memoDetail.effectType == MemoEffectType.CancelAppointment)
            {
                Debug.Log($"【矛盾】{nameItem.value} の予約はキャンセルされています！");
                return CompareResult.Contradiction;
            }

            // 客の名前が手配メモの対象者なら矛盾（尋問できるようにして、警備員を呼べるようにする）
            // ※連行の判定と同じ RuleEvaluator で見るので、連行基準が無効な日や、メモの有効日以外は矛盾にしない
            if (nameItem.value == memo.memoDetail.targetVisitorName &&
                memo.memoDetail.effectType == MemoEffectType.Wanted &&
                ServiceLocator.Instance.visitorManager.IsVisitorPresent &&
                RuleEvaluator.IsDetainTarget(DetainCriterion.WantedPerson, ServiceLocator.Instance.visitorManager.CurrentVisitor))
            {
                Debug.Log($"【矛盾】{nameItem.value} は手配中の人物です！");
                return CompareResult.Contradiction;
            }
        }

        return CompareResult.Match;
    }

    // パターン5：今日の日付 vs 書類の日付（作業日・有効期限）
    private CompareResult CheckDate(InspectableItem itemA, InspectableItem itemB, out InspectCategory discrepancy)
    {
        // （引数は必ず RegisterStrategy で登録した順 [CurrentDate, 書類の日付] で入ってきます）
        discrepancy = itemB.category;

        if (!int.TryParse(itemA.value, out int today))
        {
            return CompareResult.Unrelated;
        }

        return ToResult(JudgeManager.IsDateInvalid(itemB.category, itemB.value, today));
    }

    // パターン6：書類の会社名 vs マニュアルのルール（取引停止のルールの時だけ判定する）
    // （引数は必ず RegisterStrategy で登録した順 [Company, Rule] で入ってきます）
    private CompareResult CheckCompanyAndRule(InspectableItem itemA, InspectableItem itemB, out InspectCategory discrepancy)
    {
        discrepancy = InspectCategory.Company;

        if (itemB.value != RuleType.CompanyBan.ToString())
        {
            return CompareResult.Unrelated;
        }

        // ※ルールの行と照合するので、マニュアルに載っている（＝今日有効な）取引停止のリストで見る
        var ruleManager = ServiceLocator.Instance.ruleManager;
        return ToResult(ruleManager != null && ruleManager.IsCompanyBanned(itemA.value));
    }
}