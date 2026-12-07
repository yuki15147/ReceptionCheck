using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

// [SystemFlagId] を付けた string を、SystemFlagData に登録されたフラグのプルダウンとして描画する
[CustomPropertyDrawer(typeof(SystemFlagIdAttribute))]
public class SystemFlagIdDrawer : PropertyDrawer
{
    private const string NoneLabel = "（なし）";
    private const string UnregisteredSuffix = "（未登録）";

    // プロジェクト内の検索は重いので、見つけたアセットを使い回す
    private static SystemFlagData cachedFlagData;

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        SystemFlagData flagData = FindFlagData();

        // string 以外に付けられた時や、アセットがまだない時は、通常の入力枠にする
        if (property.propertyType != SerializedPropertyType.String || flagData == null)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }

        // 先頭は「なし」（空文字）
        List<string> ids = new List<string> { "" };
        List<GUIContent> options = new List<GUIContent> { new GUIContent(NoneLabel) };
        foreach (var flag in flagData.flags)
        {
            if (!string.IsNullOrEmpty(flag.flagId) && !ids.Contains(flag.flagId))
            {
                ids.Add(flag.flagId);
                options.Add(new GUIContent(flag.flagId));
            }
        }

        // 削除されたフラグを指したままのデータは、勝手に消さずに「未登録」として見せる
        int currentIndex = ids.IndexOf(property.stringValue);
        if (currentIndex == -1)
        {
            ids.Add(property.stringValue);
            options.Add(new GUIContent(property.stringValue + UnregisteredSuffix));
            currentIndex = ids.Count - 1;
        }

        EditorGUI.BeginProperty(position, label, property);
        EditorGUI.BeginChangeCheck();
        int newIndex = EditorGUI.Popup(position, label, currentIndex, options.ToArray());
        if (EditorGUI.EndChangeCheck())
        {
            property.stringValue = ids[newIndex];
        }
        EditorGUI.EndProperty();
    }

    // プロジェクト内の SystemFlagData アセットを探す
    private static SystemFlagData FindFlagData()
    {
        if (cachedFlagData != null)
        {
            return cachedFlagData;
        }

        string[] guids = AssetDatabase.FindAssets("t:SystemFlagData");
        if (guids.Length > 0)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            cachedFlagData = AssetDatabase.LoadAssetAtPath<SystemFlagData>(path);
        }
        return cachedFlagData;
    }
}
