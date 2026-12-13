# 🪢 BlazorBindings.AvaloniaBindings

## ⏱️ TL;DR
- Use <a href="https://dotnet.microsoft.com/en-us/apps/aspnet/web-apps/blazor">⚡ Blazor</a> syntax for <a href="https://avaloniaui.net/">Avalonia</a> apps
- 😎 Simpler syntax than XAML
- 🪄 IntelliSense support
- Get free <a href="https://devblogs.microsoft.com/dotnet/introducing-net-hot-reload/">🔥 Hot Reload</a> support on-top
- Still  🧪 experimental

## 🤔 What Is It?

This library enables developers to build **native <a href="https://avaloniaui.net/">Avalonia</a> apps** using the .NET's **<a href="https://dotnet.microsoft.com/en-us/apps/aspnet/web-apps/blazor">Blazor</a> UI model**.  
This means you can use the **Blazor syntax** to write and use Avalonia UI components and pages. If you used Blazor or Razor in the past, this will look very familiar.

This library **wraps native Avalonia's UI controls** and exposes them as **Blazor components**, so
- 🚫 ***no* hybrid HTML stuff**, but 
- 🤩 **real Avalonia UI controls**

As Avalonia is **cross-platform**, this 
- enables you to write beautiful 💻 **desktop, 📱 mobile and 🌐 web apps**
- **for every major platform** out there (yes, also 🐧 Linux)
- with the **same 🏁 pixel-perfect look on every platform**

And as this library builds on-top of the same foundation as the regular Blazor implementation, **Visual Studio's  🪄 IntelliSense works out-of-the-box**!

## 📋 Requirements
- **.NET 11** with C# 15 (earlier releases targeted .NET 10 and .NET 8)
- **Avalonia 12** (for Avalonia 11.3 use the `avalonia-11` branch)

## 📥 Installation
The packages are **not on nuget.org yet**. Build them from this repository and use the output folder as a NuGet source:

```sh
dotnet pack BlazorBindings.AvaloniaBindings.slnx -c Release -o ~/NugetLocal
dotnet nuget add source ~/NugetLocal --name BlazorBindingsLocal   # once
```

| Package | What |
|---|---|
| `BlazorBindings.AvaloniaBindings` | The library: Blazor components for Avalonia's built-in controls |
| `BlazorBindings.AvaloniaBindings.DataGrid` | Optional: component for `Avalonia.Controls.DataGrid` |

## 🔬 Example: Counter Component
This is an example on how you use the Blazor UI model to create a **component** (aka. "Blazor UI control").

This is `Counter.razor`, a **Counter** Blazor UI component that **renders native Avalonia UI controls**.  
This component
- shows a `Label` stating how often the `Button` beneath was pressed,
- shows a `CheckBox` to toggle the visibility of the `Button`, and
- the `Button` that increments the value on each button press.

```razor
<StackPanel>
    <Label FontSize="30">You pressed @count times </Label>
    <CheckBox @bind-IsChecked="showButton">Button visible</CheckBox>
    @if (showButton)
    {
        <Button Text="+1" OnClick="@HandleClick" />
    }
</StackPanel>

@code {
    int count;
    bool showButton = true;

    void HandleClick()
    {
        count++;
    }
}
```

The UI markup uses the **Blazor/Razor syntax** with **Avalonia specific wrapper components** `StackPanel`, `Label`, `CheckBox` and `Button`. This is followed by **C# code** in the **`@code` section** which defines the variables and the click-handler method that increments the counter [^1].  

### ↔️ Binding
 For ➡️ **1-way binding**, Blazor only requires the `@<variable-name>` expression that automatically updates - here the `Label`'s text on every counter update.  
 The **`@bind-` prefix** is used only if ↔️ **2-way binding** is required like on the `CheckBox` here.

 For more advanced bindings and a more complete picture please have a look at the <a href="https://learn.microsoft.com/en-us/aspnet/core/blazor/components/data-binding?view=aspnetcore-8.0">official Blazor documents</a>.

