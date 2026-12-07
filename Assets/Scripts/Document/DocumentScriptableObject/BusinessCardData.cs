using System;
using System.Collections.Generic;
using UnityEngine;

// 名刺専用のデータ
[Serializable]
public class BusinessCardDetail : DocumentDetailBase
{
    public string companyName;   // 会社名
    public string phoneNumber;   // 電話番号
    public string department;    // 部署
}

[CreateAssetMenu(fileName = "NewBusinessCardData", menuName = "MasterData/BusinessCardData", order = 1)]
public class BusinessCardData : ScriptableObject
{
    public List<BusinessCardDetail> BusinessCardDetails= new List<BusinessCardDetail>();
}
 

