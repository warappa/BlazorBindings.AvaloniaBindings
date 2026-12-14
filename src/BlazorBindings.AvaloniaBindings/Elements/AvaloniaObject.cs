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

    // Attached property values as last applied to the native control (by registry name): an equal value on the next
    // render is not applied again, like element parameters (ParameterEquality). Created on first use.
    private Dictionary<string, object?>? _appliedAttachedValues;

    // The previous render's AttachedProperties, kept for reuse: the Attached callback fills a fresh dictionary on
    // every render, and swapping two avoids allocating one each time.
    private Dictionary<string, object?>? _spareAttachedProperties;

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
            var next = _spareAttachedProperties ?? new Dictionary<string, object?>();
            next.Clear();
            AttachedProperties = next;
            if (value is Delegate attached && !InvokeAttached(attached))
            {
                // A delegate no generated InvokeAttached knows (e.g. typed for a hand-written wrapper): invoked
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

            if (last is not null && !ReferenceEquals(last, next))
            {
                foreach (var key in last.Keys)
                {
                    if (!next.ContainsKey(key))
                        HandleParameter(key, AvaloniaProperty.UnsetValue);
                }

                _spareAttachedProperties = last;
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
            ApplyAttachedValue(name, value, handler);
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

    /// <summary>
    /// Calls the <see cref="Attached"/> callback with this component, typed: generated components override this for
    /// their own type (an <c>Action&lt;Label&gt;</c>, and by contravariance an <c>Action&lt;Control&gt;</c>, on a
    /// <c>Label</c>). Returns <see langword="false"/> for a delegate of another shape; the caller then invokes it
    /// dynamically.
    /// </summary>
    protected virtual bool InvokeAttached(Delegate attached)
    {
        if (attached is Action<AvaloniaObject> typed)
        {
            typed(this);
            return true;
        }

        return false;
    }

    private void ApplyAttachedValue(string name, object? value, Action<AvaloniaBindableObject, object?> handler)
    {
        var unset = value == AvaloniaProperty.UnsetValue;
        if (!unset
            && _appliedAttachedValues is not null
            && _appliedAttachedValues.TryGetValue(name, out var applied)
            && ParameterEquality.AreEqual(applied, value))
        {
            return;
        }

        handler(NativeControl, value);
        if (unset)
            _appliedAttachedValues?.Remove(name);
        else
            (_appliedAttachedValues ??= new Dictionary<string, object?>())[name] = value;
    }

    protected override RenderFragment? GetChildContent() => _attachmentContent;

    protected abstract AvaloniaBindableObject CreateNativeElement();

    object IElementHandler.TargetElement => NativeControl;
}
