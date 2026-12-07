using UnityEngine;
using TMPro;

public class WorkOrderUI : InspectableDocumentBase
{
    [Header("UI参照")]
    public TextMeshProUGUI nameLabel;
    public TextMeshProUGUI companyNameLabel;
    public TextMeshProUGUI workContentLabel;
    public TextMeshProUGUI workDateLabel;

    public void SetData(WorkOrderDetail data)
    {
        // 作業日はデータ上「来訪日の何日後か」で持っているので、今日を基準に実際の日付へ直す
        int workDate = ServiceLocator.Instance.gameManager.TodayDateSerial + data.workDateOffsetDays;

        nameLabel.text = data.personName;
        companyNameLabel.text = data.companyName;
        workContentLabel.text = data.workContent;
        workDateLabel.text = "作業日: " + TimeUtil.FormatDate(workDate);

        InitializeInspectItem(InspectCategory.Name, data.personName);
        InitializeInspectItem(InspectCategory.Company, data.companyName);
        // 日付の照合値は通算日数で持つ（表示は月日だが、比較は数値で行う）
        InitializeInspectItem(InspectCategory.WorkDate, workDate.ToString());
    }
}
