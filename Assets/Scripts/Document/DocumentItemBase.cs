using UnityEngine;

public abstract class DocumentItemBase : MonoBehaviour
{
    public virtual bool IsReturnable => true;
    
    // DragDoc が左側エリアで縮小している状態か
    // ※lossyScale は Canvas Scaler の倍率を含んで画面解像度で変わるので、localScale で判定する
    public virtual bool IsIconSize
    {
        get { return transform.localScale.x < 0.9f; }
    }

    public virtual bool IsDraggable
    {
        get 
        {
            // 確認モード中なら移動不可
            if (ServiceLocator.Instance.inspectManager != null && ServiceLocator.Instance.inspectManager.isInspectMode)
            {
                return false;
            }
            return true;
        }       
    }

    public virtual bool IsInspectable
    {
        get
        {
            // アイコン状態なら照合不可
            if (IsIconSize)
            {
                return false;
            }
            
            // 確認モード以外なら照合不可
            if (ServiceLocator.Instance.inspectManager != null && !ServiceLocator.Instance.inspectManager.isInspectMode)
            {
                return false;
            }

            return true; // 全ての条件をクリアしていれば照合OK
        }
    }
    
    public abstract string GetInspectValue(InspectCategory category);
    
    // 書類を消去するメソッド
    public virtual void DestroyObject()
    {
        Destroy(gameObject);
    }
}
