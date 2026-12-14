# Tensei Colonists 開発メモ(引き継ぎ用仕様書)

別のゲームで保存した入植者を,今のゲームに「転生」させるRimWorld MOD.
VeteranColonist(Udon氏)に着想を得たが,ライセンスがないため**コード,Def,画像,翻訳はすべて新規**.
元MODや逆コンパイルしたコードを持ち込まないこと(バニラのコードやDefを参考にするのは可).

- ライセンス: MIT(`LICENSE`).GitHub: Kulur-K/TenseiColonists(公開).Workshop: 3856101394(2026-12-14公開.`About/PublishedFileId.txt`)
- packageId: `klr.TenseiColonists` / 名前: Tensei Colonists / バージョン 0.1.0(1.0未満は開発中)
- 対象: RimWorld 1.6 / 1.7(`LoadFolders.xml`: `/`,`Common`,`<版>`)
- 言語: 英語,日本語のみ.日本語のゲーム内文章は半角の「, . ?」を使う
- 小さい文字は `GameFont.Tiny`
- 旧フォーク(VeteranColonist_dev)は公開しない.ユーザー自身が足した仕様だけを引き継いだ

## ビルド

クラウド(Linux)で `dotnet build Source/Build/<版>/TenseiColonists.csproj -c Release`.
参照は NuGet の `Krafs.Rimworld.Ref`(1.6: net472,1.7: net10.0).出力は `<版>/Assemblies/TenseiColonists.dll`.
ゲームDLLは不要.Harmony は `Lib.Harmony.Ref`(コンパイル時のみ,DLLは同梱しない).前提MODに Harmony(`brrainz.harmony`).配置はゲームの `Mods\TenseiColonists` に配布物(About,Common,1.6,1.7,Textures,LoadFolders.xml)をコピー.

## ファイル形式

`<ユーザーデータ>/TenseiColonists/<soulId>.xml`(`GenFilePaths.SaveDataFolderPath` 直下.Windows では `AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios\TenseiColonists`)
```
<TenseiColonist>
  <info>…SoulInfo(一覧用の要約)…</info>
  <pawn>…Scribe_Deep で保存したポーン…</pawn>
</TenseiColonist>
```
- soulId: `w<世界のpersistentRandomValue(16進8桁)>_<ThingID>`.転生して来た人は前世の soulId を引き継ぐので,保存し直すと同じファイルを更新する
- 旧VeteranColonistのファイル(`<ユーザーデータ>/VeteranColonist/VeteranColonist_*.xml`,`<character><SavedColonist>`)は,一覧の「取り込む」ボタンでこの形式にコピーする.soulId は `legacy_<ThingID>`.元ファイルは変更しない
- info: 名前,性別,誕生tick,肉体年齢tick,ゼノタイプ,生い立ち,特性(`def|degree`),スキル(`def|level|passion|x=無効`),関係(`def|相手のsoulId`),コロニー名,世界名,保存日時,ゲーム版,有効MOD一覧

## 登場の流れ

1. `TenseiWorld`(WorldComponent)が1時間ごとに `Rand.MTBEventOccurs(平均日数)`.開始から猶予日数の間は何もしない
2. `TenseiArrival.TryArrive`: 候補(登場オン,待機中,生まれている)から登場方法を重みで選び,人を選ぶ.赤子はポッド降下のみ
3. `PawnPreparer.Prepare`: 読み込み(下記) → ID振り直し(ポーン,装備,所持品,hediff,遺伝子,能力) → 前の世界への参照を切る(関係,ジョブ,所有,任務,囚人/奴隷状態,相手不明の社会的記憶) → 爵位 → 年齢 → 引き継ぎフィルタ → イデオロギー
   `SoulArchive.LoadRaw`: ポーンXMLを `PawnXmlSanitizer` で掃除(前の世界への参照 `Faction_` `Ideo_` `Thing_` など → null,参照だけのリスト要素や辞書の組は削除,ジョブ削除,今のゲームにないThingDefのアイテム削除)してから一時ファイル経由で読む.他MOD(Defaults)が読み込み中に設定を保存して Scribe を止めることがあるため,中断を検知して1回だけやり直す.スキルを引き継がないときは VSE の専門技能(`skills/expertise`)も空にする
   最後に「転生の余韻」(思い出 `TC_PastLifeMemory`,気分+3,10日)を付ける(設定でオフ可)
4. 実行.失敗したら放浪者,ポッド降下の順に試す.成功したら関係を復元して記録(`ArrivalRecord`)
5. 記録の更新: 加入したら「登場済み」で確定.加入前に死亡,消滅,クエスト終了で世界ポーンになった場合は待機に戻る
6. このワールドで保存した人(soulId が今の世界の `w<キー>_`)は,この世界では登場しない(状態 `Native`「この世界の出身」).死んでも同じ世界で生き返れると不死になるため

