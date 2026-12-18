using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;

namespace DeskNotes
{
    internal sealed class ExportNote
    {
        internal readonly string Title, Text, Color;
        internal readonly bool Markdown;

        internal ExportNote(Note note)
        {
            Title = note.Title;
            Text = note.Text;
            Markdown = note.Markdown;
            Color = string.Format("#{0:X2}{1:X2}{2:X2}", note.Color.R, note.Color.G, note.Color.B);
        }
    }

    internal static class Exporter
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        internal static void Write(string destination, ExportNote[] notes, bool pdf)
        {
            string staging = Path.Combine(Path.GetDirectoryName(destination), ".desknotes-" + Guid.NewGuid().ToString("N") + ".tmp");
            try {
                if (pdf) WritePdf(staging, Html(notes));
                else File.WriteAllText(staging, MarkdownBundle(notes), Utf8);
                if (File.Exists(destination)) File.Replace(staging, destination, null);
                else File.Move(staging, destination);
            }
            finally { if (File.Exists(staging)) File.Delete(staging); }
        }

        private static string MarkdownBundle(IEnumerable<ExportNote> notes)
        {
            var output = new StringBuilder("# 全部便签\n");
            foreach (var note in notes) {
                output.Append("\n---\n\n## ").Append(Regex.Replace(note.Title, @"[\x21-\x2F\x3A-\x40\x5B-\x60\x7B-\x7E]", @"\$0")).Append("\n\n");
                string text = note.Text.Replace("\r\n", "\n").Replace('\r', '\n');
                if (note.Markdown) {
                    output.Append(text).Append('\n');
                    var last = Markdown.Parse(text, MarkdownView.Pipeline).Descendants<Markdig.Syntax.FencedCodeBlock>().LastOrDefault();
                    if (last != null && last.ClosingFencedCharCount == 0 && last.Span.End >= text.TrimEnd('\n').Length - 1)
                        output.Append(new string(last.FencedChar, last.OpeningFencedCharCount)).Append('\n');
                } else {
                    int longestRun = Regex.Matches(text, "`+").Cast<Match>().Select(match => match.Length).DefaultIfEmpty(0).Max();
                    var fence = new string('`', Math.Max(3, longestRun + 1));
                    output.Append(fence).Append("text\n").Append(text);
                    if (!text.EndsWith("\n", StringComparison.Ordinal)) output.Append('\n');
                    output.Append(fence).Append('\n');
                }
            }
            return output.ToString();
        }

