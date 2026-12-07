using UnityEngine;

public class BadgeDispenser : MonoBehaviour
{
    [Header("生成するバッジのプレハブ")]
    public GuestBadgeUI blueBadgePrefab;
    public GuestBadgeUI redBadgePrefab;
    [Tooltip("VIP用（金）の入館証")]
    public GuestBadgeUI goldBadgePrefab;

    [Header("生成する場所（机の上など）")]
    public Transform spawnPoint;

    // 現在机に出しているバッジ（1枚しか出せないようにする）
    private GuestBadgeUI currentBadge;

    // 青ボタンを押した時
    public void DispenseBlueBadge() { SpawnBadge(blueBadgePrefab); }
    // 赤ボタンを押した時
    public void DispenseRedBadge() { SpawnBadge(redBadgePrefab); }
    // 金ボタンを押した時
    public void DispenseGoldBadge() { SpawnBadge(goldBadgePrefab); }

    private void SpawnBadge(GuestBadgeUI prefab)
    {
        if (prefab == null)
        {
            Debug.LogWarning("入館証のプレハブが BadgeDispenser に設定されていません！");
            return;
        }

        // すでにバッジが出ていて、かつ押したボタンと同じ色のバッジなら
        if (currentBadge != null && currentBadge.badgeColor == prefab.badgeColor)
        {
            // バッジを消す
            RemoveCurrentBadge();
            ServiceLocator.Instance.documentManager.NotifyBadgeWithdrawn();
            return;
        }

        // 違う色のバッジが出ている場合は古いものを消す
        if (currentBadge != null)
        {
            RemoveCurrentBadge();
        }

        // 新しいバッジを生成
        currentBadge = Instantiate(prefab, spawnPoint);
        SoundManager.Play(SeType.BadgeDispense);

        // 少しズラして生成するなどの演出も可能です
        RectTransform rect = currentBadge.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchoredPosition = Vector2.zero;
            ServiceLocator.Instance.documentManager.currentDocumentItems.Add(currentBadge);
        }
    } 
    
    // バッジを消す処理
    private void RemoveCurrentBadge()
    {
        if (currentBadge != null)
        {
            if (ServiceLocator.Instance.documentManager.currentDocumentItems.Contains(currentBadge))
            {
                ServiceLocator.Instance.documentManager.currentDocumentItems.Remove(currentBadge);
            }
            Destroy(currentBadge.gameObject);
            currentBadge = null; // 参照をリセットする
        }
    }
}
