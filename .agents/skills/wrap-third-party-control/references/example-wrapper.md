# Example: hand-written wrapper

Shape taken from the generated `Elements/Button.generated.cs` and `Elements/ContentControl.generated.cs`.
Replace `AC.Button`/`ContentControl` with your control and its Blazor base wrapper.

```csharp
using BlazorBindings.AvaloniaBindings.Elements;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using AC = Avalonia.Controls;

namespace MyApp.Components;

/// <summary>Blazor wrapper for <see cref="AC.Button"/>.</summary>
public partial class Button : ContentControl          // Blazor wrapper of the native base class
{
    static Button()
    {
        RegisterAdditionalHandlers();                    // attached properties (optional)
    }

    // 1:1 Avalonia properties, value types nullable
    [Parameter] public AC.ClickMode? ClickMode { get; set; }

    // Template/content property
    [Parameter] public RenderFragment? Flyout { get; set; }

    // Events
    [Parameter] public EventCallback<global::Avalonia.Interactivity.RoutedEventArgs> OnClick { get; set; }

    public new AC.Button NativeControl => (AC.Button)((AvaloniaObject)this).NativeControl;

    protected override AC.Button CreateNativeElement() => new();

    protected override void HandleParameter(string name, object? value)
    {
        switch (name)
        {
            case nameof(ClickMode):
                if (!Equals(ClickMode, value))
                {
                    ClickMode = (AC.ClickMode?)value;
                    NativeControl.ClickMode = ClickMode
                        ?? (AC.ClickMode)AC.Button.ClickModeProperty.GetDefaultValue(AC.Button.ClickModeProperty.OwnerType);
                }
                break;

            case nameof(Flyout):
                Flyout = (RenderFragment?)value;
                break;

            case nameof(OnClick):
                if (!Equals(OnClick, value))
                {
                    void NativeControlClick(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
                        => InvokeEventCallback(OnClick, e);

                    OnClick = (EventCallback<global::Avalonia.Interactivity.RoutedEventArgs>)value!; // struct: never null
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

        // Hook RenderFragment parameters into the native control
        RenderTreeBuilderHelper.AddContentProperty<AC.Button>(builder, sequence++, Flyout,
            (nativeControl, data) =>
            {
                // nativeControl is null when the content sits below a non-physical element
                if (nativeControl is not null)
                    nativeControl.Flyout = (AC.Primitives.FlyoutBase?)data;
            });
    }

    static partial void RegisterAdditionalHandlers();
    // Implement it in another partial part if you have attached properties, e.g.:
    // static partial void RegisterAdditionalHandlers()
    // {
    //     AttachedPropertyRegistry.RegisterAttachedPropertyHandler("MyPanel.Column",
    //         (element, value) =>
    //         {
    //             if (value?.Equals(Avalonia.AvaloniaProperty.UnsetValue) == true)
    //                 element.ClearValue(MyLib.MyPanel.ColumnProperty);
    //             else
    //                 MyLib.MyPanel.SetColumn((Avalonia.AvaloniaObject)element,
    //                     AttachedPropertyRegistry.ConvertValue<int>(value));
    //         });
    // }
}
```

Usage:

```razor
@using MyApp.Components

<Button ClickMode="AC.ClickMode.Press" OnClick="() => count++">Press me</Button>
```

> Check the exact signatures of `RenderTreeBuilderHelper.*` and `AttachedPropertyRegistry.RegisterAttachedPropertyHandler`
> in `src/BlazorBindings.AvaloniaBindings/` before copying. They are the source of truth.
