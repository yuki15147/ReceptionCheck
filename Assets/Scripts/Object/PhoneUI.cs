using UnityEngine;
using UnityEngine.EventSystems;

public class PhoneUI : MonoBehaviour, IPointerClickHandler
{
    private Vector3 basePosition;

    void Start()
    {
        // ゲーム開始時（Sceneに配置されている）の座標を記憶する
        basePosition = transform.localPosition;
    }
    
    public void OnPointerClick(PointerEventData eventData)
    {
        if (ServiceLocator.Instance.inspectManager != null && 
            ServiceLocator.Instance.inspectManager.isInspectMode)
        {
            // 照合モード中は何もしない
            return; 
        }
        
        var phoneManager = ServiceLocator.Instance.phoneManager;

        if (phoneManager.currentState == PhoneManager.PhoneState.Ringing)
        {
            // 着信中なら、電話に出る
            phoneManager.AnswerPhone();
        }
        else if (phoneManager.currentState == PhoneManager.PhoneState.Idle)
        {
                    
            if (ServiceLocator.Instance.visitorManager != null && 
                !ServiceLocator.Instance.visitorManager.canCallSecurity)
            {
                // 汎用ログシステムを使って警告を出す
                if (ServiceLocator.Instance.notificationManager != null)
                {
                    ServiceLocator.Instance.notificationManager.ShowLog("今は警備員を呼ぶ理由がない", Color.yellow);
                }
                return; 
            }
            
            // 待機中なら、警備員を呼ぶ（発信する）
            // ※本家のように、矛盾を指摘した後だけ電話のフタが開く（押せるようになる）仕様にするのも面白いです
            phoneManager.CallSecurity();
        }
    }

    void Update()
    {
        // 演出：着信中なら電話の画像を震わせる
        var phoneManager = ServiceLocator.Instance.phoneManager;
        if (phoneManager != null && phoneManager.currentState == PhoneManager.PhoneState.Ringing)
        {
            
            transform.localPosition = basePosition + new Vector3(Mathf.Sin(Time.time * 30f) * 5f, 0, 0); // ブルブル震える
        }
        else
        {
            transform.localPosition = basePosition;
        }
    }
}
