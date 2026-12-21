# TOKYO DOMINION

東京都の自治体を舞台にした、スマートフォン向けターン制領土拡大型戦略シミュレーションです。自治体同士の競争を描く架空のゲームであり、実際の自治体制度や政治を再現するものではありません。

## 使用技術・開発環境

- Unity 6（6000.0系）とC#
- 2D、横画面、iOS / Androidを想定
- データ形式: JSON（自治体データ）、将来の地理データ: GeoJSON
- オフライン・シングルプレイ。バックエンドやオンライン機能は導入しません。

## 起動方法

Unity Hubで`Unity/`フォルダをプロジェクトとして開き、Unity 6で読み込みます。Build Settingsのシーン順は`TitleScene` → `MunicipalitySelectScene` → `GameScene`です。Unity EditorでTitleSceneを開いてPlayを押すとタイトル画面を確認できます。Android / iOSのビルドには各プラットフォームのUnity Build Supportが必要です。

既存のGodotプロトタイプもリポジトリルートに保持しています。Godot 4で開く場合はルートの`project.godot`を使用してください。CLIでは`godot --path .`で起動し、既存テストは`godot --headless --path . --script res://tests/test_municipality_manager.gd`で実行できます。ルートの`data/municipalities.json`には既存プロトタイプ用の自治体ID・名称が収録されています。Unity側とは別のプロジェクトです。

## プロジェクト構成

```text
Unity/
  Assets/
    Scenes/                 TitleScene、MunicipalitySelectScene、GameScene
    Scripts/
      Core/                 ゲーム状態、ターン進行
      Municipality/         自治体モデル、JSON検証・検索
      UI/                   画面表示と共通UI生成
      Save/                 将来のセーブデータ形式
    Resources/Data/         起動時に読み込むJSON
  Tools/                    自治体データの元CSVと生成スクリプト（Unityにはインポートされません）
  Packages/                 Unityパッケージ定義
  ProjectSettings/          Unity・画面・シリアライズ設定

data/, scenes/, scripts/, tests/, project.godot   既存Godotプロトタイプ
```

UnityのVersion Control ModeはVisible Meta Files、Asset SerializationはForce Textです。Unityの生成物（Library、Temp、Buildなど）はGit管理しません。`.meta`ファイルはアセット参照を保つためGit管理します。

## 現在の実装状況

- Unityプロジェクトの横画面・モバイル初期設定と、タイトル / ゲームシーン
- タイトル → 自治体選択 → ゲーム画面の遷移、ターン進行、自治体情報表示
- 自治体選択画面: 区部 / 多摩 / 島しょのタブ、スクロール一覧、選択中自治体の詳細、選んだ自治体でゲーム開始
- JSONからの自治体読み込み、必須値・種別・地域・団体コード・数値範囲・重複ID/コードの検証、ID・地域別検索
- 東京都62区市町村の正式データ（全国地方公共団体コード、名称、種別、地域、人口）
- 自治体の隣接関係データ（陸の隣接130組、島しょ部の海路9本）の読み込みと検証（未知のID・自己参照・重複・種別の誤り・到達できない自治体を検出）、隣接判定・隣接自治体の取得

### 自治体データと出典

能力値はすべて公的統計から算出しています。各指標を62自治体の中で10〜95に換算し（規模を表す値は対数で換算）、2つの指標を使う項目は平均しています。

| 項目 | 元データ | 出典 |
|---|---|---|
| 人口 | 推計人口（2026年11月1日） | 東京都「東京都の人口（推計）」 |
| 資金 | 歳入決算総額（2022年度、億円） | 総務省 地方財政状況調査 |
| 経済 | 納税義務者1人当たり課税対象所得（2024）、人口当たり民営従業者数（2021） | 総務省 市町村税課税状況等の調、経済センサス-活動調査 |
| 産業 | 製造品出荷額等（2023） | 経済構造実態調査 |
| インフラ | 可住地面積当たり鉄道駅数（2024）、人口集中地区人口比率（2020） | 国土交通省 国土数値情報（鉄道・行政区域）、国勢調査 |
| 治安 | 人口当たり刑法犯認知件数（2025、少ないほど高い） | 警視庁 区市町村の町丁別認知件数 |
| 軍事 | 15〜64歳人口（2020） | 国勢調査 |
| 外交 | 昼夜間人口比率（2020） | 国勢調査 |
| 安定 | 完全失業率（2020）、転出率（2024）（低いほど高い） | 国勢調査、住民基本台帳人口移動報告 |

