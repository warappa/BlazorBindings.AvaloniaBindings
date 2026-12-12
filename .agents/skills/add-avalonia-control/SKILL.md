---
name: add-avalonia-control
description: Expose a built-in Avalonia control (or change an existing generated wrapper) as a Blazor component via the repository's Roslyn source generator - register a GenerateComponent attribute, build to regenerate Elements/*.generated.cs, add hand-written hooks, test, and showcase. Use when a control from Avalonia itself is missing, a generated property/event/template is wrong, or generated wrappers changed unexpectedly.
license: MIT
---

# Add or change a generated Avalonia control wrapper

Generated wrappers live in `src/BlazorBindings.AvaloniaBindings/Elements/**` as
`<Name>.generated.cs` (component) and `<Name>.generated.attachment.cs` (attached properties + extension methods).
**Never edit them by hand.** Change the input, then build: a source generator regenerates them on every build (they
are committed for reviewable diffs, but not compiled).

For controls from 3rd-party packages or your own app, use skill `wrap-third-party-control` instead.

## 1. Check prerequisites

- The control's **base class must already be wrapped** (e.g. `ContentControl` before `Button`). Look for
  `Elements/**/<BaseName>.generated.cs`. If it's missing, register the base class first (same steps).
- Look at how similar controls are registered in
  `src/BlazorBindings.AvaloniaBindings/Properties/AttributeInfo.cs` (alphabetical list).

## 2. Register the control

Add an assembly attribute to `Properties/AttributeInfo.cs`, keeping alphabetical order:

```csharp
[assembly: GenerateComponent(typeof(Button))]                       // plain

[assembly: GenerateComponent(typeof(ContentControl),
    ContentProperties = new[]                                        // properties rendered as RenderFragment
    {
        nameof(ContentControl.Content),
        nameof(ContentControl.ContentTemplate)
    })]
```

Options (see `src/BlazorBindings.AvaloniaBindings/ComponentGenerator/GenerateComponentAttribute.cs`):

| Option | Use for |
|---|---|
| `ContentProperties` | Properties that take child content / templates → `RenderFragment` (e.g. `Content`, `ItemTemplate`, `Child`) |
| `GenericProperties` + `IsGeneric` | Item-typed properties (`ItemsSource`, `ItemTemplate`) → generic component `<ListBox T="...">` |
| `Exclude` / `Include` | Drop a member that doesn't map well / force-include one normally skipped |
| `PropertyChangedEvents` | Generate an `XChanged` `EventCallback` (enables `@bind-X`) from `AvaloniaObject.PropertyChanged`, for properties without a CLR change event (or whose inferred one misses changes, e.g. `Expander.IsExpanded`) |
| `Aliases` | Rename a parameter: `"AvaloniaName:GeneratedName"` |

Existing entries for `ItemsControl`, `ListBox` (and `DataGrid` in its own project, see below) show the more complex combinations.

**Control from a separate Avalonia package** (not the `Avalonia` package itself, e.g. `Avalonia.Controls.DataGrid`):
don't add that package to the core library. It gets its own project like
`src/BlazorBindings.AvaloniaBindings.DataGrid` (own `Properties/AttributeInfo.cs`, `Usings.cs`, `IsAotCompatible`,
`PrivateAssets="none"` on the library reference, and the import of
`../BlazorBindings.AvaloniaBindings.ComponentGenerator/build/GeneratedWrappers.targets` that runs the generator).

## 3. Regenerate

Build the project: the source generator rewrites **all** its wrappers in `Elements/`.

```sh
dotnet build src/BlazorBindings.AvaloniaBindings     # or the separate package's project
```

- Errors from the generator are reported as `BBAG001` (e.g. a type registered twice, or an exception while
  generating a type). Fix the registration; don't work around it by hand-writing generated files.
- A build of an unchanged tree must produce **no diff** in `Elements/`. If it does, the committed wrappers had
  drifted (e.g. from the Avalonia version). Commit that regeneration separately from your feature.
- Grouped controls are written to sub-folders (e.g. `Elements/Shapes/`). New files may appear there; files of
  unregistered controls are deleted.
- IDE (design-time) builds don't update `Elements/`; a real build does.

## 4. Review the diff

```sh
git status --short src/BlazorBindings.AvaloniaBindings/Elements
git diff --stat src/BlazorBindings.AvaloniaBindings/Elements
```

- Expect new `<Name>.generated*.cs` files plus, at most, related changes.
- **Unexpected churn in unrelated wrappers** usually means a different Avalonia version or generator change.
  Don't commit that churn with your feature. Investigate it or ask the user.

## 5. Hand-written behavior (only if needed)

Put custom logic in a sibling partial **without** `.generated` in the name, e.g. `Elements/<Name>.cs`
(see `Button.cs`, `TextBlock.cs`, `Canvas.cs`, `ListBox.cs`). Hooks available on the generated partial class:

- `static partial void RegisterAdditionalHandlers()`: register extra attached-property handlers
  (pattern: `AttachedPropertyRegistry.RegisterAttachedPropertyHandler(...)` in `Canvas.generated.attachment.cs`).
- `protected override bool HandleAdditionalParameter(string name, object value)`: parameters that aren't Avalonia properties (e.g. `ChildContent`).
- `protected override void RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)`: extra
  `RenderFragment` wiring via `RenderTreeBuilderHelper` (see `ContentControl.generated.cs`).

## 6. Test and showcase

- Add `src/BlazorBindings.UnitTests/Elements/<Name>Tests.razor` covering at least one property and one event or
  template (see skill `build-and-test`).
- Optionally add a ControlGallery page (skill `control-gallery-sample`).
- Run the full build and tests. Commit `AttributeInfo.cs`, the generated files, hand-written partials and tests together.
