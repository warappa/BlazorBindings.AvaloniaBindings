using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Xml;

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator.XmlDocs;

/// <summary>
/// The XML documentation file of a referenced assembly (e.g. <c>Avalonia.Controls.xml</c> next to
/// <c>Avalonia.Controls.dll</c>), passed to the generator as an additional file. Parsed on first use only, so the
/// documentation of assemblies without wrapped types costs nothing.
/// </summary>
/// <remarks>
/// The compiler creates references without documentation, so <see cref="ISymbol.GetDocumentationCommentXml"/>
/// returns nothing for referenced symbols in a source generator.
/// </remarks>
internal sealed class ReferenceDocFile
{
    private readonly AdditionalText _text;
    private readonly Lazy<Dictionary<string, string>> _members;

    public ReferenceDocFile(AdditionalText text)
    {
        _text = text;
        AssemblyName = Path.GetFileNameWithoutExtension(text.Path);
        _members = new Lazy<Dictionary<string, string>>(Parse, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public string AssemblyName { get; }

    /// <param name="documentationCommentId">E.g. <c>P:Avalonia.Controls.Button.IsDefault</c>.</param>
    /// <returns>The <c>&lt;member&gt;</c> element, or <see langword="null"/> if the member isn't documented.</returns>
    public string? GetMemberXml(string documentationCommentId)
    {
        return _members.Value.TryGetValue(documentationCommentId, out var xml) ? xml : null;
    }

    private Dictionary<string, string> Parse()
    {
        var members = new Dictionary<string, string>(StringComparer.Ordinal);
        var content = _text.GetText()?.ToString();
        if (string.IsNullOrEmpty(content))
            return members;

        try
        {
            using var reader = XmlReader.Create(new StringReader(content), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            reader.MoveToContent();
            while (!reader.EOF)
            {
                if (reader.NodeType == XmlNodeType.Element && reader.Name == "member" && reader.GetAttribute("name") is { } name)
                {
                    members[name] = reader.ReadOuterXml();
                }
                else
                {
                    reader.Read();
                }
            }
        }
        catch (XmlException)
        {
            // A malformed documentation file only costs the doc comments.
        }

        return members;
    }
}