総務省・経済産業省・国勢調査の値は、e-Stat「統計でみる市区町村のすがた2026」（総務省統計局）から取得しています。軍事・外交はゲーム上の見立てで、実際の軍事力や外交力を表すものではありません。

### 隣接関係データ

`Unity/Assets/Resources/Data/adjacency.json`に、自治体どうしのつながりを`land`（陸の隣接）と`sea`（海路）の2種類で収録しています。東京都内の自治体どうしのみで、神奈川県・埼玉県・千葉県・山梨県との境界は含みません。

- 陸の隣接: 国土交通省 国土数値情報「行政区域データ」（2025年1月1日時点、N03-20250101_13）の境界から、線で接している組を求めました。点で接するだけの組（10m未満）は隣接としません。共有する境界のおおよその長さを`boundaryMeters`に記録しています。所属未定地（鳥島、新海面処分場の未帰属部分など）はどの自治体にも含めません。
- 海路: 島しょ部の9町村は陸で接していないため、定期旅客航路の寄港順に隣どうしをつなぎました。竹芝桟橋のある港区が本土側の港です。新島と式根島はどちらも新島村なので、新島村から神津島村へつないでいます。航空路線（調布飛行場、羽田空港、ヘリコミューター）は含みません。

| 航路 | 運航 | つながり |
|---|---|---|
| 竹芝〜大島〜利島〜新島・式根島〜神津島 | 東海汽船 | 港区—大島町—利島村—新島村—神津島村 |
| 竹芝〜三宅島〜御蔵島〜八丈島 | 東海汽船 | 港区—三宅村—御蔵島村—八丈町 |
| 八丈島〜青ヶ島 | 伊豆諸島開発 | 八丈町—青ヶ島村 |
| 竹芝〜父島 | 小笠原海運 | 港区—小笠原村 |

航路と寄港順は、東京都の観光公式サイトGO TOKYO「東京の島々へは船や飛行機でアクセス」（2026年5月時点）と各社の時刻表によります。

`Unity/Tools/`のファイル:

- `municipality_source.csv`: 団体コード、名称、種別、地域、現在の人口
- `municipality_stats.csv`: 上の表の元になる公的統計の値
- `build_municipality_stats.py`: ダウンロードした元ファイルから`municipality_stats.csv`を作成（取得先URLはスクリプト冒頭に記載。`xlrd`と`shapely`が必要）
- `generate_municipalities.py`: 2つのCSVから`Unity/Assets/Resources/Data/municipalities.json`を生成
- `build_adjacency.py`: 国土数値情報 行政区域データのGeoJSONから`municipality_land_borders.csv`（陸の隣接と境界の長さ）を作成（取得先URLはスクリプト冒頭に記載。`shapely`が必要）
- `sea_routes.csv`: 島しょ部の海路（航路名・運航会社）
- `generate_adjacency.py`: 陸の隣接と海路から`Unity/Assets/Resources/Data/adjacency.json`を生成し、全自治体がつながっていることを確認

```bash
python3 Unity/Tools/build_municipality_stats.py <元データのフォルダ>   # 統計を更新するときのみ
python3 Unity/Tools/generate_municipalities.py
python3 Unity/Tools/build_adjacency.py <N03-20250101_13.geojson>   # 境界データを更新するときのみ
python3 Unity/Tools/generate_adjacency.py
```

Unity Editor上でのシーン実行、各プラットフォームへのビルドはまだ確認していません。

## Gitブランチ運用

- `main`: 安定版
- `develop`: 開発内容の統合先
- `feature/<機能名>`: 個別機能の開発用。Pull Requestで`develop`へ統合します。
- シーンやPrefabを複数人が同時編集しないよう、担当を分け、Force Text形式の差分をレビューします。

## 今後の開発予定

1. 自治体の隣接関係データ
2. GeoJSON地図表示
3. 経済、外交、軍事、AI、イベント、研究システム
4. 完成版セーブ / ロード
5. iOS / Android実機でのレイアウト・操作確認

戦闘、オンライン、課金・広告、バックエンドは今回の基盤に含めていません。
