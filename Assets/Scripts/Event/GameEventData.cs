using UnityEngine;
using UnityEngine.Serialization;
using System.Collections.Generic;

// イベントの発生条件の種類
// ※数値でシリアライズされるので、追加するときは必ず末尾に足す
public enum GameEventTriggerType
{
    Always,        // 条件なし（発生日になれば必ず起きる）
    ItemPurchased, // 発生日より前に、ショップで指定の商品を買っている
    FlagOn,        // 指定のシステムフラグが立っている（別のイベントの達成など）
}

// ミッションの達成条件の種類
// ※数値でシリアライズされるので、追加するときは必ず末尾に足す
public enum GameEventMissionType
{
    None,              // ミッションなし（イベントが起きれば、期限日に達成扱いになる）
    PurchaseItemCount, // 指定した商品を、指定した個数以上持っている
    HoldMoney,         // 所持金が指定した金額以上ある
    PurchaseAllItems,  // 指定した商品をすべて1つ以上持っている
    PassVisitor,       // イベントの客を、発生日に正しく通した（入館証を渡して正解になった）
}

// イベント1件分のデータ
// 流れ：発生条件を満たす → 発生日にイベント開始（客が窓口に来る）→ 期限日までにミッション達成 → 翌朝シナリオ ＋ フラグ
[System.Serializable]
public class GameEventDetail
{
    [Tooltip("イベントを識別するID（他のイベントと重複させない）")]
    public string eventId;

    [Header("発生条件")]
    public GameEventTriggerType triggerType = GameEventTriggerType.Always;
    [Tooltip("ItemPurchased の時に、買っている必要がある商品（ShopData の itemId と一致させる）")]
    [FormerlySerializedAs("triggerTargetId")]
    public string triggerItemId;
    [Tooltip("FlagOn の時に、立っている必要があるフラグ")]
    [SystemFlagId]
    public string triggerFlagId;
    [Tooltip("イベントが起きる日。この日の業務開始より前に条件を満たしていないと何も起きない")]
    public int eventDay = 2;
    [Tooltip("窓口に来る客の名前（VisitorData 上の名前と一致させる）。この客は通常のランダム抽選には出なくなる。空なら客は来ず、発生日の業務開始時にイベントが始まる")]
    public string visitorName;
    [Tooltip("発生日にだけ客が使う会話ID（DialogueMasterData の id と一致させる）。空なら客のいつもの会話を使う")]
    public string visitorDialogueId;

    [Header("ミッション")]
    [TextArea(2, 4)]
    [Tooltip("リザルト画面に表示するミッションの内容")]
    public string missionText;
    public GameEventMissionType missionType = GameEventMissionType.None;
    [Tooltip("ミッションの対象。PurchaseItemCount なら ShopData の itemId（それ以外では使わない）")]
    public string missionTargetId;
    [Tooltip("PurchaseAllItems の時に、すべて買う必要がある商品（ShopData の itemId）")]
    public List<string> missionTargetIdList = new List<string>();
    [Tooltip("達成に必要な値。PurchaseItemCount なら個数（イベントより前に買った分も数える）、HoldMoney なら金額（円）。PurchaseAllItems・PassVisitor では使わない")]
    public int missionRequiredValue = 1;
    [Tooltip("リザルト画面にミッションを表示しない（隠しクエスト用）")]
    public bool isHiddenMission;
    [Tooltip("期限日。この日のリザルト（ショップ）までに達成していなければ失敗")]
    public int deadlineDay = 3;

    [Header("達成した時")]
    [Tooltip("期限日の翌朝に再生するシナリオ（なければ空）")]
    public ScenarioData successScenario;
    [Tooltip("達成すると立つシステムフラグ（エンディングの分岐や、別のイベントの発生条件に使う）")]
    [SystemFlagId]
    public string successFlagId;

    public bool HasVisitor => !string.IsNullOrEmpty(visitorName);
    public bool HasMission => missionType != GameEventMissionType.None;
}

[CreateAssetMenu(fileName = "NewGameEventData", menuName = "MasterData/GameEventData")]
public class GameEventData : ScriptableObject
{
    public List<GameEventDetail> events = new List<GameEventDetail>();

    private void Reset()
    {
        // アセットが新規作成された時、自動的に「初期値入りのテンプレ」を1つ追加する
        events.Clear();
        events.Add(new GameEventDetail()
        {
            eventId = "event_001",
        });
    }
}
