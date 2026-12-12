# Worked example

Three custom controls in an app project `MyApp`, wrapped with the generator and used by a `.razor` page of the same
project, checked headless. Every file below was compiled and run as shown: the build generated 3 files and had
0 warnings, the headless check printed `PASS`.

## The custom controls

`Controls/RatingControl.cs`: a templated control with two properties, a routed event and a `ValueChanged` event
for `@bind-Value`:

```csharp
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace MyApp.Controls;

/// <summary>A star rating.</summary>
public class RatingControl : TemplatedControl
{
    public static readonly StyledProperty<int> ValueProperty = AvaloniaProperty.Register<RatingControl, int>(nameof(Value));
    public static readonly StyledProperty<int> MaximumProperty = AvaloniaProperty.Register<RatingControl, int>(nameof(Maximum), 5);
    public static readonly RoutedEvent<RoutedEventArgs> RatedEvent = RoutedEvent.Register<RatingControl, RoutedEventArgs>(nameof(Rated), RoutingStrategies.Bubble);

    /// <summary>The current rating.</summary>
    public int Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

    public event EventHandler<RoutedEventArgs>? Rated { add => AddHandler(RatedEvent, value); remove => RemoveHandler(RatedEvent, value); }

    /// <summary>Raised when <see cref="Value"/> changes: enables <c>@bind-Value</c> in Blazor.</summary>
    public event EventHandler<AvaloniaPropertyChangedEventArgs>? ValueChanged;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty)
            ValueChanged?.Invoke(this, change);
    }

    public void Rate(int value)
    {
        Value = value;
        RaiseEvent(new RoutedEventArgs(RatedEvent));
    }
}
```

`Controls/Card.cs`: a content control with an extra content property:

```csharp
using Avalonia;
using Avalonia.Controls;

namespace MyApp.Controls;

/// <summary>A content control with a header.</summary>
public class Card : ContentControl
{
    public static readonly StyledProperty<object?> HeaderProperty = AvaloniaProperty.Register<Card, object?>(nameof(Header));
    public object? Header { get => GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
}
```

`Controls/Badge.cs`: a static class with an attached property:

```csharp
using Avalonia;
using Avalonia.Controls;

namespace MyApp.Controls;

/// <summary>Attached badge text for any control.</summary>
public static class Badge
{
    public static readonly AttachedProperty<string?> TextProperty = AvaloniaProperty.RegisterAttached<Control, string?>("Text", typeof(Badge));
    public static string? GetText(Control element) => element.GetValue(TextProperty);
    public static void SetText(Control element, string? value) => element.SetValue(TextProperty, value);
}
```

## Project file, registration and global usings

`MyApp.csproj` (the controls and the `.razor` pages are in the same project, so same-project mode is on):

```xml
<Project Sdk="Microsoft.NET.Sdk.Razor">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <BlazorBindingsWrappersBeforeCompile>true</BlazorBindingsWrappersBeforeCompile>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Avalonia" Version="<Avalonia version>" />
    <PackageReference Include="Avalonia.Headless" Version="<Avalonia version>" />
    <PackageReference Include="Avalonia.Themes.Fluent" Version="<Avalonia version>" />
    <PackageReference Include="BlazorBindings.AvaloniaBindings" Version="<library version>" />
  </ItemGroup>
</Project>
```

`Properties/WrapperInfo.cs`:

```csharp
using BlazorBindings.AvaloniaBindings.ComponentGenerator;
using MyApp.Controls;

[assembly: GenerateComponent(typeof(RatingControl))]
[assembly: GenerateComponent(typeof(Card),
    ContentProperties = new[] { nameof(Card.Header) })]
[assembly: GenerateComponent(typeof(Badge))]
```

`Usings.cs` (the project also has `<ImplicitUsings>enable</ImplicitUsings>`, which covers the `System` usings):

```csharp
global using Microsoft.AspNetCore.Components;
global using BlazorBindings.Core;
global using Avalonia;
global using AC = Avalonia.Controls;
```

## Build

```sh
dotnet build
```

Generated (in `obj/Debug/net10.0/bbwrappers/`):

```
MyApp/Badge.generated.attachment.cs
MyApp/Card.generated.cs
MyApp/RatingControl.generated.cs
```

