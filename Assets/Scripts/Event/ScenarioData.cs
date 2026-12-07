using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
public class ScenarioLine
{
    [Header("テキスト情報")]
    public string speakerName;
    [TextArea(3, 5)]
    public string message;

    [Header("画像情報")]
    [Tooltip("画面中央に表示する立ち絵（不要な場合は空）")]
    public Sprite characterSprite;
    
    [Tooltip("画面全体に表示するイベントCG（不要な場合は空）")]
    public Sprite eventCG;

    [Tooltip("この行から切り替える背景（空なら直前の背景のまま）")]
    public Sprite backgroundSprite;

    [Header("背景の色")]
    [Tooltip("この行から変える窓の外の色（「そのまま」なら直前の色のまま）。夕方・夜は業務中の時計と同じ色")]
    public ScenarioBackgroundTint backgroundTint = ScenarioBackgroundTint.Keep;

    [Tooltip("背景の色が「自由に指定」の時に重ねる色（A が濃さ）")]
    public Color customTintColor = new Color(0f, 0f, 0f, 0.5f);

    [Header("横長の画像")]
    [Tooltip("この行から会話ウィンドウの上に出す横長の画像（空なら直前のまま）。枠に合わせて上下か左右が切れる")]
    public Sprite insetSprite;

    [Tooltip("この行で横長の画像を消す（insetSprite が空の時だけ見る）")]
    public bool isInsetHidden;
}

// シナリオで窓の外（背景）に重ねる色
public enum ScenarioBackgroundTint
{
    [InspectorName("そのまま")] Keep,
    [InspectorName("なし（元の画像のまま）")] None,
    [InspectorName("夕方")] Evening,
    [InspectorName("夜")] Night,
    [InspectorName("自由に指定")] Custom,
}

[CreateAssetMenu(fileName = "NewScenarioData", menuName = "MasterData/ScenarioData")]
public class ScenarioData : ScriptableObject
{
    [Tooltip("シナリオの最初に表示する背景（空ならシーンに置いた通常の背景）")]
    public Sprite background;

    [Tooltip("シナリオの最初の窓の外の色（「そのまま」は「なし」と同じ）")]
    public ScenarioBackgroundTint backgroundTint = ScenarioBackgroundTint.Keep;

    [Tooltip("背景の色が「自由に指定」の時に重ねる色（A が濃さ）")]
    public Color customTintColor = new Color(0f, 0f, 0f, 0.5f);

    [Tooltip("このシナリオで再生される会話のリスト")]
    public List<ScenarioLine> lines = new List<ScenarioLine>();
}