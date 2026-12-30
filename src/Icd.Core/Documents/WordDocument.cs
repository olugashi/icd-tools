using System.IO.Compression;
using System.Security;
using System.Text;

namespace Icd.Core.Documents;

/// <summary>Writes a document as a Word file (.docx), which is a ZIP archive of XML files.</summary>
public static class WordDocument
{
    private const string Background = "050B16";
    private const string Stripe = "0D1625";
    private const string Muted = "8D939D";
    private const string Header = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""" + "\n";
    private const string Main = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private const string Relations = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageRelations = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml";
    private const string Symbols = """<w:rFonts w:ascii="Segoe UI Symbol" w:hAnsi="Segoe UI Symbol" w:eastAsia="Segoe UI Symbol" w:cs="Segoe UI Symbol"/><w:color w:val="C9CCD2"/>""";

    /// <summary>The widths of the columns for field, type and description, in twentieths of a point.</summary>
    private static readonly int[] Widths = [4100, 1900, 3638];

    /// <summary>The same document always gives the same bytes.</summary>
    public static byte[] Write(IcdDocument document)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add(archive, "[Content_Types].xml", $"""<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/word/document.xml" ContentType="{ContentType}.document.main+xml"/><Override PartName="/word/styles.xml" ContentType="{ContentType}.styles+xml"/><Override PartName="/word/settings.xml" ContentType="{ContentType}.settings+xml"/></Types>""");
            Add(archive, "_rels/.rels", $"""<Relationships xmlns="{PackageRelations}"><Relationship Id="rId1" Type="{Relations}/officeDocument" Target="word/document.xml"/></Relationships>""");
            Add(archive, "word/_rels/document.xml.rels", $"""<Relationships xmlns="{PackageRelations}"><Relationship Id="rId1" Type="{Relations}/styles" Target="styles.xml"/><Relationship Id="rId2" Type="{Relations}/settings" Target="settings.xml"/></Relationships>""");
            Add(archive, "word/settings.xml", $"""<w:settings xmlns:w="{Main}"><w:displayBackgroundShape/><w:compat><w:compatSetting w:name="compatibilityMode" w:uri="http://schemas.microsoft.com/office/word" w:val="15"/></w:compat></w:settings>""");
            Add(archive, "word/styles.xml", Styles);
            Add(archive, "word/document.xml", Body(document));
        }

        return stream.ToArray();
    }

    private static string Body(IcdDocument document)
    {
        var xml = new StringBuilder($"""<w:document xmlns:w="{Main}"><w:background w:color="{Background}"/><w:body>""");
        xml.Append(Paragraph(Run(document.Heading), "<w:pStyle w:val=\"Title\"/>"));
        xml.Append(Paragraph(Run(document.Source)));
        if (document.AllModules is { } all)
        {
            xml.Append(Paragraph(Run($"All modules: {all}")));
        }

        xml.Append(Paragraph(Run("Contents"), "<w:pStyle w:val=\"Heading1\"/>"));
        // Word limits the length of the name of a bookmark, so the bookmarks have numbers.
        var number = 0;
        foreach (var module in document.Modules)
        {
            foreach (var message in module.Messages)
            {
                xml.Append(Paragraph($"<w:hyperlink w:anchor=\"message_{++number}\">{Run($"{message.Name}  -  {module.Title}")}</w:hyperlink>"));
            }
        }

        number = 0;
        foreach (var message in document.Modules.SelectMany(m => m.Messages))
        {
            Message(xml, message, ++number);
        }

        return xml.Append("""<w:sectPr><w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1134" w:right="1134" w:bottom="1134" w:left="1134" w:header="567" w:footer="567" w:gutter="0"/></w:sectPr></w:body></w:document>""").ToString();
    }

    private static void Message(StringBuilder xml, DocumentMessage message, int number)
    {
        xml.Append(Paragraph(
            $"<w:bookmarkStart w:id=\"{number}\" w:name=\"message_{number}\"/>{Run(message.Name)}<w:bookmarkEnd w:id=\"{number}\"/>",
            "<w:pStyle w:val=\"Heading2\"/>"));
        xml.Append(Paragraph(Run($"Package: {message.Package}{(message.Deprecated ? " (outdated)" : "")}")));
        xml.Append(message.Comment == "" ? "" : Paragraph(Run(message.Comment), Direction(message.Comment)));
        foreach (var fact in message.Facts)
        {
            xml.Append(Paragraph(Run($"{fact.Label}: {fact.Value}"), "<w:spacing w:after=\"0\"/>"));
        }

        xml.Append("<w:tbl><w:tblPr><w:tblStyle w:val=\"TableGrid\"/><w:tblW w:w=\"9638\" w:type=\"dxa\"/><w:tblLayout w:type=\"fixed\"/></w:tblPr><w:tblGrid>");
        xml.AppendJoin("", Widths.Select(w => $"<w:gridCol w:w=\"{w}\"/>")).Append("</w:tblGrid>");
        Row(xml, true, Background, [.. new[] { "Field", "Type", "Description" }.Select(t => Cell(Run(t, $"<w:color w:val=\"{Muted}\"/>")))]);
        var row = 0;
        foreach (var field in message.Fields)
        {
            Field(xml, field, 0, ref row);
        }

        // Word joins two tables that have no paragraph between them.
        xml.Append("</w:tbl>").Append(Paragraph(""));
    }

    private static void Field(StringBuilder xml, DocumentField field, int depth, ref int row)
    {
        // A very deep structure must leave room for its name.
        var indent = $"<w:ind w:left=\"{280 + (Math.Min(depth, 12) * 220)}\" w:hanging=\"280\"/>";
        var type = field.TypeName == "" ? field.Kind : $"{field.Kind} {field.TypeName}";
        var description = new StringBuilder();
        if (field.Marks.Count > 0)
        {
            description.Append(Cell(string.Join(Run(" "), field.Marks.Select(m => Run(m, "<w:b/><w:sz w:val=\"15\"/><w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"363636\"/>")))));
        }

        description.AppendJoin("", field.Lines.Select(l => Cell(Run(l), Direction(l))));
        if (field.EnumValues.Count > 0)
        {
            description.Append(Cell(Run(string.Join('\n', field.EnumValues.Prepend("Enum values:")))));
        }

        Row(
            xml, false, row++ % 2 == 0 ? Background : Stripe,
            Cell(Run(field.Children.Count > 0 ? "\u2296 " : "\u2500 ", Symbols) + Run(field.Name, "<w:b/>"), after: indent),
            Cell(Run(type, $"<w:b/><w:color w:val=\"{Muted}\"/>")),
            description.Length > 0 ? description.ToString() : Cell(""));
        foreach (var child in field.Children)
        {
            Field(xml, child, depth + 1, ref row);
        }
    }

    private static void Row(StringBuilder xml, bool header, string fill, params string[] cells)
    {
        xml.Append("<w:tr><w:trPr><w:cantSplit/>").Append(header ? "<w:tblHeader/>" : "").Append("</w:trPr>");
        for (var i = 0; i < cells.Length; i++)
        {
            xml.Append($"<w:tc><w:tcPr><w:tcW w:w=\"{Widths[i]}\" w:type=\"dxa\"/><w:shd w:val=\"clear\" w:color=\"auto\" w:fill=\"{fill}\"/><w:vAlign w:val=\"center\"/></w:tcPr>{cells[i]}</w:tc>");
        }

        xml.Append("</w:tr>");
    }

    /// <summary>A paragraph in a cell. The order of the properties is fixed: direction, spacing, indent.</summary>
    private static string Cell(string runs, string before = "", string after = "") =>
        Paragraph(runs, $"{before}<w:spacing w:before=\"40\" w:after=\"40\"/>{after}");

    private static string Paragraph(string runs, string properties = "") =>
        $"<w:p>{(properties == "" ? "" : $"<w:pPr>{properties}</w:pPr>")}{runs}</w:p>";

    private static string Run(string text, string properties = "")
    {
        properties += IsRightToLeft(text) ? "<w:rtl/>" : "";
        var lines = Clean(text).Split('\n').Select(l => $"<w:t xml:space=\"preserve\">{SecurityElement.Escape(l)}</w:t>");
        return $"<w:r>{(properties == "" ? "" : $"<w:rPr>{properties}</w:rPr>")}{string.Join("<w:br/>", lines)}</w:r>";
    }

    private static string Direction(string text) => IsRightToLeft(text) ? "<w:bidi/>" : "";

    /// <summary>The first letter decides, as in a browser. Hebrew and Arabic are between these two characters.</summary>
    private static bool IsRightToLeft(string text) => text.FirstOrDefault(char.IsLetter) is >= '\u0590' and <= '\u08FF';

    /// <summary>Removes control characters, which XML does not allow.</summary>
    private static string Clean(string text) => string.Concat(text.ReplaceLineEndings("\n").Where(c => c is '\n' or '\t' || !char.IsControl(c)));

    private static void Add(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path);
        entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(Header);
        writer.Write(content);
    }

    private static readonly string Styles = $"""<w:styles xmlns:w="{Main}"><w:docDefaults><w:rPrDefault><w:rPr><w:rFonts w:ascii="Segoe UI" w:hAnsi="Segoe UI" w:cs="Segoe UI"/><w:color w:val="E4E6EA"/><w:sz w:val="19"/><w:szCs w:val="19"/></w:rPr></w:rPrDefault><w:pPrDefault><w:pPr><w:spacing w:after="80"/></w:pPr></w:pPrDefault></w:docDefaults><w:style w:type="paragraph" w:default="1" w:styleId="Normal"><w:name w:val="Normal"/></w:style><w:style w:type="paragraph" w:styleId="Title"><w:name w:val="Title"/><w:basedOn w:val="Normal"/><w:rPr><w:b/><w:sz w:val="40"/></w:rPr></w:style>{HeadingStyle(1, 360, 120, 32)}{HeadingStyle(2, 280, 80, 26)}<w:style w:type="table" w:styleId="TableGrid"><w:name w:val="Table Grid"/><w:tblPr><w:tblBorders><w:top w:val="single" w:sz="4" w:space="0" w:color="1D2838"/><w:bottom w:val="single" w:sz="4" w:space="0" w:color="1D2838"/><w:insideH w:val="single" w:sz="4" w:space="0" w:color="1D2838"/></w:tblBorders></w:tblPr></w:style></w:styles>""";

    private static string HeadingStyle(int level, int before, int after, int size) => $"""<w:style w:type="paragraph" w:styleId="Heading{level}"><w:name w:val="heading {level}"/><w:basedOn w:val="Normal"/><w:next w:val="Normal"/><w:pPr><w:keepNext/><w:spacing w:before="{before}" w:after="{after}"/><w:outlineLvl w:val="{level - 1}"/></w:pPr><w:rPr><w:b/><w:sz w:val="{size}"/></w:rPr></w:style>""";
}
