# ReceptionCheck（ソースコード）

会社の受付係になって、来訪者が出した書類を照合し、「通す」「追い返す」「警備員を呼ぶ」を判断する 2D 審査ゲームです。
日単位で進み、日ごとにルール・来客・電話の指示・シナリオが変わります。

> このリポジトリにはソースコードとプロジェクト設定だけを入れています。
> こちらのゲームは二次創作ゲームのため、シーン・プレハブ・マスターデータ・画像・フォント・購入アセットは権利の都合で含めていないので、このままではゲームとして遊べません。

## 環境

- Unity 6000.4.4f1（URP 2D）
- uGUI + TextMesh Pro
- 新 Input System

## 主な仕組み

| 仕組み | 内容 | 主なファイル |
|---|---|---|
| 書類の照合 | 2 つの項目を選んで矛盾を判定する。カテゴリーの組み合わせごとに判定メソッドを登録する Strategy 方式 | `Manager/InspectManager.cs` |
| 判定 | 返却時に、入館証の色・予約・矛盾・その日のルールから正誤を決める | `Manager/JudgeManager.cs`, `Manager/RuleEvaluator.cs` |
| ルール | Day1 から累積して追加・廃止されるルールを管理（取引停止の会社、遅刻の許容時間など） | `Manager/RuleManager.cs` |
| 来客 | 固定客・電話イベント客・ランダム客から 1 日の来客スケジュールを組み、ゲーム内時計で到着させる | `Manager/VisitorManager.cs` |
| 会話・尋問 | 会話ウィンドウのキュー、尋問と後出し書類・賄賂などの分岐 | `Manager/DialogueManager.cs` |
| イベント | 発生条件・ミッション・システムフラグによるシナリオ分岐とエンディング | `Manager/GameEventManager.cs`, `Manager/SystemFlagManager.cs` |
| セーブ | 1 日の終わりの状態を JSON で保存（スロット 3 つ + オートセーブ） | `Manager/SaveManager.cs`, `Save/SaveData.cs` |
| デバッグ | 指定した正解率で自動プレイし、日をまたいだ進行を確認する | `UI/DebugAutoPlayer.cs`, `UI/DebugPanel.cs` |

## 設計

- マネージャーは `ServiceLocator` に集め、マネージャー同士は直接参照を持たずに `ServiceLocator.Instance.xxxManager` 経由で呼び合います。
- マスターデータ（来訪者・書類・ルール・シナリオ・ショップなど）はすべて ScriptableObject で定義し、`MasterDataManager` から引きます。
- 時刻は「0 時からの経過分」、日付は「通算日数」で内部処理し、表示する時だけ `TimeUtil` で文字列にします。
- `Assets/Editor/` には、マスターデータを Inspector で入力しやすくする PropertyDrawer を置いています。

## ディレクトリ

| パス | 内容 |
|---|---|
| `Assets/Scripts/Manager/` | ゲーム進行・書類・判定・来客・会話・電話などのマネージャー |
| `Assets/Scripts/Document/` | 書類 UI（名刺・社員証・入館証・メモ・アポイント帳・マニュアル）とドラッグ・照合部品 |
| `Assets/Scripts/Visitor/` | 来訪者・会話・来客スケジュールのデータ定義 |
| `Assets/Scripts/Event/` | シナリオ・イベント・システムフラグのデータ定義 |
| `Assets/Scripts/Save/` | セーブデータと、タイトル・セーブロード画面 |
| `Assets/Scripts/Shop/` | ショップ |
| `Assets/Scripts/Object/` | 机まわりの小物（電話・時計・シュレッダー・入館証ディスペンサー） |
| `Assets/Scripts/UI/` | 汎用 UI 部品とデバッグ用ツール |
| `Assets/Editor/` | Inspector 用の PropertyDrawer |
