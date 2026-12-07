using UnityEngine;
using System.Collections.Generic;

//--------------------------------------------------------------------
// 照合項目（InspectableItem）を持つ書類の共通親クラス
// 名刺・社員証など、項目ごとに値を照合する書類はこれを継承する
//--------------------------------------------------------------------
public abstract class InspectableDocumentBase : DocumentItemBase
{
    [Header("インスペクト部品の設定")]
    public List<InspectMapping> inspectMappings;
    private Dictionary<InspectCategory, InspectableItem> inspectDict = new Dictionary<InspectCategory, InspectableItem>();

    protected virtual void Awake()
    {
        // ゲーム開始時に List の中身を Dictionary に詰め替える
        foreach (var mapping in inspectMappings)
        {
            if (mapping.item != null && !inspectDict.ContainsKey(mapping.category))
            {
                inspectDict.Add(mapping.category, mapping.item);
            }
        }
    }

    // 指定カテゴリーの照合項目に値を流し込む
    protected void InitializeInspectItem(InspectCategory category, string value)
    {
        if (inspectDict.TryGetValue(category, out InspectableItem item))
        {
            item.Initialize(category, value);
        }
    }

    public override string GetInspectValue(InspectCategory category)
    {
        if (inspectDict.TryGetValue(category, out InspectableItem item))
        {
            return item.value;
        }
        return null;
    }
}
