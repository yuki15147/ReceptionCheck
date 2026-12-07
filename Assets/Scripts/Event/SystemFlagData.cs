using UnityEngine;
using System.Collections.Generic;

// string のフィールドに付けると、Inspector で SystemFlagData に登録されたフラグから選べるようになる
public class SystemFlagIdAttribute : PropertyAttribute
{
}

// システムフラグ1件分のデータ
[System.Serializable]
public class SystemFlagDetail
{
    [Tooltip("フラグを識別するID（他のフラグと重複させない）")]
    public string flagId;
    [TextArea(1, 3)]
    [Tooltip("何のためのフラグかのメモ（ゲームには表示されない）")]
    public string note;
    [Tooltip("ゲーム開始時から立てておくか")]
    public bool isOnAtStart;
}

// ゲーム進行を管理するフラグの一覧。ここに登録したフラグだけが使える
[CreateAssetMenu(fileName = "NewSystemFlagData", menuName = "MasterData/SystemFlagData")]
public class SystemFlagData : ScriptableObject
{
    public List<SystemFlagDetail> flags = new List<SystemFlagDetail>();

    private void Reset()
    {
        // アセットが新規作成された時、自動的に「初期値入りのテンプレ」を1つ追加する
        flags.Clear();
        flags.Add(new SystemFlagDetail()
        {
            flagId = "flag_001",
        });
    }

    // そのIDのフラグが登録されているか
    public bool Contains(string flagId)
    {
        return flags.Exists(f => f.flagId == flagId);
    }
}
