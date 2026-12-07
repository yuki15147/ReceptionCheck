using UnityEngine;
using System.Collections.Generic;

public class EconomyManager : MonoBehaviour
{
    [Header("現在の所持金")]
    public int currentMoney = 0;

    [Header("本日の収支データ（毎日リセット）")]
    public int todayProcessedVisitors = 0; // さばいた人数
    public int salaryPerVisitor = 500;     // 1人あたりの給料（例：500円）
    
    public int todayPenaltyCount = 0;      // ミスした回数
    public int penaltyAmount = 200;        // 1ミスあたりの罰金
    
    public int todayBribeAmount = 0;       // 今日もらった賄賂の合計

    [Header("ボーナス")]
    [Tooltip("不審者を正しく警備員に連行させた時のボーナス（円）")]
    public int detainBonus = 500;

    // 今日もらったボーナスの合計（リザルトの表示用。お金はもらった時に足している）
    public int TodayBonusAmount { get; private set; }

    [Header("待ち時間による減給")]
    [Tooltip("長く待たせた客1人あたり、給料から引く金額（円）")]
    public int longWaitDeduction = 100;
    [Tooltip("待たせすぎて帰ってしまった客1人あたり、給料から引く金額（円）")]
    public int leftVisitorDeduction = 300;

    // 今日、長く待たせた客の人数と、待ちきれずに帰った客の人数
    public int TodayLongWaitCount { get; private set; }
    public int TodayLeftVisitorCount { get; private set; }
    // 待ち時間による今日の減給の合計（リザルトで給料から引く）
    public int TodayWaitDeductionTotal { get; private set; }

    // 今日引かれた罰金の合計（ショップで罰金額が変わっても、当日の表示がずれないように控える）
    public int TodayPenaltyTotal { get; private set; }

    // 今日のミスの理由（リザルトで一覧にする）
    private readonly List<string> todayPenaltyReasons = new List<string>();
    public IReadOnlyList<string> TodayPenaltyReasons => todayPenaltyReasons;

    // ショップで買った商品の効果を反映した、1人あたりの給料
    public int CurrentSalaryPerVisitor
    {
        get { return salaryPerVisitor + GetShopEffectValue(ShopEffectType.SalaryUp); }
    }

    // ショップで買った商品の効果を反映した、1ミスあたりの罰金（0円より下にはならない）
    public int CurrentPenaltyAmount
    {
        get { return Mathf.Max(0, penaltyAmount - GetShopEffectValue(ShopEffectType.PenaltyDown)); }
    }

    // 1日の始まりに呼ぶ
    public void ResetDailyData()
    {
        todayProcessedVisitors = 0;
        todayPenaltyCount = 0;
        todayBribeAmount = 0;
        TodayBonusAmount = 0;
        TodayPenaltyTotal = 0;
        todayPenaltyReasons.Clear();
        TodayLongWaitCount = 0;
        TodayLeftVisitorCount = 0;
        TodayWaitDeductionTotal = 0;
    }

    // --------------------------------------------------------
    // ショップなどでお金を使う時の処理（足りなければ何もせず false を返す）
    // --------------------------------------------------------
    public bool TrySpend(int amount)
    {
        if (amount < 0 || currentMoney < amount)
        {
            return false;
        }

        currentMoney -= amount;
        return true;
    }

    private int GetShopEffectValue(ShopEffectType effectType)
    {
        var shop = ServiceLocator.Instance.shopManager;
        return shop != null ? shop.GetTotalEffectValue(effectType) : 0;
    }

    // これまでに賄賂を受け取った回数（日をまたいで残る）
    public int TotalBribeCount { get; private set; }
    // 受け取った賄賂のうち、記録に残った（監査で発覚する）回数。1 回でもあれば監査の日に解雇になる
    public int TracedBribeCount { get; private set; }

    // 賄賂を受け取った記録を消して、監査で発覚しない状態に戻す（デバッグパネルから呼ばれる）
    public void DebugClearBribeRecords()
    {
        TotalBribeCount = 0;
        TracedBribeCount = 0;
        Debug.Log("【デバッグ】賄賂を受け取った記録を消しました。");
    }

    // プレイヤーが賄賂を受け取ると決めた時（DialogueManager から呼ぶ）
    public void AcceptBribe(int amount)
    {
        TotalBribeCount++;

        // 記録に残るかは受け取った時に決めてセーブする（監査の日に抽選すると、ロードし直すたびに結果が変わるため）
        var scenarioSchedule = ServiceLocator.Instance.masterDataManager.scenarioScheduleData;
        float traceRate = (scenarioSchedule != null) ? scenarioSchedule.bribeTraceRate : 1f;
        bool isTraced = Random.value < traceRate;
        if (isTraced)
        {
            TracedBribeCount++;
        }
        Debug.Log($"【賄賂】記録に{(isTraced ? "残った" : "残らなかった")}（記録に残る確率 {traceRate:P0}）");

        AddBribe(amount);
    }

