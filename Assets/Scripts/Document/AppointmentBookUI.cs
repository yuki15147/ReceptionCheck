using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class AppointmentBookUI : DocumentItemBase
{
    [Header("UIパーツ（テーブル用）")]
    public Transform contentContainer;  // 行を並べる親オブジェクト（コンテナ）
    public GameObject rowPrefab;        // 1行分のプレハブ
    
    [Header("照合用")]
    public InspectableItem bookInspectItem;
    
    public override bool IsReturnable => false;

    // ゲームマネージャーなどから呼ばれてリストを生成する処理
    public void SetupBook(List<AppointmentData> appointments)
    {
        // 初期化
        foreach (Transform child in contentContainer)
        {
            Destroy(child.gameObject);
        }
        
        List<string> namesForInspection = new List<string>();

        foreach (var app in appointments)
        {
            GameObject rowObj = Instantiate(rowPrefab, contentContainer);
            TextMeshProUGUI nameText = rowObj.GetComponentInChildren<TextMeshProUGUI>();
            
            if (nameText != null)
            {
                // 時間と名前を並べて表示する
                nameText.text = $"{app.time}   {app.name}";
            }
            
            InspectableItem rowTimeItem = rowObj.GetComponentInChildren<InspectableItem>();
            if (rowTimeItem != null)
            {
                rowTimeItem.category = InspectCategory.AppointmentTime;
                rowTimeItem.value = app.time;
            }
            
            // 照合用には「名前」だけをカンマ区切りで保存する
            namesForInspection.Add(app.name);
        }
        
        bookInspectItem.category = InspectCategory.AppointmentBook;
        bookInspectItem.value = string.Join(",", namesForInspection);
    }

    public override string GetInspectValue(InspectCategory category)
    {
        if (category == InspectCategory.AppointmentBook)
        {
            return bookInspectItem.value;
        }
        return "";
    }
}
