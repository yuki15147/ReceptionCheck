using UnityEngine;
using TMPro;
using System;

public class MemoUI : DocumentItemBase
{
    [Header("UI参照")]
    public TextMeshProUGUI callerText;   // 「本部より」などの相手の名前
    public TextMeshProUGUI messageText;  // 電話の内容
    
    public MemoDetail memoDetail { get; private set; }
    // 電話の相手の名前（セーブ時に控えるために持っておく）
    public string CallerName { get; private set; }

    // 客には返却しない書類
    public override bool IsReturnable => false; 
    
    public void SetData(string callerName, MemoDetail data)
    {
        memoDetail = data;
        CallerName = callerName;

        if (callerText != null)
        {
            callerText.text = callerName;
        }

        if (messageText != null)
        {
            messageText.text = data.messageText;
        }
        
        InspectableItem inspectItem = GetComponent<InspectableItem>();
        if (inspectItem != null)
        {
            inspectItem.category = InspectCategory.Memo;
            inspectItem.value = data.memoId; 
        }
    }

    public override string GetInspectValue(InspectCategory category)
    {
        return String.Empty;
    }
}