    public void SaveTo(SaveData data)
    {
        data.money = currentMoney;
        data.totalBribeCount = TotalBribeCount;
        data.tracedBribeCount = TracedBribeCount;
    }

    public void LoadFrom(SaveData data)
    {
        currentMoney = data.money;
        TotalBribeCount = data.totalBribeCount;
        TracedBribeCount = data.tracedBribeCount;
    }

    // --------------------------------------------------------
    // 正規のボーナスをもらった時の処理（即時加算＆ログ表示）。reason は通知に出す理由
    // --------------------------------------------------------
    public void AddBonus(int amount, string reason)
    {
        currentMoney += amount;
        TodayBonusAmount += amount;

        Debug.Log($"ボーナス {amount}円（{reason}） 現在の所持金: {currentMoney}円");

        if (ServiceLocator.Instance.notificationManager != null)
        {
            ServiceLocator.Instance.notificationManager.ShowLog($"+{amount} 円 ({reason})", Color.green);
        }
    }

    // --------------------------------------------------------
    // 賄賂をもらった時の処理（即時加算＆ログ表示）
    // --------------------------------------------------------
    private void AddBribe(int amount)
    {
        currentMoney += amount;
        todayBribeAmount += amount;

        Debug.Log($"賄賂 {amount}円 を受け取った！ 現在の所持金: {currentMoney}円");

        // UIで「+〇〇円」のフライテキストを出す
        if (ServiceLocator.Instance.notificationManager != null)
        {
            ServiceLocator.Instance.notificationManager.ShowLog($"+{amount} 円 (賄賂)", Color.green);
        }
    }

    // --------------------------------------------------------
    // 客をさばいた時（JudgeManagerなどから呼ぶ）
    // --------------------------------------------------------
    public void AddProcessedVisitor()
    {
        todayProcessedVisitors++;
        // ※ここではまだ currentMoney に足しません（リザルトで足すため）
    }

    // --------------------------------------------------------
    // ミスをした時（JudgeManagerなどから呼ぶ）
    // --------------------------------------------------------
    // reason はプレイヤーに見せるミスの理由（その場の通知とリザルトに出す）
    public void AddPenalty(string reason = "")
    {
        todayPenaltyCount++;

        // 罰金はその場で引き、何が悪かったかを通知で見せる
        int penalty = CurrentPenaltyAmount;
        currentMoney -= penalty;
        TodayPenaltyTotal += penalty;

        SoundManager.Play(SeType.Mistake);

        if (!string.IsNullOrEmpty(reason))
        {
            todayPenaltyReasons.Add(reason);
        }

        if (ServiceLocator.Instance.notificationManager != null)
        {
            if (string.IsNullOrEmpty(reason))
            {
                ServiceLocator.Instance.notificationManager.ShowLog($"-{penalty} 円 (ペナルティ)", Color.red);
            }
            else
            {
                // 理由まで読み切れるように長めに出す
                ServiceLocator.Instance.notificationManager.ShowLog($"-{penalty} 円 (ペナルティ：{reason})", Color.red, true);
            }
        }
    }

    // --------------------------------------------------------
    // 客を長く待たせた時（VisitorManagerから呼ぶ）。減給はリザルトでまとめて行う
    // --------------------------------------------------------
    public void AddLongWait()
    {
        TodayLongWaitCount++;
        AddWaitDeduction(longWaitDeduction, "お客様を待たせた");
    }

    // --------------------------------------------------------
    // 待たせすぎて客が帰ってしまった時（VisitorManagerから呼ぶ）
    // --------------------------------------------------------
    public void AddLeftVisitor()
    {
        TodayLeftVisitorCount++;
        AddWaitDeduction(leftVisitorDeduction, "お客様が帰ってしまった");
    }

    private void AddWaitDeduction(int amount, string reason)
    {
        TodayWaitDeductionTotal += amount;

        if (ServiceLocator.Instance.notificationManager != null)
        {
            ServiceLocator.Instance.notificationManager.ShowLog($"給料 -{amount} 円 ({reason})", new Color(1f, 0.6f, 0.2f));
        }
    }

    // --------------------------------------------------------
    // 1日の終わりに給料を計算して所持金に足す
    // --------------------------------------------------------
    public int CalculateAndApplyDailySalary()
    {
        int todaySalary = todayProcessedVisitors * CurrentSalaryPerVisitor;
        // 待ち時間による減給はここで引く（返すのは引く前の基本給。リザルトでは別の行に出す）
        currentMoney += todaySalary - TodayWaitDeductionTotal;
        return todaySalary;
    }    
}
