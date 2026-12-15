using System.Text;

namespace MonBureau.Services;

/// <summary>Lecteur minimal du format texte VDF/ACF de Steam.</summary>
public sealed class VdfNode
{
    public Dictionary<string, VdfNode> Children { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);

    public VdfNode? Child(string key) => Children.TryGetValue(key, out var c) ? c : null;
    public string? Value(string key) => Values.TryGetValue(key, out var v) ? v : null;

    /// <summary>Suit un chemin « a/b/c » de nœuds enfants.</summary>
    public VdfNode? Path(string path)
    {
        VdfNode? n = this;
        foreach (var part in path.Split('/'))
        {
            n = n?.Child(part);
            if (n == null) return null;
        }
        return n;
    }

    public static VdfNode? ParseFile(string path)
    {
        try { return Parse(File.ReadAllText(path)); }
        catch { return null; }
    }

    public static VdfNode Parse(string text)
    {
        int i = 0;
        var root = new VdfNode();
        ParseInto(root, text, ref i);
        return root;
    }

    private static void ParseInto(VdfNode node, string s, ref int i)
    {
        while (true)
        {
            var key = NextToken(s, ref i);
            if (key == null || key == "}") return;
            var val = NextToken(s, ref i);
            if (val == null) return;
            if (val == "{")
            {
                var child = new VdfNode();
                ParseInto(child, s, ref i);
                node.Children[key] = child;
            }
            else
            {
                node.Values[key] = val;
            }
        }
    }

    private static string? NextToken(string s, ref int i)
    {
        while (i < s.Length)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
            {
                while (i < s.Length && s[i] != '\n') i++;
                continue;
            }
            if (c == '{' || c == '}') { i++; return c.ToString(); }
            if (c == '"')
            {
                i++;
                var sb = new StringBuilder();
                while (i < s.Length && s[i] != '"')
                {
                    if (s[i] == '\\' && i + 1 < s.Length)
                    {
                        char n = s[i + 1];
                        sb.Append(n switch { 'n' => '\n', 't' => '\t', _ => n });
                        i += 2;
                        continue;
                    }
                    sb.Append(s[i++]);
                }
                i++;
                return sb.ToString();
            }
            // jeton sans guillemets
            int start = i;
            while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '{' && s[i] != '}' && s[i] != '"') i++;
            return s[start..i];
        }
        return null;
    }
}
