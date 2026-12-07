using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

// MemoDetail クラスのインスペクター表示を拡張する
[CustomPropertyDrawer(typeof(MemoDetail))]
public class MemoDetailDrawer : PropertyDrawer
{
    private string[] visitorNameOptions = null;

    // インスペクター上の高さを計算
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (property.isExpanded)
        {
            float height = EditorGUIUtility.singleLineHeight + 2; // Foldout (折りたたみの見出し)
            height += EditorGUIUtility.singleLineHeight + 2; // memoId
            height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative("messageText")) + 2; // messageText (TextAreaの高さ)
            height += EditorGUIUtility.singleLineHeight + 2; // effectType
            height += EditorGUIUtility.singleLineHeight + 2; // targetVisitorName
            height += EditorGUIUtility.singleLineHeight + 2; // targetDay
            return height;
        }
        return EditorGUIUtility.singleLineHeight;
    }

    // 実際の描画処理
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        Rect rect = position;
        rect.height = EditorGUIUtility.singleLineHeight;

        // 見出し（リストを閉じた状態でも、何のメモか分かりやすいようにメモIDを見出しにする）
        SerializedProperty idProp = property.FindPropertyRelative("memoId");
        string displayName = string.IsNullOrEmpty(idProp.stringValue) ? "New Memo" : idProp.stringValue;
        
        property.isExpanded = EditorGUI.Foldout(rect, property.isExpanded, displayName);

        if (property.isExpanded)
        {
            EditorGUI.indentLevel++;

            // 1. memoId
            rect.y += EditorGUIUtility.singleLineHeight + 2;
            EditorGUI.PropertyField(rect, property.FindPropertyRelative("memoId"));

            // 2. messageText (TextArea対応)
            rect.y += EditorGUIUtility.singleLineHeight + 2;
            SerializedProperty msgProp = property.FindPropertyRelative("messageText");
            float msgHeight = EditorGUI.GetPropertyHeight(msgProp);
            rect.height = msgHeight;
            EditorGUI.PropertyField(rect, msgProp);

            // 3. effectType
            rect.y += msgHeight + 2;
            rect.height = EditorGUIUtility.singleLineHeight;
            EditorGUI.PropertyField(rect, property.FindPropertyRelative("effectType"));

            // 4. targetVisitorName
            rect.y += EditorGUIUtility.singleLineHeight + 2;
            DrawVisitorNamePopup(rect, property.FindPropertyRelative("targetVisitorName"));

            // 5. targetDay
            rect.y += EditorGUIUtility.singleLineHeight + 2;
            EditorGUI.PropertyField(rect, property.FindPropertyRelative("targetDay"));

            EditorGUI.indentLevel--;
        }

        EditorGUI.EndProperty();
    }

    // プルダウンを描画するメソッド
    private void DrawVisitorNamePopup(Rect rect, SerializedProperty nameProp)
    {
        if (visitorNameOptions == null)
        {
            LoadVisitorNames();
        }

        // リストが取得できなかった場合は、通常の文字入力枠に戻す
        if (visitorNameOptions == null || visitorNameOptions.Length == 0)
        {
            EditorGUI.PropertyField(rect, nameProp);
            return;
        }

        int currentIndex = System.Array.IndexOf(visitorNameOptions, nameProp.stringValue);
        if (currentIndex == -1) 
        { 
            currentIndex = 0;
        }

        currentIndex = EditorGUI.Popup(rect, "Target Visitor Name", currentIndex, visitorNameOptions);

        nameProp.stringValue = (currentIndex == 0) ? "" : visitorNameOptions[currentIndex];
    }

    private void LoadVisitorNames()
    {
        var options = new List<string>();
        options.Add("None"); // 対象なし（全員向けメモの場合）

        string[] guids = AssetDatabase.FindAssets("t:VisitorData"); 
        
        if (guids.Length > 0)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            VisitorData masterData = AssetDatabase.LoadAssetAtPath<VisitorData>(path);
            
            if (masterData != null)
            {
                // 例：masterData の中に visitors というリストがある場合
                foreach (var visitor in masterData.visitors) 
                {
                    if (!string.IsNullOrEmpty(visitor.name))
                    {
                        options.Add(visitor.name);
                    }
                }
            }
        }

        visitorNameOptions = options.ToArray();
    }
}