using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

[CustomPropertyDrawer(typeof(VisitorInfo))]
public class VisitorInfoDrawer: PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        var note = property.FindPropertyRelative("note");
        var name = property.FindPropertyRelative("name");
        var art = property.FindPropertyRelative("standingArt");
        var allowed = property.FindPropertyRelative("isAllowed");
        var visitPurpose = property.FindPropertyRelative("visitPurpose");
        var docs = property.FindPropertyRelative("documents");
        var lateMins  = property.FindPropertyRelative("lateMins");
        var dialogueIdProp = property.FindPropertyRelative("dialogueId");
        var isCriminal = property.FindPropertyRelative("isCriminal");
        var isVIP = property.FindPropertyRelative("isVIP");
        var isImpostor = property.FindPropertyRelative("isImpostor");
        var dialogueWindowOffsetY = property.FindPropertyRelative("dialogueWindowOffsetY");

        Rect foldoutRect = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        property.isExpanded = EditorGUI.Foldout(foldoutRect, property.isExpanded, label);

        if (property.isExpanded)
        {
            EditorGUI.indentLevel++;
            float line = EditorGUIUtility.singleLineHeight + 2;
            int i = 1;

            Draw(position, note, "Note", ref i);
            Draw(position, name, "Name", ref i);
            Draw(position, art, "Standing Art", ref i);
            Draw(position, visitPurpose, "Visit Purpose", ref i);
            Draw(position, allowed, "Is Allowed", ref i);
            Draw(position, lateMins, "Late Mins", ref i);
            Draw(position, isCriminal, "Is Criminal (連行させたい客・判定には不使用)", ref i);
            Draw(position, isVIP, "Is VIP", ref i);
            Draw(position, isImpostor, "Is Impostor", ref i);

            MasterDataManager master = Object.FindObjectOfType<MasterDataManager>();
            
            // ==========================================
            // 会話システムのインスペクター描画
            // ==========================================
            Rect popupRect = GetRect(position, ref i);
            if (master != null && master.dialogueData && master.dialogueData.allDialogues != null)
            {
                List<string> options = new List<string> { "--- 選択してください ---" };
                int selectedIndex = 0;
                string currentId = dialogueIdProp.stringValue;

                for (int j = 0; j < master.dialogueData.allDialogues.Count; j++)
                {
                    string id = master.dialogueData.allDialogues[j].id;
                    if (string.IsNullOrEmpty(id))
                    {
                        id = $"[未設定 ID {j}]";
                    }
                    
                    options.Add(id);

                    if (id == currentId)
                    {
                        selectedIndex = j + 1;
                    }
                }

                int newIndex = EditorGUI.Popup(popupRect, "Dialogue ID", selectedIndex, options.ToArray());

                if (newIndex != selectedIndex)
                {
                    if (newIndex == 0)
                    {
                        dialogueIdProp.stringValue = "";
                    }
                    else
                    {
                        dialogueIdProp.stringValue = master.dialogueData.allDialogues[newIndex - 1].id;
                    }
                }
            }
            else
            {
                // マスターデータがない場合は通常の文字入力枠を表示
                EditorGUI.PropertyField(popupRect, dialogueIdProp, new GUIContent("Dialogue ID"));
            }

            Draw(position, dialogueWindowOffsetY, "Dialogue Window Offset Y（+で上・-で下）", ref i);

            // --- 書類配列の管理 ---
            EditorGUI.LabelField(GetRect(position, ref i), "Holding Documents", EditorStyles.boldLabel);
            docs.arraySize = EditorGUI.IntField(GetRect(position, ref i), "Size", docs.arraySize);

            for (int j = 0; j < docs.arraySize; j++)
            {
                SerializedProperty element = docs.GetArrayElementAtIndex(j);
                SerializedProperty typeProp = element.FindPropertyRelative("docType");
                SerializedProperty indexProp = element.FindPropertyRelative("detailIndex");
                SerializedProperty isHiddenProp  = element.FindPropertyRelative("isHidden");

                Rect rowRect = GetRect(position, ref i);
                float typeWidth = 110f;     // 書類種類のドロップダウン幅
                float hiddenWidth = 65f;    // 「Hide」チェックボックスの幅
                float indexWidth = rowRect.width - typeWidth - hiddenWidth - 15f; // 残りをデータ選択枠にする

                //書類の種類（DocumentType）を選択
                EditorGUI.PropertyField(new Rect(rowRect.x, rowRect.y, typeWidth, rowRect.height), typeProp, GUIContent.none);

                // 後出し（isHidden）のチェックボックスを表示
                if (isHiddenProp != null)
                {
                    // 狭い幅でも確実に表示される ToggleLeft を使用！
                    isHiddenProp.boolValue = EditorGUI.ToggleLeft(
                        new Rect(rowRect.x + typeWidth + 5, rowRect.y, hiddenWidth, rowRect.height), 
                        new GUIContent("Hide", "チェックを入れると後出し書類になります"), 
                        isHiddenProp.boolValue
                    );
                }
                else
                {
                    // 万が一プロパティが見つからない場合のエラー表示
                    EditorGUI.LabelField(new Rect(rowRect.x + typeWidth + 5, rowRect.y, hiddenWidth, rowRect.height), "Err");
                }
                
                // その種類に応じたデータリストを表示
                if (master != null)
                {
                    string[] names = GetNameList(master, (DocumentType)typeProp.enumValueIndex);
                    if (names != null && names.Length > 0)
                    {
                        indexProp.intValue = EditorGUI.Popup(
                            new Rect(rowRect.x + typeWidth + hiddenWidth + 10, rowRect.y, indexWidth, rowRect.height),
                            indexProp.intValue, names);
                    }
                    else
                    {
                        EditorGUI.LabelField(new Rect(rowRect.x + typeWidth + hiddenWidth + 10, rowRect.y, indexWidth, rowRect.height), "No Data / Asset Missing");
                    }
                }
            }
            EditorGUI.indentLevel--;
        }

        EditorGUI.EndProperty();
    }

    // 書類タイプに応じて表示する名前リストを切り替える
    private string[] GetNameList(MasterDataManager master, DocumentType type)
    {
        switch (type)
        {
            case DocumentType.BusinessCard:
                if (master.businessCardMaster == null)
                {
                    return null;
                }
                var list = master.businessCardMaster.BusinessCardDetails;
                string[] names = new string[list.Count];
                for (int i = 0; i < list.Count; i++)
                {
                    names[i] = $"{i}: {list[i].personName}";
                }
                return names;
            
            case DocumentType.EmployeeIDCard:
                if (master.employeeIDCardMaster == null)
                {
                    return null;
                }
                var eList = master.employeeIDCardMaster.EmployeeIDCardDetails;
                string[] eNames = new string[eList.Count];
                for (int i = 0; i < eList.Count; i++)
                {
                    eNames[i] = $"{i}: {eList[i].personName}";
                }
                return eNames;

            case DocumentType.WorkOrder:
                if (master.workOrderMaster == null)
                {
                    return null;
                }
                var wList = master.workOrderMaster.WorkOrderDetails;
                string[] wNames = new string[wList.Count];
                for (int i = 0; i < wList.Count; i++)
                {
                    wNames[i] = $"{i}: {wList[i].personName}";
                }
                return wNames;

            // 他の書類タイプが増えたらここに追加
            default:
                return null;
        }
    }

    private Rect GetRect(Rect totalPos, ref int lineIndex)
    {
        float yOffset = (EditorGUIUtility.singleLineHeight + 2) * lineIndex;
        lineIndex++;
        return new Rect(totalPos.x, totalPos.y + yOffset, totalPos.width, EditorGUIUtility.singleLineHeight);
    }

    private void Draw(Rect totalPos, SerializedProperty prop, string label, ref int lineIndex)
    {
        EditorGUI.PropertyField(GetRect(totalPos, ref lineIndex), prop, new GUIContent(label));
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        if (!property.isExpanded)
        {
            return EditorGUIUtility.singleLineHeight;
        }
        var docs = property.FindPropertyRelative("documents");
        return (EditorGUIUtility.singleLineHeight + 2) * (13 + docs.arraySize) + 15;
    }
}
