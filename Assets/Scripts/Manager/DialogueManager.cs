using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System;

public class DialogueManager : MonoBehaviour
{
    [Header("UIパーツの割り当て")]
    public GameObject dialoguePanel; // 会話ウィンドウの背景
    public TextMeshProUGUI nameText;            // 話者の名前
    public TextMeshProUGUI messageText;         // 会話のテキスト
    public Button interrogateButton; // 尋問ボタン
    [Tooltip("内線確認ボタン。書類の矛盾を見つけた時に尋問ボタンと一緒に出て、相手部署に本当かを確かめる")]
    public Button extensionButton;
    [Tooltip("賄賂を差し出された時に出す「受け取る」ボタン")]
    public Button acceptBribeButton;
    [Tooltip("賄賂を差し出された時に出す「断る」ボタン")]
    public Button declineBribeButton;

    [Header("演出設定")]
    public float typeSpeed = 0.05f;  // 文字が出るスピード
    public float waitTimeBetweenSpeakers = 1.0f; // プレイヤーが喋った後、相手が答えるまでのタメ時間
    public float autoCloseTime = 2.0f;  // 喋り終わった後、ウィンドウが自動で閉じるまでの時間
    [Tooltip("長いセリフを区切って出す時、1区切りを読み終えてから次の区切りを出すまでの時間（秒）")]
    public float pageWaitTime = 1.5f;
    
    private class DialogueRequest
    {
        public string speakerName;
        public string message;
        public Action onComplete; // 読み終わった後のアクション
        public Action onTyped;    // 文字送りが終わった直後のアクション（会話が中断されても必ず1回呼ばれる）
        public bool isLogged;     // ログに記録済みか（電話の後に流し直した時に二重に記録しない）
    }

    private Queue<DialogueRequest> dialogueQueue = new Queue<DialogueRequest>();
    private Coroutine currentDialogueCoroutine;
    // 今表示している会話
    private DialogueRequest currentRequest;

    // 電話の応対中は、客の会話をここで待たせて、電話が終わってから流す
    private Queue<DialogueRequest> heldQueue = new Queue<DialogueRequest>();

    // 電話の応対で客の会話を中断している間か
    public bool IsInterrupted { get; private set; }

    // 会話ウィンドウにセリフを表示している（閉じるのを待っている間も含む）か
    public bool IsPlaying
    {
        get { return currentDialogueCoroutine != null; }
    }

    // 現在尋問対象になっているカテゴリーを記憶
    private InspectCategory currentDiscrepancyCategory; 
    
    // 現在の会話データ
    private VisitorDialogueContainer currentVisitorDialogue;
    // 今の客の会話データ（イベントの日はイベント用の会話。内線確認も尋問と同じデータで答えを決めるために公開する）
    public VisitorDialogueContainer CurrentVisitorDialogue => currentVisitorDialogue;

    // 差し出されている賄賂の金額（受け取るか断るかを選ぶまで控えておく）
    private int pendingBribeAmount;

    private const string DeclineBribeLine = "こういったものは受け取れません。";

    // シーンで置いた会話ウィンドウの位置（客ごとの高さ補正はここからずらす）
    private RectTransform dialoguePanelRect;
    private Vector2 defaultPanelPosition;

    void Awake()
    {
        if (dialoguePanel != null)
        {
            dialoguePanelRect = dialoguePanel.GetComponent<RectTransform>();
            if (dialoguePanelRect != null)
            {
                defaultPanelPosition = dialoguePanelRect.anchoredPosition;
            }
        }


        // 最初はUIを隠しておく
        HideDialogue();
        if (interrogateButton != null)
        {
            interrogateButton.gameObject.SetActive(false);
            interrogateButton.onClick.AddListener(OnInterrogateButtonClicked);
        }
        if (extensionButton != null)
        {
            extensionButton.gameObject.SetActive(false);
            extensionButton.onClick.AddListener(OnExtensionButtonClicked);
        }
        if (acceptBribeButton != null)
        {
            acceptBribeButton.onClick.AddListener(OnAcceptBribeClicked);
        }
        if (declineBribeButton != null)
        {
            declineBribeButton.onClick.AddListener(OnDeclineBribeClicked);
        }
        HideBribeChoice();
    }
    
    // 来訪者の会話データをセットし、挨拶を表示する
    // onGreetingTyped は挨拶の文字送りが終わった時に呼ばれる（挨拶がない客ではすぐに呼ばれる）
    public void SetCurrentVisitorDialogue(VisitorDialogueContainer dialogueData, Action onGreetingTyped = null)
    {
        currentVisitorDialogue = dialogueData;

        if (currentVisitorDialogue != null && !string.IsNullOrEmpty(currentVisitorDialogue.greeting))
        {
            ShowDialogue("来訪者", currentVisitorDialogue.greeting, null, onGreetingTyped);
        }
        else
        {
            onGreetingTyped?.Invoke();
        }
    }

