using UnityEngine;
using System.Collections.Generic;

//--------------------------------------------------------------------
// 書類の判定をするマネージャー
//--------------------------------------------------------------------
public class JudgeManager : MonoBehaviour
{
    // 今の客について、内線で確認した矛盾のカテゴリーと、その結果（true = 問題なしと分かった）
    private readonly Dictionary<InspectCategory, bool> extensionResults = new Dictionary<InspectCategory, bool>();

    // 今の客に「入館証を渡し忘れた」罰金をもう付けたか
    // ※渡し忘れた後は客が窓口に残るので、入館証を出して引っ込め直すたびに罰金が重ならないようにする
    private bool hasPenalizedMissingBadge = false;

    // 新しい客が窓口に来た時に呼ぶ
    public void ResetForNewVisitor()
    {
        ResetExtensionResults();
        hasPenalizedMissingBadge = false;
    }

    // ==========================================
    // 内線確認の結果
    // ==========================================

    public void ResetExtensionResults()
    {
        extensionResults.Clear();
    }

    public void RecordExtensionResult(InspectCategory category, bool isCleared)
    {
        extensionResults[category] = isCleared;
    }

    // 今の客のこのカテゴリーを、もう内線で確認したか
    public bool HasCheckedByExtension(InspectCategory category)
    {
        return extensionResults.ContainsKey(category);
    }

    // 今の客のこのカテゴリーの矛盾が、内線で問題なしと分かっているか
    public bool IsClearedByExtension(InspectCategory category)
    {
        return extensionResults.TryGetValue(category, out bool isCleared) && isCleared;
    }

    // 内線で確認できる（矛盾を解消できる）カテゴリーか
    // ※書類どうし・日付の矛盾だけ。予約・遅刻・取引停止などのルール違反は内線では消えない
    public static bool IsExtensionCheckable(InspectCategory category)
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

    // 今の客が提出した書類どうしの共通項目（名前・会社名など）を照合し、矛盾があれば true を返す
    // ※ルール違反は RuleManager.CheckAllRulesSatisfied で別途判定する
    public bool CheckAutoContradiction()
    {
        return FindContradictionText() != null;
    }

    // ログを出さずに今の客の書類の矛盾を調べる（デバッグパネルが毎フレーム正解を表示するために使う）
    public string PeekContradictionText()
    {
        return FindContradictionText(false);
    }

    // ログを出さずに、今の客が違反しているルールの説明を返す（違反がなければ null）
    // ※RuleManager.TryGetViolatedRule は呼ぶたびにログを出すので、同じ判定を直接たどる
    public string PeekViolationText(VisitorInfo visitor)
    {
        var ruleManager = ServiceLocator.Instance.ruleManager;
        if (ruleManager == null)
        {
            return null;
        }
        foreach (RuleType rule in ruleManager.GetActiveRules())
        {
            if (!RuleEvaluator.IsRuleSatisfied(rule, visitor, RuleEvaluator.CheckMode.FinalJudge))
            {
                return RuleEvaluator.GetViolationText(rule);
            }
        }
        return null;
    }

    // 今の客が当てはまる連行基準の説明を返す（当てはまらなければ null）
    public string PeekDetainText(VisitorInfo visitor)
    {
        var ruleManager = ServiceLocator.Instance.ruleManager;
        if (ruleManager == null || !ruleManager.TryGetDetainCriterion(visitor, out DetainCriterion criterion))
        {
            return null;
        }
        return RuleEvaluator.GetDetainText(criterion);
    }

    // ==========================================
    // デバッグ：目の前の客を、正解または間違いの対応で処理する
    // ==========================================

    // 客への対応の種類
    public enum VisitorAction
    {
        Pass,         // 入館証を渡して通す
        Reject,       // 入館証を渡さずに書類を返す
        CallSecurity, // 警備員を呼んで連行させる
    }

    // 今の客への正しい対応を返す（CheckAndEvaluateReturn / EvaluateDetain の判定と同じ考え方）
    // ※提出済みの書類だけで判定するので、尋問で出る後出し書類は考えない
    public VisitorAction GetCorrectAction(VisitorInfo visitor)
    {
        if (PeekDetainText(visitor) != null)
        {
            return VisitorAction.CallSecurity;
        }
        if (PeekContradictionText() != null || PeekViolationText(visitor) != null)
        {
            return VisitorAction.Reject;
        }
        return VisitorAction.Pass;
    }

