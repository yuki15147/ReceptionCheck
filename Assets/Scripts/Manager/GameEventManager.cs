using UnityEngine;
using System.Collections.Generic;

//--------------------------------------------------------------------
// イベントを管理するマネージャー
// 発生条件の判定・特別な客の来訪・ミッションの進行を扱う（フラグは SystemFlagManager が持つ）
//--------------------------------------------------------------------
public class GameEventManager : MonoBehaviour
{
    // 開始したイベントのID
    private HashSet<string> startedEventIds = new HashSet<string>();
    // 期限の判定が済んだイベントのID（達成・失敗の両方）
    private HashSet<string> resolvedEventIds = new HashSet<string>();
    // ミッションを達成したイベントのID
    private HashSet<string> succeededEventIds = new HashSet<string>();
    // 客を正しく通した PassVisitor ミッションのイベントのID
    private HashSet<string> passedVisitorEventIds = new HashSet<string>();

    private static readonly List<GameEventDetail> EmptyEvents = new List<GameEventDetail>();

    // ==========================================
    // イベントの発生
    // ==========================================

    // その客が、いずれかのイベント専用の客かどうか（通常の抽選から外すために使う）
    public bool IsEventVisitor(string visitorName)
    {
        foreach (var detail in GetEvents())
        {
            if (detail.HasVisitor && detail.visitorName == visitorName)
            {
                return true;
            }
        }
        return false;
    }

    // その客の名前のイベントが、指定した日にあるか（発生条件を満たしているかは問わない）
    // ※なりすましの客を、本物がイベントで来るかもしれない日に出さないために使う
    public bool HasEventOn(string visitorName, int day)
    {
        foreach (var detail in GetEvents())
        {
            if (detail.eventDay == day && detail.HasVisitor && detail.visitorName == visitorName)
            {
                return true;
            }
        }
        return false;
    }

    // 指定した日に窓口へ来る、イベントの客の名前を返す
    public List<string> GetEventVisitorNames(int day)
    {
        List<string> names = new List<string>();
        foreach (var detail in GetEvents())
        {
            if (detail.eventDay == day && detail.HasVisitor && IsTriggered(detail))
            {
                names.Add(detail.visitorName);
            }
        }
        return names;
    }

    // 指定した日に、イベントの客が使う会話IDを返す（イベント用の会話がなければ空文字）
    public string GetEventDialogueId(string visitorName, int day)
    {
        foreach (var detail in GetEvents())
        {
            if (detail.eventDay == day && detail.visitorName == visitorName && !string.IsNullOrEmpty(detail.visitorDialogueId) && IsTriggered(detail))
            {
                return detail.visitorDialogueId;
            }
        }
        return "";
    }

    // 業務開始時に呼ばれる。客が来ないイベントは、ここで開始する
    public void NotifyDayStarted(int day)
    {
        foreach (var detail in GetEvents())
        {
            if (detail.eventDay == day && !detail.HasVisitor && IsTriggered(detail))
            {
                StartEvent(detail);
            }
        }
    }

    // 客が窓口に現れた時に呼ばれる。イベントの客なら、そのイベントを開始する
    public void NotifyVisitorAppeared(string visitorName)
    {
        int today = ServiceLocator.Instance.gameManager.currentDay;
        foreach (var detail in GetEvents())
        {
            if (detail.eventDay == today && detail.HasVisitor && detail.visitorName == visitorName && IsTriggered(detail))
            {
                StartEvent(detail);
            }
        }
    }

    // 客を入館証を渡して正しく通した時に呼ばれる。その客を通すミッションの進み具合を記録する
    public void NotifyVisitorPassed(string visitorName)
    {
        int today = ServiceLocator.Instance.gameManager.currentDay;
        foreach (var detail in GetEvents())
        {
            if (detail.missionType != GameEventMissionType.PassVisitor || detail.visitorName != visitorName || detail.eventDay != today)
            {
                continue;
            }
            if (!startedEventIds.Contains(detail.eventId) || resolvedEventIds.Contains(detail.eventId))
            {
                continue;
            }

            if (passedVisitorEventIds.Add(detail.eventId))
            {
                Debug.Log($"【イベント】「{detail.eventId}」の客「{visitorName}」を通しました。");
            }
        }
    }

