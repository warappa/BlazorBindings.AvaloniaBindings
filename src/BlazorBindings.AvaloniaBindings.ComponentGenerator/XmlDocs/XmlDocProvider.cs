using Microsoft.CodeAnalysis;
using System.Collections.Generic;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.XmlDocs;

/// <summary>
/// Finds the XML doc comment of a symbol: from source for symbols of the compilation, from the referenced assembly's
/// documentation file (<see cref="ReferenceDocFile"/>) otherwise. Both work the same in the IDE and on the command
/// line, so generated files don't depend on where they were generated.
/// </summary>
internal sealed class XmlDocProvider
{
    public static XmlDocProvider Empty { get; } = new([]);

    private readonly Dictionary<string, ReferenceDocFile> _files;

    public XmlDocProvider(IEnumerable<ReferenceDocFile> files)
    {
        _files = new Dictionary<string, ReferenceDocFile>();
        foreach (var file in files)
        {
            _files[file.AssemblyName] = file;
        }
    }

    /// <returns>The doc comment XML, or <see langword="null"/> if there is none.</returns>
    public string? GetXml(ISymbol symbol)
    {
        if (!symbol.DeclaringSyntaxReferences.IsEmpty)
        {
            var sourceXml = symbol.GetDocumentationCommentXml();
            return string.IsNullOrEmpty(sourceXml) ? null : sourceXml;
        }

        if (symbol.ContainingAssembly is not { } assembly
            || !_files.TryGetValue(assembly.Name, out var file)
            || symbol.GetDocumentationCommentId() is not { } id)
        {
            return null;
        }

        return file.GetMemberXml(id);
    }
}
