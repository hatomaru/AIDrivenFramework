# Changelog

All notable changes to this project will be documented in this file.

## [Unreleased]
### Fixed
- Guess the Topic now uses the runtime selected during setup, restores input after failed requests, and counts only successful questions.
### Documentation
- Clarified the sample package import order and first-run setup for Guess the Topic.
- Documented how to choose from game actions with a local Ollama System One model.
### Added
- Added a local Ollama System One combat decision example using tev1:0.8b and the runtime activity display.
- Added a framework-wide default language for Player Setup and new status displays, and a reduced-motion setting for player badges.
- Added an AI Status Display section to Framework Setup to select or add the player and developer prefabs to the active scene.
- Added a player-facing AI status Canvas prefab with an editable icon, bilingual messages, and adjustable fade and slide transitions.
- Show runtime setup activity in the AI status indicator, including before a generation instance is bound.
- Added per-request generation lifecycle notifications and cancellation by request ID on GenAI instances.
- Added a bilingual generation activity indicator with backend and HTTP destination details, stop controls, and automatic hiding when idle.
- Added a Setup menu entry with llama.cpp backend selection, dependency diagnostics, configuration asset creation, and Play Mode test generation.
- Added request-level structured output control using JSON Schema sources written in JSON or YAML.
- Added Core-side YAML-to-JSON Schema normalization before generation.
- Added JSON Schema-to-GBNF conversion for llama.cpp CLI and server executors, with configuration errors for unsupported keywords.
- Added native JSON Schema forwarding through Ollama's `format` request field.
- Added `StructuredOutputFormatConverter` for explicitly converting JSON/YAML schema sources to llama.cpp GBNF or Ollama format JSON.
- Added conversion of generated JSON responses to YAML documents.
- Added GenerateStructured<T> with caller-supplied response preprocessing and conversion.
- Rebuilt the optional player setup scene in English and Japanese with one purpose per slide, a consent-first local AI flow, short transitions, model choices, installed-model selection, existing GGUF support, recovery guidance and reduced motion.
- Added overall setup progress based on completed stages and downloaded model layers, with 100% reserved for verified completion, plus automated contrast checks for text and control states.
- Added pinned, SHA-256 verified Windows x64 Ollama acquisition, consent/attempt records, real generation before atomic settings commit, and a deterministic UnityPackage exporter with reviewable scene sources.
- Added explicit runtime selection when Ollama and llama.cpp are both available, config-driven model names/sizes/sources/licenses, Windows file selection for existing GGUF/runtime files, and downloaded/remaining capacity per preparation step.

### Fixed
- Resolved optional UnityPackages from both package and Assets checkouts, and imported the required AISetup scene before the Example Scene.
- Preserved llama.cpp CLI responses that start on the prompt line.
- Declining additive setup now returns false to the game. First-run readiness no longer launches local AI before consent; verified settings use writable player storage with legacy read compatibility.
- Restored saved model selection and Japanese localization in retained optional helpers, and corrected setup-related owned ScriptableObject lifetimes.
- Smoothed the gradient icon's edges and clear model-license choices when changing a GGUF file, instead of inheriting another model's terms.

See [player setup and validation](Docs/player-setup.md) / [日本語ガイド](Docs/ja/player-setup.md).

## [3.2.1] - 2026-09-12
### Changed
- Added support for selecting Ollama or Llama.cpp during setup when Ollama is installed.

## [3.2.0] - 2026-08-11
### Changed
- `GenAI` now treats its `IAIExecutor` as an exclusively owned per-instance dependency.
- `SetExecutor` synchronously stops the previous executor and switches only after successful cleanup; failures preserve the old references, but executor side effects cannot be rolled back.
- Migration: create a separate executor for each `GenAI`; sharing one executor instance is discouraged because lifecycle operations can stop resources used by another `GenAI`.
- Generation and setup-initialization cancellation now propagate `OperationCanceledException`; the real-time request deadline is independent of Unity time scale, covers initialization/retry, propagates `TimeoutException`, and stops the active Executor on a best-effort basis.
- Executor failures are retried up to three times and then propagate `GenAIExecutionException` with the final cause in `InnerException`; initialization retry no longer depends on matching symbols in generated text.
- Migration: callers that previously inspected emoji-prefixed error strings should catch the typed exceptions instead.
- Updated the setup documentation and samples to match the current package layout and configuration workflow.

