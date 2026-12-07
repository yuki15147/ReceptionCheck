using System.Collections.Generic;
using TMPro;
using UnityEngine;

//--------------------------------------------------------------------
// 長いセリフを、ウィンドウに収まる行数ごとの区切り（ページ）に分ける
//--------------------------------------------------------------------
public static class TextPageUtil
{
    // 会話ウィンドウ・シナリオのセリフ枠に一度に出す行数の上限
    public const int MaxLinesPerPage = 3;

    // message を、text に流し込んだ時に maxLines 行以内に収まる区切りに分ける
    // 折り返し位置は枠の幅とフォントで変わるので、実際に TextMeshPro に流し込んで行を数える
    // ※text の中身は空に戻す（呼び出し側で文字送りし直す前提）
    public static List<string> SplitIntoPages(TextMeshProUGUI text, string message, int maxLines = MaxLinesPerPage)
    {
        var pages = new List<string>();
        if (text == null || string.IsNullOrEmpty(message))
        {
            pages.Add(message ?? "");
            return pages;
        }

        text.text = message;
        text.ForceMeshUpdate();
        TMP_TextInfo textInfo = text.textInfo;
        text.text = "";

        if (textInfo.lineCount <= maxLines)
        {
            pages.Add(message);
            return pages;
        }

        for (int line = 0; line < textInfo.lineCount; line += maxLines)
        {
            int lastLine = Mathf.Min(line + maxLines, textInfo.lineCount) - 1;
            TMP_CharacterInfo firstChar = textInfo.characterInfo[textInfo.lineInfo[line].firstCharacterIndex];
            TMP_CharacterInfo lastChar = textInfo.characterInfo[textInfo.lineInfo[lastLine].lastCharacterIndex];

            // characterInfo.index は元の文字列での位置（絵文字などの 2 文字分の文字も正しく切れる）
            int start = firstChar.index;
            int end = lastChar.index + lastChar.stringLength;
            // 区切り目の改行が次の区切りの頭に残ると 1 行目が空くので落とす
            string page = message.Substring(start, end - start).Trim('\n', '\r');
            if (page.Length > 0)
            {
                pages.Add(page);
            }
        }

        if (pages.Count == 0)
        {
            pages.Add(message);
        }
        return pages;
    }
}
