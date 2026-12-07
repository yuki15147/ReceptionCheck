using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class EmployeeIDCardUI : InspectableDocumentBase
{
    [Header("UI参照")]
    public TextMeshProUGUI nameLabel;
    public TextMeshProUGUI companyNameLabel;
    public TextMeshProUGUI employeeNumberLabel;
    public Image photoImage;
    [Tooltip("有効期限の表示（未設定なら表示しない）")]
    public TextMeshProUGUI expiryDateLabel;

    // データを受け取って表示する
    public void SetData(EmployeeIDCardDetail data)
    {
        // 有効期限はデータ上「来訪日の何日後か」で持っているので、今日を基準に実際の日付へ直す
        int expiryDate = ServiceLocator.Instance.gameManager.TodayDateSerial + data.expiryOffsetDays;

        nameLabel.text = data.personName;
        companyNameLabel.text = data.companyName;
        employeeNumberLabel.text = data.employeeNumber;

        if (data.photo != null)
        {
            photoImage.sprite = data.photo;
        }

        InitializeInspectItem(InspectCategory.Name, data.personName);
        InitializeInspectItem(InspectCategory.Company, data.companyName);
        InitializeInspectItem(InspectCategory.EmployeeNumber, data.employeeNumber);

        if (expiryDateLabel != null)
        {
            expiryDateLabel.text = "有効期限: " + TimeUtil.FormatDate(expiryDate);
        }
        // 日付の照合値は通算日数で持つ（表示は月日だが、比較は数値で行う）
        InitializeInspectItem(InspectCategory.ExpiryDate, expiryDate.ToString());
    }
}