### Fixed
- Limited generation retries to explicitly transient process, timeout, network, and stream failures; configuration, argument, missing-model, and implementation errors now fail immediately with an error log.
- Validated llama.cpp model arguments before constructing the process so generation cannot start without a usable model path.
- AI Setup now stops after the first invalid AI configuration error instead of starting the process up to three times.
- Llama CLI and HTTP executors now reject missing models before launch and use the configured model path for both client and server arguments.
- AI process cleanup no longer reports an error when startup failed before an operating-system process was associated.
- Restored the `GenAIConfig` namespace import required by the EditMode generation contract tests.
- Isolated temporary staging and cleanup for optional packages in the AI Setup Wizard.
- Ensured `GenAIConfig` initializes correctly when enabled and framework-created configurations are disposed with their owners.
- Allowed Ollama to complete its first-run setup when `AISetup.json` or model configuration is not yet available.

### Security
- Prevented path traversal while extracting AI Setup archives.
- Launches macOS and Linux child processes directly without a shell and parses configured arguments into a structured argument list.

## [3.1.1] - 2026-04-26
### Changed
- Updated the AISetup package and fixed an issue where scenes were not included.

## [3.1.0] - 2026-04-25
### Added
- Support for setting default arguments in the Executor
- Detection for mismatched AI configurations in the Executor
- Separate configuration options for Ollama-specific models and other models
- Retry logic for the generation process (up to 3 attempts)
- Behavior to apply default arguments on the `Executer` side when generating `GenAIConfig` with default settings

## [3.0.0] - 2026-03-14
### Added
- SampleGame #02: GuessTopicGame

### Changed
- Fixed an issue where some Executors would not restart when their process had already terminated

## [2.4.0] - 2026-03-13
### Added
- SampleGame #01: AI NPC Roleplay Chat
- Built-in executors for common LLM runtimes:
  - `OllamaHTTPExecutor`
  - `LlamaCliExecutor` (llama.cpp CLI)
  - `LlamaHTTPExecutor` (llama.cpp server)
- ScriptableObject-based framework configuration system
- Config Editor UI for managing AIDrivenFW settings
- Model metadata support (download URLs, filters, file paths)
- Unity Tools menu integration (`Tools → AIDrivenFW`)

### Changed
- Improved configuration workflow and Editor UI organization
- Refactored runtime execution layer with a unified Executor architecture

## [2.3.1] - 2026-03-09

### Added
- AI Setup Wizard for easier local AI configuration
- Model recommendation based on detected GPU memory
- Light / Balanced / Powerful model presets

### Changed
- Improved onboarding with a step-based AI setup interface

## [2.3.0] - 2026-03-08
### Added
- macOS support (Apple Silicon confirmed)
- Built-in file browser
- Glob-based file filtering

### Changed
- Updated AI Setup UI for improved file selection workflow

### Changed
- Removed StandaloneFileBrowser dependency

## [2.2.0] - 2026-03-03
### Added
- AISetup now supports English and Japanese.
- Automatic language detection based on system settings.
- Optional streaming mode for incremental output updates.
- Streaming `onUpdate` callback support in `Generate()`.

### Changed
- `IsPrepared()` now accepts an optional `GenAI` instance to prevent duplicate LLM initialization.

### Improved
- Added foundation for UI text localization system.
- Updated Example scene to align with the latest framework architecture.

## [2.1.3] - 2026-02-27
### Changed
- Documentation: Overall review and fixes to README / README_ja.md
  - Corrected several inaccuracies in installation, dependencies, and usage sections
  - Improved clarity and consistency across the document
### Notes
No code changes

## [2.1.2] - 2026-02-26
### Added
- Integration test suite (Initialization / Generate flow / End-to-End)
### Changed
- Stability and reliability improvements
- Minor internal refactoring
### Notes
Integration tests require a valid local LLM environment.

## [2.1.1] - 2026-02-25
### Changed
- Minor improvements and stability fixes

## [2.0.0] - 2026-02-19
### Added
- Swappable Executor architecture
- API and Core assembly separation

### Changed
- Improved configuration handling

## [1.0.0] - 2026-01-25
### Added
- Basic local LLM integration via llama.cpp
