using UnityEngine;
using UnityEngine.EventSystems;

// シュレッダー
public class Shredder : MonoBehaviour, IDropHandler
{
    // ==========================================
    // 自分の上にUIがドロップされた瞬間に呼ばれる
    // ==========================================
    public void OnDrop(PointerEventData eventData)
    {
        // ドロップされたオブジェクト（プレイヤーが掴んでいたもの）を取得
        GameObject droppedObj = eventData.pointerDrag;
        if (droppedObj == null) return;

        // そのオブジェクトが「メモ」かどうかを確認する
        MemoUI memo = droppedObj.GetComponent<MemoUI>();
        
        if (memo != null)
        {
            Debug.Log($"メモ（ID: {memo.memoDetail.memoId}）をシュレッダーにかけました！");
            
            // DocumentManagerに削除を依頼する
            RectTransform myRect = GetComponent<RectTransform>();

            if (ServiceLocator.Instance.documentManager != null)
            {
                // シュレッダーの位置情報（myRect）も一緒に渡す
                ServiceLocator.Instance.documentManager.ShredMemo(memo, myRect);
            }
        }
        else
        {
            // メモ以外の書類（パスポートなど）を入れようとした場合
            ServiceLocator.Instance.notificationManager.ShowLog("それは破棄できない", Color.yellow);
        }
    }
}