    // --------------------------------------------------------
    // ① 単発の会話（挨拶など）を表示する
    // --------------------------------------------------------
    public void ShowDialogue(string speakerName, string message, Action onComplete = null, Action onTyped = null)
    {
        DialogueRequest request = new DialogueRequest
        {
            speakerName = speakerName,
            message = message,
            onComplete = onComplete,
            onTyped = onTyped
        };

        // 電話の応対中は、電話が終わるまで待たせる
        if (IsInterrupted)
        {
            heldQueue.Enqueue(request);
            return;
        }

        // すぐに上書きせず、順番待ちの列（キュー）に並ばせる
        EnqueueAndPlay(request);
    }

    // 電話の応対中に、電話のセリフを表示する（BeginInterruption の後に使う）
    public void ShowInterruptDialogue(string speakerName, string message)
    {
        EnqueueAndPlay(new DialogueRequest
        {
            speakerName = speakerName,
            message = message
        });
    }

    private void EnqueueAndPlay(DialogueRequest request)
    {
        dialogueQueue.Enqueue(request);

        // もし現在何も喋っていなければ、再生処理をスタートする
        currentDialogueCoroutine ??= StartCoroutine(ProcessDialogueQueue());
    }

    // --------------------------------------------------------
    // 電話の応対による中断
    // --------------------------------------------------------

    // 電話に出た時に呼ばれる。表示中・順番待ちの客の会話を止めて、電話が終わるまで待たせる
    public void BeginInterruption()
    {
        if (IsInterrupted)
        {
            return;
        }

        // 途中で止めたセリフは、電話の後に最初から流し直す（読み終わった後のアクションもその時に実行する）
        if (currentRequest != null)
        {
            heldQueue.Enqueue(currentRequest);
        }
        foreach (var request in dialogueQueue)
        {
            heldQueue.Enqueue(request);
        }
        StopPlayback();

        IsInterrupted = true;
    }

    // 電話が終わった時に呼ばれる。待たせていた客の会話を流す
    public void EndInterruption()
    {
        if (!IsInterrupted)
        {
            return;
        }
        IsInterrupted = false;

        while (heldQueue.Count > 0)
        {
            dialogueQueue.Enqueue(heldQueue.Dequeue());
        }
        if (dialogueQueue.Count > 0)
        {
            currentDialogueCoroutine ??= StartCoroutine(ProcessDialogueQueue());
        }
    }
    
    // キューに溜まった会話を順番に処理していく安全なコルーチン
    private IEnumerator ProcessDialogueQueue()
    {
        dialoguePanel.SetActive(true);

        // キューに会話が残っている限りループし続ける
        while (dialogueQueue.Count > 0)
        {
            var request = dialogueQueue.Dequeue();
            currentRequest = request;
            nameText.text = request.speakerName;
            messageText.text = "";

            // キューに並んだ時点ではなく、実際に表示された会話だけをログに残す
            if (!request.isLogged && ServiceLocator.Instance.dialogueLogManager != null)
            {
                ServiceLocator.Instance.dialogueLogManager.AddEntry(request.speakerName, request.message);
                request.isLogged = true;
            }

            // ウィンドウからはみ出さないよう、3行ごとに区切って1文字ずつ表示する
            List<string> pages = TextPageUtil.SplitIntoPages(messageText, request.message);
            for (int p = 0; p < pages.Count; p++)
            {
                // 2区切り目以降は、前の区切りを読む時間をとってから書き換える
                if (p > 0)
                {
                    yield return new WaitForSeconds(pageWaitTime);
                }

                messageText.text = "";
                foreach (char letter in pages[p])
                {
                    messageText.text += letter;
                    yield return new WaitForSeconds(typeSpeed);
                }
            }

            InvokeOnTyped(request);

            // 次の会話（返答や電話）が控えている場合は短いタメ時間、これが最後の会話なら長く待つ
            float waitTime = (dialogueQueue.Count > 0) ? waitTimeBetweenSpeakers : autoCloseTime;
            yield return new WaitForSeconds(waitTime);
            
            // アクション（後出し書類を出す等）があればここで実行
            request.onComplete?.Invoke();
        }

        // すべての会話を表示し終わったらウィンドウを閉じる
        currentRequest = null;
        currentDialogueCoroutine = null;
        dialoguePanel.SetActive(false);
    }

