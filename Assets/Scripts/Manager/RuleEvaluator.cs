// ==========================================
// ルールの判定のみを専門に行う一元管理クラス
// ==========================================
public static class RuleEvaluator
{
    // 判定モード
    public enum CheckMode
    {
        InspectDesk, // 照合モード
        FinalJudge   // 自動判定モード
    }

    // 指定されたルールを、現在の客が満たしているかを判定する
    public static bool IsRuleSatisfied(RuleType rule, VisitorInfo visitor, CheckMode mode = CheckMode.FinalJudge)
    {
        if (ServiceLocator.Instance.ruleManager != null)
        {
            if (!ServiceLocator.Instance.ruleManager.IsRuleActive(rule))
            {
                return true;
            }
        }

        var documentManager = ServiceLocator.Instance.documentManager;
        int currentDay = ServiceLocator.Instance.gameManager.currentDay;

        switch (rule)
        {
            // ------------------------------------------------
            // 名刺必須ルール
            // ------------------------------------------------
            case RuleType.BusinessCardRequired:
                // VIPは名刺必要ない
                if (visitor.isVIP)
                {
                    return true;
                }
                if (mode == CheckMode.InspectDesk)
                {
                    // プレイヤーが照合している時：いま机の上に名刺が出ているか
                    return documentManager.currentDocumentItems.Exists(d => d is BusinessCardUI);
                }
                // 自動判定の時：履歴を見る
                return documentManager.submittedDocumentTypes.Contains(DocumentType.BusinessCard);

            // ------------------------------------------------
            // ルール：予約必須
            // ------------------------------------------------
            case RuleType.AppointmentRequired:
                // VIPは予約必要ない
                if (visitor.isVIP)
                {
                    return true;
                }
                if (documentManager.HasActiveMemo(visitor.name, currentDay, MemoEffectType.CancelAppointment))
                {
                    return false;
                }
                if (documentManager.HasActiveMemo(visitor.name, currentDay, MemoEffectType.AddAppointment))
                {
                    return true;
                }
                // アポイントは書類の有無ではなく「許可リスト（isAllowed）」で判断するため、どちらのモードでも同じ
                return visitor.isAllowed;

            // ------------------------------------------------
            // ルール：VIPは本人確認（顔の一致）が必要である
            // ------------------------------------------------
            case RuleType.VIPReception:
                // 偽物フラグが立っていたら、VIPであってもなくてもアウト
                return !visitor.isImpostor;

            // ------------------------------------------------
            // ルール：業者は作業依頼書必須
            // ------------------------------------------------
            case RuleType.WorkOrderRequired:
                // 業者以外（会議の客）とVIPは作業依頼書必要ない
                if (visitor.visitPurpose != VisitPurpose.Maintenance || visitor.isVIP)
                {
                    return true;
                }
                if (mode == CheckMode.InspectDesk)
                {
                    // プレイヤーが照合している時：いま机の上に作業依頼書が出ているか
                    return documentManager.currentDocumentItems.Exists(d => d is WorkOrderUI);
                }
                // 自動判定の時：履歴を見る
                return documentManager.submittedDocumentTypes.Contains(DocumentType.WorkOrder);

            // ------------------------------------------------
            // ルール：遅刻の許容時間を超えた客は通さない
            // ------------------------------------------------
            case RuleType.LateArrivalLimit:
                // VIPは時間に関係なく通す
                if (visitor.isVIP)
                {
                    return true;
                }
                DailySchedule schedule = ServiceLocator.Instance.visitorManager.CurrentSchedule;
                if (schedule == null || schedule.visitor.name != visitor.name)
                {
                    return true;
                }
                // ※窓口に呼ばれた時刻ではなく、ロビーに着いた時刻で見る（受付が待たせた分は客の遅刻にしない）
                return !IsTooLate(schedule.arrivalTimeMins, schedule.appointmentTimeMins);

            // ------------------------------------------------
            // ルール：取引停止中の会社の者は通さない
            // ------------------------------------------------
            case RuleType.CompanyBan:
                // VIPは会社に関係なく通す
                if (visitor.isVIP)
                {
                    return true;
                }
                // 提出された書類の会社名で見る（名刺と社員証で会社名が違う時は、どちらかが停止中ならアウト）
                // ※返却した書類は破棄されるので、提出時に控えた値で判定する。照合中・最終判定のどちらも同じ
                foreach (var (category, value) in documentManager.SubmittedInspectValues)
                {
                    if (category == InspectCategory.Company && ServiceLocator.Instance.ruleManager.IsCompanyBanned(value))
                    {
                        return false;
                    }
                }
                return true;

            // ------------------------------------------------
            // ※今後ルールが増えたら、ここに条件を足していく
            // ------------------------------------------------
            default:
                return true; // 該当しないルールは満たしているものとして扱う
        }
    }

