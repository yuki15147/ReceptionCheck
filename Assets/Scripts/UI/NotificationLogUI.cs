using TMPro;
using UnityEngine;
using UnityEngine.UI;

//--------------------------------------------------------------------
// 机の上に出す通知（ペナルティ・賄賂など）1 件分の表示
//--------------------------------------------------------------------
public class NotificationLogUI : MonoBehaviour
{
    [Header("UIパーツの割り当て")]
    [Tooltip("通知の文章")]
    public TextMeshProUGUI messageText;
    [Tooltip("左端の色の印。通知の色（赤＝ペナルティ、緑＝収入など）で塗る")]
    public Image accentImage;

    [Header("見た目")]
    [Tooltip("文字を白に寄せる割合。原色のままだと暗い背景の上で読みにくいので、少し明るくする（0 で通知の色のまま）")]
    [Range(0f, 1f)]
    public float textWhiteBlend = 0.3f;

    // 文章と色を設定する（NotificationManager から呼ばれる）
    public void SetMessage(string message, Color color)
    {
        if (messageText != null)
        {
            messageText.text = message;
            messageText.color = Color.Lerp(color, Color.white, textWhiteBlend);
        }
        if (accentImage != null)
        {
            accentImage.color = color;
        }
    }
}