    // 今、目の前の客をデバッグで処理できる状態か（書類を出し終え、電話や警備員の対応中でない）
    public bool CanDebugProcessCurrentVisitor()
    {
        var services = ServiceLocator.Instance;
        if (!services.visitorManager.IsVisitorPresent || !services.visitorManager.HasPresentedDocuments)
        {
            return false;
        }
        var phoneManager = services.phoneManager;
        return phoneManager == null || (phoneManager.currentState == PhoneManager.PhoneState.Idle && !phoneManager.IsCallingSecurity);
    }

    // 目の前の客を、正解（isCorrect = true）または間違いの対応で処理する（デバッグパネル・自動プレイから呼ばれる）
    // プレイヤーの操作と同じ判定を通すので、給料・ペナルティ・イベントもふだんどおりに反映される
    public bool DebugProcessCurrentVisitor(bool isCorrect)
    {
        if (!CanDebugProcessCurrentVisitor())
        {
            Debug.LogWarning("【デバッグ】今は客を処理できません（書類を出す前・電話中・警備員の対応中など）。");
            return false;
        }

        VisitorInfo visitor = ServiceLocator.Instance.visitorManager.CurrentVisitor;
        BadgeColor requiredColor = visitor.GetCorrectBadgeColor();
        VisitorAction correctAction = GetCorrectAction(visitor);

        VisitorAction action = correctAction;
        BadgeColor badgeColor = requiredColor;
        if (!isCorrect)
        {
            switch (correctAction)
            {
                case VisitorAction.Pass:
                    // 通してよい客に、違う色の入館証を渡す
                    badgeColor = GetWrongBadgeColor(requiredColor);
                    break;
                default:
                    // 追い返すべき客・連行すべき客を通してしまう
                    action = VisitorAction.Pass;
                    badgeColor = requiredColor != BadgeColor.None ? requiredColor : BadgeColor.Blue;
                    break;
            }
        }

        Debug.Log($"【デバッグ】{visitor.name} を{(isCorrect ? "正解" : "間違い")}の対応で処理します（{GetActionLabel(action, badgeColor)}）。");

        if (action == VisitorAction.CallSecurity)
        {
            ServiceLocator.Instance.phoneManager.CallSecurity();
            return true;
        }

        // 机の上の入館証を返却口に入れた時と同じ状態にしてから、返却時の判定を行う
        ServiceLocator.Instance.documentManager.lastReturnedBadgeColor = action == VisitorAction.Pass ? badgeColor : BadgeColor.None;
        CheckAndEvaluateReturn();
        return true;
    }

    // 対応の、ログやデバッグパネルに出す説明
    public static string GetActionLabel(VisitorAction action, BadgeColor badgeColor)
    {
        switch (action)
        {
            case VisitorAction.Pass:
                return $"{GetBadgeColorLabel(badgeColor)}の入館証を渡して通す";
            case VisitorAction.Reject:
                return "入館証を渡さずに追い返す";
            case VisitorAction.CallSecurity:
                return "警備員を呼ぶ";
            default:
                return action.ToString();
        }
    }

    // 正しい色とは違う入館証の色を返す
    private static BadgeColor GetWrongBadgeColor(BadgeColor correctColor)
    {
        return correctColor == BadgeColor.Blue ? BadgeColor.Red : BadgeColor.Blue;
    }

    // 今の客が提出した書類の矛盾を探し、あればプレイヤーに見せる文章（「〜のに通した」とつなげる形）を返す。なければ null
    private string FindContradictionText(bool shouldLog = true)
    {
        // 机の上の書類は返却済みのものから破棄されていくので、提出時に控えた値で照合する
        var submittedValues = ServiceLocator.Instance.documentManager.SubmittedInspectValues;

        int today = ServiceLocator.Instance.gameManager.TodayDateSerial;

        var referenceValues = new System.Collections.Generic.Dictionary<InspectCategory, string>();
        foreach (var (category, value) in submittedValues)
        {
            // 内線で問題なしと確認できた項目は、矛盾として扱わない
            if (IsClearedByExtension(category))
            {
                continue;
            }

            // 日付は書類どうしではなく「今日」と比べる（作業日のずれ・有効期限切れ）
            if (IsDateInvalid(category, value, today))
            {
                if (shouldLog)
                {
                    Debug.Log($"【自動チェックで矛盾発見！】 カテゴリ: {category}（{TimeUtil.FormatDate(today)} 時点で無効な日付です）");
                }
                return GetInvalidDateText(category);
            }

            if (!referenceValues.TryGetValue(category, out string referenceValue))
            {
                referenceValues[category] = value;
            }
            else if (referenceValue != value)
            {
                if (shouldLog)
                {
                    Debug.Log($"【自動チェックで矛盾発見！】 カテゴリ: {category}");
                    Debug.Log($"内容: '{referenceValue}' と '{value}' が一致しません！");
                }
                return $"書類の{GetCategoryLabel(category)}が食い違っていた";
            }
        }

        if (shouldLog)
        {
            Debug.Log("【自動チェック完了】 すべての共通項目で矛盾はありませんでした。");
        }
        return null;
    }

