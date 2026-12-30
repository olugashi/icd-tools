using System.Net;
using System.Text;

namespace Icd.Core.Documents;

/// <summary>Writes a document as one HTML file that needs no other file and no network.</summary>
public static class HtmlDocument
{
    private static readonly string Style = Resource("document.css");
    private static readonly string Script = Resource("document.js");

    public static string Write(IcdDocument document)
    {
        var html = new StringBuilder();
        html.Append($$"""
            <!DOCTYPE html>
            <html lang="en" dir="ltr">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{Encode(document.Heading)}}</title>
            <style>
            {{Style}}</style>
            <style id="page-bg"></style>
            <script>
            { let t; try { t = localStorage.getItem('icd-theme'); } catch {} document.documentElement.dataset.theme = t === 'light' ? 'light' : 'dark'; }
            </script>
            </head>
            <body>
            <button id="theme" type="button"></button>
            <div class="wrap">
            <nav>
            <h1>{{Encode(document.ProjectTitle)}}</h1>
            <div class="sub">v{{Encode(document.Version)}}</div>
            <input id="q" type="search" placeholder="Search message or field..." aria-label="Search message or field" autocomplete="off">

            """);
        foreach (var module in document.Modules)
        {
            html.Append($"<div class=\"grp\"><h4>{Encode(module.Title)}</h4>\n");
            foreach (var message in module.Messages)
            {
                var names = Names(message.Fields).Prepend(message.Name).Distinct().Select(n => n.ToLowerInvariant());
                html.Append($"<a href=\"#{message.Id}\" data-search=\"{Encode(string.Join(' ', names))}\">{Encode(message.Name)}</a>\n");
            }

            html.Append("</div>\n");
        }

        html.Append($"</nav>\n<main>\n<header class=\"doc-head\"><h1>{Encode(document.Heading)}</h1><p class=\"sub\">{Encode(document.Source)}</p>");
        if (document.AllModules is { } all)
        {
            // A printed link would contain the folder of the computer that printed it.
            html.Append($"<p class=\"sub\">All modules: <a class=\"screen-only\" href=\"{Encode(all)}.html\">{Encode(all)}.html</a><span class=\"print-only\">{Encode(all)}</span></p>");
        }

        html.Append("</header>\n<div class=\"ctl\"><button type=\"button\" onclick=\"setAll(true)\">Expand all</button><button type=\"button\" onclick=\"setAll(false)\">Collapse all</button></div>\n");
        foreach (var message in document.Modules.SelectMany(m => m.Messages))
        {
            Message(html, message);
        }

        return html.Append($"</main>\n</div>\n<script>\n{Script}</script>\n</body>\n</html>\n").Replace("\r\n", "\n").ToString();
    }

    private static void Message(StringBuilder html, DocumentMessage message)
    {
        html.Append($"<article class=\"card\" id=\"{message.Id}\">\n<h3><code>{Encode(message.Name)}</code><span class=\"badge\">message</span>");
        html.Append(message.Deprecated ? "<span class=\"badge\">OUTDATED</span>" : "").Append($"<span class=\"pkg\">{Encode(message.Package)}</span></h3>\n");
        if (message.Comment != "")
        {
            html.Append($"<p class=\"line\" dir=\"auto\">{Encode(message.Comment)}</p>\n");
        }

        if (message.Facts.Count > 0)
        {
            html.Append("<p class=\"meta\">").AppendJoin("", message.Facts.Select(f => $"<span>{f.Label}: {Encode(f.Value)}</span>")).Append("</p>\n");
        }

        html.Append("<div class=\"tree\"><div class=\"thead\"><span>Field</span><span>Type</span><span>Description</span></div><div class=\"rows\">");
        foreach (var field in message.Fields)
        {
            Field(html, field, 0);
        }

        html.Append("</div></div>\n</article>\n");
    }

    private static void Field(StringBuilder html, DocumentField field, int depth)
    {
        html.Append($"<div class=\"item\" style=\"--d:{depth}\">");
        if (field.Children.Count == 0)
        {
            html.Append("<div class=\"row leaf\">");
            Cells(html, field);
            html.Append("</div></div>");
            return;
        }

        html.Append("<details class=\"node\"><summary class=\"row\"><span class=\"tg\"></span>");
        Cells(html, field);
        html.Append("</summary><div class=\"children\">");
        foreach (var child in field.Children)
        {
            Field(html, child, depth + 1);
        }

        html.Append("</div></details></div>");
    }

    private static void Cells(StringBuilder html, DocumentField field)
    {
        html.Append($"<span class=\"name\">{Encode(field.Name)}</span><span class=\"type\">{Encode(field.Kind)}");
        html.Append(field.TypeName == "" ? "" : $"<span class=\"sub-t\">{Encode(field.TypeName)}</span>").Append("</span><span class=\"desc\">");
        html.AppendJoin("", field.Marks.Select(m => $"<span class=\"badge-list\">{m}</span>"));
        html.AppendJoin("", field.Lines.Select(l => $"<span class=\"line\" dir=\"auto\">{Encode(l)}</span>"));
        if (field.EnumValues.Count > 0)
        {
            html.Append("<span class=\"enumv\"><span>Enum values:</span>")
                .AppendJoin("", field.EnumValues.Select(v => $"<span>{Encode(v)}</span>")).Append("</span>");
        }

        html.Append("</span>");
    }

    private static IEnumerable<string> Names(IEnumerable<DocumentField> fields) => fields.SelectMany(f => Names(f.Children).Prepend(f.Name));

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    private static string Resource(string name)
    {
        using var stream = typeof(HtmlDocument).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