### 🔤 Values Like In XAML
Parameters of Avalonia types that have a string form in XAML take that string form: `Margin="8,4"`, `CornerRadius="6"`, `Background="#60A917"` or `Background="Red"`, `ColumnDefinitions="*,Auto"`, `RenderTransform="rotate(-90deg)"`.
An expression still passes the Avalonia value itself: `Margin="@(new Thickness(8, 4))"`, `Background="@AccentBrush"`.
A value that doesn't change between renders - a string, or the same object - is not set on the control again.

> [!IMPORTANT]
> A plain attribute value is a **string**: write C# as an expression, `Background="@Brushes.Red"`, not `Background="Brushes.Red"`.
> The analyzer reports a string that is not a valid value of the type as build error **BBAR002**.

### ⤵️ Conditionals
This code also showcases the use of a regualar `if` statement that adds or removes the Button from the UI tree.
 

> [!NOTE]
> Unlike **XAML**, there is ***no* verbose and complex data-binding syntax** but just a **straight-forward use of variables and methods**.
> Also, Blazor supports real conditionals that allows you to actually add and remove parts of the UI from the UI tree, while XAML only supports hiding.

## 🔬 Example: MainPage View
This is an example on how you use the Blazor UI model to create a **page**.

This is `MainPage.razor` page shows the current time and embedds the previous `Counter.razor` component.

```razor
@page "/"
<StackPanel>
    <Label FontSize="30" Text="@time"></Label>
    <Counter />
</StackPanel>

@code {
    string time = DateTime.Now.ToString();
}
```

As you might already noted, this looks very familiar like a standard component - and this is by design. Only the name and the `@page "/"` declaration give hints that this should be used as a page.  
The `"/"` part is a route. It is useful if you want use routing in your application and paths like this can be used for navigating from one page to another.

> [!TIP]
> For a (somewhat) complete example please look at the `MainPage.razor` and `SubPage.razor` pages in `BlazorBindings.AvaloniaBindings.HelloWorld` sample.

## 🧭 Navigation
Navigation uses Avalonia's page controls (`NavigationPage`, `TabbedPage`, `DrawerPage`, `CarouselPage`, `ContentPage`), wrapped as Blazor components like every other control.
Put a `NavigationPage` into your app, e.g. as the root component, and navigate with the injected `INavigation`:

```razor
@* AppShell.razor, the root component *@
<NavigationPage>
    <ContentPage>
        <Header><TextBlock Text="Home" /></Header>
        <ChildContent>
            <Button OnClick="@(() => Navigation.PushAsync<DetailsPage>())">Details</Button>
        </ChildContent>
    </ContentPage>
</NavigationPage>

@code {
    [Inject] INavigation Navigation { get; set; } = null!;
}
```

