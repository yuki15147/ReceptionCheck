using System;
using System.Collections.Generic;
using UnityEngine;

// --- 効果音（SE）の種類 ---
// ※数値でシリアライズされるので、追加するときは必ず末尾に足す
public enum SeType
{
    ButtonClick,    // ボタンを押した
    DocumentIn,     // 客から書類を受け取った（机に出てきた）
    DocumentOut,    // 書類を客に返した
    InspectLine,    // 照合で 2 つの項目に線を引いた
    Contradiction,  // 照合で矛盾を見つけた
    Match,          // 照合で一致した
    Correct,        // 来客の対応が正解だった
    Mistake,        // ミスをした（罰金）
    BadgeDispense,  // 入館証を出した
    PhoneRing,      // 電話の着信（鳴っている間、一定間隔で鳴らす）
    PhonePickUp,    // 電話に出た
    Shredder,       // シュレッダーにかけた
    WorkEndBell,    // 定時のベル
    Purchase,       // ショップで買った
    Save,           // セーブした
}

// SE 1 種類分の設定
[Serializable]
public class SeEntry
{
    public SeType type;
    [Tooltip("鳴らす音。空にしておくと、その SE は鳴らさない")]
    public AudioClip clip;
    [Tooltip("この SE の音量")]
    [Range(0f, 1f)]
    public float volume = 1f;
}

//--------------------------------------------------------------------
// 効果音（SE）を鳴らすマネージャー
//--------------------------------------------------------------------
[RequireComponent(typeof(AudioSource))]
public class SoundManager : MonoBehaviour
{
    [Header("SE の一覧")]
    [Tooltip("SE の種類ごとに音を割り当てる。コンポーネントを追加した時に全種類の枠が入る")]
    public List<SeEntry> seList = new List<SeEntry>();

    [Header("音量")]
    [Tooltip("SE 全体の音量")]
    [Range(0f, 1f)]
    public float seVolume = 1f;

    private AudioSource seSource;
    private readonly Dictionary<SeType, SeEntry> seTable = new Dictionary<SeType, SeEntry>();
    // 一覧に枠がない SE の警告は、種類ごとに 1 回だけ出す（毎回出すとログが埋まるため）
    private readonly HashSet<SeType> warnedTypes = new HashSet<SeType>();

    // どこからでも 1 行で SE を鳴らせるようにする（SoundManager がシーンにない時は何もしない）
    public static void Play(SeType type)
    {
        if (ServiceLocator.Instance == null || ServiceLocator.Instance.soundManager == null)
        {
            return;
        }
        ServiceLocator.Instance.soundManager.PlaySe(type);
    }

    // コンポーネントを追加した時に、全種類の SE の枠を入れておく
    private void Reset()
    {
        seList = new List<SeEntry>();
        foreach (SeType type in Enum.GetValues(typeof(SeType)))
        {
            seList.Add(new SeEntry { type = type });
        }
    }

    private void Awake()
    {
        seSource = GetComponent<AudioSource>();
        seSource.playOnAwake = false;

        seTable.Clear();
        foreach (var entry in seList)
        {
            // 同じ種類が 2 つある時は先に書いたほうを使う
            if (entry != null && !seTable.ContainsKey(entry.type))
            {
                seTable.Add(entry.type, entry);
            }
        }
    }

    public void PlaySe(SeType type)
    {
        if (!seTable.TryGetValue(type, out SeEntry entry))
        {
            if (warnedTypes.Add(type))
            {
                Debug.LogWarning($"SE「{type}」が SoundManager の SE の一覧にありません");
            }
            return;
        }

        // 枠はあるが音が空のものは、意図して鳴らさないものとして黙って飛ばす
        if (entry.clip == null)
        {
            return;
        }

        seSource.PlayOneShot(entry.clip, entry.volume * seVolume);
    }
}
