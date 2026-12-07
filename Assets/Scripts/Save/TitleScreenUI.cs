using UnityEngine;
using UnityEngine.UI;

//--------------------------------------------------------------------
// タイトル画面
// 「はじめから」「つづきから」「エンディング」「終了」を選ぶ
//--------------------------------------------------------------------
public class TitleScreenUI : MonoBehaviour
{
    [Header("UI参照")]
    [Tooltip("タイトル画面のパネル全体")]
    public GameObject panel;
    [Tooltip("「はじめから」のボタン")]
    public Button newGameButton;
    [Tooltip("「つづきから」のボタン（セーブデータがない時は押せなくなる）")]
    public Button continueButton;
    [Tooltip("「終了」のボタン（なくてもよい）")]
    public Button quitButton;
    [Tooltip("「エンディング」のボタン（なくてもよい）。エンディングを 1 つでも見るまでは出さない")]
    public Button endingGalleryButton;
    [Tooltip("タイトル画面の背景。見たエンディングに応じて、ScenarioSchedule で設定した画像に差し替える（なければ差し替えない）")]
    public Image backgroundImage;

    [Header("連携する画面")]
    [Tooltip("「つづきから」で開くセーブ・ロード画面")]
    public SaveLoadScreenUI saveLoadScreen;
    [Tooltip("「エンディング」で開くエンディング一覧画面")]
    public EndingGalleryScreenUI endingGalleryScreen;

    private bool isInitialized = false;
    private Sprite defaultBackgroundSprite; // シーンで最初に設定されていた背景（どのエンディングも見ていない時に使う）

    // タイトル画面を表示する（ゲーム起動時に GameManager から呼ばれる）
    public void Show()
    {
        Initialize();
        ApplyEndingBackground();

        var saveManager = ServiceLocator.Instance.saveManager;
        if (continueButton != null)
        {
            continueButton.interactable = (saveManager != null && saveManager.HasAnySaveData());
        }
        if (endingGalleryButton != null)
        {
            // エンディングの存在自体を最初は見せないように、押せないボタンではなく隠す
            endingGalleryButton.gameObject.SetActive(EndingRecord.HasSeenAny());
        }

        if (panel != null)
        {
            panel.SetActive(true);
        }
    }

    public void Hide()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    // ※このコンポーネントをパネル自身に付けて非表示にしていると Awake が呼ばれないので、表示する時に初期化する
    private void Initialize()
    {
        if (isInitialized)
        {
            return;
        }
        isInitialized = true;

        if (backgroundImage != null)
        {
            defaultBackgroundSprite = backgroundImage.sprite;
        }

        if (newGameButton != null)
        {
            newGameButton.onClick.AddListener(OnNewGameClicked);
        }
        if (continueButton != null)
        {
            continueButton.onClick.AddListener(OnContinueClicked);
        }
        if (quitButton != null)
        {
            quitButton.onClick.AddListener(OnQuitClicked);
        }
        if (endingGalleryButton != null)
        {
            endingGalleryButton.onClick.AddListener(OnEndingGalleryClicked);
        }
    }

    // 見たエンディング・イベントのシナリオに応じて背景を差し替える（どれも見ていなければ元の背景に戻す）
    private void ApplyEndingBackground()
    {
        if (backgroundImage == null)
        {
            return;
        }

        Sprite endingSprite = null;
        var masterData = ServiceLocator.Instance.masterDataManager;
        if (masterData != null && masterData.scenarioScheduleData != null)
        {
            endingSprite = masterData.scenarioScheduleData.GetTitleBackground(EndingRecord.HasSeen, ScenarioRecord.HasSeen);
        }
        backgroundImage.sprite = endingSprite != null ? endingSprite : defaultBackgroundSprite;
    }

    private void OnNewGameClicked()
    {
        ServiceLocator.Instance.gameManager.StartNewGame();
    }

    private void OnContinueClicked()
    {
        if (saveLoadScreen == null)
        {
            Debug.LogWarning("タイトル画面にセーブ・ロード画面がセットされていません。");
            return;
        }
        saveLoadScreen.Open(SaveLoadMode.Load);
    }

    private void OnEndingGalleryClicked()
    {
        if (endingGalleryScreen == null)
        {
            Debug.LogWarning("タイトル画面にエンディング一覧画面がセットされていません。");
            return;
        }
        endingGalleryScreen.Open();
    }

    private void OnQuitClicked()
    {
        // ※エディタの再生中は何も起きない（ビルドしたゲームでだけ終了する）
        Application.Quit();
    }
}
