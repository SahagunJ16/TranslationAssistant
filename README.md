# TranslationAssistant

A modern WinUI 3 desktop application for real-time caption translation with clean architecture, strict MVVM, and a modular design.

## Architecture

The solution follows a strict layered architecture with dependency inversion:

```
┌─────────────────────────────────────────────────┐
│  TranslationAssistant (Presentation)            │
│  Views, ViewModels, Navigation, Overlay Window  │
├─────────────────────────────────────────────────┤
│  TranslationAssistant.Application               │
│  Abstractions, Services, Pipeline               │
├─────────────────────────────────────────────────┤
│  TranslationAssistant.Core                      │
│  Models, Interfaces, Enums, Results             │
├─────────────────────────────────────────────────┤
│  TranslationAssistant.Infrastructure            │
│  Providers, Persistence, Diagnostics, Config    │
└─────────────────────────────────────────────────┘
```

**Dependency direction:** Presentation → Application → Core ← Infrastructure

## Project Structure

| Project | Purpose |
|---|---|
| `TranslationAssistant` | WinUI 3 app – Views, ViewModels, Navigation, OverlayWindow, DI bootstrap |
| `TranslationAssistant.Application` | Abstractions (interfaces) and orchestration services (pipeline, normalizer) |
| `TranslationAssistant.Core` | Domain models, enums, result types, provider interface contract |
| `TranslationAssistant.Infrastructure` | Concrete implementations – SQLite persistence, diagnostics, config, providers |

## Features

- **Live Translation Pipeline** – Captions are normalized, deduplicated, and translated via a pluggable provider abstraction with latest-wins cancellation.
- **Floating Overlay** – An always-on-top compact window displays the latest translation in real time.
- **Translation History** – All successful translations persist to a local SQLite database and are queryable via the History page with pagination.
- **Diagnostics** – In-memory log buffer (capped at 1000 entries) surfaces pipeline activity, errors, and warnings in a live console view.
- **Navigation Shell** – WinUI 3 `NavigationView` with Live, History, Providers, Settings, and Diagnostics pages.

## Technology Stack

| Technology | Usage |
|---|---|
| .NET 8 | Runtime |
| WinUI 3 (Windows App SDK) | UI framework |
| CommunityToolkit.Mvvm | MVVM infrastructure (ObservableObject, RelayCommand) |
| Microsoft.Extensions.Hosting | Dependency injection, logging |
| Entity Framework Core + SQLite | Persistence |

## Pages

| Page | Description |
|---|---|
| **Live** | Start/stop caption capture, toggle overlay, view pipeline status and latest translation |
| **History** | Browse past translations with timestamps, paginated from SQLite |
| **Providers** | View active translation provider (currently DummyProvider) |
| **Settings** | Placeholder sections for Translation, Overlay, and Data configuration |
| **Diagnostics** | Live log viewer with empty-state indicator |

## Translation Pipeline Flow

```
Caption Received → Normalize → Deduplicate → Provider.TranslateAsync
                                                    ↓
                                              TranslationResult
                                                    ↓
                                    ┌───────────────┼──────────────┐
                                    ↓               ↓              ↓
                              Save History    Overlay Update    UI Update
```

- **Latest-wins:** A new caption cancels any in-flight translation job.
- **Provider timeout:** Handled via `CancellationToken` propagation.

## Building

```bash
dotnet build TranslationAssistant.slnx
```

Requires:
- .NET 8 SDK
- Windows App SDK 1.8+
- Windows 10 (19041) or later

## Running

```bash
dotnet run --project TranslationAssistant
```

Or press **F5** in Visual Studio.

## Data Storage

- **SQLite database:** `%LOCALAPPDATA%\TranslationAssistant\app.db`
- Created automatically on first launch via `EnsureCreated()`.

## Known Limitations

1. **Mock provider only** – `DummyTranslationProvider` simulates a 500ms delay. Real providers (OpenAI, DeepL, etc.) are not yet integrated.
2. **Mock caption source** – `MockCaptionCaptureService` generates test captions. Real OS caption capture is not yet connected.
3. **Settings are in-memory** – `InMemoryConfigurationService` does not persist between sessions. A file-backed or registry-backed implementation is needed.
4. **No unit tests** – The `Tests` project is not yet created. The architecture supports testing via interface abstractions.
5. **Overlay positioning** – The overlay can be dragged freely but does not remember its position between sessions.
6. **History pagination** – The "Load More" capability exists in the ViewModel but is not yet exposed via a UI button.

## Design Decisions

- **`TranslationAssistant.*` naming** was adopted instead of the spec's `LiveCaptionsTranslator.*` to match the Visual Studio project template that was already in place.
- **Navigation routing** lives in `MainWindow.xaml.cs` because WinUI `NavigationView` events require direct access to the `Frame`. The `ShellViewModel` is deliberately minimal.
- **`OverlayWindow`** sits in the app root (not `Views/`) because it is a `Window`, not a `Page`.
- **`DiagnosticsService`** uses a `ConcurrentQueue<string>` capped at 1000 entries to prevent unbounded memory growth while keeping recent logs immediately available.

## RebuildPlan Compliance

| Rule | Status |
|---|---|
| UI must not contain business logic | ✅ Code-behind only dispatches to ViewModels |
| ViewModels orchestrate services only | ✅ No direct DB/provider access |
| Core contains models and contracts | ✅ |
| Infrastructure implements Core interfaces | ✅ |
| No SQL in ViewModels | ✅ |
| No provider calls from Views | ✅ |
| No business logic in code-behind | ✅ |
| Strict layer dependency direction | ✅ Presentation → Application → Core ← Infrastructure |
