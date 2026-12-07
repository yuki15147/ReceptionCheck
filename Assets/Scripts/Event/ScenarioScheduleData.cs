using UnityEngine;
using System.Collections.Generic;

// シナリオを再生するタイミング
// ※数値でシリアライズされるので、追加するときは必ず末尾に足す
public enum ScenarioTiming
{
    BeforeBusiness, // 業務開始前（朝）
    AfterBusiness,  // 業務終了後（夜）
}

// フラグが立っている時に、その日のシナリオと差し替えるシナリオ1件分
[System.Serializable]
public class FlagScenarioEntry
{
    [Tooltip("朝・夜のどちらのシナリオと差し替えるか")]
    public ScenarioTiming timing = ScenarioTiming.AfterBusiness;

    [Tooltip("これらのフラグがすべて立っていると、このシナリオに差し替わる")]
    [SystemFlagId]
    public List<string> requiredFlagIds = new List<string>();

    [Tooltip("差し替えるシナリオ")]
    public ScenarioData scenario;
}

// 1日分のシナリオスケジュール
[System.Serializable]
public class DailyScenario
{
    [Tooltip("何日目か")]
    public int day; 
    
    [Tooltip("業務開始前（朝）に再生するシナリオ（なければ空）")]
    public ScenarioData beforeBusinessScenario;
    
    [Tooltip("業務終了後（夜）に再生するシナリオ（なければ空）")]
    public ScenarioData afterBusinessScenario;

    [Tooltip("フラグで差し替えるシナリオ。上から順に調べ、フラグがすべて立っている最初のものを、同じタイミングのシナリオの代わりに再生する")]
    public List<FlagScenarioEntry> flagScenarios = new List<FlagScenarioEntry>();

    [Header("業務")]
    [Tooltip("この日は業務がない（朝のシナリオの後、業務・リザルトをせずに夜のシナリオへ進む）")]
    public bool isHoliday;

    [Header("ライブ抽選")]
    [Tooltip("抽選券になる商品（ShopData の itemId）。買った数だけ抽選し、1回でも当たれば当選。空なら抽選しない")]
    public string lotteryItemId;
    [Tooltip("1回の抽選で当たる確率")]
    [Range(0f, 1f)]
    public float lotteryWinRate = 0.2f;
    [Tooltip("当選した時に朝のシナリオの後に再生するシナリオ。当選するとその日は業務なしになる")]
    public ScenarioData lotteryWinScenario;
    [Tooltip("落選した時に朝のシナリオの後に再生するシナリオ。その後は通常どおり業務")]
    public ScenarioData lotteryLoseScenario;
    [Tooltip("落選した時に、その日の夜のシナリオの代わりに再生するシナリオ（なければ通常の夜のシナリオ）")]
    public ScenarioData lotteryLoseEveningScenario;
    [Tooltip("抽選券を1枚も買っていない時に再生するシナリオ（なければ空）。その後は通常どおり業務")]
    public ScenarioData lotteryNoEntryScenario;

    public bool HasLottery => !string.IsNullOrEmpty(lotteryItemId);

    // 指定したタイミングに再生するシナリオを返す（フラグで差し替えるものがあれば、そちらを優先する）。hasFlag にはフラグが立っているかの判定を渡す
    public ScenarioData GetScenario(ScenarioTiming timing, System.Func<string, bool> hasFlag)
    {
        foreach (var entry in flagScenarios)
        {
            if (entry.timing == timing && entry.scenario != null && entry.requiredFlagIds.Count > 0 && entry.requiredFlagIds.TrueForAll(id => hasFlag(id)))
            {
                return entry.scenario;
            }
        }
        return timing == ScenarioTiming.BeforeBusiness ? beforeBusinessScenario : afterBusinessScenario;
    }
}

// 1日分の日付設定（Day n がゲーム内の何月何日か）
[System.Serializable]
public class DayDateEntry
{
    [Tooltip("何日目か")]
    public int day = 1;

    [Tooltip("月")]
    [Range(1, 12)]
    public int month = 4;

    [Tooltip("日")]
    [Range(1, 31)]
    public int dayOfMonth = 1;
}

