using UnityEngine;
using UnityEngine.EventSystems; // クリック判定に必要
using UnityEngine.UI;

//--------------------------------------------------------------------
// 比較するオブジェクト
//--------------------------------------------------------------------
public class InspectableItem : MonoBehaviour, IPointerClickHandler
{
    public InspectCategory category; 
    [HideInInspector] public string value;

    public Image highlightImage; // 選択中の赤枠などを表示するための画像

    private DocumentItemBase parentDocument;
    
    void Awake()
    {
        if (highlightImage != null)
        {
            highlightImage.enabled = false;
        }
        
        parentDocument = GetComponentInParent<DocumentItemBase>();
    }

    // BusinessCardUIなどからデータを流し込む関数
    public void Initialize(InspectCategory setCategory, string setValue)
    {
        category = setCategory;
        value = setValue;
    }

    // プレイヤーがこのUIをクリックした瞬間に呼ばれる
    public void OnPointerClick(PointerEventData eventData)
    {
        // 照合モード中じゃない場合は何もしない
        if (ServiceLocator.Instance.inspectManager != null && 
            !ServiceLocator.Instance.inspectManager.isInspectMode)
        {
            return; 
        }
        if (parentDocument != null && !parentDocument.IsInspectable)
        {
            return; 
        }
        
        // InspectManagerに「自分がクリックされた」と伝える
        ServiceLocator.Instance.inspectManager.OnItemClicked(this);
    }

    // 選ばれている時の見た目を変える
    public void SetHighlight(bool isActive)
    {
        if (highlightImage != null)
        {
            highlightImage.enabled = isActive;
        }
    }
}
