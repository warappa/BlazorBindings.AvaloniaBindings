using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Avalonia.Data;
using Avalonia.Data.Core;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Markup.Xaml.MarkupExtensions.CompiledBindings;

namespace BlazorBindings.AvaloniaBindings.Elements.Internal;

/// <summary>
/// Turns a property path lambda (<c>p =&gt; p.Address.City</c>) into an Avalonia <see cref="CompiledBindingExtension"/>.
/// </summary>
/// <remarks>
/// Avalonia 12's <c>CompiledBinding.Create&lt;TIn, TOut&gt;</c> rejects the boxing conversion that a value-type property gets in an
/// <c>Expression&lt;Func&lt;T, object?&gt;&gt;</c>, so the path is built here from the lambda's properties. No member is
/// looked up by name: the properties come from the compiler-generated expression tree, so this is trimming-safe.
/// </remarks>
internal static class PropertyPathBinding
{
    public static (CompiledBindingExtension Binding, string Path) Create(LambdaExpression expression)
    {
        var properties = GetProperties(expression);

        var builder = new CompiledBindingPathBuilder();
        foreach (var property in properties)
        {
            var info = new ClrPropertyInfo(
                property.Name,
                target => property.GetValue(target),
                property.CanWrite ? (target, value) => property.SetValue(target, value) : null,
                property.PropertyType);
            builder.Property(info, PropertyInfoAccessorFactory.CreateInpcPropertyAccessor);
        }

        var binding = new CompiledBindingExtension(builder.Build());
        if (!properties[^1].CanWrite)
            binding.Mode = BindingMode.OneWay;

        return (binding, string.Join('.', properties.Select(p => p.Name)));
    }

    /// <summary>The properties of the path, outermost first.</summary>
    public static IReadOnlyList<PropertyInfo> GetProperties(LambdaExpression expression)
    {
        var body = expression.Body;
        if (body is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } convert)
            body = convert.Operand;

        var properties = new List<PropertyInfo>();
        while (body is MemberExpression { Member: PropertyInfo property } member)
        {
            properties.Insert(0, property);
            body = member.Expression;
        }

        if (properties.Count == 0 || body != expression.Parameters[0])
        {
            throw new NotSupportedException(
                $"Property only supports a property path of the row, like 'p => p.Name' or 'p => p.Address.City', not '{expression}'. " +
                "Use a DataGridTemplateColumn or the Binding parameter for anything else.");
        }

        return properties;
    }
}
