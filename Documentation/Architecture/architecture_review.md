# VeloFetch Architecture Review

## Executive Decision

Do not rebuild the whole application from scratch.

The current codebase builds successfully and already has the right high-level project split:

- `VeloFetch.Core`
- `VeloFetch.Application`
- `VeloFetch.Infrastructure`
- `VeloFetch.UI`

The problem is not the folder layout. The problem is that the boundaries are still weak:

- `Core` contains string-based state instead of domain concepts.
- `Application` has service classes, but not clear use cases.
- `Infrastructure` works, but some classes do too much.
- `UI` owns too much layout, startup, navigation, and user feedback logic.

Recommended path: incremental clean rebuild inside the existing solution.

## Keep / Refactor / Rewrite

| Area | Decision | Reason |
| --- | --- | --- |
| Project split | Keep | The four-project layout is a good base for Clean Architecture. |
| `Core.Entities.DownloadJob` | Refactor | Useful entity, but `Status` should become an enum/value object and UI display fields should move out. |
| `Core.Models.VideoMetadata`, `FormatOption` | Refactor | Good concepts, but display formatting belongs closer to UI/Application DTOs. |
| Core interfaces | Refactor | Names are service-oriented and some contracts leak infrastructure details. |
| `Application.Services.SettingsManager` | Refactor | Keep the idea, but convert magic setting keys into typed settings/options. |
| `Application.Services.QueueManager` | Rewrite internally | It mixes queue orchestration, file naming, persistence, concurrency, status transitions, and events. |
| SQL schema | Keep with migration cleanup | The schema is acceptable for this app size, but scripts should be managed as migrations. |
| SQL repositories | Refactor | Repository pattern is usable, but repeated parameter mapping should be extracted. |
| `DatabaseInitializer` | Refactor | Startup initialization is useful, but should be an injectable hosted/startup service, not static. |
| `YtDlpDownloadEngine` | Split/refactor | It handles path resolution, process execution, progress parsing, JSON parsing, and binary update. |
| `SqlServerLogger` | Keep/refactor | Good addition, but should support cancellation and typed log levels. |
| `App.xaml.cs` composition | Refactor | DI registration belongs in extension methods; connection string must move to config/settings. |
| `MainWindow.xaml` | Rewrite UI structure | Too many views/styles/templates in one file. Split into Views and ResourceDictionaries. |
| UI ViewModels | Refactor | Good starting point, but they use `async void`, `MessageBox`, dispatcher calls, and direct service orchestration. |
| `Presentation` project | Exclude/ignore for VeloFetch | It appears unrelated to the VeloFetch downloader architecture. |

## Main Architecture Problems

### 1. Domain model is too primitive

Examples:

- `DownloadJob.Status` is a string.
- `AppLog.LogLevel` is a string.
- setting keys are string literals.

This allows invalid state at compile time. Replace these with enums/constants and typed settings.

Target:

- `DownloadStatus`
- `LogLevel`
- `AppSettings`
- `DownloadRequest`
- `DownloadProgress`

### 2. Application layer is not use-case driven

`QueueManager` is currently the center of the application. It does too many jobs:

- creates folders
- builds file names
- creates jobs
- schedules queue work
- handles concurrency
- mutates status
- updates persistence
- emits UI-style events

Target use cases:

- `AnalyzeUrlUseCase`
- `CreateDownloadJobUseCase`
- `StartDownloadQueueUseCase`
- `PauseDownloadJobUseCase`
- `ResumeDownloadJobUseCase`
- `CancelDownloadJobUseCase`
- `GetDownloadHistoryUseCase`
- `UpdateSettingsUseCase`

### 3. Infrastructure classes need smaller responsibilities

`YtDlpDownloadEngine` should be split into:

- `IProcessRunner`
- `IYtDlpLocator`
- `IYtDlpUpdater`
- `IYtDlpMetadataParser`
- `IYtDlpProgressParser`
- `YtDlpDownloadEngine`

The engine should orchestrate those pieces, not implement all details.

### 4. UI is too centralized

`MainWindow.xaml` contains:

- global styles
- navigation shell
- analyzer view
- queue view
- history view
- settings view

Target:

- `Views/AnalyzerView.xaml`
- `Views/QueueView.xaml`
- `Views/HistoryView.xaml`
- `Views/SettingsView.xaml`
- `Resources/Styles/*.xaml`
- `Resources/Templates/*.xaml`

### 5. Startup owns too much infrastructure

`App.xaml.cs` currently owns:

- connection string
- DI registration
- database initialization
- logging
- main window creation

Target:

- `InfrastructureServiceCollectionExtensions`
- `ApplicationServiceCollectionExtensions`
- `UiServiceCollectionExtensions`
- `IAppStartupTask` or `IDatabaseInitializer`
- config-driven `DatabaseOptions`

## Recommended Refactor Plan

### Phase 1: Stabilize contracts

- Add `DownloadStatus` enum.
- Add `AppLogLevel` enum.
- Replace status string comparisons.
- Create typed `AppSettings`.
- Rename `IHistoryRepository` to `IDownloadJobRepository`.

### Phase 2: Extract application use cases

- Split `QueueManager` into queue orchestration and use cases.
- Add `IDownloadQueueService`.
- Add a result type for user-facing failures instead of raw exceptions.
- Remove fire-and-forget calls where possible.

### Phase 3: Split infrastructure

- Extract process running from `YtDlpDownloadEngine`.
- Extract metadata parsing.
- Extract progress parsing.
- Move database registration into extension methods.
- Keep SQL Server implementation, but reduce Dapper mapping duplication.

### Phase 4: Clean UI

- Split each page into its own view.
- Move styles into resource dictionaries.
- Inject ViewModels directly through DI.
- Replace `MessageBox` calls in ViewModels with `IDialogService`.
- Replace dispatcher usage in ViewModels with UI-safe observable patterns.

### Phase 5: Add tests

Start with tests that do not need SQL Server:

- status transitions
- file name generation
- settings parsing
- yt-dlp progress parsing
- metadata parsing
- queue scheduling decisions

## Final Recommendation

Treat the current project as a working prototype.

Keep the solution and most concepts, but rebuild the internal architecture gradually. A full rewrite would likely waste the working pieces. A careful refactor will give the same clean result with less risk.
