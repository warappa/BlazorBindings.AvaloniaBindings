---
name: create-avalonia-blazorbinding
description: Generate Blazor component wrappers for your own (custom) or third-party Avalonia controls with the BlazorBindings.AvaloniaBindings component generator, so they can be used in .razor files - parameters, events, @bind, RenderFragment content and attached properties. Use in an app or library that references BlazorBindings.AvaloniaBindings when a custom Avalonia control has no Blazor component yet, when a control's wrapper must be regenerated after the control changed, or when generated wrappers fail to compile.
license: MIT
---

# Generate Blazor wrappers for custom Avalonia controls

[BlazorBindings.AvaloniaBindings](https://github.com/warappa/BlazorBindings.AvaloniaBindings) renders real
Avalonia controls from Razor components. Every Avalonia control needs a Blazor *wrapper* component. The library
ships wrappers for Avalonia's built-in controls. For your own controls, its **component generator** (a dotnet tool)
writes the wrappers from `[assembly: GenerateComponent(typeof(MyControl))]` attributes in your project.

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

## 2. Install the generator

Install it as a local tool, with **the same version as the `BlazorBindings.AvaloniaBindings` package**. The generated
code calls library APIs, so a mismatched generator can emit code that doesn't compile against your library version.

```sh
dotnet new tool-manifest            # once per repository, if .config/dotnet-tools.json doesn't exist yet
dotnet tool install BlazorBindings.AvaloniaBindings.ComponentGenerator --version <library version>
```

Take it from the same NuGet feed your library package comes from (add `--add-source <feed>` if that feed isn't
in `nuget.config`). The packages aren't on nuget.org yet; projects usually use a local feed built with
`dotnet pack` from the library repository, which contains the tool too. If the tool isn't on any feed, run it from a source checkout of the library instead,
on the tag/commit that matches your package version:
`dotnet run --project <checkout>/src/BlazorBindings.AvaloniaBindings.ComponentGenerator --no-launch-profile -- <args>`.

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

Add `Properties/BlazorWrappers.cs` (any file name works) with one attribute per control:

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

Generator versions from before December 2026 generate non-compiling code for `PropertyChangedEvents`. If yours
does (`CS1061` on `PropertyName`), update the tool or use the naming convention in step 6.

## 5. Generate

```sh
dotnet restore
dotnet tool run dotnet-generate-avalonia-blazor-components MyApp.csproj -o Elements
```

- The tool loads the project with MSBuild/Roslyn and writes wrappers for **the types registered in that project
  only**. Expected output ends with `Generating <n> files.`
- Output: `<out>/<Group>/<Control>.generated.cs` (component) and `<Control>.generated.attachment.cs` (attached
  properties). `<Group>` is the control's namespace without the segments `Avalonia`, `Controls`, `Views`, `UI` and
  `Microsoft`. Components get the namespace `BlazorBindings.AvaloniaBindings.Elements.<Group>`. Example:
  `MyApp.Controls.Card` becomes `Elements/MyApp/Card.generated.cs` with the component
  `BlazorBindings.AvaloniaBindings.Elements.MyApp.Card`.
- Use a dedicated output folder. The tool doesn't delete wrappers of controls you unregistered or renamed, so
  delete the folder before regenerating.
- **Never edit `*.generated*.cs` by hand.** Change the control or the attribute and regenerate. Commit the
  generated files.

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
  <Button Attached="@((Button b) => b.BadgeText("new"))" />
  <Button>Save <Badge_Attachment Text="new" /></Button>
  ```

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
| Tool: `Avalonia.Visual not found` | The project isn't restored, or doesn't reference Avalonia. Run `dotnet restore`. |
| Tool: no usable .NET SDK / MSBuild | Install the .NET 10+ SDK. The tool runs on the newest installed runtime. |
| An option (`ContentProperties`, `Exclude`, …) has no effect | Names that don't exist on the control are ignored silently. Use `nameof(MyControl.Property)` instead of strings where possible. |
| CS0104 `'Control' is an ambiguous reference` | `global using BlazorBindings.AvaloniaBindings.Elements;` in a project with native controls. Remove it (step 3). |
| CS0246 `NativeControlComponentBase` / `INonPhysicalChild` not found | `global using BlazorBindings.Core;` is missing (step 3). |
| CS0246 `RenderFragment` / `Parameter` / `EventCallback` not found | `global using Microsoft.AspNetCore.Components;` is missing (step 3). |
| CS0104 `'Dispatcher' is ambiguous` in your own code | The global `Microsoft.AspNetCore.Components` using brings its `Dispatcher`. Alias it: `using Dispatcher = Avalonia.Threading.Dispatcher;`. |
| CS0234 `'Controls' does not exist in the namespace 'BlazorBindings.AvaloniaBindings.Elements.MyApp'` in an attachment file | Generator too old: it emitted unqualified names that resolve to the generated namespace. Update the tool. |
| CA2252 (preview feature) in an attachment file | Generator too old. Update the tool, or add `<NoWarn>$(NoWarn);CA2252</NoWarn>`. |
| CS1503 `EventCallback<int>` → `EventCallback` on `@bind-X` | Bind to a nullable field (`int?`). |
| Generated class derives from a missing `Elements.<Base>` type | The base class has no wrapper. Register the base class too (step 1). |
| A property is missing | It has no public setter, is `[Obsolete]` or `[EditorBrowsable(Never)]`, or its type can't be mapped. Expose a settable property, or use `Include`. |
