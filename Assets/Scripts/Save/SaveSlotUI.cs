using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

//--------------------------------------------------------------------
// セーブ・ロード画面のスロット1つ分のUI
//--------------------------------------------------------------------
public class SaveSlotUI : MonoBehaviour
{
    [Header("UIパーツ")]
    [Tooltip("スロットの名前（「オートセーブ」「セーブ 1」など）")]
    public TextMeshProUGUI slotNameText;
    [Tooltip("セーブデータの内容（日数・所持金・日時）")]
    public TextMeshProUGUI infoText;
    [Tooltip("このスロットを選ぶボタン")]
    public Button button;

    private const string AutoSaveName = "オートセーブ";
    private const string EmptyInfo = "データなし";

    // 画面を開くたびに呼ばれる。ボタンが押されたら onClicked にスロット番号を渡す
    public void Setup(int slot, SaveData data, SaveLoadMode mode, Action<int> onClicked)
    {
        bool isAutoSave = (slot == SaveManager.AutoSaveSlot);

        if (slotNameText != null)
        {
            slotNameText.text = isAutoSave ? AutoSaveName : $"セーブ {slot}";
        }

        if (infoText != null)
        {
            infoText.text = (data != null) ? BuildInfoText(data) : EmptyInfo;
        }

        if (button != null)
        {
            // セーブ先にオートセーブは選べないので、押せないボタンを見せずに隠す
            bool isSelectable = !(mode == SaveLoadMode.Save && isAutoSave);
            button.gameObject.SetActive(isSelectable);

            // ロード元にはデータのあるスロットしか選べない
            button.interactable = (mode == SaveLoadMode.Save) || (data != null);

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClicked?.Invoke(slot));
        }
    }

    private string BuildInfoText(SaveData data)
    {
        return $"Day {data.currentDay} 業務終了後　所持金 {data.money} 円\n{data.savedAt}";
    }
}
