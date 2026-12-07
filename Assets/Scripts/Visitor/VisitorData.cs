using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;

[Serializable]
public struct DocumentReference
{
    public DocumentType docType;
    public int detailIndex;
    
    [Tooltip("チェックを入れると最初は提出せず、尋問で要求された時に出します")]
    public bool isHidden;
}

// 1人のお客様のデータ
[Serializable]
public struct VisitorInfo
{
    public string note;                 // 管理用のメモ
    public string name;                 // 名前
    public Sprite standingArt;          // 立ち絵の画像
    public bool isAllowed;              // 予約があるか（アポイント帳に載る。予約必須の日はこれがないと通せない）
    public VisitPurpose visitPurpose;   // この来訪者の目的
    public int lateMins;                // 遅刻する時間
    public bool isCriminal;             // 連行させたい客の印（判定には使わない。連行の正解はマニュアルの連行基準で決まる。デバッグパネルで基準と食い違うと警告する）
    public bool isVIP; // trueならVIP（書類・アポイント不要）
    public bool isImpostor; // trueなら顔が違う偽物（VIPでも拒否すべき）
    [Tooltip("この来訪者が使う会話ID（マスターデータの visitorId と一致させてください）")]
    public string dialogueId;
    [Tooltip("この客が窓口にいる間、会話ウィンドウを上下にずらす量（UI の単位。プラスで上、マイナスで下）。立ち絵の顔が会話ウィンドウとかぶる客（パペットなど）だけ設定する")]
    public float dialogueWindowOffsetY;

    public List<DocumentReference> documents;
    
    public bool IsEmpty => string.IsNullOrEmpty(name);
    
    public T GetDocumentDetail<T>(DocumentType type) where T : DocumentDetailBase
    {
        // 指定した Type を持つ参照を探す
        var docRef = documents.FirstOrDefault(d => d.docType == type);

        // 判定が構造体なので、None または 登録なしでチェック
        if (docRef.docType == DocumentType.None)
        {
            return null;
        }

        return ServiceLocator.Instance.masterDataManager.GetDocumentDetail<T>(docRef.docType, docRef.detailIndex);
    }
    
    public VisitorDialogueContainer GetMyDialogueData()
    {
        if (ServiceLocator.Instance.masterDataManager.dialogueData != null)
        {
            return ServiceLocator.Instance.masterDataManager.dialogueData.GetDialogueById(dialogueId);
        }
        return null;
    }
    
    // 目的から「本来渡すべき正しいバッジの色」を割り出すヘルパー関数
    public BadgeColor GetCorrectBadgeColor()
    {
        // VIPは目的に関係なく金の入館証
        if (isVIP)
        {
            return BadgeColor.Gold;
        }

        switch (visitPurpose)
        {
            case VisitPurpose.Meeting:
                return BadgeColor.Blue;
            case VisitPurpose.Maintenance:
                return BadgeColor.Red;
            default:
                return BadgeColor.None;
        }
    }
}

[CreateAssetMenu(fileName = "NewVisitorData", menuName = "MasterData/VisitorData")]
public class VisitorData : ScriptableObject
{
    public List<VisitorInfo> visitors;
}
