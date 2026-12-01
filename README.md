# TOKYO DOMINION

東京都の自治体を舞台にした、スマートフォン向けターン制領土拡大型戦略シミュレーションです。自治体同士の競争を描く架空のゲームであり、実際の自治体制度や政治を再現するものではありません。

## 使用技術・開発環境

- Unity 6（6000.0系）とC#
- 2D、横画面、iOS / Androidを想定
- データ形式: JSON（自治体データ）、将来の地理データ: GeoJSON
- オフライン・シングルプレイ。バックエンドやオンライン機能は導入しません。

## 起動方法

Unity Hubで`Unity/`フォルダをプロジェクトとして開き、Unity 6で読み込みます。Build Settingsの最初のシーンは`Assets/Scenes/TitleScene.unity`です。Unity EditorでTitleSceneを開いてPlayを押すとタイトル画面を確認できます。Android / iOSのビルドには各プラットフォームのUnity Build Supportが必要です。

既存のGodotプロトタイプもリポジトリルートに保持しています。Godot 4で開く場合はルートの`project.godot`を使用してください。CLIでは`godot --path .`で起動し、既存テストは`godot --headless --path . --script res://tests/test_municipality_manager.gd`で実行できます。ルートの`data/municipalities.json`には既存プロトタイプ用の自治体ID・名称が収録されています。Unity側とは別のプロジェクトです。

## プロジェクト構成

```text
Unity/
  Assets/
    Scenes/                 TitleScene、GameScene
    Scripts/
      Core/                 ゲーム状態、ターン進行
      Municipality/         自治体モデル、JSON検証・検索
      UI/                   画面表示と共通UI生成
      Save/                 将来のセーブデータ形式
    Resources/Data/         起動時に読み込むJSON
  Packages/                 Unityパッケージ定義
  ProjectSettings/          Unity・画面・シリアライズ設定

data/, scenes/, scripts/, tests/, project.godot   既存Godotプロトタイプ
```

UnityのVersion Control ModeはVisible Meta Files、Asset SerializationはForce Textです。Unityの生成物（Library、Temp、Buildなど）はGit管理しません。`.meta`ファイルはアセット参照を保つためGit管理します。

## 現在の実装状況

- Unityプロジェクトの横画面・モバイル初期設定と、タイトル / ゲームシーン
- タイトル画面からゲーム画面への遷移、ターン進行、自治体情報表示
- JSONからの自治体読み込み、必須値・数値範囲・重複IDの検証、ID検索
- 5自治体分のバランス調整用サンプルデータ
- セーブデータのスキーマ案（実際のファイル保存・ロードは未実装）

Unity Editor上でのシーン実行、各プラットフォームへのビルドはまだ確認していません。

## Gitブランチ運用

- `main`: 安定版
- `develop`: 開発内容の統合先
- `feature/<機能名>`: 個別機能の開発用。Pull Requestで`develop`へ統合します。
- シーンやPrefabを複数人が同時編集しないよう、担当を分け、Force Text形式の差分をレビューします。

## 今後の開発予定

1. 自治体選択と東京都62自治体の正式データ・隣接関係
2. GeoJSON地図表示
3. 経済、外交、軍事、AI、イベント、研究システム
4. 完成版セーブ / ロード
5. iOS / Android実機でのレイアウト・操作確認

戦闘、オンライン、課金・広告、バックエンドは今回の基盤に含めていません。
