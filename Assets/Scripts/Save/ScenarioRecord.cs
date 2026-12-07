using System.Collections.Generic;
using UnityEngine;

//--------------------------------------------------------------------
// 最後まで見たシナリオの記録
// エンディング以外のイベント（記念日のイベントなど）を見たかでタイトル画面を変えるために、セーブスロットとは別に端末全体で持つ
// ※シナリオのアセット名で記録するので、アセットの名前を変えると前の記録は引き継がれない
//--------------------------------------------------------------------
public static class ScenarioRecord
{
    private const string SeenScenariosPrefsKey = "SeenScenarios";
    private const char Separator = ',';

    // 指定したシナリオを最後まで見たことがあるか
    public static bool HasSeen(ScenarioData scenario)
    {
        if (scenario == null)
        {
            return false;
        }
        return LoadSeenNames().Contains(scenario.name);
    }

    // シナリオを最後まで見たことを記録する（シナリオが終わった時に ScenarioManager から呼ばれる）
    public static void MarkSeen(ScenarioData scenario)
    {
        if (scenario == null)
        {
            return;
        }

        List<string> seenNames = LoadSeenNames();
        if (seenNames.Contains(scenario.name))
        {
            return;
        }
        seenNames.Add(scenario.name);

        // 途中で強制終了しても残るように、すぐに書き込む
        PlayerPrefs.SetString(SeenScenariosPrefsKey, string.Join(Separator.ToString(), seenNames));
        PlayerPrefs.Save();
    }

    // 指定したシナリオの見た記録だけを消す（デバッグパネルから呼ばれる）
    public static void Unmark(ScenarioData scenario)
    {
        if (scenario == null)
        {
            return;
        }
        List<string> seenNames = LoadSeenNames();
        if (!seenNames.Remove(scenario.name))
        {
            return;
        }
        PlayerPrefs.SetString(SeenScenariosPrefsKey, string.Join(Separator.ToString(), seenNames));
        PlayerPrefs.Save();
        Debug.Log($"【デバッグ】シナリオ「{scenario.name}」を見た記録を消しました。");
    }

    // 見たシナリオの記録をすべて消す（デバッグパネルから呼ばれる）
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(SeenScenariosPrefsKey);
        PlayerPrefs.Save();
        Debug.Log("【デバッグ】最後まで見たシナリオの記録を消しました。");
    }

    private static List<string> LoadSeenNames()
    {
        string saved = PlayerPrefs.GetString(SeenScenariosPrefsKey, string.Empty);
        List<string> names = new List<string>();
        foreach (string name in saved.Split(Separator))
        {
            if (!string.IsNullOrEmpty(name))
            {
                names.Add(name);
            }
        }
        return names;
    }
}
