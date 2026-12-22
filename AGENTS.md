# AGENTS.md — ComicLayout Editor

## Build & test

```powershell
dotnet build                              # restore + build all
dotnet test                               # run all tests
dotnet run --project src/ComicLayoutEditor.App
dotnet publish src/ComicLayoutEditor.App -c Release -r win-x64  # single .exe distributable
```

Tests live in `src/ComicLayoutEditor.Tests/` (xUnit). They reference **only Core**, not App. No UI tests exist.

## Architecture

Three projects:
- **Core** (`net8.0`) — domain model, serialization. **No WPF references allowed.** Pure `net8.0` TFM (not `net8.0-windows`).
- **App** (`net8.0-windows`) — WPF UI, ViewModels, controls. Depends on Core.
- **Tests** (`net8.0`) — xUnit. Depends only on Core.

### MVVM: CommunityToolkit.Mvvm (source generators)

ViewModels are `partial class` inheriting `ObservableObject`. The source generator creates code for `[ObservableProperty]` fields and `[RelayCommand]` methods. Naming conventions are enforced by the generator:
- `[ObservableProperty]` on `_foo` → generates public `Foo` property with `OnFooChanged` partial hook.
- `[RelayCommand]` on `DoSomething()` → generates `DoSomethingCommand`. A companion `bool CanDoSomething()` method enables/disables the command automatically.

### Coordinate system (critical)

- **Panel.Bounds** = fractions [0,1] relative to the **page**.
- **Balloon.Bounds** / **TailPoint** = fractions [0,1] relative to the **page**. Balloons belong to `Page`, not to `Panel`, and always draw above panels with their own `ZIndex`. A balloon may set `AnchorPanelId` to follow a panel when it moves or resizes (`PageViewModel.MoveAnchoredBalloons`). Schema-1 files (balloons nested in panels) are converted on load by `ComicDocument.UpgradeSchema()`.

ViewModels convert between normalized model coordinates and WPF pixel coordinates. Changing panel/page size must call `PageViewModel.RefreshGeometry()` to recalculate child positions.

### Undo/redo

`UndoRedoStack` in `MainWindowViewModel` with two patterns:
- `Undo.Do(action)` — executes `Redo()` immediately and pushes (for discrete commands).
- `Undo.Push(action)` — pushes an already-executed action (for post-hoc commits of interactive drag/resize).
- Use `EndInteractiveChange()` / `EndBalloonChange()` / `EndImageAdjust()` which diff old/new state before deciding whether to push.

### Project file format (.comicproj)

Standard ZIP containing `manifest.json` + `assets/` folder. Save creates temp ZIP then atomically moves to destination. Load extracts to temp directory. **Images are copied into assets** on import (originals not referenced). Zip Slip protection validates all entry paths.

### Internal clipboard

Copy/Cut/Paste use `_panelClipboard` / `_balloonClipboard` (model clones), **not** the OS clipboard. This preserves full model fidelity (images, rich text, tail points).

### Text editing gotcha

Before save/export, call `CommitPendingEditsRequested` event to flush in-progress inline balloon text editing to the model. The balloon can have `IsEditing = true` at the point serialization is triggered.

### Key non-obvious details

- WPF geometry helpers (`PointD`, `SizeD`, `RectD`) are `readonly record struct` in Core to avoid WPF dependency.
- `UserSettings` persists to `%AppData%\ComicLayout Editor\settings.json` with graceful degradation on corruption.
- Balloon `RichText` (List\<TextRun\>) coexists with plain `Text`; always update both. `RichTextIo` converts between WPF `FlowDocument` and model `List<TextRun>`.
- `ImageFit.Cover` uses `Stretch.Uniform` + computed scale + parent `ClipToBounds` (not `UniformToFill`) to enable pan/zoom.
- Rulers are not data-bound; call `RulerControl.Update()` imperatively.
- Temp working directories at `%TEMP%\ComicLayoutEditor\<guid>` are never auto-cleaned.
