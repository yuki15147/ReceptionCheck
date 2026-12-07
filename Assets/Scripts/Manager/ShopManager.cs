using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections.Generic;

//--------------------------------------------------------------------
// リザルト画面から開くショップを管理するマネージャー
// 商品の一覧表示・購入処理・購入履歴（効果の合計）を扱う
//--------------------------------------------------------------------
public class ShopManager : MonoBehaviour
{
    [Header("ショップ画面UI")]
    [Tooltip("ショップ画面のパネル全体")]
    public GameObject shopPanel;
    [Tooltip("商品を並べる親（Grid Layout Group や Horizontal Layout Group などを付けたもの）")]
    public Transform itemListParent;
    [Tooltip("商品1件分の行のプレハブ")]
    public ShopItemUI itemRowPrefab;
    [Tooltip("所持金を表示するテキスト")]
    public TextMeshProUGUI moneyText;
    [Tooltip("ショップを閉じるボタン")]
    public Button closeButton;

    [Header("机の飾り")]
    [Tooltip("買った商品を飾る親（机の上に置いた空のオブジェクト）")]
    public RectTransform decorationParent;

    public bool IsOpen { get; private set; }

    // 商品IDごとの、初めて買った日（購入が発生条件のイベントの判定に使う）
    private Dictionary<string, int> firstPurchaseDays = new Dictionary<string, int>();

    // 机に飾ってある商品（商品ID → 飾りのオブジェクト）
    private Dictionary<string, GameObject> deskDecorations = new Dictionary<string, GameObject>();

    // 商品IDごとの購入回数
    private Dictionary<string, int> purchaseCounts = new Dictionary<string, int>();

    // 現在ショップに並んでいる行
    private List<ShopItemUI> spawnedRows = new List<ShopItemUI>();

    private Action onClosed;

