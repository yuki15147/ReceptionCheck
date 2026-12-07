//--------------------------------------------------------------------
// ゲーム内時刻（0時からの経過分）と "HH:MM" 文字列の相互変換、
// および日付（通算日数）と月日の相互変換
//--------------------------------------------------------------------
public static class TimeUtil
{
    // "09:30" などの文字列を「分」に変換する（形式が不正なら0）
    public static int ParseMinutes(string timeStr)
    {
        if (string.IsNullOrEmpty(timeStr))
        {
            return 0;
        }

        string[] parts = timeStr.Split(':');
        if (parts.Length == 2 && int.TryParse(parts[0], out int h) && int.TryParse(parts[1], out int m))
        {
            return h * 60 + m;
        }
        return 0;
    }

    // 「分」を "09:30" 形式の文字列に変換する
    public static string FormatMinutes(int totalMins)
    {
        int h = totalMins / 60;
        int m = totalMins % 60;
        return $"{h:D2}:{m:D2}";
    }

    // ==========================================
    // 日付（通算日数 ⇔ 月日）
    // 日付は「基準年の 1/1 からの通算日数」（int）で扱い、日数の足し引きと前後の比較をできるようにする
    // ==========================================

    // 年は画面に出さないが、月またぎ・年またぎの計算に使う（うるう年でない年にしておく）
    private const int BaseYear = 2025;
    // 日ごとの日付が設定されていない時の Day1 の日付
    private const int DefaultStartMonth = 4;
    private const int DefaultStartDayOfMonth = 1;

    // 月日を通算日数に変換する（yearOffset は基準年から何年後か。存在しない月日は範囲内に丸める）
    public static int ToDateSerial(int month, int dayOfMonth, int yearOffset = 0)
    {
        int year = BaseYear + yearOffset;
        month = System.Math.Max(1, System.Math.Min(12, month));
        dayOfMonth = System.Math.Max(1, System.Math.Min(System.DateTime.DaysInMonth(year, month), dayOfMonth));

        return (new System.DateTime(year, month, dayOfMonth) - new System.DateTime(BaseYear, 1, 1)).Days;
    }

    // 日ごとの日付が設定されていない時の日付（Day1 から1日ずつ進む）
    public static int GetDefaultDateSerial(int day)
    {
        return ToDateSerial(DefaultStartMonth, DefaultStartDayOfMonth) + (day - 1);
    }

    // 通算日数を "4/3" 形式の日付に変換する
    public static string FormatDate(int dateSerial)
    {
        System.DateTime date = new System.DateTime(BaseYear, 1, 1).AddDays(dateSerial);
        return $"{date.Month}/{date.Day}";
    }

    // 通算日数を "4月3日" 形式の日付に変換する
    public static string FormatDateJapanese(int dateSerial)
    {
        System.DateTime date = new System.DateTime(BaseYear, 1, 1).AddDays(dateSerial);
        return $"{date.Month}月{date.Day}日";
    }
}
