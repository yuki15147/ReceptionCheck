using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

// このドロワーが PhoneEvent クラス専用であることを指定
[CustomPropertyDrawer(typeof(PhoneEvent))]
public class PhoneEventDrawer : PropertyDrawer
{
    private string[] memoIdOptions = null;

    // インスペクター上での高さを計算する
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (property.isExpanded)
        {
            // 折りたたみが開いている時の高さ（各項目の高さの合計）
            float height = (EditorGUIUtility.singleLineHeight + 2) * 4; // Foldout, triggerTime, callerName, memoId
            height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative("message")) + 2; // message(TextArea)の高さ
            return height;
        }
        return EditorGUIUtility.singleLineHeight; // 閉じている時は1行分
    }

    // インスペクターの描画処理
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        Rect rect = position;
        rect.height = EditorGUIUtility.singleLineHeight;

        // 折りたたみ（Foldout）の表示
        property.isExpanded = EditorGUI.Foldout(rect, property.isExpanded, label);

        if (property.isExpanded)
        {
            EditorGUI.indentLevel++; // インデントを1段下げる

            // 1. triggerTime
            rect.y += EditorGUIUtility.singleLineHeight + 2;
            EditorGUI.PropertyField(rect, property.FindPropertyRelative("triggerTime"));

            // 2. callerName
            rect.y += EditorGUIUtility.singleLineHeight + 2;
            EditorGUI.PropertyField(rect, property.FindPropertyRelative("callerName"));

            // 3. message (TextArea対応)
            rect.y += EditorGUIUtility.singleLineHeight + 2;
            SerializedProperty messageProp = property.FindPropertyRelative("message");
            float messageHeight = EditorGUI.GetPropertyHeight(messageProp);
            rect.height = messageHeight;
            EditorGUI.PropertyField(rect, messageProp);

            // 4. memoId (プルダウン化)
            rect.y += messageHeight + 2;
            rect.height = EditorGUIUtility.singleLineHeight;
            DrawMemoIdPopup(rect, property.FindPropertyRelative("memoId"));

            EditorGUI.indentLevel--;
        }

        EditorGUI.EndProperty();
    }

    // memoId をプルダウンとして描画する処理
    private void DrawMemoIdPopup(Rect rect, SerializedProperty memoIdProp)
    {
        // MemoMasterData から IDリストを取得（毎フレームやると重いので、キャッシュが空の時だけ）
        if (memoIdOptions == null)
        {
            LoadMemoIds();
        }

        // マスターデータが見つからなかった場合は、通常のテキスト入力枠にする
        if (memoIdOptions == null || memoIdOptions.Length == 0)
        {
            EditorGUI.PropertyField(rect, memoIdProp);
            return;
        }

        // 現在プロパティに入っている文字が、配列の何番目かを探す
        int currentIndex = System.Array.IndexOf(memoIdOptions, memoIdProp.stringValue);
        if (currentIndex == -1) 
        {
            currentIndex = 0; // 見つからなければ一番上の "None" にする
        }

        // プルダウン（Popup）を描画
        currentIndex = EditorGUI.Popup(rect, "Memo ID", currentIndex, memoIdOptions);

        // 選ばれた値をプロパティに保存（Noneが選ばれた場合は空文字にする）
        memoIdProp.stringValue = (currentIndex == 0) ? "" : memoIdOptions[currentIndex];
    }

    // プロジェクト内の MemoMasterData アセットを探して、IDのリストを作る
    private void LoadMemoIds()
    {
        // "t:MemoData" で、MemoData型のアセットをプロジェクト全体から検索
        string[] guids = AssetDatabase.FindAssets("t:MemoData");
        
        if (guids.Length > 0)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            
            // ★ここを MemoData に修正しました
            MemoData masterData = AssetDatabase.LoadAssetAtPath<MemoData>(path);
            
            if (masterData != null)
            {
                var options = new List<string>();
                
                // 選択肢の先頭に「なし（メモを発行しない）」を追加しておく
                options.Add("None"); 
                
                // マスターデータに登録されているすべてのIDを追加
                foreach (var memo in masterData.memos)
                {
                    if (!string.IsNullOrEmpty(memo.memoId))
                    {
                        options.Add(memo.memoId);
                    }
                }
                memoIdOptions = options.ToArray();
            }
        }
    }
}