# ComicCut

ComicCut is a local Windows screenshot and polygon-cropping studio. Its WPF interface uses a compact floating toolbar, a pixel loupe, and an original violet capture-bracket identity.

## Run

For Windows x64, run [ComicCutSetup.exe](releases/ComicCutSetup.exe). The installer places the application in the current user's local Programs folder and adds a Start menu shortcut. Uninstall through Windows Installed Apps. Captures and preferences are retained on uninstall.

The installer includes a private .NET 10 Desktop runtime. It is unsigned. Sign the installer and executables with your organization's certificate before public distribution.

For development, install the .NET 10 SDK with Windows Desktop support, then run from the project directory.

```powershell
dotnet build ComicCut.slnx -c Release
dotnet run --project ComicCut.App
.\tools\Test.ps1
.\tools\Test.ps1 -TestArgs '--desktop'
.\tools\Build-Installer.ps1
```

The scripts also detect the workspace SDK in `.build/sdk10/sdk` when present. Use `-DotnetPath` to select another SDK installation. The installer build expects an x64 SDK with its matching Windows Desktop runtime and the Windows .NET Framework C# compiler.

## Capture workflow

1. Press **Ctrl+Shift+F8**, or select **Capture screen** on the home window.
2. Move the pointer to inspect pixels. Use the wheel to set the loupe between 2× and 32×.
3. Click polygon corners. Click the first corner, double-click, or press **Enter** to close the shape.
4. Drag a corner to adjust it. Click an edge to insert a corner. Right-click a corner or select it and press **Delete** to remove it. Hold **Shift** while dragging to lock an axis.
5. Use the floating toolbar to undo, redo, set background and padding, copy, save, or cancel.

Hold **Shift** while clicking to place a horizontal or vertical segment from the previous corner. To keep all polygon edges aligned, enable **Keep polygon edges horizontal or vertical** in Settings. Closing the polygon adds a right-angle corner when needed. Dragging a corner of an orthogonal polygon adjusts its connected edges to stay aligned.

In **Freehand**, hold **Shift** while dragging to draw a straight line at any angle. Release Shift to resume freehand drawing. Hover over any capture toolbar or selection-mode icon to see its name and description.

Press **1**, **2**, or **3** to switch between polygon, rectangle, and freehand modes. Arrow keys move the active corner by one pixel, or the whole selection when no corner is active. **Ctrl+Z** and **Ctrl+Y** undo and redo. **Ctrl+C** copies. **Ctrl+S** saves a PNG to the configured folder. **Ctrl+Shift+S** opens Save As. The Save button also has a right-click menu for Save As and editable projects. **Esc** cancels.

Settings include the capture shortcut, theme, snap grid, alignment, magnifier zoom, output folder, filename template, padding, and Windows startup. Filename tokens are `{date}`, `{time}`, `{width}`, and `{height}`.

## Files and privacy

PNG and lossless WebP preserve the decoded source pixels inside the polygon. JPEG is lossy and flattens transparency onto white. Background and padding affect the area outside the selection. No missing artwork is generated.

Editable `.comiccut` projects contain the original image and the selection. A screenshot project can therefore contain other monitors and material outside the crop. Export an image when only the selected artwork should be shared.

Preferences and capture history are stored under `%LOCALAPPDATA%\ComicCut`. History is searchable and can be deleted from the History window. Debug builds use a `DevData` folder next to the executable. Processing stays on the device.

## Architecture

- **ComicCut.Core** contains UI-independent geometry, snapping, undo history, viewport mapping, raster masking, and the lossless WebP writer.
- **ComicCut.App** contains the WPF windows, per-monitor capture overlays, pointer and keyboard handling, Windows integration, image I/O, and local storage.
- **ComicCut.Tests** is a dependency-free test runner. The `--desktop` option additionally checks Windows capture, hotkey registration, WPF keyboard editing, and surface rendering.
- **installer** and **tools** contain the per-user installer, private-runtime launcher, and build scripts.

WPF provides native Windows integration, vector controls, and per-monitor DPI handling. The overlay maps device-independent coordinates to physical image pixels. Capture and export have extension points through `IScreenCapture` and `IImageExporter`. Register additional exporters with `Images.RegisterExporter` during startup and add their formats to the Save As dialog.

The WebP writer follows the [WebP lossless bitstream specification](https://developers.google.com/speed/webp/docs/webp_lossless_bitstream_specification). It uses literal codes for predictable fidelity, so its files can be larger than optimized WebP encoders.

## Future development

The separate raster and viewport layers provide a place to add zoomable document navigation, non-destructive crop layers, and more efficient lossless compression. Additional work can include monitor-specific visual testing, accessibility review, and signed release automation.