    // ルールを満たしていない客が「どうだったか」を、ミスの理由としてプレイヤーに見せる文章にする
    // ※「〜のに通した」とつなげて使うので、客の状態を過去形で書く
    public static string GetViolationText(RuleType rule)
    {
        switch (rule)
        {
            case RuleType.BusinessCardRequired:
                return "名刺を出していなかった";
            case RuleType.AppointmentRequired:
                return "予約がなかった";
            case RuleType.VIPReception:
                return "VIPのなりすましだった";
            case RuleType.WorkOrderRequired:
                return "業者なのに作業依頼書がなかった";
            case RuleType.LateArrivalLimit:
                return "遅刻の許容時間を超えていた";
            case RuleType.CompanyBan:
                return "取引停止中の会社の人だった";
            default:
                return "ルールに違反していた";
        }
    }

    // ==========================================
    // 連行基準
    // ==========================================

    // 客が連行基準に当てはまる（警備員を呼ぶべき客）かを判定する。基準が今日有効でなければ false
    // ※プレイヤーが机の上の情報（マニュアル・メモ）から見抜けることだけで判定する
    public static bool IsDetainTarget(DetainCriterion criterion, VisitorInfo visitor)
    {
        var ruleManager = ServiceLocator.Instance.ruleManager;
        if (ruleManager == null || !ruleManager.IsDetainCriterionActive(criterion))
        {
            return false;
        }

        switch (criterion)
        {
            case DetainCriterion.ImpostorVIP:
                // 顔をマニュアルの VIP 名簿と見比べて見抜く
                return visitor.isVIP && visitor.isImpostor;

            case DetainCriterion.WantedPerson:
                // 手配の電話を受けて机にメモが出ていれば対象（電話が来る前は、まだ手配されていない）
                int currentDay = ServiceLocator.Instance.gameManager.currentDay;
                return ServiceLocator.Instance.documentManager.HasActiveMemo(visitor.name, currentDay, MemoEffectType.Wanted);

            default:
                return false;
        }
    }

    // 連行基準に当てはまる客が「どうだったか」を、ミスの理由としてプレイヤーに見せる文章にする
    // ※「〜のに通した」とつなげて使うので、客の状態を過去形で書く
    public static string GetDetainText(DetainCriterion criterion)
    {
        switch (criterion)
        {
            case DetainCriterion.ImpostorVIP:
                return "VIPのなりすましだった";
            case DetainCriterion.WantedPerson:
                return "手配中の人物だった";
            default:
                return "警備員を呼ぶべき人物だった";
        }
    }

    // ロビーに着いた時刻が、アポイント時間から許容時間を超えて遅れているか（時刻はどちらも0時からの経過分）
    public static bool IsTooLate(int arrivalMins, int appointmentMins)
    {
        var ruleManager = ServiceLocator.Instance.ruleManager;
        int toleranceMins = (ruleManager != null) ? ruleManager.lateToleranceMins : 0;
        return arrivalMins - appointmentMins > toleranceMins;
    }
}