- Pushed components that don't render a page are shown in a `ContentPage`. `NavigationPage` shows a navigation bar with a back button; hide it per page with `<NavigationPage_Attachment HasNavigationBar="false" />`.
- The system back button (Android back, mouse back button, Alt+Left) goes back. A root page is hosted in a `PageNavigationHost`, which routes it; inside a `<Window>`, wrap the page in `<PageNavigationHost>` yourself.
- Navigation pages can be nested, e.g. a `TabbedPage` with one `NavigationPage` per tab: `INavigation` and the back button apply to the innermost active one (the selected tab's).
- `NavigateToAsync("/route")` navigates to components with an `@page` route.

## 🧩 Components Inside XAML Views
`BlazorHost` is an Avalonia control that renders a Blazor component, so existing XAML apps can adopt Blazor one view
at a time (runnable example: [`samples/XamlHosting`](samples/XamlHosting), a XAML MVVM app
with one Razor page, a Razor status bar, a ViewLocator and two of its own controls, code-only and XAML, wrapped in same-project mode):

```xml
<UserControl xmlns:bb="using:BlazorBindings.AvaloniaBindings"
             xmlns:views="using:MyApp.Views">
    <bb:BlazorHost ComponentType="{x:Type views:SuppliesView}" />
</UserControl>
```

Like an Avalonia view, a component gets its view model from the host's (inherited) `DataContext` if it has a
`DataContext` parameter. `DataContextComponent<T>` provides a typed one, like `x:DataType`, and re-renders when the
view model raises `PropertyChanged`:

```razor
@* SuppliesView.razor *@
@inherits DataContextComponent<SuppliesViewModel>

<StackPanel>
    <TextBlock Text="@DataContext.Title" />
    <Button OnClick="@(() => DataContext.AddCommand.Execute(null))" Content="@("Add")" />
</StackPanel>
```

```csharp
// e.g. in a ViewLocator: the ContentControl showing the view sets its DataContext, as usual
public Control Build(object? data) => new BlazorHost { ComponentType = typeof(SuppliesView) };
```

- The app must derive from `BlazorBindingsApplication` (without a `ComponentType`, it renders no root component of its own) and be set up with `UseAvaloniaBlazorBindings`.
- The component is rendered while the host is in the logical tree and disposed when it's removed. The host passes its `DataContext` even when it's `null` (check for it in views that can be shown without one), and passes a new one to the running component.
- Other parameters go into `Parameters` (a `DataContext` there takes precedence). Assigning a new dictionary updates the component, which keeps its state. To change the component type and its parameters together, use `SetComponent(type, parameters)`.
- Inside Razor, `DataContext` is a parameter like any other, e.g. for item view models: `<ItemTemplate><SupplyRow DataContext="context" /></ItemTemplate>`.
- `DataContextComponent<T>` re-renders the whole component on any property change and watches only its own `DataContext`: give nested view models their own `DataContextComponent`. It subscribes weakly, like Avalonia's bindings, so the view model never keeps a component alive.

## 📊 DataGrid
The optional package `BlazorBindings.AvaloniaBindings.DataGrid` wraps Avalonia's `DataGrid`. Columns go into `<Columns>`, like `<DataGrid.Columns>` in XAML; they get the row type from the grid's `T`:

```razor
<DataGrid T="Person" ItemsSource="people" @bind-SelectedItem="selected">
    <Columns>
        <DataGridTextColumn Header="@("Name")" Property="p => p.Name" />
        <DataGridTextColumn Header="@("City")" Property="p => p.Address.City" IsReadOnly="true" />
        <DataGridCheckBoxColumn Header="@("Active")" Property="p => p.IsActive" />
        <DataGridTemplateColumn Header="@("Actions")" CanUserSort="false">
            <Button OnClick="() => Remove(context)">Remove</Button>
        </DataGridTemplateColumn>
    </Columns>
</DataGrid>
```

- **`Property`** takes a typed property path (`p => p.Name`, `p => p.Address.City`) and turns it into a compiled, two-way binding; the column sorts by the same path unless `SortMemberPath` is given. Anything else (converters, string formats) goes into Avalonia's own `Binding` parameter instead - one or the other, not both.
- **Template columns:** the content of `<DataGridTemplateColumn>` is the cell template (`context` is the row), as in XAML; `<CellEditingTemplate>` and a column's `<HeaderTemplate>` work the same way.
- Columns can be added and removed with `@if` / `@foreach`, and all of Avalonia's column properties (`Width`, `IsReadOnly`, `CanUserSort`, ...) are parameters.

## ⚡ Blazor
Blazor was originally a technology for interactive web apps. But the authors imagined from the start that it could also be used on-top of any UI framework. This architecture allows us to use Blazor to drive Avalonia controls.

### 🔥 Sweet Extra: Hot Reload
As this library builds on the standard Blazor building blocks, this comes with free support of **<a href="https://devblogs.microsoft.com/dotnet/introducing-net-hot-reload/">Hot Reload</a>**. This means you can make code or UI changes while your app is running.

To see how Hot Reload in action, here's a video of how well it integrates in .NET applications which also in general applies to the support in this library:  

<a href="https://www.youtube.com/watch?v=H5vVVyrqdH8">📺 Hot Reload in .NET 6 In 10 Minutes or Less</a>

### 📈 Metrics (experimental)
The renderer reports [.NET metrics](https://learn.microsoft.com/dotnet/core/diagnostics/metrics) on the meter `BlazorBindings.AvaloniaBindings`, for `dotnet-counters`, OpenTelemetry or a `MeterListener`. They are off by default. Turn them on in the app's project file:

```xml
<BlazorBindingsMetricsSupport>true</BlazorBindingsMetricsSupport>
```

When they are off, they cost nothing: trimmed and Native AOT apps don't contain the instrumentation. Names and meanings may still change.

| Instrument | Unit | What |
|---|---|---|
| `blazorbindings.apply_batch.duration` | s | Applying one render batch to the native controls |
| `blazorbindings.apply_batch.edits` | {edit} | Render tree edits in one batch |
| `blazorbindings.data_context.render_requests` | {render} | Renders a `DataContextComponent` requested; tag `trigger`: `property_changed`, `event`, `async_event` |
| `blazorbindings.data_context.suppressed_renders` | {render} | PropertyChanged notifications covered by the render after the running event handler |
| `blazorbindings.bind.dropped_echoes` | {notification} | Two-way binding notifications that only reported back the value the component had applied (not passed to the `...Changed` callback); tag `property`: `Component.Property` of the declaring wrapper, e.g. `TextBox.Text` |
| `blazorbindings.components.live` | {component} | Components created and not yet disposed (counted while metrics are on) |

Blazor's own metrics complement these. Register them with `services.AddComponentsMetrics()` (namespace `Microsoft.AspNetCore.Components.Infrastructure`) in `UseAvaloniaBlazorBindings(services => ...)`. Its meter `Microsoft.AspNetCore.Components.Lifecycle` has `aspnetcore.components.render_diff.duration` (rendering, diffing, and applying a batch) and `aspnetcore.components.update_parameters.duration`. Avalonia reports layout and render times on `Avalonia.Diagnostic.Meter` when the switch `Avalonia.Diagnostics.Diagnostic.IsEnabled` is on.

## ✂️ Trimming & Native AOT
The library is trim- and Native AOT-compatible (`PublishTrimmed`, `PublishAot`); CI publishes and runs a smoke-test app both ways ([`src/BlazorBindings.TrimmingTests`](src/BlazorBindings.TrimmingTests)).

- **Pages for URI navigation stay.** `NavigateToAsync("/route")` finds `@page` components by reflection over your app assembly, which a trimmed app would otherwise drop. The package therefore roots your app assembly when trimming. Opt out with `<BlazorBindingsTrimmerRootAppAssembly>false</BlazorBindingsTrimmerRootAppAssembly>`.
- **Expect warnings from Blazor itself.** `Microsoft.AspNetCore.Components` reports a few `IL2072` warnings (`GetType()` on component instances). They are false positives: component types are created through annotated paths, which keep their members. To keep detailed warnings for everything else, collapse just that assembly, as the smoke test's project file does, and suppress its summary warning (`IL2104`; `IL3053` with AOT):

  ```xml
  <PropertyGroup>
    <TrimmerSingleWarn>false</TrimmerSingleWarn>
    <NoWarn>$(NoWarn);IL2104;IL3053</NoWarn>
  </PropertyGroup>
  <Target Name="CollapseAspNetCoreComponentsTrimWarnings" AfterTargets="PrepareForILLink">
    <ItemGroup>
      <_AspNetCoreComponentsAssembly Include="@(ManagedAssemblyToLink)" Condition="'%(Filename)' == 'Microsoft.AspNetCore.Components'" />
      <ManagedAssemblyToLink Remove="@(_AspNetCoreComponentsAssembly)" />
      <ManagedAssemblyToLink Include="@(_AspNetCoreComponentsAssembly)" TrimmerSingleWarn="true" />
    </ItemGroup>
  </Target>
  ```
- **`DataGrid` is a separate package:** `BlazorBindings.AvaloniaBindings.DataGrid`. Avalonia's `DataGrid` itself is not trim-safe (it generates columns and sorts via reflection), so only apps that use it should depend on it. Columns with `Property` use compiled bindings and add no trim warnings of their own.

## 📦 Using This Repository
### 🛠️ Building
- Open `BlazorBindings.AvaloniaBindings.slnx` in Visual Studio 2026 or Rider
- Build solution

### 🤖 AI Coding Agents
This repository ships vendor-neutral instructions for AI coding agents ([`AGENTS.md`](AGENTS.md) and skills in [`.agents/skills/`](.agents/skills/)) - see [docs/ai-agents.md](docs/ai-agents.md).

### 📏 Benchmarks
[`benchmarks/`](benchmarks/README.md) holds a headless benchmark: a large Razor page and its XAML twin, with time split into phases, allocations, counts and a leak check. `benchmarks/gate.sh` compares a run with the committed baseline. Use `benchmarks/gate.sh --ab main` to compare two commits.

### 🪛 (Re-)Generate Blazor Wrappers
Just build. A source generator (`BlazorBindings.AvaloniaBindings.ComponentGenerator`) creates the wrapper classes on every build of `BlazorBindings.AvaloniaBindings` and writes them to `Elements/**/*.generated*.cs`. Those files are committed, so changes show up in diffs - commit them with the change that caused them (CI checks they are up to date). Controls from separate Avalonia packages have their own project with its own `Properties/AttributeInfo.cs` (currently `BlazorBindings.AvaloniaBindings.DataGrid`).

#### 🌟 Register A New Avalonia Control With The Generator
- Open `src/BlazorBindings.AvaloniaBindings/Properties/AttributeInfo.cs`
- Add new `GenerateComponent` attribute for new UI controls that are not yet supported
- Build

```csharp
// Generate `Button` wrapper without further special customizations
[assembly: GenerateComponent(typeof(Button))]

// Generate `ContentControl` wrapper with 2 properties marked as accepting Blazor templates aka. `RenderFragment`s.
[assembly: GenerateComponent(typeof(ContentControl),
    ContentProperties = new[]
    {
        nameof(ContentControl.Content),
        nameof(ContentControl.ContentTemplate)
    })]
```

### ✍️ Blazorize Your Own Avalonia Controls
If you use **3rd party Avalonia controls** or have **self-made Avalonia controls**, the easiest way is to **generate** their wrappers with the component generator, a source generator included in the `BlazorBindings.AvaloniaBindings` package: register them with `[assembly: GenerateComponent(typeof(MyControl))]` in your project and build. If the controls and the `.razor` pages that use them are in the same project, also set `<BlazorBindingsWrappersBeforeCompile>true</BlazorBindingsWrappersBeforeCompile>` (example: `TodoProgress` and the XAML `UserControl` `EmptyState` in [`samples/XamlHosting`](samples/XamlHosting)). Step-by-step instructions (also usable by AI coding agents - copy the folder into your repository's `.agents/skills/`) are in [docs/skills/create-avalonia-blazorbinding](docs/skills/create-avalonia-blazorbinding/SKILL.md).

You can also write a Blazor wrapper class yourself **by hand**:

1) Ensure the **Avalonia base class** of your component is **already blazorized** - if not, handle that one first following these steps
2) Create a class **named like your Avalonia control**, eg. `Button`
3) **Inherit** it from the ***Blazor* component equivalent** your Avalonia control inherits from
4) **Add properties** for each Avalonia property named as in Avalonia
5) Add the **`[Parameter]` attribute** to the property
6) Use the **actual property type** like `Thickness` but not `StyledProperty<Thickness>` - although if it is a **template property** like `ContentControl`'s `Content` property then use **`RenderFragment`** as its type
7) Add a `CreateNativeElement()` method that returns a new Avalonia control that this Blazor component should wrap
8) Override `HandleParameter(string name, object value)` to map the native value of a property to its Blazor counterpart and also set it on the native control
9) If you have a `RenderFragment` or attached properties, please follow the tips below 


