using UnityEngine;
using UnityEngine.EventSystems;

public class ReturnZone : MonoBehaviour, IDropHandler
{
    public void OnDrop(PointerEventData eventData)
    {
        // 照合モード中は返せない
        if (ServiceLocator.Instance.inspectManager != null && ServiceLocator.Instance.inspectManager.isInspectMode)
        {
            return;
        }
        
        // ドロップされたオブジェクト（ドラッグされていた書類）を取得
        GameObject droppedObj = eventData.pointerDrag;
        if (droppedObj != null)
        {
            // それが書類（IDocumentItem）かどうか確認
            DocumentItemBase docItem = droppedObj.GetComponent<DocumentItemBase>();
            if (docItem != null)
            {
                if (!docItem.IsReturnable)
                {
                    return;
                }
                
                // DocumentManagerに「この書類を返す」と指示する
                ServiceLocator.Instance.documentManager.ReturnSingleDocument(docItem);
                
                Debug.Log("書類を1枚返却しました！");
            }
        }
    }
}
