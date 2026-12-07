using UnityEngine;
using System;
using System.Collections.Generic;

// 社員証専用のデータ
[Serializable]
public class EmployeeIDCardDetail : DocumentDetailBase
{
    public string companyName;     // 会社名
    public string employeeNumber;  // 社員番号
    public Sprite photo;           // 顔写真
    [Tooltip("有効期限が来訪日の何日後か（0 = 当日まで有効、マイナス = 期限切れ）。年は表示しないので 1 年未満にする")]
    public int expiryOffsetDays = 30;
}

[CreateAssetMenu(fileName = "NewEmployeeIDCardData", menuName = "MasterData/EmployeeIDCardData", order = 2)]
public class EmployeeIDCardData : ScriptableObject
{
    public List<EmployeeIDCardDetail> EmployeeIDCardDetails = new List<EmployeeIDCardDetail>();
}