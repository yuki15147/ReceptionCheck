using UnityEngine;
using System.Collections.Generic;

// 電話イベントのデータ構造
[System.Serializable]
public class PhoneEvent
{
    [Tooltip("電話が鳴る時間（例：09:30）")]
    public string triggerTime;
    public string callerName = "上司";
    [TextArea(2, 4)]
    public string message;
    public string memoId;
}

// 1日分のルールデータ
[System.Serializable]
public class DailyRuleData
{
    public int day;
    
    [Tooltip("この日から【追加】されるルール")]
    public List<RuleType> activeRules = new List<RuleType>();

    [Tooltip("この日から【無効（廃止）】になるルール")]
    public List<RuleType> removedRules = new List<RuleType>();

    [Tooltip("この日から【取引停止】になる会社名（名刺・社員証などの会社名と完全に一致させる）。1社でもあれば取引停止のルールが自動で有効になる")]
    public List<string> bannedCompanies = new List<string>();

    [Tooltip("この日から【取引再開】する会社名")]
    public List<string> unbannedCompanies = new List<string>();

    [Tooltip("この日から【追加】される連行基準（警備員を呼ぶべき客の条件。マニュアルに載る）。ImpostorVIP は VIPReception ルール（VIP 名簿）と同じ日以降にする")]
    public List<DetainCriterion> detainCriteria = new List<DetainCriterion>();

    [Tooltip("この日から【無効（廃止）】になる連行基準")]
    public List<DetainCriterion> removedDetainCriteria = new List<DetainCriterion>();

    public List<PhoneEvent> phoneEvents = new List<PhoneEvent>();
}
 
[CreateAssetMenu(fileName = "NewRuleConfig", menuName = "MasterData/RuleConfig")]
public class RuleConfig : ScriptableObject
{
    public List<DailyRuleData> dailyRules = new List<DailyRuleData>();
    
    private void Reset()
    {
        // アセットが新規作成された時、自動的に「初期値入りのテンプレ」を1つ追加する
        dailyRules.Clear();
        dailyRules.Add(new DailyRuleData()
        {
            phoneEvents = new List<PhoneEvent>{ new PhoneEvent(){callerName = "上司"}}
        });
    }
}