using UnityEngine;
using UnityEngine.UI;
using TMPro;

//--------------------------------------------------------------------
// エンディング一覧の1行分のUI
//--------------------------------------------------------------------
public class EndingGalleryRowUI : MonoBehaviour
{
    [Header("UIパーツ")]
    [Tooltip("エンディングの名前（見ていなければヒントか「？？？」）")]
    public TextMeshProUGUI nameText;
    [Tooltip("エンディングの番号（「No.1」など。なくてもよい）")]
    public TextMeshProUGUI numberText;
    [Tooltip("見た後に出す画像（なくてもよい）。見ていない・画像がない時は隠す")]
    public Image thumbnailImage;
    [Tooltip("見ていない時に出す鍵マークなど（なくてもよい）")]
    public GameObject lockedMark;

    [Header("見た目")]
    [Tooltip("見ていないエンディングの文字色")]
    public Color unseenTextColor = new Color(0.5f, 0.5f, 0.5f);

    private const string UnknownName = "？？？";

    private Color seenTextColor;
    private bool hasSavedColor = false;

    // 一覧を開くたびに呼ばれる。number は 1 から数えた番号
    public void Setup(int number, EndingListItem item, bool isSeen)
    {
        if (nameText != null)
        {
            // 行を使い回しても見た時の色に戻せるように、最初の色を控えておく
            if (!hasSavedColor)
            {
                seenTextColor = nameText.color;
                hasSavedColor = true;
            }

            string unseenText = string.IsNullOrEmpty(item.unseenHint) ? UnknownName : item.unseenHint;
            nameText.text = isSeen ? item.displayName : unseenText;
            nameText.color = isSeen ? seenTextColor : unseenTextColor;
        }

        if (numberText != null)
        {
            numberText.text = $"No.{number}";
        }

        if (thumbnailImage != null)
        {
            bool hasThumbnail = isSeen && item.thumbnail != null;
            thumbnailImage.gameObject.SetActive(hasThumbnail);
            if (hasThumbnail)
            {
                thumbnailImage.sprite = item.thumbnail;
            }
        }

        if (lockedMark != null)
        {
            lockedMark.SetActive(!isSeen);
        }
    }
}
