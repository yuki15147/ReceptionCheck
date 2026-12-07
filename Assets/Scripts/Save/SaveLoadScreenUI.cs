using UnityEngine;
using UnityEngine.UI;
using TMPro;

// セーブ・ロード画面を、どちらの用途で開くか
public enum SaveLoadMode
{
    Save,
    Load,
}

//--------------------------------------------------------------------
// セーブ・ロード画面
// タイトル画面からはロード用、リザルト画面からはセーブ用として開く
//--------------------------------------------------------------------
public class SaveLoadScreenUI : MonoBehaviour
{
    [Header("UI参照")]
    [Tooltip("セーブ・ロード画面のパネル全体")]
    public GameObject panel;
    [Tooltip("画面の見出し（「セーブ」／「ロード」を切り替える）")]
    public TextMeshProUGUI titleText;
    [Tooltip("スロットのUI。上から オートセーブ・セーブ1・セーブ2 の順に3つ登録する")]
    public SaveSlotUI[] slots;
    [Tooltip("画面を閉じるボタン")]
    public Button closeButton;

    private const string SaveTitle = "セーブ";
    private const string LoadTitle = "ロード";

    private SaveLoadMode currentMode;
    private bool isInitialized = false;

    // 画面を開く
    public void Open(SaveLoadMode mode)
    {
        Initialize();
        currentMode = mode;

        if (titleText != null)
        {
            titleText.text = (mode == SaveLoadMode.Save) ? SaveTitle : LoadTitle;
        }

        RefreshSlots();

        if (panel != null)
        {
            panel.SetActive(true);
        }
    }

    // 画面を閉じる（閉じるボタンから呼ばれる）
    public void Close()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    // ※このコンポーネントをパネル自身に付けて非表示にしていると Awake が呼ばれないので、開く時に初期化する
    private void Initialize()
    {
        if (isInitialized)
        {
            return;
        }
        isInitialized = true;

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
        }
    }

    // 各スロットの表示を、ファイルの内容で更新する
    private void RefreshSlots()
    {
        var saveManager = ServiceLocator.Instance.saveManager;
        if (saveManager == null)
        {
            Debug.LogWarning("SaveManager が ServiceLocator にセットされていません。");
            return;
        }

        if (slots == null || slots.Length < SaveManager.SlotCount)
        {
            Debug.LogWarning($"セーブ・ロード画面のスロットUIが {SaveManager.SlotCount} つ登録されていません。");
        }

        for (int slot = 0; slots != null && slot < slots.Length && slot < SaveManager.SlotCount; slot++)
        {
            if (slots[slot] != null)
            {
                slots[slot].Setup(slot, saveManager.ReadSlot(slot), currentMode, OnSlotClicked);
            }
        }
    }

    private void OnSlotClicked(int slot)
    {
        var saveManager = ServiceLocator.Instance.saveManager;
        if (saveManager == null)
        {
            return;
        }

        if (currentMode == SaveLoadMode.Load)
        {
            // 成功するとシーンが読み込み直されるので、この画面も一緒に消える
            saveManager.Load(slot);
            return;
        }

        if (saveManager.SaveManually(slot))
        {
            SoundManager.Play(SeType.Save);
            if (ServiceLocator.Instance.notificationManager != null)
            {
                ServiceLocator.Instance.notificationManager.ShowLog("セーブしました", Color.white);
            }
            RefreshSlots();
        }
    }
}