    // 客の会話を打ち切ってウィンドウを閉じる（客が帰った時など）
    // ※電話の応対中は電話のセリフは止めず、待たせている客の会話だけを捨てる
    public void HideDialogue()
    {
        // 会話が打ち切られても、文字送り後の処理（書類を出す等）が抜けないように控えておく
        List<DialogueRequest> discardedRequests;
        if (IsInterrupted)
        {
            discardedRequests = new List<DialogueRequest>(heldQueue);
            heldQueue.Clear();
        }
        else
        {
            discardedRequests = new List<DialogueRequest>(dialogueQueue);
            if (currentRequest != null)
            {
                discardedRequests.Insert(0, currentRequest);
            }
            StopPlayback();
        }

        foreach (var request in discardedRequests)
        {
            InvokeOnTyped(request);
        }
    }

    // 表示中・順番待ちの会話を止めてウィンドウを閉じる（文字送り後の処理は呼ばない）
    private void StopPlayback()
    {
        dialogueQueue.Clear();
        currentRequest = null;
        if (currentDialogueCoroutine != null)
        {
            StopCoroutine(currentDialogueCoroutine);
            currentDialogueCoroutine = null;
        }

        if (dialoguePanel != null)
        {
            dialoguePanel.SetActive(false);
        }
    }

    // 会話ウィンドウの高さを、シーンで置いた位置から offsetY だけずらす（0 で元の位置に戻る）
    // 立ち絵の顔の位置が客によって違うので、窓口に客が来た時・帰った時に VisitorManager から呼ばれる
    public void SetPanelOffsetY(float offsetY)
    {
        if (dialoguePanelRect == null)
        {
            return;
        }
        dialoguePanelRect.anchoredPosition = defaultPanelPosition + new Vector2(0f, offsetY);
    }

    // 文字送り後のアクションを、1回だけ実行する
    private void InvokeOnTyped(DialogueRequest request)
    {
        // 実行中に再びここへ来ても二重に呼ばれないよう、先に空にしてから呼ぶ
        Action callback = request.onTyped;
        request.onTyped = null;
        callback?.Invoke();
    }

    // --------------------------------------------------------
    // ② 矛盾を発見した時（InspectManagerから呼ばれる）
    // --------------------------------------------------------
    // canUseExtension は内線で確認できる矛盾か（書類どうし・日付の矛盾。ルール違反は false）
    public void ShowInterrogateButton(InspectCategory category, bool canUseExtension = false)
    {
        currentDiscrepancyCategory = category;
        interrogateButton.gameObject.SetActive(true);

        // 同じ客の同じ項目は 1 回だけ確認できる（何度掛けても答えは変わらないため）
        var judgeManager = ServiceLocator.Instance.judgeManager;
        bool hasChecked = judgeManager != null && judgeManager.HasCheckedByExtension(category);
        // 内線確認は決まった日から解禁される
        var phoneManager = ServiceLocator.Instance.phoneManager;
        bool isUnlocked = phoneManager != null && phoneManager.IsExtensionUnlocked;
        if (extensionButton != null)
        {
            extensionButton.gameObject.SetActive(canUseExtension && !hasChecked && isUnlocked);
        }
    }

    // 尋問ボタンと内線確認ボタンをまとめて隠す
    public void HideInterrogateButton()
    {
        interrogateButton.gameObject.SetActive(false);
        if (extensionButton != null)
        {
            extensionButton.gameObject.SetActive(false);
        }
    }

    // --------------------------------------------------------
    // ③ 尋問ボタンが押された時の処理
    // --------------------------------------------------------
    private void OnInterrogateButtonClicked()
    {
        // 言い訳を聞いてから内線で確かめられるように、内線確認ボタンは残す
        interrogateButton.gameObject.SetActive(false);
        TriggerInterrogation(currentDiscrepancyCategory);
    }

    // 内線確認ボタンが押された時の処理
    private void OnExtensionButtonClicked()
    {
        if (ServiceLocator.Instance.phoneManager == null)
        {
            return;
        }
        if (ServiceLocator.Instance.phoneManager.CallExtension(currentDiscrepancyCategory))
        {
            HideInterrogateButton();
        }
    }