// エンディングを見た後のタイトル画面の差し替え
[System.Serializable]
public class EndingTitleArt
{
    [Tooltip("このエンディングを見た後のタイトル画面の背景（空なら差し替えない）")]
    public Sprite backgroundSprite;

    [Tooltip("複数のエンディング・イベントを見ている時の優先度。大きいほど優先する（同じ値なら、エンディングのリストの上から → フラグなし → 解雇 → タイトル画面を変えるシナリオのリストの上からの順）")]
    public int priority = 0;
}

// 見たらタイトル画面を変えるシナリオ1件分（エンディング以外のイベント用）
[System.Serializable]
public class ScenarioTitleArtEntry
{
    [Tooltip("このシナリオを最後まで見たら、タイトル画面を変える（朝・夜のシナリオ、フラグで差し替えるシナリオ、イベント達成のシナリオなど、どれでもよい）")]
    public ScenarioData scenario;

    [Tooltip("このシナリオを見た後のタイトル画面")]
    public EndingTitleArt titleArt = new EndingTitleArt();
}

// タイトル画面のエンディング一覧に出す内容
[System.Serializable]
public class EndingGalleryInfo
{
    [Tooltip("一覧に出すエンディングの名前（空ならエンディング画面の文言を使う）")]
    public string displayName;

    [Tooltip("まだ見ていない時に、名前の代わりに出すヒント（空なら「？？？」）")]
    public string unseenHint;
}

// エンディング一覧の1件分（ScenarioScheduleData.GetAllEndings で作る）
public struct EndingListItem
{
    public string endingId;       // 見た記録に使う ID（EndingRecord）
    public string displayName;    // 一覧に出す名前
    public string unseenHint;     // まだ見ていない時に出すヒント
    public Sprite thumbnail;      // 見た後に出す画像（タイトル画面の差し替え背景。なければ null）
}

// フラグが立っている時に再生するエンディング1件分
[System.Serializable]
public class EndingEntry
{
    [Tooltip("このシステムフラグが立っていると、このエンディングになる")]
    [SystemFlagId]
    public string requiredFlagId;

    [Tooltip("再生するエンディングのシナリオ")]
    public ScenarioData scenario;
    [Tooltip("シナリオの後のエンディング画面に出す文言（空なら画面に書いてある文言のまま）")]
    public string endingTitle;

    [Tooltip("このエンディングを見た後のタイトル画面")]
    public EndingTitleArt titleArt = new EndingTitleArt();

    [Tooltip("タイトル画面のエンディング一覧に出す内容")]
    public EndingGalleryInfo galleryInfo = new EndingGalleryInfo();
}

// スケジュール全体を管理するマスターデータ
[CreateAssetMenu(fileName = "NewScenarioSchedule", menuName = "MasterData/ScenarioSchedule")]
public class ScenarioScheduleData : ScriptableObject
{
    [Tooltip("日ごとのシナリオ設定リスト")]
    public List<DailyScenario> dailyScenarios = new List<DailyScenario>();

    [Header("日付")]
    [Tooltip("日ごとの日付。設定のない日は、直前に設定した日から1日ずつ進む（何も設定しなければ Day1 = 4/1）。前の日より月日が戻ると翌年として扱う")]
    public List<DayDateEntry> dayDates = new List<DayDateEntry>();

    [Header("エンディング")]
    [Tooltip("最終日。この日の夜のシナリオの後にエンディングになる（0 = エンディングなしで続く）")]
    public int finalDay = 0;

    [Tooltip("フラグで分岐するエンディング。上から順に調べ、フラグが立っている最初のものを再生する")]
    public List<EndingEntry> endings = new List<EndingEntry>();

    [Tooltip("どのフラグも立っていない時のエンディング")]
    public ScenarioData defaultEnding;
    [Tooltip("どのフラグも立っていない時の、エンディング画面に出す文言（空なら画面に書いてある文言のまま）")]
    public string defaultEndingTitle;
    [Tooltip("どのフラグも立っていない時のエンディングを見た後のタイトル画面")]
    public EndingTitleArt defaultEndingTitleArt = new EndingTitleArt();
    [Tooltip("どのフラグも立っていない時のエンディングの、タイトル画面のエンディング一覧に出す内容")]
    public EndingGalleryInfo defaultEndingGalleryInfo = new EndingGalleryInfo();

