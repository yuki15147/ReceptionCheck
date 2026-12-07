using UnityEngine;
using System.Collections.Generic;

public enum MemoEffectType
{
    None,                // 単なる連絡（システム影響なし）
    CancelAppointment,   // 特定の客の予約を取り消す
    AddAppointment,      // 特定の客の予約を追加する（当日予約など）
    Wanted,              // 特定の客を手配する（連行基準 WantedPerson が有効な日は、警備員を呼ぶべき客になる）
}

[System.Serializable]
public class MemoDetail
{
    public string memoId;         // 例："Day1_Notice", "Penalty_Warning" など
    [TextArea(3, 5)]
    public string messageText;    // 電話の内容（そのままメモの本文になる）
    
    public MemoEffectType effectType;
    [Tooltip("キャンセル・追加・手配の対象となる客の名前（Noneの場合は空でOK）。※手配は名前で客を指すので、VIP の名前は指定しない（なりすましは ImpostorVIP の基準で扱う）")]
    public string targetVisitorName;
    
    [Tooltip("このメモが有効な日数（0ならいつでも有効、3ならDay3のみ有効）")]
    public int targetDay;

    // 指定した日にこのメモが有効か（targetDay が 0 ならいつでも有効）
    public bool IsActiveOn(int day)
    {
        return targetDay == 0 || targetDay == day;
    }
}

[CreateAssetMenu(fileName = "NewMemoData", menuName = "MasterData/MemoData", order = 3)]
public class MemoData : ScriptableObject
{
    public List<MemoDetail> memos = new List<MemoDetail>();

    public MemoDetail GetMemo(string id)
    {
        return memos.Find(m => m.memoId == id);
    }
}