> [!TIP]
> If you have a `RenderFragment` property, you also must override `RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)`.  
> Please refer to this library's components also using `RenderFragment`s like `ContentControl` or `ItemsControl` to see what `RenderTreeBuilderHelper` method you should call.

> [!TIP]
> If you have attached properties, you can register them by adding them to the static constructor.  
> Please refer to this library's components also using them like `Grid` or `Canvas`, especially the `RegisterAdditionalHandlers()` method found in `<component-name>.generated.attachment.cs`.

#### 🔌 Example: Blazorize Avalonia's Button
This simplified example is taken from this repository's generated `Button` Blazor component.

We use the `AC` namespace alias for `Avalonia.Controls` to make it easier to differenciate between `Avalonia.Controls.Button` and the current ***Blazor*** `Button` class we create. So all types prefixed with `AC` are the native Avalonia types.

```csharp
using System.Windows.Input;
using AC = Avalonia.Controls;

/// <summary>
/// A standard button control.
/// </summary>
public partial class Button : ContentControl
{
    static Button()
    {
        RegisterAdditionalHandlers();
    }

    /// <summary>
    /// Gets or sets a value indicating how the <see cref="T:Avalonia.Controls.Button" /> should react to clicks.
    /// </summary>
    [Parameter] public AC.ClickMode? ClickMode { get; set; }

    ...

    [Parameter] public EventCallback<global::Avalonia.Interactivity.RoutedEventArgs> OnClick { get; set; }

    public new AC.Button NativeControl => (AC.Button)((AvaloniaObject)this).NativeControl;

    protected override AC.Button CreateNativeElement() => new();

    protected override void HandleParameter(string name, object value)
    {
        switch (name)
        {
            case nameof(ClickMode):
                if (!Equals(ClickMode, value))
                {
                    ClickMode = (AC.ClickMode?)value;
                    NativeControl.ClickMode = ClickMode ?? (AC.ClickMode)AC.Button.ClickModeProperty.GetDefaultValue(AC.Button.ClickModeProperty.OwnerType);
                }
                break;
            
            ...

            case nameof(OnClick):
                if (!Equals(OnClick, value))
                {
                    void NativeControlClick(object sender, global::Avalonia.Interactivity.RoutedEventArgs e) => InvokeEventCallback(OnClick, e);

                    OnClick = (EventCallback<global::Avalonia.Interactivity.RoutedEventArgs>)value;
                    NativeControl.Click -= NativeControlClick;
                    NativeControl.Click += NativeControlClick;
                }
                break;

            default:
                base.HandleParameter(name, value);
                break;
        }
    }

    protected override void RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)
    {
        base.RenderAdditionalElementContent(builder, ref sequence);

        // If the control has a `RenderFragment`, here is the place to hook this up to the rendering tree - see `ContentControl.generated.cs` for how this can be done.
    }

    static partial void RegisterAdditionalHandlers()
    {
        // Used for registering attached properties - see `Grid.generated.attachment.cs` for how that can be done
    }
}
```

## ℹ️ About this repository

This repository is a fork of Deamescapers's [Experimental MobileBlazorBindings](https://github.com/DreamEscaper/MobileBlazorBindings), which I decided to fork and maintain separately. If at any point of time Avalonia developers decide to push that repository moving forward, I'll gladly contribute all of my changes to the original repository. 

# 🤝 Code of Conduct

This project has adopted the code of conduct defined by the Contributor Covenant
to clarify expected behavior in our community.

For more information, see the [.NET Foundation Code of Conduct](https://dotnetfoundation.org/code-of-conduct).

Thank you!

[^1]: You can also use a code-behind file, eg. for Blazor component `Foo.razor` you can add a `Foo.razor.cs` file. More details can be found in <a href="https://learn.microsoft.com/en-us/aspnet/core/blazor/components/?view=aspnetcore-8.0#partial-class-support">Blazor documentation</a>.