using UnityEngine;
using TMPro;

//--------------------------------------------------------------------
// 受付票（客がロビーの受付機で受け取る票。ロビーに着いた時刻が印字されている）
// 窓口に呼ぶのが遅れても到着時刻は変わらないので、客の遅刻と受付が待たせた分を見分けられる
//--------------------------------------------------------------------
public class ArrivalTicketUI : InspectableDocumentBase
{
    [Header("UI参照")]
    public TextMeshProUGUI arrivalTimeLabel;

    // 受付票は客から預かる物ではないので、返却しなくても判定に進める
    public override bool IsReturnable => false;

    // arrivalTimeMins は0時からの経過分
    public void SetData(int arrivalTimeMins)
    {
        string timeStr = TimeUtil.FormatMinutes(arrivalTimeMins);
        arrivalTimeLabel.text = "到着 " + timeStr;

        InitializeInspectItem(InspectCategory.ArrivalTime, timeStr);
    }
}
