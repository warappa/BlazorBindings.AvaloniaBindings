// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Microsoft.AspNetCore.Components.Rendering;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace BlazorBindings.AvaloniaBindings.Elements;

public abstract class AvaloniaObject : NativeControlComponentBase, IElementHandler
{
    [Parameter] public Delegate? Attached { get; set; }

    public Dictionary<string, object?> AttachedProperties { get; set; } = new Dictionary<string, object?>();

    [Parameter(CaptureUnmatchedValues = true)]
    public Dictionary<string, object?> AdditionalProperties { get; set; } = new Dictionary<string, object?>();

    private AvaloniaBindableObject? _nativeControl;

    // Content between the tags of a wrapper without a content property of its own (ProgressBar, Slider, TextBox, an
    // app's templated control, ...): it can hold attachments such as <ToolTip_Attachment>, like a <ToolTip.Tip>
    // property element works on any control in XAML. A visual child in there fails when it is added
    // (ElementManager: "doesn't support adding a child").
    private RenderFragment? _attachmentContent;

    public AvaloniaBindableObject NativeControl => _nativeControl ??= CreateNativeElement();

    public override async Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parameterValue in parameters)
        {
            HandleParameter(parameterValue.Name, parameterValue.Value);
        }

        foreach (var parameterValue in AdditionalProperties)
        {
            HandleParameter(parameterValue.Key, parameterValue.Value);
        }

        foreach (var parameterValue in AttachedProperties)
        {
            HandleParameter(parameterValue.Key, parameterValue.Value);
        }

        await base.SetParametersAsync(ParameterView.Empty);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "AsUntyped")]
    public static extern EventCallback AsUntyped<T>(EventCallback<T> component);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "Receiver")]
    public static extern IHandleEvent? GetReceiver<T>(EventCallback<T> component);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "Delegate")]
    public static extern ref MulticastDelegate? GetDelegate<T>(EventCallback<T> component);

    protected virtual void HandleParameter(string name, object? value)
    {
        if (name == "Attached")
        {
            var last = AttachedProperties;
            AttachedProperties = new Dictionary<string, object?>();
            if (value is Delegate attached)
            {
                // The delegate is typed for the concrete component (e.g. Action<Label>), so it is invoked
                // dynamically. DynamicInvoke (unlike 'dynamic') is trim- and NativeAOT-safe.
                try
                {
                    attached.DynamicInvoke(this);
                }
                catch (TargetInvocationException ex) when (ex.InnerException is not null)
                {
                    ExceptionDispatchInfo.Throw(ex.InnerException);
                }
            }

            var toReset = last?.Keys.Except(AttachedProperties.Keys) ?? Array.Empty<string>();
            foreach (var reset in toReset)
            {
                HandleParameter(reset, AvaloniaProperty.UnsetValue);
            }

            return;
        }

        if (HandleAdditionalParameter(name, value))
            return;

        // Wrappers with content handle ChildContent themselves (generated code or HandleAdditionalParameter).
        if (name == "ChildContent")
        {
            _attachmentContent = value as RenderFragment;
            return;
        }

        if (AttachedPropertyRegistry.AttachedPropertyHandlers.TryGetValue(name, out var handler))
        {
            handler(NativeControl, value);
            return;
        }

        throw new NotImplementedException($"{GetType().FullName} doesn't recognize parameter '{name}'");
    }

    protected override void RenderAdditionalElementContent(RenderTreeBuilder builder, ref int sequence)
    {
        RenderAdditionalPartialElementContent(builder, ref sequence);
    }

    [RequiresPreviewFeatures]
    protected virtual void RenderAdditionalPartialElementContent(RenderTreeBuilder builder, ref int sequence) { }

    protected virtual bool HandleAdditionalParameter(string name, object? value) => false;

    protected override RenderFragment? GetChildContent() => _attachmentContent;

    protected abstract AvaloniaBindableObject CreateNativeElement();

    object IElementHandler.TargetElement => NativeControl;
}
