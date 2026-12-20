# AIDrivenFramework 🚀  
**Unity × Local LLM Safe Framework**

A setup & execution framework for safely integrating local LLMs into Unity.

<img src="https://github.com/hatomaru/AIDrivenFramework/blob/main/Docs/Banner.png" width="800">

[![License](https://img.shields.io/badge/LICENSE-MIT-green.svg)](LICENSE)  
[![Discord](https://img.shields.io/badge/Discord-CommunityGuild-5865F2?logo=discord&logoColor=white)](https://discord.gg/dfzwqCHSW2)

🎥 [Introduction Video](https://www.youtube.com/watch?v=FkSMRITf-4Q)  
🇯🇵 [日本語READMEはこちら](README_ja.md)

---
## 🎞 Demo

### Model Setup Demo
<img src="https://github.com/hatomaru/AIDrivenFramework/blob/main/Docs/en/AISetupWalkthrough.gif" width="800">

---
## 🛠 System Architecture

![System Flow](Docs/system_flow.png)

AIDrivenFramework connects Unity games with Local LLM environments through a flexible Executor architecture.

---
## ✨ Main Features

- 🎯 **Designed for Unity**: Seamlessly integrates into games with full support for Play Mode and builds
- 🧠 **Simple Integration**: Embed a local LLM into your game with just three lines of code
- 💬 **Streaming Generation Support**: Receive and display generated text in real time, ideal for chat and interactive experiences
- 🔁 **Automatic Retry Mechanism**: Automatically retries up to three times if generation fails
- 🛠 **Integrated Setup Wizard**: Easy GUI-based setup with no need for Ollama
- 🚀 **Automatic Setup Launch**: If AISetup is present, setup starts automatically on first run
- 🔒 **Safe-by-Design**: Prevents generation before the model is fully ready
- ⚡ **Automatic Initialization**: Prepares the LLM environment automatically when Play begins
- 🧩 **Modular Execution Framework**: Flexibly switch between CLI, HTTP, and custom execution backends
- 🧼 **Clean & Stable Execution**: Eliminates CLI noise and returns only pure responses

Unity interacts only with a minimal, clean API.

---

## ⚡ Quick Start

### 1️⃣ Install

OpenUPM is the recommended installation path:

```bash
openupm add com.hatomaru.ai.framework
```

Alternatively, add the package through Unity Package Manager using the Git URL:

```
https://github.com/hatomaru/AIDrivenFramework.git?path=src/AIDrivenFramework
```

> [!IMPORTANT]
> When installing from the Git URL, make sure the required dependencies listed below are available in the project first. They are not bundled in this repository.

---

### 2️⃣ Prepare Local LLM (If not using Ollama)

Download separately:

- `llama.cpp`
- `.gguf` model file

(Not included in this repository)

> [!TIP]
> Use pre-built llama.cpp binaries from https://github.com/ggerganov/llama.cpp/releases  
> Recommended starting model: [Llama-3-ELYZA-JP-8B-GGUF](https://huggingface.co/elyza/Llama-3-ELYZA-JP-8B-GGUF)
---

### 3️⃣ Initialization

If the environment is not set up:

- The setup scene will open automatically  
- The optional **AISetup** component is required  

> [!TIP]  
> `IsPrepared()` accepts an optional `GenAI` instance.  
>  
> Passing an existing instance prevents the LLM process from shutting down after a health check,  
> avoids reloading the model twice, and improves startup performance.

---

### 4️⃣ Generation

```csharp
using AIDrivenFW.API;

var genAI = new GenAI();
var result = await genAI.Generate("Hello AI");
Debug.Log(result);
```

To constrain the response with a JSON Schema, pass `StructuredOutputOptions` as the final option. The schema source can be JSON or YAML:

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
    "Create one character.",
    structuredOutput: StructuredOutputOptions.FromYaml(schema));
```

YAML schemas are normalized to JSON in Core before generation. Built-in llama.cpp executors convert the JSON Schema to GBNF; the Ollama executor sends the JSON Schema through its `format` field. Custom executors can opt in by implementing `IStructuredOutputExecutor`.

The built-in GBNF converter supports the common JSON Schema subset used for structured generation: `type`, `properties`, `required`, `items`, `enum`, `const`, `oneOf`, `anyOf`, and local `$defs` / `definitions` references. Unsupported keywords raise a `GenAIConfigurationException`. Object grammars emit declared properties and accept `additionalProperties: false`.

Provider-specific formats can also be inspected or tested directly:

```csharp
var source = StructuredOutputOptions.FromJson(jsonSchema);
string llamaGbnf = StructuredOutputFormatConverter.ToLlamaCppGbnf(source);
string ollamaFormatJson = StructuredOutputFormatConverter.ToOllamaFormatJson(source);
```

Convert a generated JSON response to a YAML document with `StructuredOutputFormatConverter.ToYaml(result)`. For a custom result type, supply your own parser and validation. The optional preprocessing step runs before JSON parsing and conversion.

```csharp
Character character = await genAI.GenerateStructured(
    "Create one character.",
    StructuredOutputOptions.FromYaml(schema),
    converter: ParseCharacter,
    preprocess: json => json.Trim());
```

Define `ParseCharacter` as a `Func<string, Character>` that throws when a required field is missing or has the wrong type. The API checks JSON syntax and reports parsing or conversion errors as `StructuredOutputResponseException`. The converter defines the supported DTO types and field rules.

You're all set 🎉

---
## Supported LLM runtimes

- Ollama (HTTP)
- llama.cpp CLI (default Executor)
- llama.cpp server (HTTP)

---

## 🧙 Setup Wizard (AISetup Component)

The optional AISetup package
provides a setup wizard for beginners.

- Automatic detection of unconfigured states
- llama.cpp executable selection GUI
- .gguf model file selection GUI

> [!TIP]
> Installation of the optional sample scenes
> 
> Manual launch from the menu:
> `Tools > AIDrivenFW > Optional Packages`

It can be installed from the setup window (optional dependency).

> This greatly simplifies the initial setup, especially recommended for beginners.

---
## 🎮 Sample Games

Two sample games are currently included in the optional **Example** package.

To install them, open `Tools > AIDrivenFW > Optional Packages`, select both **Example Scene** and **AISetup**, and click **Install Selected**. The samples depend on AISetup. If the setup scene is missing, the installer queues AISetup before Example Scene. When importing the packages manually, import AISetup first.

### Try Guess the Topic

1. Import **TMP Essential Resources** from **Window > TextMeshPro** if missing. Open `Assets/AIDrivenFW/Sample/Sample02_GuessTheTopic_Scene.unity` and enter Play Mode.
2. On first launch, select **Change Model or Runtime** if needed, then **Continue or Prepare**.
3. If prompted, review **Runtime Terms** and **Model Terms**. Continue only if you agree. Use **Back or Cancel** to leave setup without accepting.

| Sample | Name | Overview | Executor used by the sample |
|---|---|---|---|
| 1 | AI NPC Roleplay Chat | Freely talk with an AI NPC while maintaining its personality and conversation history | `OllamaHTTPExecutor` |
| 2 | Guess the Topic | Ask questions and guess the hidden topic selected by the game | `LlamaHTTPExecutor` |

**Planned, not currently included:** Dialogue Battle and AI Story Generator.

---

## 🎯 Primary Public API (V1)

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
        config.sysPrompt = "You are a helpful NPC.";

        var isPrepared = await AIDrivenInitializer.Initialize(defaultGenAI: genAI);
        if (!isPrepared) return;

        var result = await genAI.Generate("Hello AI", config);
        Debug.Log(result);
    }
}
```

These are the recommended entry points. Advanced Executor implementations are also public and may evolve as the framework develops.

---

## 🧠 Why AIDrivenFramework?

Unlike simple wrappers, this framework:

- Prevents generation before model load  
- Prevents missing process startup  
- Guarantees execution safety at API level  
- Supports Executor replacement  

Designed for **long-term Unity × AI architecture**, not just quick calls.

---

## 🔁 Executor Replacement (Advanced)

You can replace the execution layer:

```csharp
var genAI = new GenAI();
genAI.SetExecutor(customExecutor);
```

Default implementation:

```
LlamaCliExecutor
```

This allows HTTP executors or custom process handlers.

---

## 🔧 Required Dependencies

The following packages are required:

- [UniTask](https://github.com/Cysharp/UniTask) (Asynchronous processing)
- [LitMotion](https://github.com/AnnulusGames/LitMotion/blob/main/README_JA.md) (UI / animation control) 

---

## 🖥 System Requirements

### Minimum
- Unity 6 (6000.0) or later, matching the current package manifest
- Windows 10 / 11 (64-bit) or macOS
- RAM: 8 GB or more

> Earlier Unity versions have not been validated against the current package manifest.

### Recommended
- RAM: 16 GB or more
- GPU VRAM: 8 GB or more (depending on the AI model used)

---

## 💬 Community

Questions? Experiments? Unity × Local LLM discussion?

👉 Join CommunityGuild  
https://discord.gg/dfzwqCHSW2

---

## ⚖ License

- Framework core: MIT License  
- Models & runtimes: Not included  
- Follow each official distribution license  

---

## 🎮 Target Users

- Unity developers exploring local LLM  
- Developers concerned about execution safety  
- Experimental AI × Game creators  
- OSS contributors  

---

## ✍ From the Author

AIDrivenFramework was created to provide  
a **safe entry point for local LLM integration in Unity**.

Issues, PRs, and feedback are welcome.


### Generation status in a game scene

For players, add the `PlayerAIStatus` prefab from `Runtime/API` to your scene and call `playerStatus.Bind(genAI)` before starting generation. Set the **Activity Icon** Image sprite and edit the English or Japanese messages on **Player AI Status** in Prefab Mode. The **Status Text** child controls typography. The badge appears during setup or generation and hides when idle.

For developer diagnostics, add the `GenerationStatusIndicator` prefab and bind it to the same `GenAI` instance your game uses. Enable **Japanese** in the Inspector for Japanese labels.

In **Tools > AIDrivenFW > Setup**, use **AI Status Display** to add either prefab to the active scene, choose its initial language, or select an existing display.

In **Tools > AIDrivenFW > Settings**, use **Language > Default Language** to set the framework default for Player Setup and new status displays. Enable reduced motion for player badges under **AI Status Display**.

Adjust **Show Duration**, **Hide Duration**, and **Slide Distance** on **Player AI Status** to tune the badge animation. A duration of zero makes that transition immediate. The animation uses unscaled time, so it continues while gameplay is paused.

```csharp
statusIndicator.Bind(ai);
string reply = await ai.Generate(prompt);
```

The indicator hides while idle. Open it during generation to see the configured backend and destination and stop an individual request.

## Local combat decisions with Ollama

With local Ollama running, install the decision model with `ollama pull tev1:0.8b`. Bind the player status prefab to the decision instance to show activity during the System One request. Check that the selected action is still legal before applying it.

```csharp
var combatDecision = new OllamaCombatDecision();
playerStatus.Bind(combatDecision.StatusSource);

var action = await combatDecision.ChooseAsync(
    "The player has 1 HP and can heal immediately. An attack cannot defeat the enemy this turn.",
    cancellationToken);
```
