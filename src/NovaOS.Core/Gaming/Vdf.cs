using System.Text;

namespace NovaOS.Core.Gaming;

// Knoten einer Steam-Datei: Text oder Unterknoten
public sealed class VdfNode
{
    public string? Text { get; init; }
    public Dictionary<string, VdfNode> Children { get; } = new(StringComparer.OrdinalIgnoreCase);

    public VdfNode? this[params ReadOnlySpan<string> path]
    {
        get
        {
            var node = this;
            foreach (var name in path)
                if (!node.Children.TryGetValue(name, out node!))
                    return null;
            return node;
        }
    }
}

// Textformat von Steam (.vdf, .acf)
public static class Vdf
{
    private const int MaxDepth = 64;

    // Beschädigte Dateien liefern, was lesbar ist
    public static VdfNode Parse(string text)
    {
        var root = new VdfNode();
        var stack = new Stack<VdfNode>([root]);
        string? name = null;
        for (var index = 0; index < text.Length; index++)
        {
            var sign = text[index];
            if (sign == '/' && index + 1 < text.Length && text[index + 1] == '/')
            {
                while (index < text.Length && text[index] != '\n')
                    index++;
            }
            else if (sign == '{')
            {
                if (name is null || stack.Count > MaxDepth)
                    return root;
                var child = new VdfNode();
                stack.Peek().Children[name] = child;
                stack.Push(child);
                name = null;
            }
            else if (sign == '}')
            {
                if (stack.Count == 1)
                    return root;
                stack.Pop();
                name = null;
            }
            else if (sign == '"')
            {
                var value = Quoted(text, ref index);
                if (name is null)
                    name = value;
                else
                {
                    stack.Peek().Children[name] = new VdfNode { Text = value };
                    name = null;
                }
            }
        }
        return root;
    }

    private static string Quoted(string text, ref int index)
    {
        var result = new StringBuilder();
        for (index++; index < text.Length && text[index] != '"'; index++)
        {
            if (text[index] == '\\' && index + 1 < text.Length)
                result.Append(text[++index] switch { 'n' => '\n', 't' => '\t', var other => other });
            else
                result.Append(text[index]);
        }
        return result.ToString();
    }
}