The generated `RatingControl` component has the parameters `int? Value`, `int? Maximum`,
`EventCallback<RoutedEventArgs> OnRated` and `EventCallback<int?> ValueChanged`. `Card` has `RenderFragment Header`
and inherits `ChildContent`/`Content` from the library's `ContentControl` wrapper.

## Usage

`_Imports.razor`:

```razor
@using BlazorBindings.AvaloniaBindings
@using BlazorBindings.AvaloniaBindings.Elements
@using BlazorBindings.AvaloniaBindings.Elements.MyApp
@using AC = Avalonia.Controls
```

`Root.razor`:

```razor
<StackPanel>
    <RatingControl @bind-Value="rating" Maximum="10" OnRated="@(() => rated++)" Badge.Text="@("rating-badge")" />
    <Card Content="@("body")">
        <Header>
            <TextBlock>Title</TextBlock>
        </Header>
    </Card>
    <TextBlock Attached="@((TextBlock t) => t.Badge_Text("ext"))">x</TextBlock>
    <Button>
        btn
        <Badge_Attachment Text="tag" />
    </Button>
    <TextBlock Text="@($"{rating}/{rated}")" />
</StackPanel>

@code {
    public int? rating = 3;   // nullable: the generated ValueChanged is EventCallback<int?>
    public int rated;
}
```

## Headless check

`MyApp` is a console app (see the project file above) that renders `Root.razor` and asserts the native controls. It's the quickest way to prove a wrapper works without a display. In a test project,
use the same calls inside an `[AvaloniaTest]` (`Avalonia.Headless.NUnit` or `.XUnit`).

`App.cs`:

```csharp
using Avalonia.Themes.Fluent;
using BlazorBindings.AvaloniaBindings;

namespace MyApp;

public sealed class App : BlazorBindingsApplication
{
    public App() => Styles.Add(new FluentTheme());
}
```

`Program.cs`:

```csharp
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using BlazorBindings.AvaloniaBindings;
using Dispatcher = Avalonia.Threading.Dispatcher;   // Microsoft.AspNetCore.Components has a Dispatcher too
using MyApp.Controls;
using Microsoft.Extensions.DependencyInjection;

namespace MyApp;

public static class Program
{
    public static int Main()
    {
        var lifetime = new ClassicDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .UseAvaloniaBlazorBindings(_ => { })
            .SetupWithLifetime(lifetime);

        var failures = 0;
        void Check(bool ok, string what) { Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}"); if (!ok) failures++; }

        using var done = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        Dispatcher.UIThread.Post(async () =>
        {
            try
            {
                var app = (App)Application.Current!;
                var renderer = app.ServiceProvider.GetRequiredService<AvaloniaBlazorBindingsRenderer>();
                await renderer.AddComponent<Root>(app);
                var window = lifetime.MainWindow!;
                window.Show();
                var root = (StackPanel)window.Content!;

                var rating = (RatingControl)root.Children[0];
                Check(rating.Value == 3 && rating.Maximum == 10, "RatingControl parameters");
                Check(Badge.GetText(rating) == "rating-badge", "attached property, attribute syntax");

                rating.Rate(4);
                await Task.Delay(50);
                Check(((TextBlock)root.Children[4]).Text == "4/1", "@bind-Value and OnRated reach the component");

                var card = (Card)root.Children[1];
                Check(card.Content as string == "body", "Card content");
                Check((card.Header as TextBlock)?.Text == "Title", "Card Header as RenderFragment");
                Check(Badge.GetText(root.Children[2]) == "ext", "attached property, extension method");
                Check(Badge.GetText(root.Children[3]) == "tag" && (root.Children[3] as Button)?.Content as string == "btn",
                    "attached property, attachment element");
            }
            catch (Exception ex) { Console.WriteLine($"FAIL {ex}"); failures++; }
            finally { done.Cancel(); }
        });
        Dispatcher.UIThread.MainLoop(done.Token);

        Console.WriteLine(failures == 0 ? "PASS" : "FAILED");
        return failures == 0 ? 0 : 1;
    }
}
```

Output:

```
ok   RatingControl parameters
ok   attached property, attribute syntax
ok   @bind-Value and OnRated reach the component
ok   Card content
ok   Card Header as RenderFragment
ok   attached property, extension method
ok   attached property, attachment element
PASS
```