| 方法 | 実装 |
|---|---|
| 放浪者 | `TC_Wanderer`(IncidentWorker_WandererJoin のサブクラス) |
| 追われる者 | クエスト `TC_Quest_Chased`(襲撃付き) |
| 囚われの身 | クエスト `TC_Quest_Prisoner`(サイト `TC_Prisoner`) |
| 行き倒れ | クエスト `TC_Quest_Refugee`(サイト `TC_DownedRefugee`) |
| 野人 | `TC_WildMan` |
| ポッド降下 | `TC_DropPod` |

### 新規ゲームの初期メンバー

入植者作成画面(`Page_ConfigureStartingPawns`)のタイトル行中央に「転生者から選ぶ」ボタン(Harmony postfix.下段は他MODのボタンで埋まりやすい).選んだ枠を転生者に置き換え,`ArrivalRecord`(joined=false)を付ける.最初の更新で加入扱い.置き去り,置き換え,ランダム生成で外れたら待機に戻る.転生者の枠でランダム生成を押すと確認を出す(`StartingPawnUtility.RandomizePawn` prefix).

クエストは `QuestNode_TenseiPawn` で準備済みのポーンを受け取る.Incident と Quest はどれも `baseChance 0` / `isRootSpecial` で,ストーリーテラーは選ばない.

## 引き継ぎ(`InheritProfile`)

共通設定 + 入植者ごとの個別設定(MOD設定の `Overrides`,soulId がキー).表示順とグループ(`SettingsWindow.Groups`):

| グループ | 項目(既定) |
|---|---|
| 名前 | 名,ニックネーム,姓,肩書き(`story.title`)(すべてオン) |
| 人となり | 経歴(オン),特性(オン),外見(オン.髪型,ひげ,タトゥー,頭,体型.肌と髪の色は遺伝子のまま) |
| 能力 | スキル(オフ),情熱(オン),超能力(オフ),異種遺伝子(オフ) |
| 体 | 負傷と症状(オフ),義肢・バイオニクス(オフ) |
| 持ち物 | 衣服・武器・所持品(オフ) |
| 人間関係 | 恋人・婚姻(オン),親子(オン) |
| 記憶と経歴の記録 | 気分の記憶(オフ),記録(オフ),爵位(オフ) |
| 信仰 | コロニーのイデオロギーにする(オフ) |

- 古い設定ファイルは true を省略して保存していたので,読み込みの既定値は true のまま,書き込みは `forceSave`.後から分けた「情熱」「義肢」は,ファイルにない場合それぞれ「スキル」「負傷と症状」と同じ値にする
- VSE など他MODごとの個別項目は作らない(ユーザー方針)
詳細な動作は `InheritFilter.cs` と `BirthDate.cs` のコメント(旧フォークでユーザーと決めた仕様のまま).
- 関係は「両方がこの世界にいるとき」だけ復元する(登場済みの保存入植者,またはこのゲームから保存した入植者)
- 年齢: 生年月日準拠(既定)なら,この世界の暦年齢を上限に若返る.まだ生まれていない人は登場しない

## 設定画面

- 入植者タブ: 左=保存する人(入植者と奴隷,キャラバン含む),中=保存済み一覧(登場オン,状態色,無効MOD警告,上書き防止の鍵),右=詳細(肖像.この世界にいる人は本人を描く.年齢,特性,スキル,前世,無効MOD,今すぐ登場,引き継ぎ設定,削除).鍵は かかっている=白,外れ=灰,マウスオーバー=黄
- 引き継ぎタブ: 「全般」(年齢は生年月日に準拠,転生の余韻) + 共通の引き継ぎ設定(2列).個別設定ダイアログは同じグループを1列で
- 登場タブ: 平均日数(1〜120),猶予日数(0〜60),方法ごとの重み(0〜10,割合表示)
- 「今すぐ登場」「今すぐ誰かを登場させる」は開発者モードのときだけ表示(テスト用)
- 状態色: 緑=待機,灰=除外/未誕生,青=登場の途中,黄=在籍,赤=登場済み/この世界の出身

## 保存場所

| データ | 保存先 |
|---|---|
| 頻度,重み,年齢モード,共通/個別の引き継ぎ,上書き防止 | MOD設定 |
| 登場オンの一覧,登場記録 | セーブデータ(TenseiWorld) |
| 保存した入植者 | `<ユーザーデータ>/TenseiColonists/` |

## 未検証・今後

- 2026-12-10〜11 にユーザーがゲーム内で一通り確認済み.新しい引き継ぎ項目(名前,経歴,外見,情熱,義肢)と転生の余韻はゲーム内未確認
- 見送り: 初期メンバー専用の引き継ぎ設定,健康の3段階,装備の細分化.名前と誕生日での照合(Character Editor で持ち込んだ人との関係)は不採用
- 残っている既知のログ: VAspirE と Royalty Tweaks が読み込み途中の依存症を見て「had some null needs」を出す(ゲームが自動で補う)
- 旧フォークの案「登場時フック(RJWPreceptTweaks 用)」は未実装.RJW固有処理は入れない方針
