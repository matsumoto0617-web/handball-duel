# ハンドボール対決（handball-duel）

大学ハンドボールの「1本」をめぐる、シューターとキーパーの1対1を再現するゲーム。
Unity 6（C#）で作り、WebGL（ブラウザ版）として公開して、iPhone などのスマホからリンクで遊ぶ。

## 遊べる場面（第1段階）

| 場面 | シューターで打つ | キーパーで止める |
|---|---|---|
| 7mスロー | 笛から3秒以内に投げる。GKは前に出てくることもある | シューターの体の向きを読んで飛ぶ。早く動きすぎると逆を突かれる |
| 9mジャンプシュート | 助走して跳び、DFのブロックを避けて打つ | ブロックと反対側を守る |

- 操作：ドラッグで狙い → 指を離して投げ始める → 輪が重なった瞬間にタップ（タイミングで精度と球速が変わる）
- シュートの種類：ストレート／ループ（前に出たGKの頭越し）／バウンド
- 1ラウンド5本。結果は最高記録として端末に保存される

## フォルダー構成

```
Assets/
  Scripts/        ゲーム本体（C#）
    DuelManager.cs  進行（準備→狙う→振りかぶり→飛行→結果）
    ShotModel.cs    ボールの軌道・GKの判定・ブロック判定
    Player.cs       選手（Mixamoキャラ＋ビブス＋アニメ切り替え）
    Arena.cs        体育館・コート・ゴール・ネット・観客
    Hud.cs          画面の文字とボタン
    Sfx.cs          効果音（その場で合成）
    Tuning.cs       バランス数値の読み込み
  Editor/
    MixamoSetup.cs  Mixamo素材の取り込み設定とアニメーター自動作成
    BuildScript.cs  WebGLビルド
  Resources/
    tuning.json     バランス数値（ここを編集する）
    Characters/     Mixamoのキャラクター（Shannon）
    Fonts/          日本語フォント（使う文字だけに絞ったもの）
  Mixamo/Anims/   Mixamoの動き（GKのセーブ、投げ、走りなど）
  WebGLTemplates/ スマホ向けのページの枠
tools/
  balance_sim.py      成功率のシミュレーション（Python）
  make_font_subset.py フォントの絞り込み（Python）
```

## バランス調整

`Assets/Resources/tuning.json` の数値を変えたら、次で成功率を確かめる。

```
python tools/balance_sim.py
```

現在の目安：7mスロー 約60〜80%、9mジャンプシュート 約30〜45%（実際の大学・トップレベルの数字に近づけている）。

## ビルド

Unity 6000.6.12f1（WebGL Build Support が必要）。メニュー「Handball → WebGL でビルド」、またはコマンドで：

```
Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod HandballBuild.BuildScript.BuildWebGL -logFile build.log
```

出力は `Builds/WebGL`。これを GitHub Pages で公開する。

## 素材

- キャラクター・アニメーション：Adobe Mixamo（無料、ゲームへの組み込み可）
- フォント：Noto Sans JP（SIL Open Font License）
