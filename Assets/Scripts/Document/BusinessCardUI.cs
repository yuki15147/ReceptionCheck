using UnityEngine;
using UnityEngine.UI;
using TMPro;

//--------------------------------------------------------------------
// 名刺の書類 UI（会社ごとに決まったデザインの台紙を使う）
//--------------------------------------------------------------------
public class BusinessCardUI : InspectableDocumentBase
{
    [Header("UI参照")]
    public TextMeshProUGUI nameLabel;
    public TextMeshProUGUI companyNameLabel;
    public TextMeshProUGUI departmentLabel;
    public TextMeshProUGUI phoneNumberLabel;

    [Header("デザイン")]
    [Tooltip("名刺の台紙にする Image（空なら自分の Image）")]
    public Image cardImage;

    [Tooltip("名刺の台紙の候補。会社名から 1 つ選ぶので、同じ会社はいつも同じデザインになる")]
    public Sprite[] designSprites;

    public void SetData(BusinessCardDetail data)
    {
        nameLabel.text = data.personName;
        departmentLabel.text = data.department;
        companyNameLabel.text = data.companyName;
        phoneNumberLabel.text = "TEL: " + data.phoneNumber;
        ApplyDesign(data.companyName);

        InitializeInspectItem(InspectCategory.Name, data.personName);
        InitializeInspectItem(InspectCategory.Company, data.companyName);
        InitializeInspectItem(InspectCategory.PhoneNumber, data.phoneNumber);
        InitializeInspectItem(InspectCategory.Department, data.department);
    }

    // 会社名から台紙のデザインを選んで差し替える
    private void ApplyDesign(string companyName)
    {
        if (designSprites == null || designSprites.Length == 0)
        {
            return;
        }

        Image target = cardImage != null ? cardImage : GetComponent<Image>();
        if (target == null)
        {
            return;
        }

        Sprite sprite = designSprites[GetDesignIndex(companyName, designSprites.Length)];
        if (sprite != null)
        {
            target.sprite = sprite;
        }
    }

    // 会社名から 0〜count-1 の番号を決める
    // ※string.GetHashCode は実行環境によって値が変わることがあるので、自前の計算（FNV-1a）で毎回同じ番号にする
    private static int GetDesignIndex(string companyName, int count)
    {
        if (string.IsNullOrEmpty(companyName))
        {
            return 0;
        }

        uint hash = 2166136261;
        foreach (char c in companyName)
        {
            hash ^= c;
            hash *= 16777619;
        }
        return (int)(hash % (uint)count);
    }
}