    // プレイヤーが質問し、来訪者が答える一連の流れ
    private void TriggerInterrogation(InspectCategory category)
    {
        if (currentVisitorDialogue == null)
        {
            return;
        }

        if (ServiceLocator.Instance.visitorManager != null)
        {
            ServiceLocator.Instance.visitorManager.canCallSecurity = true;
        }

        string playerQuestion = string.Empty;
        string visitorAnswer = string.Empty;

        var specificDialogue = currentVisitorDialogue.GetInterrogation(category);
        if (specificDialogue != null)
        {
            playerQuestion = specificDialogue.playerQuestion;
            visitorAnswer = specificDialogue.visitorAnswer;
        }
        else
        {
            playerQuestion = currentVisitorDialogue.defaultQuestion;
            visitorAnswer = currentVisitorDialogue.defaultAnswer;
        }

        // プレイヤーの質問をキューに登録
        ShowDialogue("あなた", playerQuestion);

        // 来訪者の返答をキューに登録し、読み終わった時のアクションもセット
        ShowDialogue("来訪者", visitorAnswer, () => 
        {
            if (specificDialogue != null)
            {
                ExecuteAction(specificDialogue);
            }
        });
    }
    
    // --------------------------------------------------------
    // ④ 賄賂を受け取るか断るか
    // --------------------------------------------------------
    private void ShowBribeChoice(int amount)
    {
        if (acceptBribeButton == null || declineBribeButton == null)
        {
            // 選ぶ手段がないまま受け取らせると、本人の意思でないのに監査で解雇になってしまうので、断った扱いにする
            Debug.LogWarning("DialogueManager に賄賂の「受け取る」「断る」ボタンが設定されていないため、賄賂は断った扱いにします。");
            return;
        }

        pendingBribeAmount = amount;
        acceptBribeButton.gameObject.SetActive(true);
        declineBribeButton.gameObject.SetActive(true);
    }

    // 賄賂を差し出されて、「受け取る」「断る」を選ぶのを待っているか
    public bool IsBribeChoiceShown => acceptBribeButton != null && acceptBribeButton.gameObject.activeSelf;

    // 今の客の、賄賂を差し出す尋問を返す（なければ null）
    public InterrogationData FindBribeInterrogation()
    {
        if (currentVisitorDialogue == null)
        {
            return null;
        }
        return currentVisitorDialogue.interrogationList.Find(x => x.actionType == InterrogationActionType.OfferBribe);
    }

    // 賄賂を差し出す尋問をする（自動プレイから呼ばれる。その項目の矛盾を見つけて尋問ボタンを押した時と同じ）
    // ※矛盾を見つけたかは確かめない。尋問できたら true
    public bool DebugInterrogateForBribe()
    {
        InterrogationData bribeData = FindBribeInterrogation();
        if (bribeData == null)
        {
            return false;
        }
        currentDiscrepancyCategory = bribeData.category;
        HideInterrogateButton();
        TriggerInterrogation(bribeData.category);
        return true;
    }

    // 差し出されている賄賂を受け取る・断る（自動プレイから呼ばれる。ボタンを押した時と同じ）
    public void DebugChooseBribe(bool isAccepting)
    {
        if (!IsBribeChoiceShown)
        {
            return;
        }
        if (isAccepting)
        {
            OnAcceptBribeClicked();
        }
        else
        {
            OnDeclineBribeClicked();
        }
    }

    // 客が帰った時などに、選ばれないままの賄賂を取り下げる
    public void HideBribeChoice()
    {
        pendingBribeAmount = 0;
        if (acceptBribeButton != null)
        {
            acceptBribeButton.gameObject.SetActive(false);
        }
        if (declineBribeButton != null)
        {
            declineBribeButton.gameObject.SetActive(false);
        }
    }

    private void OnAcceptBribeClicked()
    {
        int amount = pendingBribeAmount;
        HideBribeChoice();

        Debug.Log($"【賄賂】{amount} 円を受け取った");
        if (ServiceLocator.Instance.economyManager != null)
        {
            ServiceLocator.Instance.economyManager.AcceptBribe(amount);
        }
    }

    private void OnDeclineBribeClicked()
    {
        HideBribeChoice();

        Debug.Log("【賄賂】受け取りを断った");
        ShowDialogue("あなた", DeclineBribeLine);
    }

    // アクションを実際に起こす処理
    private void ExecuteAction(InterrogationData dialogue)
    {
        if (dialogue == null)
        {
            return;
        }

        // ServiceLocatorから現在の客を取得
        VisitorInfo currentVisitor = ServiceLocator.Instance.visitorManager.CurrentVisitor;

        switch (dialogue.actionType)
        {
            case InterrogationActionType.HandOverDocument:
                // 後出し書類を生成して机に落とす
                if (ServiceLocator.Instance.documentManager != null)
                {
                    ServiceLocator.Instance.documentManager.SpawnHiddenDocument(currentVisitor, dialogue.hiddenDocumentType);
                }
                break;

            case InterrogationActionType.OfferBribe:
                // 受け取るかはプレイヤーが選ぶ（受け取ると、監査の日に発覚して解雇になる）
                ShowBribeChoice(dialogue.bribeAmount);
                break;

            default:
                break;
        }
    }
}
