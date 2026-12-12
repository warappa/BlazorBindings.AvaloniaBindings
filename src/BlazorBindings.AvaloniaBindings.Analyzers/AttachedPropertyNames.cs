using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace BlazorBindings.AvaloniaBindings.Analyzers;

/// <summary>
/// The attached properties (<c>Owner.Property</c>) that components accept as attributes.
/// </summary>
/// <remarks>
/// At runtime, they are the names registered with <c>AttachedPropertyRegistry.RegisterAttachedPropertyHandler</c>. The
/// analyzer can't run that code, so it collects the same names from what it can see:
/// <list type="bullet">
/// <item>the attachment components the generator creates for every registration (<c>Grid_Attachment</c> with the
/// parameter <c>Column</c> for <c>Grid.Column</c>), from this compilation and its references,</item>
/// <item>hand-written registrations with a literal name in this compilation's source.</item>
/// </list>
/// Hand-written registrations inside referenced assemblies aren't visible (method bodies aren't).
/// </remarks>
internal static class AttachedPropertyNames
{
    private const string AttachmentSuffix = "_Attachment";

    public static HashSet<string> Collect(Compilation compilation, string elementsNamespace, INamedTypeSymbol parameterAttribute)
    {
        var names = new HashSet<string>();

        if (FindNamespace(compilation.GlobalNamespace, elementsNamespace) is { } elements)
            AddAttachmentComponents(elements, parameterAttribute, names);

        foreach (var tree in compilation.SyntaxTrees)
            AddRegistrations(tree, names);

        return names;
    }

    private static INamespaceSymbol? FindNamespace(INamespaceSymbol global, string fullName)
    {
        INamespaceSymbol? current = global;
        foreach (var part in fullName.Split('.'))
        {
            INamespaceSymbol? next = null;
            foreach (var child in current.GetNamespaceMembers())
            {
                if (child.Name == part)
                {
                    next = child;
                    break;
                }
            }

            if (next is null)
                return null;
            current = next;
        }
        return current;
    }

    // Recursive: apps' own wrappers are generated into namespaces below Elements.
    private static void AddAttachmentComponents(INamespaceSymbol ns, INamedTypeSymbol parameterAttribute, HashSet<string> names)
    {
        foreach (var type in ns.GetTypeMembers())
        {
            if (!type.Name.EndsWith(AttachmentSuffix, System.StringComparison.Ordinal))
                continue;

            var owner = type.Name.Substring(0, type.Name.Length - AttachmentSuffix.Length);
            foreach (var member in type.GetMembers())
            {
                if (member is IPropertySymbol property && property.HasAttribute(parameterAttribute))
                    names.Add(owner + "." + property.Name);
            }
        }

        foreach (var child in ns.GetNamespaceMembers())
            AddAttachmentComponents(child, parameterAttribute, names);
    }

    private static void AddRegistrations(SyntaxTree tree, HashSet<string> names)
    {
        // Cheap pre-check: most files don't register anything.
        if (tree.GetText().ToString().IndexOf("RegisterAttachedPropertyHandler", System.StringComparison.Ordinal) < 0)
            return;

        foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var name = call.Expression switch
            {
                MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.ValueText,
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                _ => null,
            };

            if (name == "RegisterAttachedPropertyHandler"
                && call.ArgumentList.Arguments.Count > 0
                && call.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax literal
                && literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                names.Add(literal.Token.ValueText);
            }
        }
    }
}
