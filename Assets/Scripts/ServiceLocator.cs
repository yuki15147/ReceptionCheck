using UnityEngine;

public class ServiceLocator : MonoBehaviour
{
    // どこからでも「ServiceLocator.Instance」でアクセス可能にする
    public static ServiceLocator Instance { get; private set; }

    // 各マネージャーへの参照
    [Header("Managers")]
    public GameManager  gameManager;
    public MasterDataManager masterDataManager;
    public DocumentManager documentManager;
    public JudgeManager judgeManager;
    public VisitorManager visitorManager;
    public InspectManager inspectManager;
    public DialogueManager dialogueManager;
    public BackgroundTimeManager backgroundTimeManager;
    public RuleManager ruleManager;
    public PhoneManager phoneManager;
    public EconomyManager economyManager;
    public NotificationManager notificationManager;
    public ScenarioManager scenarioManager;
    public ShopManager shopManager;
    public GameEventManager gameEventManager;
    public SystemFlagManager systemFlagManager;
    public SaveManager saveManager;
    public DialogueLogManager dialogueLogManager;
    public TutorialManager tutorialManager;
    public SoundManager soundManager;

    void Awake()
    {
        // ロードやタイトルへ戻る時はシーンを読み込み直すので、シーンごとに作り直して最新のものを使う
        // ※DontDestroyOnLoad で残すと、破棄された古いマネージャーを指したままになる
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
