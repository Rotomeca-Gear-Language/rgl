using System.Text;
using System.Xml;
using Rgl.IR.Expressions;
using Rgl.IR.Statements;
using Rgl.Text;

namespace Rgl.Interp;

internal sealed partial class Interpreter
{
    private bool _TryEvaluateXml(IrExpression expression, out object? result)
    {
        result = expression switch
        {
            IrReadXml read => _ReadXml(read),
            _ => _Missing,
        };
        return !ReferenceEquals(result, _Missing);
    }

    private GuardFailureException _XmlFailure(string message, string input, SourceSpan span)
    {
        var error = _MakeError(_program.ParseError, message, span);
        if (error.Fields.ContainsKey("code")) error.Fields["code"] = (Int128)400;
        if (error.Fields.ContainsKey("input")) error.Fields["input"] = input;
        return new GuardFailureException(error);
    }

    /// <summary>
    /// <c>xml "fichier"</c> : le document lu en <c>XmlNode</c> (nom de balise tel qu'écrit, attributs rangés par nom, éléments fils, texte écrit directement dans
    /// l'élément). Pas de DTD ; commentaires et instructions de traitement ignorés.
    /// </summary>
    private object? _ReadXml(IrReadXml read)
    {
        var path = (string)_Evaluate(read.Path)!;
        string text;
        try
        {
            text = _strictUtf8.GetString(File.ReadAllBytes(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            throw _IoFailure(_IoMessage(e), path, read.Span);
        }

        try
        {
            var document = new XmlDocument { XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            document.Load(reader);
            return _XmlNode(document.DocumentElement!);
        }
        catch (XmlException e)
        {
            throw _XmlFailure($"XML invalide, ligne {e.LineNumber}, colonne {e.LinePosition} : {e.Message}", path, read.Span);
        }
    }

    private RglMold _XmlNode(XmlElement element)
    {
        var node = new RglMold(_program.XmlNode!);
        var attributes = Composite.NewDictionary();
        foreach (XmlAttribute attribute in element.Attributes) attributes[attribute.Name] = attribute.Value;

        var children = new List<object?>();
        var textual = new StringBuilder();
        foreach (XmlNode child in element.ChildNodes)
        {
            switch (child)
            {
                case XmlElement inner:
                    children.Add(_XmlNode(inner));
                    break;
                case XmlText or XmlCDataSection or XmlSignificantWhitespace:
                    textual.Append(child.Value);
                    break;
            }
        }

        node.Fields["name"] = element.Name;
        node.Fields["attributes"] = attributes;
        node.Fields["children"] = children;
        // Du texte entre les fils qui n'est que des espaces (l'indentation) n'est pas du texte.
        node.Fields["text"] = children.Count > 0 && textual.ToString().Trim().Length == 0 ? "" : textual.ToString();
        return node;
    }

    /// <summary>Écrit un <c>XmlNode</c> : en-tête, indentation de deux espaces, <c>&lt;a/&gt;</c> pour un élément vide ; un nom de balise ou d'attribut invalide est une <c>ParseError</c>.</summary>
    private void _WriteXml(IrWriteXml write)
    {
        var node = (RglMold)_Evaluate(write.Value)!;
        var path = (string)_Evaluate(write.Path)!;
        var output = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        try
        {
            _XmlText(node, output, 0, write.Span, path);
        }
        catch (XmlException e)
        {
            throw _XmlFailure(e.Message, path, write.Span);
        }

        try { File.WriteAllBytes(path, Encoding.UTF8.GetBytes(output.ToString())); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw _IoFailure(_IoMessage(e), path, write.Span); }
    }

    private static string _Escape(string text) => text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

    private void _XmlText(RglMold node, StringBuilder output, int depth, SourceSpan span, string path)
    {
        var name = (string)node.Fields["name"]!;
        if (!_IsXmlName(name)) throw new XmlException($"« {name} » n'est pas un nom de balise XML valide");

        var pad = new string(' ', 2 * depth);
        var attributes = (SortedDictionary<object, object?>)node.Fields["attributes"]!;
        var children = (List<object?>)node.Fields["children"]!;
        var text = (string)node.Fields["text"]!;

        output.Append(pad).Append('<').Append(name);
        foreach (var (key, value) in attributes)
        {
            if (!_IsXmlName((string)key)) throw new XmlException($"« {key} » n'est pas un nom d'attribut XML valide");
            output.Append(' ').Append(key).Append("=\"").Append(_Escape((string)value!).Replace("\"", "&quot;", StringComparison.Ordinal)).Append('"');
        }

        if (children.Count == 0 && text.Length == 0)
        {
            output.Append("/>\n");
            return;
        }
        if (children.Count == 0)
        {
            output.Append('>').Append(_Escape(text)).Append("</").Append(name).Append(">\n");
            return;
        }

        output.Append(">\n");
        if (text.Length > 0) output.Append(pad).Append("  ").Append(_Escape(text)).Append('\n');
        foreach (var child in children) _XmlText((RglMold)child!, output, depth + 1, span, path);
        output.Append(pad).Append("</").Append(name).Append(">\n");
    }

    private static bool _IsXmlName(string name)
    {
        try
        {
            XmlConvert.VerifyName(name);
            return !name.Contains(':', StringComparison.Ordinal) || name.IndexOf(':') == name.LastIndexOf(':');
        }
        catch (XmlException)
        {
            return false;
        }
    }
}
