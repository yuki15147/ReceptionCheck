using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

//--------------------------------------------------------------------
// ショップに並ぶ商品1件分の行UI
//--------------------------------------------------------------------
public class ShopItemUI : MonoBehaviour
{
    [Header("UIパーツ")]
    public Image iconImage;
    public TextMeshProUGUI nameText;
    public TextMeshProUGUI descriptionText;
    public TextMeshProUGUI priceText;
    [Tooltip("購入済みの個数を表示するテキスト（なくてもよい）")]
    public TextMeshProUGUI ownedText;
    public Button buyButton;
    [Tooltip("購入ボタンの上の文字（「購入」／「売り切れ」を切り替える）")]
    public TextMeshProUGUI buyButtonText;

    private const string BuyLabel = "購入";
    private const string SoldOutLabel = "売り切れ";

    private ShopItemDetail item;

    // 行を生成した直後に呼ばれる。購入ボタンが押されたら onBuy に商品を渡す
    public void Setup(ShopItemDetail item, Action<ShopItemDetail> onBuy)
    {
        this.item = item;

        if (nameText != null)
        {
            nameText.text = item.itemName;
        }

        if (descriptionText != null)
        {
            descriptionText.text = item.description;
        }

        if (priceText != null)
        {
            priceText.text = $"{item.price} 円";
        }

        if (iconImage != null)
        {
            // アイコン未設定の商品は、白い四角が出ないように画像ごと隠す
            iconImage.sprite = item.icon;
            iconImage.enabled = (item.icon != null);
        }

        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => onBuy?.Invoke(this.item));
        }

        Refresh();
    }

    // 所持金や購入数が変わった時に呼ばれ、ボタンの状態を更新する
    public void Refresh()
    {
        var shop = ServiceLocator.Instance.shopManager;
        if (item == null || shop == null)
        {
            return;
        }

        bool isSoldOut = shop.IsSoldOut(item);

        if (buyButton != null)
        {
            buyButton.interactable = shop.CanPurchase(item);
        }

        if (buyButtonText != null)
        {
            buyButtonText.text = isSoldOut ? SoldOutLabel : BuyLabel;
        }

        if (ownedText != null)
        {
            int count = shop.GetPurchaseCount(item.itemId);
            // 上限が 0 の商品は無制限なので、分母を出さない
            ownedText.text = (item.maxPurchaseCount > 0)
                ? $"所持 {count} / {item.maxPurchaseCount}"
                : $"所持 {count}";
        }
    }
}
