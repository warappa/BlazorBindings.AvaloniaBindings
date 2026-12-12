---
name: create-avalonia-blazorbinding
description: Generate Blazor component wrappers for your own (custom) or third-party Avalonia controls with the BlazorBindings.AvaloniaBindings component generator, so they can be used in .razor files - parameters, events, @bind, RenderFragment content and attached properties. Use in an app or library that references BlazorBindings.AvaloniaBindings when a custom Avalonia control has no Blazor component yet, when a generated component is missing in .razor files (RZ10012), or when generated wrappers fail to compile.
license: MIT
---

# Generate Blazor wrappers for custom Avalonia controls

[BlazorBindings.AvaloniaBindings](https://github.com/warappa/BlazorBindings.AvaloniaBindings) renders real
Avalonia controls from Razor components. Every Avalonia control needs a Blazor *wrapper* component. The library
ships wrappers for Avalonia's built-in controls. For your own controls, its **component generator** (a Roslyn source
generator in the library package) generates the wrappers on every build from
`[assembly: GenerateComponent(typeof(MyControl))]` attributes in your project. There is no tool to run.

A complete worked example (control, attributes, usage, headless check) is in
[references/example.md](references/example.md).

## 1. Check prerequisites

- The project references `BlazorBindings.AvaloniaBindings`, and the control is a public class in this project or
  in a referenced assembly. Note the package version (`dotnet list package | grep BlazorBindings`).
- .NET SDK 10 or newer is installed (`dotnet --list-sdks`).
- **The control's base class must already have a wrapper.** The library wraps the usual bases (`Control`,
  `TemplatedControl`, `ContentControl`, `HeaderedContentControl`, `ItemsControl`, `Panel`, `Decorator`, `Button`,
  `TextBlock`, …). If the base is another custom class, register that class too (step 4). The generated
  class then derives from the generated base wrapper.
- Static classes that only declare attached properties (`AvaloniaProperty.RegisterAttached`) are supported: they
  get attachment code only, no component.

## 2. Decide where the wrappers are generated

Wrappers are generated in the project that has the `GenerateComponent` attributes. Razor can't see components that a
source generator creates in the same project, so pick one of these:

- **Same project as the `.razor` pages** (typical for an app): enable same-project mode in the project file. The
  generator then runs before the compilation, and its files are added as normal sources:

  ```xml
  <PropertyGroup>
    <BlazorBindingsWrappersBeforeCompile>true</BlazorBindingsWrappersBeforeCompile>
  </PropertyGroup>
  ```

- **A class library** with the controls (and attributes), referenced by the projects with the `.razor` pages: nothing
  to set. If that library is a Razor project itself (`Microsoft.NET.Sdk.Razor`) but has no pages that use the
  wrappers, set the property to `false` to silence the hint BBAG002.

The generator ships in the `BlazorBindings.AvaloniaBindings` package, so it always matches the library version.

## 3. Add the global usings the generated code needs

Generated files omit a few `using`s and expect them as global usings. Add `Usings.cs` to the project (merge with an
existing one):

```csharp
global using System;
global using System.Collections.Generic;
global using System.Threading.Tasks;
global using Microsoft.AspNetCore.Components;
global using BlazorBindings.Core;
global using Avalonia;
global using AC = Avalonia.Controls;
```

**Don't** add `global using BlazorBindings.AvaloniaBindings.Elements;` to a project that also contains native
controls: the Blazor wrappers share their names (`Control`, `ContentControl`, …), and every native reference becomes
ambiguous (CS0104). Generated files import that namespace themselves.

## 4. Register the controls

In the project chosen in step 2, add `Properties/BlazorWrappers.cs` (any file name works) with one attribute per control:

```csharp
using BlazorBindings.AvaloniaBindings.ComponentGenerator;
using MyApp.Controls;

[assembly: GenerateComponent(typeof(RatingControl))]
[assembly: GenerateComponent(typeof(Card),
    ContentProperties = new[] { nameof(Card.Header) })]
[assembly: GenerateComponent(typeof(Badge))]        // static class with attached properties
```

Attribute options (all optional):

| Option | Use for |
|---|---|
| `ContentProperties` | Properties that take child content or templates. They become `RenderFragment` parameters (`<Card><Header>…</Header></Card>`). A `Content` property of type `object` becomes `ChildContent`. |
| `Exclude` | Members that don't map well (runtime state, unsupported types). For attached properties use the field name, e.g. `"FooProperty"`. |
| `Include` | Members that are skipped by default, e.g. inherited members of a base that has no wrapper. |
| `Aliases` | Rename a parameter: `"AvaloniaName:BlazorName"`. |
| `GenericProperties`, `IsGeneric` | Item-typed properties (`ItemsSource`, `ItemTemplate`): generate a generic component `<MyList T="Item">`. |
| `PropertyChangedEvents` | Properties that need `@bind-` but have no `XChanged` CLR event: generates `XChanged` from `AvaloniaObject.PropertyChanged`. Prefer the naming convention in step 6 for your own controls. |

## 5. Build

```sh
dotnet build
```

- The generator writes wrappers for **the types registered in that project only**. Errors are reported as `BBAG001`
  (e.g. a type registered twice).
- The wrappers are part of the compilation, not files in your project. To look at them: in the IDE, under
  Dependencies > Analyzers > BlazorBindings.AvaloniaBindings.ComponentGenerator; in same-project mode in
  `obj/<Configuration>/<TargetFramework>/bbwrappers/`; otherwise set
  `<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>` and look in `obj/.../generated/`.
