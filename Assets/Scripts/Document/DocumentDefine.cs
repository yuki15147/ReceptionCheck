using System;

// --- 照合する項目 ---
public enum InspectCategory
{
    None,
    Name,
    Company,
    PhoneNumber,
    Photo,
    Department,
    EmployeeNumber,
    AppointmentBook,
    CurrentTime,
    AppointmentTime,
    Rule,
    Desk,
    Memo,
    CurrentDate,  // 今日の日付（机の上の日付表示）
    WorkDate,     // 作業日（作業依頼書）
    ExpiryDate,   // 有効期限（社員証）
    ArrivalTime,  // 到着時刻（受付票。客がロビーに着いた時刻）
}

// --- 書類の種類 ---
public enum DocumentType
{
    None,
    BusinessCard, // 名刺
    EmployeeIDCard, // 社員証
    WorkOrder, // 作業依頼書
}

// --- 来訪者の目的 ---
public enum VisitPurpose
{
    Meeting,     // 会議（一般客）
    Maintenance  // 業者（清掃・修理など）
}

// --- 入館証（バッジ）の色 ---
public enum BadgeColor
{
    None,        // 渡していない
    Blue,        // 青（一般用）
    Red,         // 赤（業者・立ち入り制限用）
    Gold,        // 金（VIP用）
}

// --- ルール ---
public enum RuleType
{
    BusinessCardRequired,   // 名刺必須
    Badge,                  // 入館証必須
    AppointmentRequired,    // 予約必須
    VIPReception,           // VIP
    WorkOrderRequired,      // 業者は作業依頼書必須
    LateArrivalLimit,       // 遅刻の許容時間を超えた客は通さない
    CompanyBan,             // 取引停止中の会社の者は通さない（RuleConfig の bannedCompanies があれば自動で有効）
}

// --- 連行基準（警備員を呼んで連行させるべき客の条件。マニュアルに載る） ---
public enum DetainCriterion
{
    ImpostorVIP,            // VIP のなりすまし（顔がマニュアルの VIP 名簿と違う）
    WantedPerson,           // 手配メモ（MemoEffectType.Wanted）に名前がある人物
}

[System.Serializable]
public struct InspectMapping
{
    public InspectCategory category;
    public InspectableItem item;
}


// 全ての書類データの共通親クラス
[Serializable]
public abstract class DocumentDetailBase
{
    // どの書類にも共通する項目
    public string personName; 
}