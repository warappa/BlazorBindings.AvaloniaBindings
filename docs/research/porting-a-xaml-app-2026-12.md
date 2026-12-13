# Porting a XAML app to Razor views: recipe and library findings (2026-12)

Findings from porting a real, private Avalonia 12 MVVM app (26 screens plus the shell, about 8.6k lines of
`.axaml`) from XAML to this library, screen by screen, in December 2026 (library 0.2.0, Avalonia 12.2.1,
.NET 11). Informative research: the findings are candidates, not decisions. Performance is in
[`rendering-performance-2026-12.md`](rendering-performance-2026-12.md).

## Result

- Every screen view became a `DataContextComponent<TViewModel>`; the shell (back button, screen area, nav bar,
  window-level input handling) became a Razor component too. View models (CommunityToolkit.Mvvm), data layer and
  the platform heads (desktop, Android, Windows) were reused unchanged.
- `App.axaml` and the theme and resource dictionaries (about 2k lines) stayed AXAML: an `App` derived from
  `BlazorBindingsApplication` still loads `StyleInclude`/`ResourceInclude`.
- Screens are hosted step by step through `BlazorHost` while the rest is still XAML, so the app stays runnable
  after every ported screen.
- Verification: the app's headless UI suite (269 tests) after every batch, plus screenshot comparison of every
  screen against the XAML build in light and dark themes. The only difference above anti-aliasing level was one
  card outline whose corner radius moved into a style.
- Trimmed single-file linux-x64 binary: +0.59 MB (+1.0%) over the XAML build. Android: launch, soft keyboard and
  BACK navigation matched the XAML build on the same emulator.

## Porting recipe

A one-off converter turned each `.axaml` into a draft `.razor`; the rest was hand work. Its rules:

