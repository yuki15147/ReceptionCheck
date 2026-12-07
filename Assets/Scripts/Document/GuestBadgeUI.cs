using System;
using UnityEngine;

public class GuestBadgeUI : DocumentItemBase
{
    [Header("バッジ設定")]
    public BadgeColor badgeColor;

    // 入館証は「客に渡す（返却する）もの」なので true にする
    public override bool IsReturnable => true; 

    public override string GetInspectValue(InspectCategory category)
    {
        return String.Empty;
        // もし将来「バッジの色」で照合したくなった時用の記述
        // return badgeColor.ToString(); 
    }
}
