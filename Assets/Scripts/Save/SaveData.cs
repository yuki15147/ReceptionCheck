using System;
using System.Collections.Generic;

// 商品1種類分の購入記録
[Serializable]
public class SavedPurchase
{
    public string itemId;
    public int count;            // 買った回数
    public int firstPurchaseDay; // 初めて買った日
}

// 机の上に残っているメモ1枚分
[Serializable]
public class SavedMemo
{
    public string callerName;
    public string memoId;
}

// セーブデータ1件分（JSON にしてファイルへ書き出す）
// 「currentDay の業務とリザルト（買い物）が終わった所」の状態を表し、ロードするとその日の夜のシナリオから再開する
// ※フィールド名を変えると過去のセーブが読めなくなるので、追加はしてもリネームはしない
[Serializable]
public class SaveData
{
    public int version;
    public string savedAt; // セーブした日時（スロットの表示用）

    public int currentDay = 1;
    public int money;
    public int totalBribeCount;  // これまでに賄賂を受け取った回数
    public int tracedBribeCount; // そのうち記録に残った（監査で発覚する）回数
    public bool isLotteryLost; // currentDay のライブ抽選に落選したか（夜のシナリオの分岐に使う）

    public List<SavedPurchase> purchases = new List<SavedPurchase>();

    public List<string> startedEventIds = new List<string>();
    public List<string> resolvedEventIds = new List<string>();
    public List<string> succeededEventIds = new List<string>();
    public List<string> passedVisitorEventIds = new List<string>(); // 客を正しく通した PassVisitor ミッションのイベント

    public List<string> activeFlags = new List<string>();

    public List<SavedMemo> memos = new List<SavedMemo>();
}