    // 無効な日付だった時の、ミスの理由の文章
    private static string GetInvalidDateText(InspectCategory category)
    {
        switch (category)
        {
            case InspectCategory.WorkDate:
                return "作業依頼書の作業日が今日ではなかった";
            case InspectCategory.ExpiryDate:
                return "社員証の有効期限が切れていた";
            default:
                return "書類の日付が無効だった";
        }
    }

    // 書類の項目の、プレイヤーに見せる呼び名
    public static string GetCategoryLabel(InspectCategory category)
    {
        switch (category)
        {
            case InspectCategory.Name:
                return "名前";
            case InspectCategory.Company:
                return "会社名";
            case InspectCategory.PhoneNumber:
                return "電話番号";
            case InspectCategory.Photo:
                return "顔写真";
            case InspectCategory.Department:
                return "部署";
            case InspectCategory.EmployeeNumber:
                return "社員番号";
            case InspectCategory.WorkDate:
                return "作業日";
            case InspectCategory.ExpiryDate:
                return "有効期限";
            default:
                return "記載";
        }
    }

    // 入館証の色の、プレイヤーに見せる呼び名
    public static string GetBadgeColorLabel(BadgeColor color)
    {
        switch (color)
        {
            case BadgeColor.Blue:
                return "青";
            case BadgeColor.Red:
                return "赤";
            case BadgeColor.Gold:
                return "金";
            default:
                return "なし";
        }
    }

    // 書類の日付が、今日から見て無効かを返す。日付でないカテゴリーは常に false
    // 日付はどちらも TimeUtil の通算日数（dateValue は照合値なので文字列）
    // ※照合モード（InspectManager）と最終判定の両方から使い、判定を食い違わせない
    public static bool IsDateInvalid(InspectCategory category, string dateValue, int today)
    {
        if (!int.TryParse(dateValue, out int date))
        {
            return false;
        }

        switch (category)
        {
            case InspectCategory.WorkDate:
                // 作業日は当日でなければ無効（前日の使い回しも、先の日付の依頼書も通さない）
                return date != today;
            case InspectCategory.ExpiryDate:
                // 有効期限は当日まで有効
                return date < today;
            default:
                return false;
        }
    }

