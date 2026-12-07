using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class FixedVisitorEntry
{
    [Tooltip("何人目に来るか（1なら1人目）")]
    public int order;
    
    [Tooltip("来る客の名前（マスターデータ上の名前と一致させる）")]
    public string visitorName;
}

[System.Serializable]
public class DailyVisitorSchedule
{
    public int day;
    [Tooltip("この日の全体の来客数")]
    public int totalVisitorCount = 10;
    
    [Tooltip("指定した順番で来る固定の来客（空き枠にはランダム客が入ります）")]
    public List<FixedVisitorEntry> fixedVisitors = new List<FixedVisitorEntry>();
}

[CreateAssetMenu(fileName = "NewVisitorSchedule", menuName = "MasterData/VisitorSchedule")]
public class VisitorScheduleConfig : ScriptableObject
{
    public List<DailyVisitorSchedule> dailySchedules = new List<DailyVisitorSchedule>();
    
    public DailyVisitorSchedule GetScheduleForDay(int day)
    {
        return dailySchedules.Find(s => s.day == day);
    }
}
