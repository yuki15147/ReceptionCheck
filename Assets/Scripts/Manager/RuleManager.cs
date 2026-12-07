using UnityEngine;
using System.Collections.Generic;

public class RuleManager : MonoBehaviour
{
    private HashSet<RuleType> activeRules = new HashSet<RuleType>();
    // 今日の時点で取引停止中の会社名（Day1 から累積）
    private List<string> bannedCompanies = new List<string>();
    public IReadOnlyList<string> BannedCompanies => bannedCompanies;
    // 今日の時点で有効な連行基準（Day1 から累積）
    private HashSet<DetainCriterion> activeDetainCriteria = new HashSet<DetainCriterion>();

    [Header("遅刻の許容時間")]
    [Tooltip("アポイント時間から何分の遅れまで通してよいか（ゲーム内の分）。LateArrivalLimit ルールが有効な日に使う")]
    public int lateToleranceMins = 15;

    // 今日のルールをセットする（ゲーム開始時や日が変わる時に呼ぶ）
    public void LoadRules(RuleConfig config, int currentDay)
    {
        activeRules.Clear();
        bannedCompanies.Clear();
        activeDetainCriteria.Clear();

        if (config == null || config.dailyRules == null)
        {
            return;
        }
        
        for (int i = 1; i <= currentDay; i++)
        {
            // その日のデータを取得
            var dailyData = config.dailyRules.Find(d => d.day == i);
            
            if (dailyData != null)
            {
                // 1. その日に追加されたルールを有効化
                if (dailyData.activeRules != null)
                {
                    foreach (var rule in dailyData.activeRules)
                    {
                        activeRules.Add(rule);
                    }
                }

                // 2. その日に廃止されたルールを無効化（リストから消す）
                if (dailyData.removedRules != null)
                {
                    foreach (var rule in dailyData.removedRules)
                    {
                        activeRules.Remove(rule);
                    }
                }

                // 3. その日からの取引停止・取引再開
                if (dailyData.bannedCompanies != null)
                {
                    foreach (var company in dailyData.bannedCompanies)
                    {
                        if (!string.IsNullOrEmpty(company) && !bannedCompanies.Contains(company))
                        {
                            bannedCompanies.Add(company);
                        }
                    }
                }
                if (dailyData.unbannedCompanies != null)
                {
                    foreach (var company in dailyData.unbannedCompanies)
                    {
                        bannedCompanies.Remove(company);
                    }
                }

                // 4. その日に追加・廃止された連行基準
                if (dailyData.detainCriteria != null)
                {
                    foreach (var criterion in dailyData.detainCriteria)
                    {
                        activeDetainCriteria.Add(criterion);
                    }
                }
                if (dailyData.removedDetainCriteria != null)
                {
                    foreach (var criterion in dailyData.removedDetainCriteria)
                    {
                        activeDetainCriteria.Remove(criterion);
                    }
                }
            }
        }

        // 取引停止のルールは会社名のリストだけで決まる（activeRules に手で入れなくてよい）
        if (bannedCompanies.Count > 0)
        {
            activeRules.Add(RuleType.CompanyBan);
            Debug.Log($"【取引停止】{string.Join("、", bannedCompanies)}");
        }
        else
        {
            activeRules.Remove(RuleType.CompanyBan);
        }

        if (activeDetainCriteria.Count > 0)
        {
            Debug.Log($"【連行基準】{string.Join("、", GetActiveDetainCriteria())}");
        }

        Debug.Log($"Day {currentDay} のルールをロードしました。最終的な有効ルール数: {activeRules.Count}");
    }

    // ルールが有効かどうかをチェックする関数
    public bool IsRuleActive(RuleType type)
    {
        return activeRules.Contains(type);
    }
    
    // 指定した会社が今日の時点で取引停止中か
    public bool IsCompanyBanned(string companyName)
    {
        return !string.IsNullOrEmpty(companyName) && bannedCompanies.Contains(companyName);
    }

    public List<RuleType> GetActiveRules()
    {
        return new List<RuleType>(activeRules);
    }
    
    // 有効なルールをすべて満たしているか（最終判定用）
    // 個々のルールの判定内容は RuleEvaluator に一元化している
    public bool CheckAllRulesSatisfied(VisitorInfo visitor)
    {
        return !TryGetViolatedRule(visitor, out _);
    }

    // 今の客が満たしていないルールを 1 つ探す。見つかれば true（ミスの理由の表示に使う）
    public bool TryGetViolatedRule(VisitorInfo visitor, out RuleType violatedRule)
    {
        foreach (var rule in activeRules)
        {
            if (!RuleEvaluator.IsRuleSatisfied(rule, visitor, RuleEvaluator.CheckMode.FinalJudge))
            {
                Debug.Log($"【自動判定】ルール違反：{rule} を満たしていません！");
                violatedRule = rule;
                return true;
            }
        }
        violatedRule = default;
        return false;
    }

    // ==========================================
    // 連行基準
    // ==========================================

    public bool IsDetainCriterionActive(DetainCriterion criterion)
    {
        return activeDetainCriteria.Contains(criterion);
    }

    // 有効な連行基準を定義順に返す（マニュアルの並び・判定の優先順を毎回同じにするため）
    public List<DetainCriterion> GetActiveDetainCriteria()
    {
        var list = new List<DetainCriterion>(activeDetainCriteria);
        list.Sort();
        return list;
    }

    // 今の客が当てはまる連行基準を 1 つ探す。見つかれば true
    // 個々の基準の判定内容は RuleEvaluator.IsDetainTarget に一元化している
    public bool TryGetDetainCriterion(VisitorInfo visitor, out DetainCriterion matchedCriterion)
    {
        foreach (var criterion in GetActiveDetainCriteria())
        {
            if (RuleEvaluator.IsDetainTarget(criterion, visitor))
            {
                matchedCriterion = criterion;
                return true;
            }
        }
        matchedCriterion = default;
        return false;
    }
}