- Each control gets `<Group>/<Control>.generated.cs` (component) and/or `<Control>.generated.attachment.cs` (attached
  properties). `<Group>` is the control's namespace without the segments `Avalonia`, `Controls`, `Views`, `UI` and
  `Microsoft`. Components get the namespace `BlazorBindings.AvaloniaBindings.Elements.<Group>`. Example:
  `MyApp.Controls.Card` becomes the component `BlazorBindings.AvaloniaBindings.Elements.MyApp.Card`.
- Changing a control or an attribute updates the wrappers with the next build. Wrappers of unregistered controls
  disappear.
- In same-project mode the IDE's Razor tooling knows the components from the last build: build once after adding or
  changing a registration.

## 6. Use the wrappers

Import the component namespace in `_Imports.razor`:

```razor
@using BlazorBindings.AvaloniaBindings.Elements
@using BlazorBindings.AvaloniaBindings.Elements.MyApp
```

What gets generated:

- **Properties** with a public getter and setter become `[Parameter]`s with the same name. Value types become
  nullable (`int?`): `null` (not set) restores the Avalonia default.
- **Events** `(object sender, TArgs e)` become `EventCallback<TArgs>` named `On<Event>`: `OnRated="@(() => ...)"`.
- **Two-way binding:** an event named `<Property>Changed` (also `<Property>Selected`, `Is<Property>Changed`) becomes
  `EventCallback<TProperty?>` named `<Property>Changed`, which enables `@bind-<Property>`. Because value-type
  parameters are nullable, bind to a nullable field (`int? rating`), otherwise you get CS1503.
  An Avalonia control can raise that event from `OnPropertyChanged`:

  ```csharp
  public event EventHandler<AvaloniaPropertyChangedEventArgs>? ValueChanged;

  protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
  {
      base.OnPropertyChanged(change);
      if (change.Property == ValueProperty)
          ValueChanged?.Invoke(this, change);
  }
  ```

- **Attached properties** work in three equivalent forms:

  ```razor
  <Button Badge.Text="@("new")" />
  <Button Attached="@((Button b) => b.Badge_Text("new"))" />
  <Button>Save <Badge_Attachment Text="new" /></Button>
  ```

  The extension method is named `<Owner>_<Property>`, like the attribute `<Owner>.<Property>` (C# names can't contain
  dots). Attribute values are converted like in XAML: `DockPanel.Dock="Left"` and `Canvas.Left="1.5"` (invariant culture).

Razor treats values of `object`-typed parameters as C# (`Header="Title"` looks for a field named `Title`). Write
string literals for them as `Header="@("Title")"`.

## 7. Add hand-written behavior (only if needed)

Put custom logic into a partial class **next to** the generated one, same namespace and name, without `.generated`
in the file name. Hooks on the generated class:

- `protected override bool HandleAdditionalParameter(string name, object? value)`: parameters that aren't Avalonia
  properties.
- `protected override void RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)`: extra
  `RenderFragment` wiring via `RenderTreeBuilderHelper` (add `#pragma warning disable CA2252`; it's a preview API).
- `static partial void RegisterAdditionalHandlers()`: runs in the static constructor.

For a control that the generator can't express at all, write the whole wrapper by hand: same shape as a
generated file. See the library's README, section "Blazorize Your Own Avalonia Controls".

## 8. Verify

1. `dotnet build` must finish with 0 errors and no new warnings.
2. Render the wrapper and assert the native control: put it on a page and run the app, or render it headless (see
   [references/example.md](references/example.md#headless-check)).

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| RZ10012 `Found markup element with unexpected name 'MyControl'` | The wrappers are generated in the same project as the page: enable same-project mode (step 2), or the `@using` for the component namespace is missing (step 6). |
| BBAG002 warning | A Razor project generates wrappers without same-project mode. Set `BlazorBindingsWrappersBeforeCompile` to `true` (pages in this project use them) or `false` (only other projects do), step 2. |
| BBAG001 `... is already generated` | The type is registered twice, or two types share a name and group: remove the duplicate. |
| An option (`ContentProperties`, `Exclude`, …) has no effect | Names that don't exist on the control are ignored silently. Use `nameof(MyControl.Property)` instead of strings where possible. |
| CS0104 `'Control' is an ambiguous reference` | `global using BlazorBindings.AvaloniaBindings.Elements;` in a project with native controls. Remove it (step 3). |
| CS0246 `NativeControlComponentBase` / `INonPhysicalChild` not found | `global using BlazorBindings.Core;` is missing (step 3). |
| CS0246 `RenderFragment` / `Parameter` / `EventCallback` not found | `global using Microsoft.AspNetCore.Components;` is missing (step 3). |
| CS0104 `'Dispatcher' is ambiguous` in your own code | The global `Microsoft.AspNetCore.Components` using brings its `Dispatcher`. Alias it: `using Dispatcher = Avalonia.Threading.Dispatcher;`. |
| CS1503 `EventCallback<int>` → `EventCallback` on `@bind-X` | Bind to a nullable field (`int?`). |
| Generated class derives from a missing `Elements.<Base>` type | The base class has no wrapper. Register the base class too (step 1). |
| A property is missing | It has no public setter, is `[Obsolete]` or `[EditorBrowsable(Never)]`, or its type can't be mapped. Expose a settable property, or use `Include`. |
