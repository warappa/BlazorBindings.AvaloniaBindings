using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using BlazorBindings.AvaloniaBindings.Elements.Internal;

namespace BlazorBindings.AvaloniaBindings.Elements;

public partial class DataGridBoundColumn<T>
{
    private IReadOnlyList<PropertyInfo>? _propertyPath;

    /// <summary>
    /// The row property the column shows and edits, as a typed property path: <c>Property="p =&gt; p.Name"</c> or
    /// <c>Property="p =&gt; p.Address.City"</c>. Sets the column's <see cref="Binding"/> (a compiled, trimming-safe binding)
    /// and, if <see cref="DataGridColumn{T}.SortMemberPath"/> isn't given, sorts by the same path.
    /// Use <see cref="Binding"/> instead for converters, string formats or other binding features; not both.
    /// </summary>
    [Parameter] public Expression<Func<T, object?>>? Property { get; set; }

    protected override bool HandleAdditionalParameter(string name, object? value)
    {
        if (name == nameof(Property))
        {
            Property = (Expression<Func<T, object?>>?)value;
            return true;
        }

        return base.HandleAdditionalParameter(name, value);
    }

    // After all parameters: Binding and SortMemberPath may come after Property.
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        ApplyProperty();
    }

    private void ApplyProperty()
    {
        if (Property is null)
        {
            if (_propertyPath is not null)
            {
                _propertyPath = null;
                NativeControl.Binding = Binding;
            }
            return;
        }

        if (Binding is not null)
            throw new InvalidOperationException($"{GetType().Name}: set either Property or Binding, not both.");

        // The parent creates a new lambda on every render: only rebind when the path changes, otherwise
        // the DataGrid would rebuild the column's cells on every render.
        var properties = PropertyPathBinding.GetProperties(Property);
        if (_propertyPath is not null && _propertyPath.SequenceEqual(properties))
            return;

        _propertyPath = properties;
        var (binding, path) = PropertyPathBinding.Create(Property);
        NativeControl.Binding = binding;

        if (SortMemberPath is null)
            NativeControl.SortMemberPath = path;
    }
}
