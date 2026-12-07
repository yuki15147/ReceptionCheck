using TMPro;
using UnityEngine;
using UnityEngine.UI;

//--------------------------------------------------------------------
// 会話ウィンドウの話者名の下地（名前が空の時は下地も隠す）
//--------------------------------------------------------------------
[RequireComponent(typeof(Image))]
public class NamePlateUI : MonoBehaviour
{
    [Tooltip("話者名のテキスト（この下地の子に置く）")]
    public TextMeshProUGUI nameText;

    private Image plateImage;

    private void Awake()
    {
        plateImage = GetComponent<Image>();
    }

    // 名前は各マネージャーが直接書き換えるので、毎フレーム見て下地の表示を合わせる
    private void LateUpdate()
    {
        if (nameText == null || plateImage == null)
        {
            return;
        }

        bool hasName = !string.IsNullOrWhiteSpace(nameText.text);
        if (plateImage.enabled != hasName)
        {
            plateImage.enabled = hasName;
        }
    }
}
