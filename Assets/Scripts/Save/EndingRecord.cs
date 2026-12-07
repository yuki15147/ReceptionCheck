using System.Collections.Generic;
using UnityEngine;

//--------------------------------------------------------------------
// 見たことのあるエンディングの記録
// セーブスロットとは別に端末全体で持つ（タイトル画面はロード前に出るので、どのスロットからでも分かるようにする）
//--------------------------------------------------------------------
public static class EndingRecord
{
    // フラグのない「どのフラグも立っていない時のエンディング」と「解雇のエンディング」の記録用 ID
    // ※フラグで分岐するエンディングは、EndingEntry.requiredFlagId をそのまま ID にする
    public const string DefaultEndingId = "ending_default";
    public const string DismissalEndingId = "ending_dismissal";

    private const string SeenEndingsPrefsKey = "SeenEndings";
    private const char Separator = ',';

    // 指定したエンディングを見たことがあるか
    public static bool HasSeen(string endingId)
    {
        if (string.IsNullOrEmpty(endingId))
        {
            return false;
        }
        return LoadSeenIds().Contains(endingId);
    }

    // エンディングを 1 つでも見たことがあるか（タイトル画面のエンディング一覧ボタンを出すかに使う）
    public static bool HasSeenAny()
    {
        return LoadSeenIds().Count > 0;
    }

    // エンディングを見たことを記録する（エンディング画面を出す時に GameManager から呼ばれる）
    public static void MarkSeen(string endingId)
    {
        if (string.IsNullOrEmpty(endingId))
        {
            Debug.LogWarning("記録するエンディングの ID が空です。");
            return;
        }

        List<string> seenIds = LoadSeenIds();
        if (seenIds.Contains(endingId))
        {
            return;
        }
        seenIds.Add(endingId);

        // 途中で強制終了しても残るように、すぐに書き込む
        PlayerPrefs.SetString(SeenEndingsPrefsKey, string.Join(Separator.ToString(), seenIds));
        PlayerPrefs.Save();
        Debug.Log($"【エンディング】「{endingId}」を見た記録を残しました。");
    }

    // 指定したエンディングの見た記録だけを消す（デバッグパネルから呼ばれる）
    public static void Unmark(string endingId)
    {
        List<string> seenIds = LoadSeenIds();
        if (!seenIds.Remove(endingId))
        {
            return;
        }
        PlayerPrefs.SetString(SeenEndingsPrefsKey, string.Join(Separator.ToString(), seenIds));
        PlayerPrefs.Save();
        Debug.Log($"【デバッグ】エンディング「{endingId}」を見た記録を消しました。");
    }

    // 見たエンディングの記録をすべて消す（デバッグパネルから呼ばれる）
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(SeenEndingsPrefsKey);
        PlayerPrefs.Save();
        Debug.Log("【デバッグ】見たエンディングの記録を消しました。");
    }

    private static List<string> LoadSeenIds()
    {
        string saved = PlayerPrefs.GetString(SeenEndingsPrefsKey, string.Empty);
        List<string> ids = new List<string>();
        foreach (string id in saved.Split(Separator))
        {
            if (!string.IsNullOrEmpty(id))
            {
                ids.Add(id);
            }
        }
        return ids;
    }
}
