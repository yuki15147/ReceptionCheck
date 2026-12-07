using UnityEngine;
using System.Collections.Generic;

//--------------------------------------------------------------------
// ゲーム進行のフラグ（システムフラグ）を管理するマネージャー
// 使えるフラグは SystemFlagData に登録されたものだけ
//--------------------------------------------------------------------
public class SystemFlagManager : MonoBehaviour
{
    // 現在立っているフラグのID
    private HashSet<string> activeFlags = new HashSet<string>();

    private bool isInitialized = false;

    // フラグが立っているか（未登録のフラグは常に false）
    public bool HasFlag(string flagId)
    {
        EnsureInitialized();
        return !string.IsNullOrEmpty(flagId) && activeFlags.Contains(flagId);
    }

    // フラグを立てる
    public void SetFlag(string flagId)
    {
        EnsureInitialized();
        if (!IsRegistered(flagId))
        {
            return;
        }

        if (activeFlags.Add(flagId))
        {
            Debug.Log($"【フラグ】「{flagId}」が立ちました。");
        }
    }

    // フラグを下ろす
    public void ClearFlag(string flagId)
    {
        EnsureInitialized();
        if (!IsRegistered(flagId))
        {
            return;
        }

        if (activeFlags.Remove(flagId))
        {
            Debug.Log($"【フラグ】「{flagId}」を下ろしました。");
        }
    }

    // 立っているフラグをセーブデータに書き込む
    public void SaveTo(SaveData data)
    {
        EnsureInitialized();
        data.activeFlags = new List<string>(activeFlags);
    }

    // セーブデータからフラグの状態を戻す
    public void LoadFrom(SaveData data)
    {
        // プレイ中に下ろしたフラグが復活しないように、「開始時から立てておく」設定は適用しない
        isInitialized = true;
        activeFlags = new HashSet<string>(data.activeFlags);
    }

    // 最初に使われた時に、ゲーム開始時から立てておくフラグを立てる
    // ※Awake / Start で行うと、他のマネージャーの Start から先に呼ばれた場合に間に合わないので、ここで行う
    private void EnsureInitialized()
    {
        if (isInitialized)
        {
            return;
        }

        SystemFlagData flagData = GetFlagData();
        if (flagData == null)
        {
            return;
        }
        isInitialized = true;

        foreach (var flag in flagData.flags)
        {
            if (flag.isOnAtStart && !string.IsNullOrEmpty(flag.flagId))
            {
                activeFlags.Add(flag.flagId);
            }
        }
    }

    // SystemFlagData に登録されているフラグか（未登録なら警告を出す）
    private bool IsRegistered(string flagId)
    {
        if (string.IsNullOrEmpty(flagId))
        {
            return false;
        }

        SystemFlagData flagData = GetFlagData();
        if (flagData == null)
        {
            Debug.LogWarning("SystemFlagData が MasterDataManager にセットされていません。");
            return false;
        }

        if (!flagData.Contains(flagId))
        {
            Debug.LogWarning($"フラグ「{flagId}」が SystemFlagData に登録されていません。");
            return false;
        }
        return true;
    }

    private SystemFlagData GetFlagData()
    {
        var masterData = ServiceLocator.Instance.masterDataManager;
        return masterData != null ? masterData.systemFlagData : null;
    }
}