    void Awake()
    {
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(CloseShop);
        }

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }
    }

    // ==========================================
    // 開閉
    // ==========================================

    // ショップを開く。閉じた時に onClosed が呼ばれる
    public void OpenShop(Action onClosed = null)
    {
        this.onClosed = onClosed;
        IsOpen = true;

        if (shopPanel != null)
        {
            shopPanel.SetActive(true);
        }

        BuildItemList();
        RefreshView();
        ResetScrollPosition();
    }

    // 商品一覧を先頭（左端）までスクロールし直す
    // ※スクロール位置は開き直しても残るので、前日に右端まで送っていると、先頭に並ぶ商品（その日だけの商品など）が画面外に隠れてしまう
    private void ResetScrollPosition()
    {
        if (itemListParent == null)
        {
            return;
        }

        ScrollRect scrollRect = itemListParent.GetComponentInParent<ScrollRect>();
        if (scrollRect == null)
        {
            return;
        }

        // 行を作り直した直後は一覧の幅がまだ古いので、先に並べ直してから位置を戻す
        LayoutRebuilder.ForceRebuildLayoutImmediate(itemListParent as RectTransform);
        scrollRect.StopMovement();
        scrollRect.normalizedPosition = new Vector2(0f, 1f);
    }

    // ショップを閉じる（閉じるボタンから呼ばれる）
    public void CloseShop()
    {
        if (!IsOpen)
        {
            return;
        }
        IsOpen = false;

        if (shopPanel != null)
        {
            shopPanel.SetActive(false);
        }

        // コールバックの中で再びショップを開かれてもいいように、先に空にしてから呼ぶ
        Action callback = onClosed;
        onClosed = null;
        callback?.Invoke();
    }

    // ==========================================
    // 購入
    // ==========================================

    // 商品の購入を試みる。買えたら true を返す
    public bool TryPurchase(ShopItemDetail item)
    {
        var economy = ServiceLocator.Instance.economyManager;
        if (item == null || economy == null || !CanPurchase(item))
        {
            return false;
        }

        if (!economy.TrySpend(item.price))
        {
            return false;
        }

        RecordPurchase(item);
        Debug.Log($"【ショップ】「{item.itemName}」を {item.price}円 で購入。現在の所持金: {economy.currentMoney}円");

        SoundManager.Play(SeType.Purchase);
        return true;
    }

    // お金を払わずに商品を 1 つ買ったことにする（デバッグパネルから呼ばれる。販売期間・上限は無視する）
    public void DebugGrantItem(ShopItemDetail item)
    {
        if (item == null || string.IsNullOrEmpty(item.itemId))
        {
            return;
        }
        RecordPurchase(item);
        Debug.Log($"【デバッグ】「{item.itemName}」を無料で入手しました（{GetPurchaseCount(item.itemId)} 個目）。");
    }

    // 購入履歴に 1 回分を記録し、机に飾る
    private void RecordPurchase(ShopItemDetail item)
    {
        purchaseCounts[item.itemId] = GetPurchaseCount(item.itemId) + 1;
        if (!firstPurchaseDays.ContainsKey(item.itemId))
        {
            firstPurchaseDays.Add(item.itemId, ServiceLocator.Instance.gameManager.currentDay);
        }

        PlaceDeskDecoration(item);
        RefreshView();
    }

    // 買った商品を机に飾る（同じ商品を何度買っても飾るのは1つだけ）
    private void PlaceDeskDecoration(ShopItemDetail item)
    {
        Sprite sprite = item.DeskSprite;
        if (sprite == null || deskDecorations.ContainsKey(item.itemId))
        {
            return;
        }

        if (decorationParent == null)
        {
            Debug.LogWarning($"机の飾りの親がセットされていないため、「{item.itemName}」を飾れません。");
            return;
        }

        GameObject decorationObj = new GameObject($"Decoration_{item.itemId}", typeof(RectTransform), typeof(Image));
        decorationObj.transform.SetParent(decorationParent, false);

        Image image = decorationObj.GetComponent<Image>();
        image.sprite = sprite;
        image.SetNativeSize();
        // 書類のドラッグや照合のクリックを邪魔しないようにする
        image.raycastTarget = false;

        RectTransform rect = decorationObj.GetComponent<RectTransform>();
        rect.anchoredPosition = item.deskPosition;
        rect.localScale = Vector3.one * item.deskScale;

        deskDecorations.Add(item.itemId, decorationObj);
    }

    // 今その商品を買えるか（売り切れておらず、所持金が足りているか）
    public bool CanPurchase(ShopItemDetail item)
    {
        var economy = ServiceLocator.Instance.economyManager;
        if (item == null || economy == null || IsSoldOut(item))
        {
            return false;
        }
        return economy.currentMoney >= item.price;
    }

    // 購入回数の上限に達しているか
    public bool IsSoldOut(ShopItemDetail item)
    {
        return item.maxPurchaseCount > 0 && GetPurchaseCount(item.itemId) >= item.maxPurchaseCount;
    }

    // その商品を初めて買った日（買っていなければ 0）
    public int GetFirstPurchaseDay(string itemId)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            return 0;
        }
        return firstPurchaseDays.TryGetValue(itemId, out int day) ? day : 0;
    }

    // その商品をこれまでに買った回数
    public int GetPurchaseCount(string itemId)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            return 0;
        }
        return purchaseCounts.TryGetValue(itemId, out int count) ? count : 0;
    }

    // 購入済みの商品のうち、指定した種類の効果の合計値を返す
    public int GetTotalEffectValue(ShopEffectType effectType)
    {
        var shopData = GetShopData();
        if (shopData == null)
        {
            return 0;
        }

        int total = 0;
        foreach (var item in shopData.items)
        {
            if (item.effectType == effectType)
            {
                total += item.effectValue * GetPurchaseCount(item.itemId);
            }
        }
        return total;
    }

    // ==========================================
    // セーブ・ロード
    // ==========================================

    // 購入履歴をセーブデータに書き込む
    public void SaveTo(SaveData data)
    {
        data.purchases.Clear();
        foreach (var pair in purchaseCounts)
        {
            data.purchases.Add(new SavedPurchase()
            {
                itemId = pair.Key,
                count = pair.Value,
                firstPurchaseDay = GetFirstPurchaseDay(pair.Key),
            });
        }
    }

    // セーブデータから購入履歴を戻し、机の飾りも置き直す
    public void LoadFrom(SaveData data)
    {
        purchaseCounts.Clear();
        firstPurchaseDays.Clear();
        foreach (var decoration in deskDecorations.Values)
        {
            if (decoration != null)
            {
                Destroy(decoration);
            }
        }
        deskDecorations.Clear();

        var shopData = GetShopData();
        foreach (var purchase in data.purchases)
        {
            if (string.IsNullOrEmpty(purchase.itemId) || purchase.count <= 0)
            {
                continue;
            }

            purchaseCounts[purchase.itemId] = purchase.count;
            firstPurchaseDays[purchase.itemId] = purchase.firstPurchaseDay;

            ShopItemDetail item = (shopData != null) ? shopData.items.Find(i => i.itemId == purchase.itemId) : null;
            if (item == null)
            {
                // 商品データから消された商品でも、購入履歴は残しておく（イベントの判定に使われるため）
                Debug.LogWarning($"セーブデータの商品「{purchase.itemId}」が ShopData に見つかりません。");
                continue;
            }
            PlaceDeskDecoration(item);
        }
    }

    // ==========================================
    // 表示
    // ==========================================

    // 今日買える商品の行を作り直す
    private void BuildItemList()
    {
        foreach (var row in spawnedRows)
        {
            if (row != null)
            {
                // Destroy はフレームの最後まで待つので、それまで古い行が一覧の幅に数えられないように先に隠す
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
        }
        spawnedRows.Clear();

        var shopData = GetShopData();
        if (shopData == null)
        {
            Debug.LogWarning("ShopData が MasterDataManager にセットされていません。");
            return;
        }

        if (itemRowPrefab == null || itemListParent == null)
        {
            Debug.LogWarning("ショップの行プレハブ、または行を並べる親がセットされていません。");
            return;
        }

        int today = ServiceLocator.Instance.gameManager.currentDay;
        foreach (var item in shopData.items)
        {
            if (string.IsNullOrEmpty(item.itemId))
            {
                // IDがないと購入履歴を記録できないので並べない
                Debug.LogWarning($"ショップの商品「{item.itemName}」に itemId が設定されていません。");
                continue;
            }

            if (!item.IsAvailableOn(today))
            {
                continue;
            }

            ShopItemUI row = Instantiate(itemRowPrefab, itemListParent);
            row.Setup(item, OnBuyClicked);
            spawnedRows.Add(row);
        }
    }

    private void OnBuyClicked(ShopItemDetail item)
    {
        TryPurchase(item);
    }

    // 所持金の表示と、各行のボタンの状態を最新にする
    private void RefreshView()
    {
        var economy = ServiceLocator.Instance.economyManager;
        if (moneyText != null && economy != null)
        {
            moneyText.text = $"所持金 : {economy.currentMoney} 円";
        }

        // 1つ買うと所持金が減って他の商品も買えなくなることがあるので、全行を更新する
        foreach (var row in spawnedRows)
        {
            if (row != null)
            {
                row.Refresh();
            }
        }
    }

    private ShopData GetShopData()
    {
        var masterData = ServiceLocator.Instance.masterDataManager;
        return masterData != null ? masterData.shopData : null;
    }
}
