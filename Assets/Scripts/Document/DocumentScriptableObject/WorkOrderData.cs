using System;
using System.Collections.Generic;
using UnityEngine;

// 作業依頼書専用のデータ
[Serializable]
public class WorkOrderDetail : DocumentDetailBase
{
    public string companyName;   // 会社名（作業を請け負う業者）
    [TextArea(2, 3)]
    public string workContent;   // 作業内容（表示のみ。照合はしない）
    [Tooltip("作業日が来訪日の何日後か（0 = 当日で正しい、-1 = 前日の依頼書、1 = 翌日の依頼書）")]
    public int workDateOffsetDays;
}

[CreateAssetMenu(fileName = "NewWorkOrderData", menuName = "MasterData/WorkOrderData", order = 3)]
public class WorkOrderData : ScriptableObject
{
    public List<WorkOrderDetail> WorkOrderDetails = new List<WorkOrderDetail>();
}
