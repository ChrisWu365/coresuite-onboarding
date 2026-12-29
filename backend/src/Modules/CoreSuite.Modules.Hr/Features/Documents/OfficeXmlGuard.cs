using System.Xml;

namespace CoreSuite.Modules.Hr.Features.Documents;

/// <summary>
/// What one XML part of an uploaded package may hold. <c>MaxRun</c> bounds a tag with all its attributes and a text.
/// <c>MaxElements</c> and <c>MaxBytes</c> also bound all parts of one <see cref="XmlBudget"/> together.
/// </summary>
internal sealed record XmlLimits(int MaxDepth, int MaxRun, int MaxElements, long MaxBytes)
{
    /// <summary>A spreadsheet is streamed, so its number of elements needs no bound of its own.</summary>
    public static readonly XmlLimits Spreadsheet = new(64, 256 * 1024, int.MaxValue, long.MaxValue);

    /// <summary>
    /// Word nests deeper (a table in a cell is three levels, a text box about ten) and writes long attributes for shapes.
    /// The library builds a tree of a part, so the number of elements and of bytes is bounded too, over all parsed parts
    /// together. Measured with the worst accepted files found: one request peaks at up to 271 MB of heap, two at once at up to
    /// 464 MB, which is why <see cref="OfficeParsing"/> lets two files be parsed at a time and no more. A dense contract of
    /// 100 pages with tables has about 95,000 elements and 2.5 MB.
    /// </summary>
    public static readonly XmlLimits Word = new(256, 1024 * 1024, 300_000, 10L * 1024 * 1024);
}

/// <summary>What one checked part holds.</summary>
internal readonly record struct XmlSize(int Elements, long Bytes);

/// <summary>
/// Checks the parts of one document whose trees are in memory together, so their elements and unpacked bytes are counted
/// as one.
/// </summary>
internal sealed class XmlBudget(XmlLimits limits)
{
    private int _elements;
    private long _bytes;

    public void Check(Func<Stream> open)
    {
        var size = OfficeXmlGuard.Check(open, limits);
        _elements += size.Elements;
        _bytes += size.Bytes;
        if (_elements > limits.MaxElements || _bytes > limits.MaxBytes)
        {
            throw OfficeXmlGuard.Refused();
        }
    }
}

/// <summary>
/// Checks an XML part of an untrusted package before anything parses it. Parsers build a whole tag, and often a whole text,
/// in memory, and some take quadratic time on deep nesting, so a part of a few kilobytes could cost the API minutes or all
/// its memory. A refusal is an <see cref="XmlException"/>, which every caller already answers as a damaged file.
/// </summary>
internal static class OfficeXmlGuard
{
    /// <summary>Real Office parts use a few hundred element and attribute names; a reader keeps every one it sees.</summary>
    private const int MaxNames = 10_000;

    /// <summary>Reads the part twice, as a stream, and returns its number of elements and bytes.</summary>
    public static XmlSize Check(Func<Stream> open, XmlLimits limits)
    {
        long length;
        using (var bytes = open())
        {
            length = CheckBytes(bytes, limits);
        }

        using var content = open();
        return new XmlSize(CheckStructure(content, limits), length);
    }

    // A '<' cannot occur in a tag or an attribute value, so the distance between two bounds both, before any XML reader sees
    // them. A zero byte means UTF-16 or UTF-32, which would get past that rule.
    private static long CheckBytes(Stream content, XmlLimits limits)
    {
        var maxRun = limits.MaxRun;
        long total = 0;
        var buffer = new byte[81920];
        var run = 0;
        var markup = new Markup();
        int read;
        while ((read = content.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > limits.MaxBytes)
            {
                throw Refused();
            }

            foreach (var value in buffer.AsSpan(0, read))
            {
                run = value == (byte)'<' ? 0 : run + 1;
                if (value == 0 || run > maxRun || markup.Next(value) > maxRun)
                {
                    throw Refused();
                }
            }
        }

        return total;
    }

    /// <summary>
    /// Follows comments and processing instructions, which may hold '&lt;' and which a reader builds whole. CDATA sections are
    /// followed only so that their content is not taken for markup; the reader streams them.
    /// </summary>
    private struct Markup
    {
        private uint _window;
        private uint _end;
        private uint _mask;
        private int _length;

        /// <summary>The length so far of the comment or instruction the byte belongs to, else 0.</summary>
        public int Next(byte value)
        {
            _window = (_window << 8) | value;
            if (_end == 0)
            {
                Open();
                return 0;
            }

            _length++;
            // Not before the terminator fits behind the opening: "<!-->" does not close a comment.
            if ((_window & _mask) == _end && _length >= (_mask == 0xFFFF ? 2 : 3))
            {
                _end = 0;
                return 0;
            }

            return _end == CDataEnd ? 0 : _length;
        }

        private const uint CommentStart = 0x3C212D2D; // <!--
        private const uint CommentEnd = 0x2D2D3E; // -->
        private const uint InstructionStart = 0x3C3F; // <?
        private const uint InstructionEnd = 0x3F3E; // ?>
        private const uint CDataStart = 0x3C215B; // <![ (a DTD, the other "<!", is refused)
        private const uint CDataEnd = 0x5D5D3E; // ]]>

        private void Open()
        {
            if (_window == CommentStart)
            {
                (_end, _mask) = (CommentEnd, 0xFFFFFFu);
            }
            else if ((_window & 0xFFFF) == InstructionStart)
            {
                (_end, _mask) = (InstructionEnd, 0xFFFFu);
            }
            else if ((_window & 0xFFFFFF) == CDataStart)
            {
                (_end, _mask) = (CDataEnd, 0xFFFFFFu);
            }

            _length = 0;
        }
    }

    private static int CheckStructure(Stream content, XmlLimits limits)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            CheckCharacters = false,
            NameTable = new BoundedNameTable(),
        };
        using var reader = XmlReader.Create(content, settings);
        var chunk = new char[8192];
        // Text is counted across comments, CDATA sections and instructions, which may hold '<', until the next element.
        var (elements, text) = (0, 0);
        while (reader.Read())
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    if (reader.Depth >= limits.MaxDepth || ++elements > limits.MaxElements)
                    {
                        throw Refused();
                    }

                    text = 0;
                    break;
                case XmlNodeType.EndElement:
                    text = 0;
                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Comment or XmlNodeType.ProcessingInstruction
                    or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace:
                    text = Count(reader, chunk, text, limits.MaxRun);
                    break;
            }
        }

        return elements;
    }

    private static int Count(XmlReader reader, char[] chunk, int length, int max)
    {
        int read;
        while ((read = reader.ReadValueChunk(chunk, 0, chunk.Length)) > 0)
        {
            length += read;
            if (length > max)
            {
                throw Refused();
            }
        }

        return length;
    }

    public static XmlException Refused() => new("The XML part is beyond what an Office file holds.");

    private sealed class BoundedNameTable : NameTable
    {
        private int _count;

        public override string Add(string key) => Get(key) ?? Counted(base.Add(key));

        public override string Add(char[] key, int start, int len) => Get(key, start, len) ?? Counted(base.Add(key, start, len));

        private string Counted(string added) => ++_count > MaxNames ? throw Refused() : added;
    }
}
