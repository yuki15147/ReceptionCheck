using UnityEngine;
using System.Collections.Generic;

// チュートリアル中に枠で囲んで見せる、机まわりの場所
public enum TutorialHighlightTarget
{
    None,             // 囲まない
    AppointmentBook,  // アポイント帳
    ManualBook,       // マニュアル本
    InspectButton,    // 照合モードのボタン
    BadgeDispenser,   // 入館証ディスペンサー
    ReturnZone,       // 書類を返す場所
    Phone,            // 電話
    SecurityButton,   // 警備員呼び出しボタン
    Shredder,         // シュレッダー
    Clock,            // 時計
    WaitingCount,     // ロビーで待っている人数の表示
    LogButton,        // 会話ログを開くボタン
}

// チュートリアルのセリフ1件分
[System.Serializable]
public class TutorialStep
{
    [Tooltip("話す人の名前（空ならチュートリアル全体の名前を使う）")]
    public string speakerName;

    [TextArea(3, 5)]
    public string message;

    [Tooltip("話す人の立ち絵（空ならチュートリアル全体の立ち絵を使う）")]
    public Sprite characterSprite;

    [Tooltip("このセリフの間、枠で囲んで見せる場所")]
    public TutorialHighlightTarget highlightTarget = TutorialHighlightTarget.None;
}

//--------------------------------------------------------------------
// 先輩が仕事を教えるチュートリアルのマスターデータ
//--------------------------------------------------------------------
[CreateAssetMenu(fileName = "TutorialData", menuName = "MasterData/TutorialData")]
public class TutorialData : ScriptableObject
{
    [Header("再生する日")]
    [Tooltip("何日目の業務開始前に再生するか")]
    public int day = 1;

    [Header("先輩")]
    [Tooltip("セリフごとに名前を指定しなかった時の名前")]
    public string defaultSpeakerName = "先輩";

    [Tooltip("セリフごとに立ち絵を指定しなかった時の立ち絵（なければ空）")]
    public Sprite defaultCharacterSprite;

    [Header("セリフ")]
    public List<TutorialStep> steps = new List<TutorialStep>();

    // 新規作成時に、テンプレのセリフを入れる
    private void Reset()
    {
        ResetStepsToTemplate();
    }

    // セリフを、初日の業務（ルールは予約必須・入館証必須）に沿ったテンプレに戻す
    // ※Inspector の右上のメニューから実行できる。名前・立ち絵・再生する日はそのまま残す
    [ContextMenu("セリフをテンプレートに戻す")]
    private void ResetStepsToTemplate()
    {
        steps = new List<TutorialStep>
        {
            Step("おはよう！今日から受付に入る新人さんだよね。業務が始まる前に、ひととおり教えておくね。"),
            Step("まずはアポイント帳。今日来る予定のお客さんの名前とアポイントの時間が載ってるよ。", TutorialHighlightTarget.AppointmentBook),
            Step("こっちはマニュアル。守らなきゃいけないルールが載ってる。ルールは日によって増えたり変わったりするから、毎朝確認してね。", TutorialHighlightTarget.ManualBook),
            Step("今日のルールは 2 つ。予約のない人は通さないこと。それから、通す人には必ず入館証を渡すこと。", TutorialHighlightTarget.ManualBook),
            Step("お客さんはロビーで受付票を取って、順番に窓口へ来るよ。ロビーで待ってる人数はここに出る。", TutorialHighlightTarget.WaitingCount),
            Step("長く待たせるとお給料が減るし、待たせすぎると帰っちゃう。数字が赤くなったら急いでね。", TutorialHighlightTarget.WaitingCount),
            Step("窓口に来たお客さんは、名刺なんかの書類を机に出してくれる。受付票も一緒に出てくるけど、これはロビーの機械が出す物だから返さなくていいよ。"),
            Step("この照合ボタンで照合モードに入って、項目を 2 つ選ぶと、食い違いがないか確かめられる。やめる時は右クリックね。", TutorialHighlightTarget.InspectButton),
            Step("たとえば名刺の名前とアポイント帳を選べば、予約があるか分かる。アポイント帳の時間と受付票の時刻を比べれば、遅刻も分かるよ。"),
            Step("食い違いが見つかったら尋問ボタンが出る。お客さんに理由を聞いてから、通すかどうか決めるんだ。"),
            Step("通していいお客さんには入館証を渡す。一般の方は青、業者さんは赤、VIP は金。色を間違えるとペナルティだから気をつけて。", TutorialHighlightTarget.BadgeDispenser),
            Step("確認が終わったら、書類と入館証をここに置いてお客さんに返す。通さない人には、入館証を渡さずに書類だけ返そう。", TutorialHighlightTarget.ReturnZone),
            Step("電話が鳴ったらすぐに出てね。放っておくとペナルティ。上からの指示はメモになって机に残るよ。", TutorialHighlightTarget.Phone),
            Step("メモの名前とお客さんの名前を照合すれば、予約の取り消しなんかにも気づける。いらなくなったメモはシュレッダーへ。お客さんの書類は入れちゃだめだよ。", TutorialHighlightTarget.Shredder),
            Step("尋問しても怪しい人は、この電話で警備員を呼んでね。尋問する前は呼べないし、普通のお客さんに使ったら大問題だよ。", TutorialHighlightTarget.SecurityButton),
            Step("業務は 9 時から 17 時まで。窓口にもロビーにも誰もいない時は、早送りで時間を進められるよ。", TutorialHighlightTarget.Clock),
            Step("聞き逃した話は、ログでいつでも読み返せるからね。", TutorialHighlightTarget.LogButton),
            Step("説明はこれでおしまい。準備ができたら業務開始ボタンを押してね。がんばって！"),
        };
    }

    private static TutorialStep Step(string message, TutorialHighlightTarget target = TutorialHighlightTarget.None)
    {
        return new TutorialStep { message = message, highlightTarget = target };
    }

    // 指定した日に再生するチュートリアルがあるか
    public bool IsPlayedOn(int targetDay)
    {
        return day == targetDay && steps.Count > 0;
    }
}