    [Header("監査")]
    [Tooltip("監査が入る日（0 = 監査なし）。この日の朝、それまでに受け取った賄賂が 1 回でも記録に残っていれば解雇（ゲームオーバー）になる。" +
             "発覚しなかった時は、その日の朝のシナリオがそのまま流れる")]
    public int auditDay = 0;
    [Tooltip("賄賂を 1 回受け取るごとに、記録に残る（監査で発覚する）確率。受け取るたびに抽選するので、回数が多いほどバレやすい" +
             "（例：0.5 なら 1 回で 50%、2 回で 75%、3 回で 87.5%）")]
    [Range(0f, 1f)]
    public float bribeTraceRate = 0.5f;
    [Tooltip("監査で賄賂が発覚した時に、その日の朝のシナリオの代わりに再生するシナリオ")]
    public ScenarioData auditCaughtScenario;
    [Tooltip("賄賂を受け取っていたが記録に残らず、監査をすり抜けた時に、その日の朝のシナリオの代わりに再生するシナリオ（空なら通常の朝のシナリオ）")]
    public ScenarioData auditEscapedScenario;
    [Tooltip("発覚のシナリオに続けて再生する、解雇のエンディング。再生後はエンディング画面を出す")]
    public ScenarioData dismissalEnding;
    [Tooltip("解雇のエンディングの後、エンディング画面に出す文言（空なら画面に書いてある文言のまま）")]
    public string dismissalEndingTitle;
    [Tooltip("解雇のエンディングを見た後のタイトル画面")]
    public EndingTitleArt dismissalEndingTitleArt = new EndingTitleArt();
    [Tooltip("解雇のエンディングの、タイトル画面のエンディング一覧に出す内容")]
    public EndingGalleryInfo dismissalEndingGalleryInfo = new EndingGalleryInfo();

    [Header("タイトル画面")]
    [Tooltip("エンディング以外で、見たらタイトル画面を変えるシナリオ（イベントのシナリオなど）。エンディングの差し替えと合わせて、優先度の一番高いものを使う")]
    public List<ScenarioTitleArtEntry> scenarioTitleArts = new List<ScenarioTitleArtEntry>();

    // 指定した日が監査の日かどうか
    public bool IsAuditDay(int day)
    {
        return auditDay > 0 && day == auditDay;
    }

    // 指定した日が最終日（以降）かどうか
    public bool IsFinalDay(int day)
    {
        return finalDay > 0 && day >= finalDay;
    }

    // 立っているフラグに応じたエンディングを返す（どれも当てはまらなければ null = フラグなしのエンディング）。hasFlag にはフラグが立っているかの判定を渡す
    private EndingEntry FindEndingEntry(System.Func<string, bool> hasFlag)
    {
        foreach (var ending in endings)
        {
            if (ending.scenario != null && hasFlag(ending.requiredFlagId))
            {
                return ending;
            }
        }
        return null;
    }

    // 立っているフラグに応じたエンディングのシナリオを返す
    public ScenarioData GetEndingScenario(System.Func<string, bool> hasFlag)
    {
        EndingEntry entry = FindEndingEntry(hasFlag);
        return entry != null ? entry.scenario : defaultEnding;
    }

    // 立っているフラグに応じたエンディング画面の文言を返す（GetEndingScenario と同じ順で選ぶ）
    public string GetEndingTitle(System.Func<string, bool> hasFlag)
    {
        EndingEntry entry = FindEndingEntry(hasFlag);
        return entry != null ? entry.endingTitle : defaultEndingTitle;
    }

    // 立っているフラグに応じたエンディングの、見た記録に使う ID を返す（GetEndingScenario と同じ順で選ぶ）
    public string GetEndingId(System.Func<string, bool> hasFlag)
    {
        EndingEntry entry = FindEndingEntry(hasFlag);
        return entry != null ? entry.requiredFlagId : EndingRecord.DefaultEndingId;
    }

