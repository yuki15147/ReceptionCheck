using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

//--------------------------------------------------------------------
// エンディングの収集状況を見る画面
// タイトル画面から開く。見たエンディングは名前を、見ていないものは「？？？」を出す
//--------------------------------------------------------------------
public class EndingGalleryScreenUI : MonoBehaviour
{
    [Header("UI参照")]
    [Tooltip("エンディング一覧画面のパネル全体")]
    public GameObject panel;
    [Tooltip("行を並べる親（Vertical Layout Group などを付けておく）")]
    public Transform rowParent;
    [Tooltip("1行分のプレハブ（EndingGalleryRowUI を付けたもの）")]
    public EndingGalleryRowUI rowPrefab;
    [Tooltip("見た数の表示（「2 / 5」など。なくてもよい）")]
    public TextMeshProUGUI progressText;
    [Tooltip("画面を閉じるボタン")]
    public Button closeButton;

    private readonly List<EndingGalleryRowUI> rows = new List<EndingGalleryRowUI>();
    private bool isInitialized = false;

    // 画面を開く（タイトル画面のボタンから呼ばれる）
    public void Open()
    {
        Initialize();
        RefreshRows();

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

    // 全エンディングの行を、見た記録に合わせて作り直す
    private void RefreshRows()
    {
        var masterData = ServiceLocator.Instance.masterDataManager;
        if (masterData == null || masterData.scenarioScheduleData == null)
        {
            Debug.LogWarning("エンディング一覧：ScenarioScheduleData が MasterDataManager にセットされていません。");
            return;
        }
        if (rowPrefab == null || rowParent == null)
        {
            Debug.LogWarning("エンディング一覧：行のプレハブか、並べる親がセットされていません。");
            return;
        }

        List<EndingListItem> endings = masterData.scenarioScheduleData.GetAllEndings();

        // 足りない分だけ行を作り、余った行は隠す（開くたびに作り直さず使い回す）
        while (rows.Count < endings.Count)
        {
            rows.Add(Instantiate(rowPrefab, rowParent));
        }

        int seenCount = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            bool isUsed = i < endings.Count;
            rows[i].gameObject.SetActive(isUsed);
            if (!isUsed)
            {
                continue;
            }

            bool isSeen = EndingRecord.HasSeen(endings[i].endingId);
            if (isSeen)
            {
                seenCount++;
            }
            rows[i].Setup(i + 1, endings[i], isSeen); // 番号は 1 から
        }

        if (progressText != null)
        {
            progressText.text = $"{seenCount} / {endings.Count}";
        }
    }
}