        private static string Html(ExportNote[] notes)
        {
            var output = new StringBuilder(@"<!doctype html><html lang='zh-CN'><head><meta charset='utf-8'>
<meta http-equiv='Content-Security-Policy' content=""default-src 'none'; style-src 'unsafe-inline'"">
<title>全部便签</title><style>
@page{size:A4;margin:18mm 18mm 19mm}
*{box-sizing:border-box}
body{margin:0;color:#222924;font:11pt/1.68 'Microsoft YaHei','Segoe UI',sans-serif;overflow-wrap:anywhere;print-color-adjust:exact;-webkit-print-color-adjust:exact}
header{border-bottom:1.4pt solid #263e2f;padding-bottom:11mm;margin-bottom:7mm;break-inside:avoid}
header h1{margin:0 0 2mm;color:#203e2b;font-size:26pt;line-height:1.25;letter-spacing:.035em}
.meta{color:#526457;font-size:9pt}
article{margin:0 0 7mm;padding-bottom:5mm;border-bottom:.55pt solid #d1dbd3}
.notehead{margin:0 0 3mm;border-left:3.5pt solid var(--accent);padding:0 0 0 3.3mm;break-after:avoid}
.notehead h2{font-size:15pt;line-height:1.4;margin:0;color:#233e2c}
.notehead small{display:block;margin-top:1mm;color:#526457;font-weight:600;font-size:8pt;letter-spacing:.06em}
.markdown h1,.markdown h2,.markdown h3,.markdown h4,.markdown h5,.markdown h6{font-size:12.5pt;line-height:1.43;margin:3mm 0 1.8mm;break-after:avoid}
p,ul,ol,blockquote,pre,table{margin:0 0 2.3mm}
blockquote{border-left:2pt solid #aec3b1;padding-left:3mm;color:#4c6153}
pre,code{background:#f0f4f1;font:9.5pt/1.6 Consolas,'Microsoft YaHei',monospace}
pre{border:.5pt solid #d8e2da;border-radius:3pt;padding:2.1mm 2.7mm;white-space:pre-wrap;overflow-wrap:anywhere}
.plain{white-space:pre-wrap}
table{border-collapse:collapse;width:100%;table-layout:fixed}
td,th{border:.5pt solid #d1dcd4;padding:1mm 2mm}th{background:#eaf0eb}
tr{break-inside:avoid}thead{display:table-header-group}
a{color:#18593a}
hr{border:0;border-top:1px solid #d4ddd6}
</style></head><body><header><h1>全部便签</h1><div class='meta'>");
            output.Append(notes.Length).Append(" 张便签　·　").Append(DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("</div></header>");
            foreach (var note in notes) {
                output.Append("<article style='--accent:").Append(note.Color).Append("'><div class='notehead'><h2>")
                    .Append(WebUtility.HtmlEncode(note.Title)).Append("</h2><small>")
                    .Append(note.Markdown ? "MARKDOWN" : "TXT").Append("</small></div>");
                if (note.Markdown) {
                    string html = Markdown.ToHtml(note.Text, MarkdownView.Pipeline);
                    html = Regex.Replace(html, "<img [^>]*?alt=\"([^\"]*)\"[^>]*>", "<span>[图片 $1]</span>", RegexOptions.IgnoreCase);
                    output.Append("<div class='markdown'>").Append(html).Append("</div>");
                } else output.Append("<div class='plain'>").Append(WebUtility.HtmlEncode(note.Text)).Append("</div>");
                output.Append("</article>");
            }
            return output.Append("</body></html>").ToString();
        }

        private static void WritePdf(string staging, string html)
        {
            var roots = new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) };
            var browsers = roots.Where(root => !string.IsNullOrEmpty(root)).SelectMany(root => new[] {
                    Path.Combine(root, @"Microsoft\Edge\Application\msedge.exe"),
                    Path.Combine(root, @"Google\Chrome\Application\chrome.exe") })
                .Distinct(StringComparer.OrdinalIgnoreCase).Where(File.Exists).ToArray();
            if (browsers.Length == 0) throw new InvalidOperationException("导出 PDF 需要 Microsoft Edge 或 Google Chrome。");
            string workspace = Path.Combine(Path.GetTempPath(), "DeskNotes-PDF-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workspace);
            try {
                string input = Path.Combine(workspace, "notes.html");
                string output = Path.Combine(workspace, "notes.pdf");
                File.WriteAllText(input, html, Utf8);
                for (int i = 0; i < browsers.Length; i++) {
                    var profile = Path.Combine(workspace, "profile" + i);
                    var start = new ProcessStartInfo(browsers[i]) { UseShellExecute = false, CreateNoWindow = true,
                        Arguments = "--headless=new --disable-gpu --no-first-run --no-default-browser-check --disable-background-networking " +
                            "--disable-extensions --no-pdf-header-footer --user-data-dir=\"" + profile + "\" --print-to-pdf=\"" + output +
                            "\" \"" + new Uri(input).AbsoluteUri + "\"" };
                    try {
                        using (var browser = Process.Start(start)) {
                            if (!browser.WaitForExit(30000)) browser.Kill();
                        }
                    }
                    catch (System.ComponentModel.Win32Exception) { continue; }
                    if (File.Exists(output) && new FileInfo(output).Length > 100) {
                        File.Copy(output, staging);
                        return;
                    }
                }
                throw new IOException("浏览器未能生成 PDF 文件。");
            }
            finally {
                try { Directory.Delete(workspace, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