    public void CheckAndEvaluateReturn()
    {
        // 窓口に客がいない時（客が帰った後に入館証だけ返した等）は判定しない
        if (!ServiceLocator.Instance.visitorManager.IsVisitorPresent)
        {
            return;
        }
        // 挨拶の途中でまだ書類を出していない時（先に入館証だけ返した等）は、前の客の提出記録が残っているので判定しない
        if (!ServiceLocator.Instance.visitorManager.HasPresentedDocuments)
        {
            return;
        }
        // 警備員を呼んでいる最中は、連行（EvaluateDetain）で判定するのでここでは判定しない
        if (ServiceLocator.Instance.phoneManager != null && ServiceLocator.Instance.phoneManager.IsCallingSecurity)
        {
            return;
        }
        VisitorInfo currentVisitor = ServiceLocator.Instance.visitorManager.CurrentVisitor;

        BadgeColor givenColor = ServiceLocator.Instance.documentManager.lastReturnedBadgeColor;
        BadgeColor requiredColor = currentVisitor.GetCorrectBadgeColor();

        // 予約の有無は「予約必須」ルールが有効な日だけ、ルール判定の中で見る
        // （予約不要の日は、予約なしの客も通してよい）
        string contradictionText = FindContradictionText();
        bool hasContradiction = contradictionText != null;
        bool isClearRule = !ServiceLocator.Instance.ruleManager.TryGetViolatedRule(currentVisitor, out RuleType violatedRule);
        // 連行基準に当てはまる客は、警備員を呼ぶのが正解（追い返すのも可。通すのはミス）
        string detainText = PeekDetainText(currentVisitor);
        bool isDetainTarget = detainText != null;

        // --- 判定ロジック ---
        if (givenColor != BadgeColor.None)
        {
            // 【承認ルート】バッジを渡した場合
            if (givenColor == requiredColor && !hasContradiction && isClearRule && !isDetainTarget)
            {
                Debug.Log("判定：正解！（正しい客に、正しいバッジを渡して通した）");
                SoundManager.Play(SeType.Correct);
                ServiceLocator.Instance.economyManager.AddProcessedVisitor();

                // 「この客を通す」ミッションの進み具合に反映する
                // ※なりすましは本物と同じ名前なので、本物を通したことにしない
                if (ServiceLocator.Instance.gameEventManager != null && !currentVisitor.isImpostor)
                {
                    ServiceLocator.Instance.gameEventManager.NotifyVisitorPassed(currentVisitor.name);
                }
            }
            else
            {
                // 通してはいけない理由を先に見せる（追い返すべき客なら、入館証の色は関係ないため）
                string reason;
                if (isDetainTarget)
                {
                    reason = $"{detainText}のに通した";
                }
                else if (hasContradiction)
                {
                    reason = $"{contradictionText}のに通した";
                }
                else if (!isClearRule)
                {
                    reason = $"{RuleEvaluator.GetViolationText(violatedRule)}のに通した";
                }
                else
                {
                    reason = $"入館証の色が違う（正しくは{GetBadgeColorLabel(requiredColor)}）";
                }
                Debug.LogWarning($"判定：ミス！（{reason}）");
                ServiceLocator.Instance.economyManager.AddPenalty(reason);
            }
        }
        else
        {
            // 【拒否ルート】バッジを渡さず、書類だけ突き返した場合
            if (hasContradiction || !isClearRule || isDetainTarget)
            {
                Debug.Log("判定：正解！（不審な客、または矛盾のある客を正しく追い返した）");
                SoundManager.Play(SeType.Correct);
                ServiceLocator.Instance.economyManager.AddProcessedVisitor();
            }
            else
            {
                Debug.LogWarning("判定：ミス?（正しい客です。バッジを渡し忘れています！）");
                if (ServiceLocator.Instance.dialogueManager != null)
                {
                    ServiceLocator.Instance.dialogueManager.ShowDialogue("来訪者", "あの…入館証をもらっていないのですが。");
                }
                // 同じ客への渡し忘れは1回分だけ罰金にする（客は残るので、この後に入館証を渡し直せる）
                if (!hasPenalizedMissingBadge)
                {
                    hasPenalizedMissingBadge = true;
                    ServiceLocator.Instance.economyManager.AddPenalty("通してよい客に入館証を渡さなかった");
                }
                return;
            }
        }

        StartCoroutine(ReturnAndCallNextSequence());
    }
    
    public void EvaluateDetain(VisitorInfo visitor)
    {
        var economy = ServiceLocator.Instance.economyManager;

        // 書類を机から消す
        ServiceLocator.Instance.documentManager.ClearDocument();

        string detainText = PeekDetainText(visitor);
        if (detainText != null)
        {
            // 正解：マニュアルの連行基準に当てはまる客だった
            Debug.Log($"【判定】正当な拘束です！（{detainText}）");
            SoundManager.Play(SeType.Correct);
            if (economy != null)
            {
                economy.AddBonus(economy.detainBonus, "不審者の拘束に成功");
            }
        }
        else
        {
            // 不正解：ただの書類不備や一般人を拘束してしまった（ペナルティ）
            Debug.Log("【判定】不当な拘束です！");
            if (economy != null)
            {
                economy.AddPenalty("警備員を呼ぶ基準に当てはまらない客を連行させた");
            }
        }

        // 客をさばいたカウントを増やす
        if (economy != null)
        {
            economy.AddProcessedVisitor();
        }

        // 次のスケジュールの待機状態へ移行
        ServiceLocator.Instance.visitorManager.WaitNextSchedule();
    }

    private System.Collections.IEnumerator ReturnAndCallNextSequence()
    {
        // 書類を消す
        ServiceLocator.Instance.documentManager.ClearDocument();
         
        // 客の立ち絵を消す
        ServiceLocator.Instance.visitorManager.ClearVisitor();

        yield return new WaitForSeconds(1.5f);

        ServiceLocator.Instance.visitorManager.WaitNextSchedule();
    }
}