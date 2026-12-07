using UnityEngine;
using TMPro;
using System.Collections;

public class NotificationManager : MonoBehaviour
{
    public Transform logParent;
    
    [Header("ログのプレハブ")]
    [Tooltip("CanvasGroupコンポーネントが付いているプレハブを指定してください")]
    public GameObject logTextPrefab;

    [Header("表示時間")]
    [Tooltip("通常のログが表示されてから消えるまでの秒数")]
    public float displaySeconds = 2.0f;
    [Tooltip("ミスの理由など、読ませたいログが表示されてから消えるまでの秒数")]
    public float longDisplaySeconds = 4.5f;

    // どんなメッセージでも、好きな色で出せる汎用メソッド
    // isLong を true にすると、長めに表示する（ミスの理由など、読み切ってほしい文章用）
    public void ShowLog(string message, Color color, bool isLong = false)
    {
        GameObject logObj = Instantiate(logTextPrefab, logParent);

        // 表示用の部品があれば、色の印も含めて任せる（なければ文字だけ設定する）
        NotificationLogUI logUI = logObj.GetComponent<NotificationLogUI>();
        if (logUI != null)
        {
            logUI.SetMessage(message, color);
        }
        else
        {
            TextMeshProUGUI textMesh = logObj.GetComponentInChildren<TextMeshProUGUI>();
            if (textMesh != null)
            {
                textMesh.text = message;
                textMesh.color = color;
            }
        }

        StartCoroutine(FadeOutAndDestroy(logObj, isLong ? longDisplaySeconds : displaySeconds));
    }

    // 表示したまましばらく待ち、後半でフェードアウトして消す
    private IEnumerator FadeOutAndDestroy(GameObject logObj, float duration)
    {
        // 透明度を操作するためのコンポーネントを取得（なければ追加）
        CanvasGroup canvasGroup = logObj.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = logObj.AddComponent<CanvasGroup>();
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            // 後半の50%の時間を使って、スッと消えていく
            if (t > 0.5f)
            {
                // 1.0 (不透明) から 0.0 (透明) へ
                canvasGroup.alpha = 1f - ((t - 0.5f) * 2f); 
            }

            yield return null;
        }

        Destroy(logObj);
    }    
}