    private void StartEvent(GameEventDetail detail)
    {
        if (startedEventIds.Add(detail.eventId))
        {
            Debug.Log($"【イベント】「{detail.eventId}」が発生しました（期限 Day {detail.deadlineDay}）");
        }
    }

    // イベントの発生条件を満たしているか
    private bool IsTriggered(GameEventDetail detail)
    {
        switch (detail.triggerType)
        {
            case GameEventTriggerType.Always:
                return true;

            case GameEventTriggerType.ItemPurchased:
                var shop = ServiceLocator.Instance.shopManager;
                if (shop == null)
                {
                    return false;
                }
                // 発生日当日のリザルトで買っても、その日の業務はもう終わっているので間に合わない
                int purchaseDay = shop.GetFirstPurchaseDay(detail.triggerItemId);
                return purchaseDay > 0 && purchaseDay < detail.eventDay;

            case GameEventTriggerType.FlagOn:
                var flagManager = ServiceLocator.Instance.systemFlagManager;
                return flagManager != null && flagManager.HasFlag(detail.triggerFlagId);

            default:
                Debug.LogWarning($"発生条件の種類 {detail.triggerType} の判定が GameEventManager で定義されていません。");
                return false;
        }
    }

    // ==========================================
    // ミッション
    // ==========================================

    // 1日の終わり（買い物の後）に呼ばれ、その日が期限のミッションの達成・失敗を確定する
    public void EvaluateMissionDeadlines(int day)
    {
        foreach (var detail in GetEvents())
        {
            if (!startedEventIds.Contains(detail.eventId) || resolvedEventIds.Contains(detail.eventId) || detail.deadlineDay > day)
            {
                continue;
            }

            resolvedEventIds.Add(detail.eventId);

            if (!IsMissionAchieved(detail))
            {
                Debug.Log($"【イベント】「{detail.eventId}」のミッションは期限切れで失敗しました。");
                continue;
            }

            succeededEventIds.Add(detail.eventId);
            Debug.Log($"【イベント】「{detail.eventId}」を達成しました。");

            if (string.IsNullOrEmpty(detail.successFlagId))
            {
                continue;
            }

            var flagManager = ServiceLocator.Instance.systemFlagManager;
            if (flagManager == null)
            {
                Debug.LogWarning($"SystemFlagManager が ServiceLocator にセットされていないため、フラグ「{detail.successFlagId}」を立てられません。");
                continue;
            }
            flagManager.SetFlag(detail.successFlagId);
        }
    }

    // 進行中のミッションを、リザルト画面に表示する文章にして返す（なければ空文字）
    public string GetActiveMissionText()
    {
        string text = "";
        foreach (var detail in GetEvents())
        {
            if (!detail.HasMission || detail.isHiddenMission || !startedEventIds.Contains(detail.eventId) || resolvedEventIds.Contains(detail.eventId))
            {
                continue;
            }

            text += $"ミッション : {detail.missionText}\n";
            text += $"（{GetMissionProgress(detail)} / {GetMissionRequiredValue(detail)}　期限 Day {detail.deadlineDay}）\n";
        }
        return text;
    }

    private bool IsMissionAchieved(GameEventDetail detail)
    {
        return !detail.HasMission || GetMissionProgress(detail) >= GetMissionRequiredValue(detail);
    }

    // ミッションの達成に必要な値（GetMissionProgress と比べる値）
    private int GetMissionRequiredValue(GameEventDetail detail)
    {
        switch (detail.missionType)
        {
            case GameEventMissionType.PurchaseAllItems:
                return detail.missionTargetIdList.Count;

            case GameEventMissionType.PassVisitor:
                return 1;

            default:
                return detail.missionRequiredValue;
        }
    }