| XAML | Razor |
|---|---|
| `{Binding A.B}` | `DataContext.A?.B` (deeper segments null-safe, like a binding) |
| `$parent[..].((vm:T)DataContext).X`, `#Name.DataContext.X` | the enclosing scope's variable `.X` |
| `StringFormat` | string interpolation; `Text` bindings always interpolate (non-string values) |
| `IsNotNull` / `IsNotNullOrEmpty` / value converters | plain expressions / static helper methods |
| two-way (explicit or the control's default) | `@bind-Text:event="TextChanged"`, `IsChecked` + `IsCheckedChanged` (bool vs `bool?`), `@bind-SelectedItem` / `-SelectedDate` / `-SelectedTime` |
| `DataTemplate x:DataType="T"` | `<ItemTemplate Context="t">`, and `T="T"` on the list (finding 4) |
| `ItemsControl.DataTemplates` (type-selected) | one `ItemTemplate` with `@switch (row) { case T t: … }` |
| keyed `DataTemplate` in `UserControl.Resources` | a `RenderFragment<T>` field in `@code` |
| `DataContext="{Binding X}"` on an element | `@if (X is { } x) { <Observe DataContext="x"> … }` (finding 2, 7) |
| inline `{DynamicResource K}` | a generated style class per property and key (`r-<prop>-<key>`), in an AXAML style file included last |
| `{StaticResource Icon.*}` geometries | a static helper that looks the resource up |
| view-local `Styles` | moved into the app's style files, scoped by a class where they were scoped by placement |
| code-behind handlers / `x:Name` | `@code` + `@ref` (`.NativeControl`) |
| `Margin="4,2"`-style attributes | unchanged since the union parameters; `Margin="new(4,2)"` without `@` is now an error (BBAR002) |
| app's own custom controls | `[assembly: GenerateComponent(typeof(...))]`, same-project mode via `BlazorBindingsWrappersBeforeCompile=true` (skill `create-avalonia-blazorbinding`) |

**Shell pattern that is trim-safe:** render screens as child components of the shell, not as nested hosts:
`OpenComponent(viewType)` + `SetKey(viewModel)` + the `DataContext` parameter, with the view-model → view map as
an explicit `switch` of `typeof()` values annotated `[return: DynamicallyAccessedMembers(All)]`. The Release trim
analysis rejected `DynamicComponent` (IL2111), a name-based `Type.GetType` lookup (IL2026) and a runtime
`new Binding("…")` (IL2026); all three were replaced without suppressions.

## Library findings

| # | Finding | Status (`main` @ `877e950e`) |
|---|---|---|
| 1 | `TextBox` reports text through Avalonia's `TextChanged`, which Avalonia raises *posted*: a view model sees typed text one dispatcher turn later than with a XAML binding, and a command's `CanExecute` (the button's `IsEnabled`) lags the same way. A test that set `Text` and immediately clicked the button hit a disabled button. Syncing from the `Text` property change would match binding semantics. | open (the echo of programmatic values is fixed, the lag is not) |
| 2 | Item templates re-render only with their parent component. Item view models that raise `PropertyChanged` themselves (14 types in the app) needed an app-side `Observe<T>` wrapper component (a `DataContextComponent` with `ChildContent`); the library could ship it. | open |
| 3 | `DataContextComponent` implements `IDisposable` explicitly, so a subclass cannot extend disposal (re-implementing the interface would skip the base unsubscribe). A `protected virtual Dispose(bool)` would fix it. | open |
| 4 | For a generic list (`ListBox<T>`, `ComboBox<T>`, app list controls), `T` inferred from a nullable `@bind-SelectedItem` target becomes nullable, and so does the template context (CS8602). An untyped `SelectedItemChanged` lambda blocks inference entirely. Explicit `T` fixes both. | documentation |
| 5 | An `object`-typed parameter (`Content`, `Tag`) reads a literal as C#: `Content="On board?"` fails to compile, `Content="@("On board?")"` works. BBAR001 could point at it. | open |
| 6 | A generated wrapper shadows the native type's name, so nested native types need `global::`. `ValueMemberBinding` takes a `Binding` object. Shapes needed `RelativePoint`/`TransformOperations`/`AvaloniaList<double>` values where XAML parsed strings. | string forms largely covered by the union parameters |
| 7 | A hidden element still evaluates its expressions, unlike a XAML binding on a null source, so null-guarded scopes (`@if (X is { } x)`) replace `DataContext` switching. | by design; documentation |
| 8 | A `BlazorHost` created *during* another renderer batch (a view locator building a per-screen host while the shell re-rendered `ContentControl.Content`) came up empty after two or three navigations: one host never appeared in the tree, another stayed at 0 children; no exception reached the dispatcher. Rendering screens as child components avoided it. | open: needs a repro test |
| 9 | `BlazorHost` derives from `Panel`, so as a TopLevel's content it ignores the safe-area `Padding` that `TopLevel.AutoSafeAreaPadding` sets on mobile: the content drew under the Android status bar. Wrapping it in a `UserControl` fixed it. Either honour `Padding` or document the wrapper. | open |
| 10 | `DynamicComponent` is not trim-safe (IL2111); the typed-map + `OpenComponent` pattern above is. Worth a note in the docs, since a view locator is the obvious way to host screens. | open: documentation |
| 11 | Visible gray flash on navigation: the `class` attribute was applied with `Classes.Replace` on every parameter pass; `Replace` removes and re-adds, the style system reacts to the empty step and a `BrushTransition` animates through the unstyled value. | fixed (`bugfixes/class-reapply-flash`, then `bugfixes/render-allocations`) |
| 12 | Breaking markup with the union parameters: on a non-string parameter an attribute without `@` used to be C# (`Margin="new(8)"`); now it is a string that throws at runtime. BBAR002 finds all of them (484 in the app); build with `--no-incremental` after a same-version repack, or the analyzer does not run again. | fixed by the analyzer; migration note |

## Not checked

The Android UI-automation journey of the app, hot reload of `.razor` files, Windows-specific behavior.
