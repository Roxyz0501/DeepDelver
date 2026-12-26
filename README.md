# Deep Delver

<img src="DeepDelver/images/icon.png" alt="Deep Delver" width="96" align="right">

ディープダンジョンのための攻略支援プラグイン。死者の宮殿、アメノミハシラ、オルト・エウレカ、ピルグリム・トラバースに対応します。作者は Roxyz0501 です。

**`/ddv` で攻略パネルを開きます。** 突入すると独立した HUD に残り時間や周囲の状況が表示されます。自動移動、ターゲットの変更、戦闘、アイテム使用、パーティへの投稿は行いません。

非公式の外部ツールです。FFXIV 運営は外部ツールの使用を禁止し、アカウントの利用停止などの対象になると案内しています。[公式のお知らせ](https://jp.finalfantasyxiv.com/lodestone/topics/detail/33dc2350ac49e2155dbc0c76ed2cdd78262e2f39)

## 導入とコマンド

Dalamud API 15 用。依存プラグインはありません。Dalamud のカスタムプラグインリポジトリに [Roxyz0501 の共通インデックス](https://raw.githubusercontent.com/Roxyz0501/DalamudPluginRepo/main/repo.json) を登録して有効にし、プラグインインストーラーで **Deep Delver** を検索してください。既に登録している場合は再登録不要です。[配布 ZIP](https://github.com/Roxyz0501/DeepDelver/releases/latest) も利用できます。

| コマンド | 動作 |
| --- | --- |
| `/ddv` | 攻略パネルを開閉。取得・描画停止後は再開 |
| `/ddv config` | 設定を開く |
| `/ddv hud` | 突入中の HUD の表示を切り替える |
| `/ddv mark` | 現在地にこの階だけの注意印を置く |
| `/ddv undo` | 最後に置いた注意印を取り消す |

## 初めて使うとき

1. **探索** でダンジョンを選び、所持数を確認します。先頭は選択中のダンジョン専用の回復薬です。通常の所持品4ページから確認ボタンを押した時点の数を集計します。食事や装備などのチェックは手動です。
2. **階層攻略** で10階分の区間を選ぶと、全50区間の攻略メモと時間配分を確認できます。自分用のメモは区間別に保存され、冒頭が HUD に表示されます。**要注意敵** は敵名や「視線」「中断」などで検索できます。85件の敵名IDに対応し、同じ名称・対処の行はまとめます。[攻略情報の参照先](GUIDE_SOURCES.md)
3. **アイテム** で各ダンジョンの専用品を予習できます。突入中は現在のダンジョンを選ぶと所持数、効果中、上限などを確認できます。特殊枠は所持情報のみです。「現在の階層へ」で探索中の区間に戻ります。
4. **設定** で残り時間、HP、ボス用の時間、レーダーの範囲と大きさを調整します。タイトル部分をドラッグして HUD を移動し、配置後に固定するとクリックがゲームに通ります。戻したい場合は「HUDを画面内に戻す」を押してください。

## 探索中の見方

- **時間**　残りからボス用の時間（初期値8分）を引き、現在階を含むボス前までの残り探索階数で割ります。最後の区間はボスなし、または99階ボスに合わせて計算します。ボス階・報酬階では配分を省略します。残りが不明のときは `--:--` です。
- **レーダー**　北が上。自分は白い矢印、仲間は水色、敵は赤い点と向きの線、宝箱は黄色の四角、財宝は金の輪、転移先は緑、再生は紫です。ピンクの × は手動の注意印です。ゲームから取得できた範囲のみを表示し、壁の向こう側を含む場合があります。軌跡と注意印は階ごとにリセットされます。
- **部屋図**　白点は現在地、緑の枠は転移先、紫の枠は再生、水色の枠は開始地点です。開示済みで両側の扉が一致する部屋の中から、転移先までの最短経路を緑色で示します。現在地や接続が不明なときは経路を表示しません。**隠れた罠の検知や経路の安全判定はありません。** 転移と再生の数値はゲームの進捗値です。開放はゲーム側で確認してください。
- **戦闘**　自分対象の詠唱を優先し、敵の技名、残り秒数、中断可否を表示します。HP低下時や複数の敵に狙われた場合は手持ちの立て直し候補を最大2件表示します。対象や付近の要注意敵には対処ヒントが出ます。ピルグリム・トラバース99階では、2体が取得範囲に入っているときに両方のHPと差の概算を表示します。全攻撃の予告や中断成功は保証できません。ボス手前とボス階では区間の攻略メモも出ます。
- **専用品**　HUD の「上限」は所持数3に達した通常枠の種類数です。リレイズの残数と効果、現在の階層効果や取得できた次階の効果を表示します。

## 挑戦履歴と保存

計測した区間ごとに開始時刻、階層、経過時間、各階の滞在時間、自分の戦闘不能回数を記録します。踏破はゲームから完了通知を受けたときだけ表示します。退出・終了などで計測が途切れた記録は「計測終了」です。途中参加やプラグインの再読込時は観測できた期間だけが対象で、飛ばした階は0秒になります。

「挑戦履歴」で行を選び「比較基準にする」を押すと、同じダンジョン・開始階の別の記録を選んで各階の時間差を比較できます。マイナスは短縮、プラスは超過です。表示は現地時刻、保存は開始日の UTC 基準です。

設定フォルダーの `settings.json` に言語・設定・区間メモを保存し、正常なバックアップを最大3世代保持します。変更があるときだけ60秒ごとに保存し、ログアウト・通常終了時にも反映します。強制終了時は未保存の変更が失われることがあります。履歴は `runs/yyyy-MM-dd/` に1区間1ファイルで保存します。メモと履歴は同じ環境のキャラクター間で共有します。キャラクター名・座標履歴・所持品は保存しません。外部への送信もありません。

## Language and development

**Language settings / 言語設定** switches between 日本語, English, Deutsch, Français, 한국어, 简体中文 and 繁體中文. The initial selection uses the game language, then the Dalamud UI language, then English. The saved choice takes precedence. The game supplies dungeon, enemy, action and item names and descriptions in its own language. The plugin does not translate personal notes.

Build on Windows with .NET 10 and the Dalamud API 15 development files. Run `./package.ps1` in PowerShell 7. It performs a locked restore, Release build, tests and packaging. For the optional game sheet and native UI tests, set `FFXIV_SQPACK` to the game's sqpack directory if the default installation path differs. See [validation and limits](VALIDATION.md).

[MIT License](LICENSE) · [Issues](https://github.com/Roxyz0501/DeepDelver/issues) · [Optional support on Ko-fi](https://ko-fi.com/roxyz0501)
