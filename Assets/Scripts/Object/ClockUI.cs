using UnityEngine;
using TMPro;

public class ClockUI : MonoBehaviour
{
    public TextMeshProUGUI timeText;
    public InspectableItem clockInspectItem;

    [Header("日付")]
    [Tooltip("今日の日付の表示（未設定なら表示しない）")]
    public TextMeshProUGUI dateText;
    [Tooltip("今日の日付の照合項目（作業日・有効期限との照合に使う）")]
    public InspectableItem dateInspectItem;

    private int shownDay = -1; // いま表示している日付が何日目のものか（-1 = まだ表示していない）

    void Update()
    {
        if (ServiceLocator.Instance.backgroundTimeManager != null)
        {
            // 時間の文字列を取得して表示
            string timeStr = ServiceLocator.Instance.backgroundTimeManager.GetGameTimeStr();
            timeText.text = timeStr;

            // 照合アイテムに現在の時刻をセットし続ける
            if (clockInspectItem != null)
            {
                clockInspectItem.category = InspectCategory.CurrentTime;
                clockInspectItem.value = timeStr;
            }
        }

        // 日付は日が変わった時だけ更新する（毎フレーム日付設定を調べ直さないように）
        var gameManager = ServiceLocator.Instance.gameManager;
        if (gameManager != null && gameManager.currentDay != shownDay)
        {
            shownDay = gameManager.currentDay;
            int today = gameManager.TodayDateSerial;

            if (dateText != null)
            {
                dateText.text = TimeUtil.FormatDate(today);
            }

            // 日付の照合値は通算日数で持つ（表示は月日だが、比較は数値で行う）
            if (dateInspectItem != null)
            {
                dateInspectItem.category = InspectCategory.CurrentDate;
                dateInspectItem.value = today.ToString();
            }
        }
    }
}