    // 見たエンディング・シナリオの中で最も優先度の高い、タイトル画面の背景を返す（どれも見ていない・画像がなければ null）
    // hasSeenEnding にはエンディングを見たか、hasSeenScenario にはシナリオを最後まで見たかの判定を渡す
    public Sprite GetTitleBackground(System.Func<string, bool> hasSeenEnding, System.Func<ScenarioData, bool> hasSeenScenario)
    {
        Sprite best = null;
        int bestPriority = int.MinValue;

        // 同じ優先度なら先に見つけた方を残すので、ここで調べる順がそのまま同点時の順になる
        void Consider(bool isSeen, EndingTitleArt art)
        {
            if (art == null || art.backgroundSprite == null || !isSeen)
            {
                return;
            }
            if (best == null || art.priority > bestPriority)
            {
                best = art.backgroundSprite;
                bestPriority = art.priority;
            }
        }

        foreach (var ending in endings)
        {
            Consider(hasSeenEnding(ending.requiredFlagId), ending.titleArt);
        }
        Consider(hasSeenEnding(EndingRecord.DefaultEndingId), defaultEndingTitleArt);
        Consider(hasSeenEnding(EndingRecord.DismissalEndingId), dismissalEndingTitleArt);
        foreach (var entry in scenarioTitleArts)
        {
            Consider(entry.scenario != null && hasSeenScenario(entry.scenario), entry.titleArt);
        }
        return best;
    }

    // エンディング一覧に出す全エンディングを返す（フラグの分岐 → フラグなし → 解雇の順。シナリオが未設定のものは到達できないので除く）
    public List<EndingListItem> GetAllEndings()
    {
        List<EndingListItem> items = new List<EndingListItem>();

        void Add(string endingId, string endingTitle, EndingGalleryInfo info, EndingTitleArt art)
        {
            string displayName = (info != null && !string.IsNullOrEmpty(info.displayName)) ? info.displayName : endingTitle;
            items.Add(new EndingListItem
            {
                endingId = endingId,
                displayName = displayName,
                unseenHint = info != null ? info.unseenHint : null,
                thumbnail = art != null ? art.backgroundSprite : null,
            });
        }

        foreach (var ending in endings)
        {
            if (ending.scenario != null)
            {
                Add(ending.requiredFlagId, ending.endingTitle, ending.galleryInfo, ending.titleArt);
            }
        }
        if (defaultEnding != null)
        {
            Add(EndingRecord.DefaultEndingId, defaultEndingTitle, defaultEndingGalleryInfo, defaultEndingTitleArt);
        }
        if (dismissalEnding != null)
        {
            Add(EndingRecord.DismissalEndingId, dismissalEndingTitle, dismissalEndingGalleryInfo, dismissalEndingTitleArt);
        }
        return items;
    }

    // 指定した日の日付を、TimeUtil の通算日数で返す
    public int GetDateSerial(int day)
    {
        // 入力順がばらばらでも、日の早い順にたどれるようにする
        List<DayDateEntry> sortedDates = new List<DayDateEntry>(dayDates);
        sortedDates.Sort((a, b) => a.day.CompareTo(b.day));

        bool hasBase = false;
        int baseDay = 0;
        int baseSerial = 0;
        int yearOffset = 0;

        foreach (var entry in sortedDates)
        {
            if (entry.day > day)
            {
                break;
            }

            int serial = TimeUtil.ToDateSerial(entry.month, entry.dayOfMonth, yearOffset);

            // 年は入力しないので、前に設定した日より月日が戻っていたら年をまたいだものとして扱う
            if (hasBase && serial <= baseSerial)
            {
                yearOffset++;
                serial = TimeUtil.ToDateSerial(entry.month, entry.dayOfMonth, yearOffset);
            }

            hasBase = true;
            baseDay = entry.day;
            baseSerial = serial;
        }

        if (!hasBase)
        {
            return TimeUtil.GetDefaultDateSerial(day);
        }

        // 設定のない日は、直前に設定した日から1日ずつ進める
        return baseSerial + (day - baseDay);
    }

    // 指定した日のスケジュールを取得する便利メソッド
    public DailyScenario GetScenarioForDay(int day)
    {
        return dailyScenarios.Find(s => s.day == day);
    }
}