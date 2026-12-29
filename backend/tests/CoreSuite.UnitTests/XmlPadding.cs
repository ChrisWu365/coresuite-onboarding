namespace CoreSuite.UnitTests;

/// <summary>Adds hostile or bulky content to a part of an Office package.</summary>
internal static class XmlPadding
{
    public static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));

    public static string Nested(int depth) => Repeat("<a>", depth) + Repeat("</a>", depth);

    /// <summary>Puts <paramref name="content"/> in front of the end tag of the root.</summary>
    public static string Inside(string xml, string content) => xml.Insert(xml.LastIndexOf("</", StringComparison.Ordinal), content);

    /// <summary>Adds an attribute to the start tag of the root.</summary>
    public static string OnRoot(string xml, string attribute)
    {
        var start = xml.StartsWith("<?xml", StringComparison.Ordinal) ? xml.IndexOf("?>", StringComparison.Ordinal) + 2 : 0;
        return xml.Insert(xml.IndexOfAny([' ', '>'], start), " " + attribute);
    }
}
