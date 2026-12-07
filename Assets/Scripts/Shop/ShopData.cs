using UnityEngine;
using System.Collections.Generic;

// 商品を買ったときの効果の種類
// ※数値でシリアライズされるので、追加するときは必ず末尾に足す
public enum ShopEffectType
{
    None,        // 効果なし（コレクション用・シナリオ用の品物）
    SalaryUp,    // 1人あたりの給料が effectValue 円増える
    PenaltyDown, // 1ミスあたりの罰金が effectValue 円減る
}

// 商品1件分のデータ
[System.Serializable]
public class ShopItemDetail
{
    [Tooltip("商品を識別するID（購入履歴の記録に使うので、他の商品と重複させない）")]
    public string itemId;
    [Tooltip("ショップに表示する商品名")]
    public string itemName;
    [TextArea(2, 4)]
    [Tooltip("ショップに表示する説明文")]
    public string description;
    [Tooltip("商品のアイコン（未設定でもよい）")]
    public Sprite icon;

    [Header("販売条件")]
    [Tooltip("価格（円）")]
    public int price = 1000;
    [Tooltip("この日のリザルトからショップに並ぶ（1 = 初日から）")]
    public int unlockDay = 1;
    [Tooltip("この日のリザルトを最後にショップから消える（0 = ずっと並ぶ）")]
    public int endDay = 0;
    [Tooltip("買える回数の上限（0 = 無制限）")]
    public int maxPurchaseCount = 1;

    [Header("購入時の効果")]
    public ShopEffectType effectType = ShopEffectType.None;
    [Tooltip("効果の大きさ（円）。複数回買うと回数分だけ重なる")]
    public int effectValue;

    [Header("机に飾る設定")]
    [Tooltip("買ったら机に飾るか（会費など形のない商品はオフにする）")]
    public bool showOnDesk;
    [Tooltip("机に飾る時の画像（未設定ならアイコンを使う）")]
    public Sprite deskSprite;
    [Tooltip("飾る位置（飾り用の親オブジェクトの中心からのずれ・ピクセル）")]
    public Vector2 deskPosition;
    [Tooltip("飾る時の拡大率（1 = 画像の元の大きさ）")]
    public float deskScale = 1f;

    // 机に飾る時に使う画像（飾らない商品・画像がない商品は null）
    public Sprite DeskSprite
    {
        get
        {
            if (!showOnDesk)
            {
                return null;
            }
            return deskSprite != null ? deskSprite : icon;
        }
    }

    // 指定した日のショップに並ぶかどうか
    public bool IsAvailableOn(int day)
    {
        return day >= unlockDay && (endDay <= 0 || day <= endDay);
    }
}

[CreateAssetMenu(fileName = "NewShopData", menuName = "MasterData/ShopData")]
public class ShopData : ScriptableObject
{
    public List<ShopItemDetail> items = new List<ShopItemDetail>();

    private void Reset()
    {
        // アセットが新規作成された時、自動的に「初期値入りのテンプレ」を1つ追加する
        items.Clear();
        items.Add(new ShopItemDetail()
        {
            itemId = "item_001",
            itemName = "新しい商品",
        });
    }
}