    // ミッションの現在の進み具合（missionRequiredValue と比べる値）
    private int GetMissionProgress(GameEventDetail detail)
    {
        switch (detail.missionType)
        {
            case GameEventMissionType.PurchaseItemCount:
                var shop = ServiceLocator.Instance.shopManager;
                return shop != null ? shop.GetPurchaseCount(detail.missionTargetId) : 0;

            case GameEventMissionType.HoldMoney:
                var economy = ServiceLocator.Instance.economyManager;
                return economy != null ? economy.currentMoney : 0;

            case GameEventMissionType.PurchaseAllItems:
                return CountOwnedItems(detail.missionTargetIdList);

            case GameEventMissionType.PassVisitor:
                return passedVisitorEventIds.Contains(detail.eventId) ? 1 : 0;

            default:
                Debug.LogWarning($"ミッションの種類 {detail.missionType} の判定が GameEventManager で定義されていません。");
                return 0;
        }
    }

    // 指定した商品のうち、1つ以上持っている商品の種類数（同じ商品を何個買っても1つと数える）
    private int CountOwnedItems(List<string> itemIds)
    {
        var shop = ServiceLocator.Instance.shopManager;
        if (shop == null)
        {
            return 0;
        }

        int ownedCount = 0;
        foreach (string itemId in itemIds)
        {
            if (shop.GetPurchaseCount(itemId) > 0)
            {
                ownedCount++;
            }
        }
        return ownedCount;
    }

    // ==========================================
    // 達成後のシナリオ
    // ==========================================

    // 指定した日の朝に再生する、イベント達成後のシナリオを返す
    public List<ScenarioData> GetSuccessScenarios(int day)
    {
        List<ScenarioData> scenarios = new List<ScenarioData>();
        foreach (var detail in GetEvents())
        {
            // 期限日の翌朝に再生する
            if (succeededEventIds.Contains(detail.eventId) && detail.deadlineDay + 1 == day && detail.successScenario != null)
            {
                scenarios.Add(detail.successScenario);
            }
        }
        return scenarios;
    }

    // ==========================================
    // セーブ・ロード
    // ==========================================

    // イベントの進行状況をセーブデータに書き込む
    public void SaveTo(SaveData data)
    {
        data.startedEventIds = new List<string>(startedEventIds);
        data.resolvedEventIds = new List<string>(resolvedEventIds);
        data.succeededEventIds = new List<string>(succeededEventIds);
        data.passedVisitorEventIds = new List<string>(passedVisitorEventIds);
    }

    // セーブデータからイベントの進行状況を戻す
    public void LoadFrom(SaveData data)
    {
        startedEventIds = new HashSet<string>(data.startedEventIds);
        resolvedEventIds = new HashSet<string>(data.resolvedEventIds);
        succeededEventIds = new HashSet<string>(data.succeededEventIds);
        passedVisitorEventIds = new HashSet<string>(data.passedVisitorEventIds);
    }

    // ==========================================
    // 状態の問い合わせ（デバッグパネル・自動プレイから使う）
    // ==========================================

    // 登録されているイベントの一覧
    public IReadOnlyList<GameEventDetail> Events => GetEvents();

    public bool IsEventStarted(string eventId)
    {
        return startedEventIds.Contains(eventId);
    }

    // 期限の判定が済んだか（達成・失敗の両方）
    public bool IsEventResolved(string eventId)
    {
        return resolvedEventIds.Contains(eventId);
    }

    public bool IsEventSucceeded(string eventId)
    {
        return succeededEventIds.Contains(eventId);
    }

    // 今の状態で、イベントの発生条件を満たしているか
    public bool IsEventTriggered(GameEventDetail detail)
    {
        return detail != null && IsTriggered(detail);
    }

    private List<GameEventDetail> GetEvents()
    {
        var masterData = ServiceLocator.Instance.masterDataManager;
        if (masterData == null || masterData.gameEventData == null)
        {
            return EmptyEvents;
        }
        return masterData.gameEventData.events;
    }
}
