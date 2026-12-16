# AIDrivenFramework 🚀  
**Unity × ローカルLLM セーフフレームワーク**

Unity にローカル LLM を安全に統合するための  
セットアップ & 実行管理フレームワークです。

<img src="https://github.com/hatomaru/AIDrivenFramework/blob/main/Docs/Banner.png" width="800">

[![License](https://img.shields.io/badge/LICENSE-MIT-green.svg)](LICENSE)  
[![Discord](https://img.shields.io/badge/Discord-CommunityGuild-5865F2?logo=discord&logoColor=white)](https://discord.gg/dfzwqCHSW2)

🎥 [紹介動画](https://www.youtube.com/watch?v=_Foj7tXq_Ss)  
[English version Readme is here](README.md)

---
## 🎞 Demo

### モデルセットアップデモ
<img src="https://github.com/hatomaru/AIDrivenFramework/blob/main/Docs/ja/AISetupWalkthrough.gif" width="800">

---
## 🛠 システムアーキテクチャ

![System Flow](Docs/system_flow.png)

AIDrivenFrameworkは、柔軟なExecutorアーキテクチャを通じてUnityで作られたゲームとローカルLLM環境を接続します。

---
## ✨ 主な機能

- 🎯 **Unity向け設計**: Play Mode・ビルド対応でゲームにスムーズに統合可能
- 🧠 **シンプル統合**: 三行のコードでローカルLLMをゲームに組み込み可能
- 💬 **ストリーミング生成対応**: 生成テキストを逐次受信・表示。チャットやインタラクティブな演出に活用可能。
- 🔁 **自動リトライ機構**: 生成に失敗した場合も最大3回まで自動で再試行
- 🛠 **統合セットアップウィザード**: Ollama不要・GUIで簡単に導入
- 🚀 **自動セットアップ起動**: AISetupが存在する場合、初回実行時に自動でセットアップを開始
- 🔒 **安全設計**: モデル準備完了前の生成を防止
- ⚡ **自動初期化**: Play開始時にLLM環境を自動準備
- 🧩 **モジュラー実行基盤**: CLI・HTTP・カスタムを柔軟に切り替え
- 🧼 **クリーン＆安定実行**: CLIノイズ完全除去で純粋な応答だけ返却

Unity 側は、最小限かつクリーンな API のみを扱います。

---

## ⚡ クイックスタート

### 1️⃣ インストール

OpenUPMからのインストールを推奨します：

```bash
openupm add com.hatomaru.ai.framework
```

または、Unity Package Managerから次のGit URLを追加します：

```
https://github.com/hatomaru/AIDrivenFramework.git?path=src/AIDrivenFramework
```

> [!IMPORTANT]
> Git URLから導入する場合は、後述する必須依存パッケージを先にプロジェクトへ追加してください。依存パッケージは本リポジトリに同梱されていません。

---

### 2️⃣ ローカルLLMの準備 (Ollamaを使用しない場合)

以下は別途ダウンロードしてください：

- `llama.cpp`
- `.gguf` モデルファイル

（本リポジトリには含まれていません）

> [!TIP]
> llama.cpp のビルド済みバイナリ：  
> https://github.com/ggerganov/llama.cpp/releases  
>  
> 推奨モデル例：  
> https://huggingface.co/elyza/Llama-3-ELYZA-JP-8B-GGUF  

---

### 3️⃣ 初期化

環境が未設定の場合：

- セットアップシーンが自動で開きます  
- オプションの **AISetup** コンポーネントが必要です  

> [!TIP]
> `IsPrepared()` はオプションの `GenAI` インスタンスを受け取ります。
>
> 既存のインスタンスを渡すことで、ヘルスチェック後にLLMプロセスが終了するのを防ぎ、
> モデルの二重読み込みを回避し、起動パフォーマンスを向上させます。
>

---

### 4️⃣ 生成

```csharp
using AIDrivenFW.API;

var genAI = new GenAI();
var result = await genAI.Generate("Hello AI");
Debug.Log(result);
```

JSON Schemaで出力を制約する場合は、最後のオプションに`StructuredOutputOptions`を渡します。スキーマはJSONまたはYAMLで記述できます。

```csharp
using AIDrivenFW.API;
using AIDrivenFW.Core;

const string schema = @"
type: object
properties:
  name:
    type: string
  score:
    type: integer
required: [name, score]
";

var result = await genAI.Generate(
    "キャラクターを1人作成してください。",
    structuredOutput: StructuredOutputOptions.FromYaml(schema));
```

YAMLスキーマは生成前にCoreでJSONへ正規化されます。組み込みのllama.cpp ExecutorではJSON SchemaをGBNFへ変換し、Ollama Executorでは`format`フィールドへJSON Schemaを渡します。独自Executorは`IStructuredOutputExecutor`を実装することで対応できます。

組み込みGBNF変換は、構造化生成で一般的に使う`type`、`properties`、`required`、`items`、`enum`、`const`、`oneOf`、`anyOf`、ローカルの`$defs` / `definitions`参照に対応します。未対応のキーワードは `GenAIConfigurationException` になります。オブジェクトの文法は宣言済みのプロパティを生成し、`additionalProperties: false` を指定できます。

各ランタイム向けの変換結果は、直接取得してテストすることもできます。

```csharp
var source = StructuredOutputOptions.FromJson(jsonSchema);
string llamaGbnf = StructuredOutputFormatConverter.ToLlamaCppGbnf(source);
string ollamaFormatJson = StructuredOutputFormatConverter.ToOllamaFormatJson(source);
```

生成された JSON は `StructuredOutputFormatConverter.ToYaml(result)` で YAML 本文に変換できます。自作型を使う場合は、変換と検証を行う関数を渡します。省略可能な前処理は JSON の構文検査と変換より先に実行されます。

```csharp
Character character = await genAI.GenerateStructured(
    "Create one character.",
    StructuredOutputOptions.FromYaml(schema),
    converter: ParseCharacter,
    preprocess: json => json.Trim());
```

`ParseCharacter` は `Func<string, Character>` とし、必須項目の欠落や型不一致の際に例外を送出します。JSON の構文エラーや変換エラーは `StructuredOutputResponseException` になります。サポートする自作型と項目の規則は変換関数で定義します。

これで準備完了です 🎉

---

## 対応LLMランタイム

- Ollama（HTTP）
- llama.cpp CLI（デフォルトExecutor）
- llama.cpp server（HTTP）

---

## 🧙 セットアップウィザード（AISetupコンポーネント）

オプションの **AISetup** パッケージは、  
初心者向けのセットアップウィザードを提供します。

- 未設定状態の自動検出
- `llama.cpp` 実行ファイル選択GUI
- `.gguf` モデルファイル選択GUI

> [!TIP]
> オプションのサンプルシーンを導入できます
>  
> メニューから手動起動：  
> `Tools > AIDrivenFW > Optional Packages`

セットアップウィンドウからインストール可能（オプション依存）。

> 初回導入を大幅に簡単にします。特に初心者におすすめです。

---

## 🎮 サンプルゲーム

現在、オプションの **Example** パッケージに2本のサンプルゲームを同梱しています。

`Tools > AIDrivenFW > Optional Packages`を開き、**Example Scene**と**AISetup**の両方を選択して**Install Selected**を押すと導入できます。現在のサンプルはAISetupのコンポーネントを参照しているため、Example Sceneだけを導入するとコンパイルできません。

| Sample | 名前 | 概要 | サンプルが使用するExecutor |
|---|---|---|---|
| 1 | AI NPC Roleplay Chat | NPCの人格と会話履歴を保ちながら、AI NPCと自由に会話するサンプル | `OllamaHTTPExecutor` |
| 2 | Guess the Topic | 質問を重ね、ゲームが選んだお題を当てるサンプル | `LlamaHTTPExecutor` |

**企画中・現時点では未同梱：** Dialogue Battle、AI Story Generator

---

## 🎯 主要公開API（V1）

```csharp
using AIDrivenFW.API;
using AIDrivenFW.Config;
using UnityEngine;

public sealed class AIExample : MonoBehaviour
{
    private async void Start()
    {
        var genAI = new GenAI();
        var config = ScriptableObject.CreateInstance<GenAIConfig>();
        config.sysPrompt = "親切なNPCとして応答してください。";

        var isPrepared = await AIDrivenInitializer.Initialize(defaultGenAI: genAI);
        if (!isPrepared) return;

        var result = await genAI.Generate("こんにちは、AI！", config);
        Debug.Log(result);
    }
}
```

上記が推奨されるエントリーポイントです。上級者向けのExecutor実装も公開されていますが、今後の開発で変更される可能性があります。

---

## 🧠 なぜAIDrivenFrameworkなのか？

単なるラッパーではありません。

- モデル未ロード状態での生成を防止  
- プロセス未起動状態を防止  
- APIレベルで安全性を保証  
- Executor差し替えに対応  

**長期的な Unity × AI アーキテクチャ設計** を想定しています。

---

## 🔁 Executor差し替え（上級者向け）

実行レイヤーを差し替え可能：

```csharp
var genAI = new GenAI();
genAI.SetExecutor(customExecutor);
```

デフォルト実装：

```
LlamaCliExecutor
```

HTTP通信や独自プロセス管理も実装可能です。

---

## 🔧 必須依存パッケージ

- [UniTask](https://github.com/Cysharp/UniTask)（非同期処理）
- [LitMotion](https://github.com/AnnulusGames/LitMotion/blob/main/README_JA.md)（UI / アニメーション制御）

---

## 🖥 動作環境

### 最低動作環境
- Unity 6（6000.0）以上（現行のpackage manifestに準拠）
- Windows 10 / 11（64bit）または macOS
- RAM：8GB以上

> 以前のUnityバージョンは、現行のpackage manifestに対する動作検証を行っていません。

### 推奨環境
- RAM：16GB以上
- GPU VRAM：8GB以上（使用するAIモデルに依存）

---

## 💬 コミュニティ

質問・実験共有・Unity × ローカルLLM議論はこちら：

👉 CommunityGuild  
https://discord.gg/dfzwqCHSW2

---

## ⚖ ライセンス

- フレームワーク本体：MIT License  
- モデル・LLM実行環境：含まれません  
- 各公式配布元のライセンスに従ってください  

---

## 🎮 想定ユーザー

- UnityでLLMを使いたい開発者  
- 実行安全性を重視する開発者  
- AI × ゲーム表現を試したい方  
- 実験的OSSに興味がある方  

---

## ✍ 作者より

AIDrivenFramework は  
**「ローカルLLM導入の安全な入り口」** を作るために設計されました。

Issue・PR・改善提案は大歓迎です。


### ゲーム中の生成状態を表示する

ユーザー向けには `Runtime/API` の `PlayerAIStatus` プレハブをシーンに追加し、生成前に `playerStatus.Bind(genAI)` を呼びます。Prefab Mode で **Activity Icon** の Image に Sprite を設定し、**Player AI Status** の日英メッセージを編集できます。フォントや文字サイズは子オブジェクトの **Status Text** で調整します。準備・生成時に表示し、待機時は非表示になります。

開発者向け診断には `GenerationStatusIndicator` プレハブを追加し、ゲームが使う `GenAI` インスタンスを渡します。Inspector で **Japanese** を有効にすると、表示が日本語になります。

**Tools > AIDrivenFW > Setup** の **AI Status Display** から、初期言語を指定していずれかのプレハブを現在のシーンに追加できます。追加済みの表示もここから選択できます。

**Tools > AIDrivenFW > Settings** の **Language > Default Language** で、Player Setup と新規ステータス表示の既定言語を指定します。ユーザー向けバッジの動きは **AI Status Display** で省略できます。

ユーザー向けバッジのフェードと移動は **Player AI Status** の **Show Duration**、**Hide Duration**、**Slide Distance** で調整します。時間を 0 にすると即座に切り替わります。ゲームを一時停止中もアニメーションは進みます。

```csharp
statusIndicator.Bind(ai);
string reply = await ai.Generate(prompt);
```

待機中は表示が隠れます。生成中に表示を開くと、バックエンドと送信先を確認し、リクエストを個別に停止できます。

## Ollama でゲーム内の行動を選ぶ

ローカルで Ollama を起動し、`ollama pull tev1:0.8b` で判断モデルを導入します。プレイヤー用の表示 prefab を判断インスタンスに接続すると、System One の応答待ちに稼働表示が出ます。選んだ行動は、現在も実行可能かゲーム側で確認してから適用してください。

```csharp
var combatDecision = new OllamaCombatDecision();
playerStatus.Bind(combatDecision.StatusSource);

var action = await combatDecision.ChooseAsync(
    "The player has 1 HP and can heal immediately. An attack cannot defeat the enemy this turn.",
    cancellationToken);
```
