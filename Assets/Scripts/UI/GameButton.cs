using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

//--------------------------------------------------------------------
// ゲーム内で使うボタン（押している間だけ少し縮める）
//--------------------------------------------------------------------
public class GameButton : Button
{
    [Header("押した時の演出")]
    [Tooltip("押している間の大きさ（1 で変化なし）")]
    [Range(0.8f, 1f)]
    public float pressedScale = 0.96f;

    private Vector3 originalScale;
    private bool hasOriginalScale;

    // クリックされた時に呼ばれる。押せる状態の時だけ SE を鳴らす
    public override void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && IsActive() && IsInteractable())
        {
            SoundManager.Play(SeType.ButtonClick);
        }
        base.OnPointerClick(eventData);
    }

    // 状態（通常・ホバー・押下など）が変わった時に呼ばれる
    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        base.DoStateTransition(state, instant);

        // エディタ上で縮めた大きさがシーンに保存されないように、再生中だけ動かす
        if (!Application.isPlaying)
        {
            return;
        }

        if (!hasOriginalScale)
        {
            originalScale = transform.localScale;
            hasOriginalScale = true;
        }

        transform.localScale = state == SelectionState.Pressed ? originalScale * pressedScale : originalScale;
    }
}
