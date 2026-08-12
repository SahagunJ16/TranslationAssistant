# TranslationAssistant

A WinUI 3 desktop app that translates Windows 11 Live Captions in real time. It reads the caption text
via UI Automation, sends stabilised sentences to an OpenAI-compatible model, and shows the result in the
app and in a floating always-on-top overlay.

## Architecture

The solution follows a strict layered architecture with dependency inversion:

```
┌─────────────────────────────────────────────────┐
│  TranslationAssistant (Presentation)            │
│  Views, ViewModels, Navigation, Overlay Window  │
├─────────────────────────────────────────────────┤
│  TranslationAssistant.Application               │
│  Abstractions, Services, Pipeline, Task Queue   │
├─────────────────────────────────────────────────┤
│  TranslationAssistant.Core                      │
│  Models, Interfaces, Enums, Results, TextUtil   │
├─────────────────────────────────────────────────┤
│  TranslationAssistant.Infrastructure            │
│  Providers, Persistence, Capture, Config        │
└─────────────────────────────────────────────────┘
```

**Dependency direction:** Presentation → Application → Core ← Infrastructure

| Project | Purpose |
|---|---|
| `TranslationAssistant` | WinUI 3 app – Views, ViewModels, navigation shell, overlay window, DI bootstrap |
| `TranslationAssistant.Application` | Abstractions and orchestration – pipeline, task queue, normalizer, notifications |
| `TranslationAssistant.Core` | Domain models, enums, result types, provider contract, text utilities |
| `TranslationAssistant.Infrastructure` | SQLite persistence, caption capture, diagnostics, configuration, providers |
| `TranslationAssistant.Tests` | xUnit tests for the pure-logic pieces (similarity scoring, task queue) |

## Features

- **Live caption capture** – Attaches to the Windows 11 Live Captions window through UI Automation and
  polls its caption text block.
- **Stabilised translation pipeline** – Captions are normalized and buffered; a translation is dispatched
  on end-of-sentence punctuation, on a speaker pause, or once an incomplete sentence runs long, so the
  API is not called on every keystroke-sized update.
- **Latest-wins dispatch** – When a completed translation arrives, every older in-flight request is
  cancelled, so a stale translation can never overwrite a newer one.
- **Context-aware prompting** – Optionally replays the last N sentence pairs as conversation turns so the
  model keeps continuity across a long utterance.
- **Sessions** – Translations belong to a named session. The Home page lists recent sessions with entry
  counts so a sitting can be resumed or started fresh.
- **Floating overlay** – Always-on-top, draggable, remembers its position; font size and opacity are
  configurable.
- **History** – Text search, date-range filtering, session scoping, day grouping, batch delete, and CSV
  export. Nothing is pruned automatically.
- **Diagnostics** – Live log view with a date filter, copy, and export.

## Translation pipeline

```
Live Captions → Normalize → Buffer ──┬─ ends with EOS punctuation ─┐
                                     ├─ speaker paused (idle)      ├─→ TranslationTaskQueue → Provider
                                     └─ sentence ran long (sync)   ┘            │
                                                                                ↓
                                                            ┌───────────────────┼──────────────┐
                                                            ↓                   ↓              ↓
                                                    Overlay update        Live page      History (on finalize)
```

Only finalised sentences reach the database. Before inserting, the pipeline compares the sentence against
the last stored row; if similarity exceeds `TextUtil.SIM_THRESHOLD` (or the new text extends the old as a
prefix) it replaces that row instead of appending a fragment.

## Technology stack

| Technology | Usage |
|---|---|
| .NET 8 | Runtime |
| WinUI 3 (Windows App SDK 1.8) | UI framework |
| DevWinUI | Settings cards and shell controls |
| CommunityToolkit.Mvvm | `ObservableObject`, `RelayCommand` |
| Microsoft.Extensions.Hosting | Dependency injection, logging |
| EF Core + SQLite | Persistence and migrations |
| Interop.UIAutomationClient | Live Captions capture |
| xUnit | Tests |

## Pages

| Page | Description |
|---|---|
| **Home** | Recent sessions with entry counts; resume one or start a new session |
| **Live** | Active original and translated caption cards, recent finalized captions, session rename, start/stop |
| **History** | Search, filter, group, delete, and export past translations |
| **Diagnostics** | Live log view with date filter, copy, and export |
| **Settings** | Translation, behaviour, appearance, and data settings; drills into Providers and Overlay |

## Building

The `.slnx` solution format requires Visual Studio 2022 17.10+ or a newer SDK than 8.0.x — `dotnet build`
on the `.slnx` fails with `MSB4068` on .NET SDK 8. Build the app project directly:

```bash
dotnet build TranslationAssistant/TranslationAssistant.csproj -p:Platform=x64 -p:PublishProfile=win-x64
```

An explicit platform is required. Building as `AnyCPU` fails, because a packaged .NET app with an app
host cannot be architecture-neutral.

Tests target `net8.0` and build without a platform:

```bash
dotnet test TranslationAssistant.Tests/TranslationAssistant.Tests.csproj
```

Requires:
- .NET 8 SDK
- Windows App SDK 1.8+
- Windows 11 22H2 or later (Live Captions is not present on Windows 10)

## Running

Press **F5** in Visual Studio, or run the built app from
`TranslationAssistant/bin/x64/Debug/net8.0-windows10.0.19041.0/`.

Before the first run, open **Settings → Providers** and enter an API key. Turn on Live Captions with
**Win + Ctrl + L**, or enable "Launch Live Captions automatically" in Settings.

## Data storage

- **Database:** `%LOCALAPPDATA%\TranslationAssistant\app.db`, created and migrated on launch.
- **Settings:** JSON, written through `FileConfigurationService`.

If a database created by an older `EnsureCreated()` build is found, it is deleted and rebuilt from
migrations on startup.

## Known limitations

1. **Single provider** – Only the OpenAI-compatible chat completions API is implemented. `DummyTranslationProvider`
   and `MockCaptionCaptureService` remain in the tree for offline testing but are not registered in DI.
2. **No tray icon** – Closing the window exits the process; there is no minimize-to-tray.
3. **Test coverage is narrow** – Only `TextUtil` and `TranslationTaskQueue` are covered. The pipeline,
   services, and ViewModels have no tests.
4. **Capture is polling-based** – The UI Automation loop polls the caption text block rather than
   subscribing to property-change events.

## Design decisions

- **`TranslationAssistant.*` naming** was kept instead of the spec's `LiveCaptionsTranslator.*` to match
  the project template already in place.
- **Navigation routing** lives in `MainWindow.xaml.cs` because WinUI's `NavigationView` needs direct
  access to the `Frame`. `ShellViewModel` is deliberately minimal.
- **`OverlayWindow`** sits in the app root rather than `Views/` because it is a `Window`, not a `Page`.
- **Page titles** are declared with the `Shell.HeaderTitle` attached property and relayed to the title
  bar by `HeaderService`, so pages do not host their own chrome.
- **`DiagnosticsService`** caps its buffer at 1000 entries to bound memory while keeping recent logs
  immediately available.
