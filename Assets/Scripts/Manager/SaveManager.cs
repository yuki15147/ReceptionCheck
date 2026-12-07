using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.IO;

//--------------------------------------------------------------------
// セーブ・ロードを管理するマネージャー
// スロットは3つで、1つ目（番号0）はオートセーブ専用
//--------------------------------------------------------------------
public class SaveManager : MonoBehaviour
{
    public const int SlotCount = 3;
    public const int AutoSaveSlot = 0;

    private const int CurrentVersion = 1;
    private const string FileNameFormat = "save_slot{0}.json";
    private const string DateFormat = "yyyy/MM/dd HH:mm";

    // ロードはシーンを読み込み直してから適用するので、読み込み直しをまたいで持っておく
    private static SaveData pendingLoadData;
    // ロード待ちのデータを、夜のシナリオではなくその日の朝から始めるか（デバッグパネルの日付ジャンプで使う）
    private static bool isPendingStartFromMorning;

    // ==========================================
    // スロットの照会
    // ==========================================

    public bool HasAnySaveData()
    {
        for (int slot = 0; slot < SlotCount; slot++)
        {
            if (ReadSlot(slot) != null)
            {
                return true;
            }
        }
        return false;
    }

    // スロットのセーブデータを読む（データがない・壊れている時は null）
    public SaveData ReadSlot(int slot)
    {
        string path = GetSlotPath(slot);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
            if (data == null || data.version > CurrentVersion)
            {
                Debug.LogWarning($"スロット {slot} のセーブデータを読めません（未対応のバージョン）。");
                return null;
            }
            return data;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"スロット {slot} のセーブデータの読み込みに失敗しました: {e.Message}");
            return null;
        }
    }

    // ==========================================
    // セーブ
    // ==========================================

    // オートセーブのスロットに書き込む（リザルト画面を終える時に呼ばれる）
    public void AutoSave()
    {
        Save(AutoSaveSlot);
    }

    // プレイヤーが選んだスロットに書き込む（リザルト画面のセーブ画面から呼ばれる）
    public bool SaveManually(int slot)
    {
        if (slot == AutoSaveSlot)
        {
            Debug.LogWarning("オートセーブのスロットには手動でセーブできません。");
            return false;
        }
        return Save(slot);
    }

    // ※セーブデータは「リザルト画面が終わった所」を表すので、リザルト画面の表示中にだけ呼ぶこと
    private bool Save(int slot)
    {
        if (slot < 0 || slot >= SlotCount)
        {
            Debug.LogWarning($"セーブスロットの番号が範囲外です: {slot}");
            return false;
        }

        SaveData data = CreateSaveData();
        try
        {
            File.WriteAllText(GetSlotPath(slot), JsonUtility.ToJson(data, true));
            Debug.Log($"【セーブ】スロット {slot} に Day {data.currentDay} のデータを保存しました。");
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"スロット {slot} へのセーブに失敗しました: {e.Message}");
            return false;
        }
    }

    // 現在のゲームの状態を集めて、セーブデータを作る
    public SaveData CreateSaveData()
    {
        var services = ServiceLocator.Instance;

        SaveData data = new SaveData();
        data.version = CurrentVersion;
        data.savedAt = DateTime.Now.ToString(DateFormat);
        data.currentDay = services.gameManager.currentDay;
        services.gameManager.SaveTo(data);

        if (services.economyManager != null)
        {
            services.economyManager.SaveTo(data);
        }
        if (services.shopManager != null)
        {
            services.shopManager.SaveTo(data);
        }
        if (services.gameEventManager != null)
        {
            services.gameEventManager.SaveTo(data);
        }
        if (services.systemFlagManager != null)
        {
            services.systemFlagManager.SaveTo(data);
        }
        if (services.documentManager != null)
        {
            services.documentManager.SaveTo(data);
        }
        return data;
    }

    // ==========================================
    // ロード
    // ==========================================

    // スロットのデータでゲームを再開する。机の上や各マネージャーの状態を確実に初期化するため、シーンを読み込み直す
    public bool Load(int slot)
    {
        SaveData data = ReadSlot(slot);
        if (data == null)
        {
            Debug.LogWarning($"スロット {slot} にロードできるセーブデータがありません。");
            return false;
        }

        pendingLoadData = data;
        isPendingStartFromMorning = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        return true;
    }

    // data の状態で、data.currentDay の朝からゲームを始め直す（デバッグパネルの日付ジャンプから呼ばれる）
    public void LoadFromMorning(SaveData data)
    {
        pendingLoadData = data;
        isPendingStartFromMorning = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // シーンの読み込み直し後に、ロード待ちのデータがあれば受け取る（受け取ると待ちは解除される）
    // isStartFromMorning が true なら、夜のシナリオではなくその日の朝から始める
    public bool TryTakePendingLoad(out SaveData data, out bool isStartFromMorning)
    {
        data = pendingLoadData;
        isStartFromMorning = isPendingStartFromMorning;
        pendingLoadData = null;
        isPendingStartFromMorning = false;
        return data != null;
    }

    // スロットのセーブデータを消す（デバッグパネルから呼ばれる）
    public void DeleteSlot(int slot)
    {
        string path = GetSlotPath(slot);
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
            Debug.Log($"【デバッグ】スロット {slot} のセーブデータを消しました。");
        }
        catch (Exception e)
        {
            Debug.LogWarning($"スロット {slot} のセーブデータを消せませんでした: {e.Message}");
        }
    }

    // セーブデータを置いているフォルダ
    public static string SaveFolderPath => Application.persistentDataPath;

    // セーブデータの内容を、各マネージャーに反映する
    public void ApplyToGame(SaveData data)
    {
        var services = ServiceLocator.Instance;

        services.gameManager.currentDay = data.currentDay;
        services.gameManager.LoadFrom(data);

        if (services.economyManager != null)
        {
            services.economyManager.LoadFrom(data);
            services.economyManager.ResetDailyData();
        }
        // イベントの判定がフラグと購入履歴を参照するので、先に戻しておく
        if (services.systemFlagManager != null)
        {
            services.systemFlagManager.LoadFrom(data);
        }
        if (services.shopManager != null)
        {
            services.shopManager.LoadFrom(data);
        }
        if (services.gameEventManager != null)
        {
            services.gameEventManager.LoadFrom(data);
        }
        if (services.documentManager != null)
        {
            services.documentManager.LoadFrom(data);
        }

        Debug.Log($"【ロード】Day {data.currentDay} のデータを読み込みました（{data.savedAt}）");
    }

    private string GetSlotPath(int slot)
    {
        return Path.Combine(Application.persistentDataPath, string.Format(FileNameFormat, slot));
    }
}
