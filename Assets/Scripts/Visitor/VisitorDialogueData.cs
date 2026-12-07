using UnityEngine;
using System.Collections.Generic;

// 会話後のアクション定義
public enum InterrogationActionType
{
    None,               // 何もしない
    HandOverDocument,   // 後出し書類を出す
    OfferBribe          // 賄賂を渡す
}

[System.Serializable]
public class InterrogationData
{
    [Tooltip("どのカテゴリーの矛盾に対する会話か")]
    public InspectCategory category;
    
    [Tooltip("審査官の質問")]
    [TextArea(2, 3)] // エディタで長文を書きやすくする属性
    public string playerQuestion;
    
    [Tooltip("来訪者の言い訳")]
    [TextArea(2, 3)]
    public string visitorAnswer;
    
    [Header("会話後の特殊アクション")]
    public InterrogationActionType actionType;
    
    [Tooltip("HandOverDocumentの場合、どの書類を出すか")]
    public DocumentType hiddenDocumentType;
    
    [Tooltip("OfferBribeの場合、いくらもらえるか（※マイナスにすれば罰金も可能）")]
    public int bribeAmount;

    [Header("内線で確認した時")]
    [Tooltip("チェックを入れると、内線で相手部署に確認すればこの矛盾は問題なし（記入ミス・異動など）と分かり、通してよくなる。" +
             "入れなければ、内線では確認が取れず、今まで通り追い返すのが正解")]
    public bool isClearedByExtension;

    [Tooltip("内線の相手の答え。空なら決まり文句を使う")]
    [TextArea(2, 3)]
    public string extensionAnswer;
}

[System.Serializable]
public class VisitorDialogueContainer
{
    [Tooltip("固有のID")]
    public string id;

    [Header("基本のセリフ")]
    [TextArea(2, 3)] public string greeting;

    [Header("汎用の会話（専用のセリフがない時用）")]
    [TextArea(2, 3)] public string defaultQuestion;
    [TextArea(2, 3)] public string defaultAnswer;

    [Header("カテゴリー別の専用の尋問・言い訳")]
    public List<InterrogationData> interrogationList = new List<InterrogationData>();

    public InterrogationData GetInterrogation(InspectCategory category)
    {
        return interrogationList.Find(x => x.category == category);
    }
}

[CreateAssetMenu(fileName = "NewDialogueMasterData", menuName = "MasterData/DialogueMasterData")]
public class VisitorDialogueData : ScriptableObject
{
    [Tooltip("全来訪者の会話データをここに並べて管理します")]
    public List<VisitorDialogueContainer> allDialogues = new List<VisitorDialogueContainer>();

    // IDを元に、特定の来訪者の会話データを検索して返す関数
    public VisitorDialogueContainer GetDialogueById(string id)
    {
        VisitorDialogueContainer result = allDialogues.Find(x => x.id == id);
        
        if (result == null)
        {
            Debug.LogWarning($"会話ID: '{id}' がマスターデータ内に見つかりません！");
        }
        return result;
    }
    
    private void Reset()
    {
        // アセットが新規作成された時、自動的に「初期値入りのテンプレ」を1つ追加する
        allDialogues.Clear();
        allDialogues.Add(new VisitorDialogueContainer()
        {
            id = "NewVisitor",
            greeting = "いつもお世話になっております。",
            defaultQuestion = "この書類には矛盾があります。どういうことでしょうか？",
            defaultAnswer = "すみません、単なる記入ミスです。問題ないでしょう？"
        });
    }
}
