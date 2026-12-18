using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using Markdig;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MdBlock = Markdig.Syntax.Block;
using DocBlock = System.Windows.Documents.Block;

namespace DeskNotes
{
    internal sealed class MarkdownView
    {
        internal static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
            .UsePipeTables().UseTaskLists().UseEmphasisExtras(Markdig.Extensions.EmphasisExtras.EmphasisExtraOptions.Strikethrough)
            .UseAutoLinks().DisableHtml().Build();

        private readonly Window owner;
        private readonly Brush ink, muted, panel, line, accent;
        private readonly double size;

        internal MarkdownView(Window owner, double size, Brush ink, Brush muted, Brush panel, Brush line, Brush accent)
        {
            this.owner = owner;
            this.size = size;
            this.ink = ink;
            this.muted = muted;
            this.panel = panel;
            this.line = line;
            this.accent = accent;
        }

        internal FlowDocument Render(string source)
        {
            var document = new FlowDocument { FontFamily = UI.Font, FontSize = size, Foreground = ink,
                PagePadding = new Thickness(1), IsHyphenationEnabled = false };
            foreach (var block in Markdown.Parse(source, Pipeline))
                document.Blocks.Add(RenderBlock(block));
            return document;
        }

        private DocBlock RenderBlock(MdBlock block)
        {
            var heading = block as HeadingBlock;
            if (heading != null) {
                var paragraph = Paragraph(heading);
                paragraph.FontSize = size * (heading.Level == 1 ? 1.55 : heading.Level == 2 ? 1.27 : 1.1);
                paragraph.FontWeight = FontWeights.SemiBold;
                paragraph.Margin = new Thickness(0, 8, 0, 7);
                return paragraph;
            }

            var code = block as CodeBlock;
            if (code != null) {
                return new Paragraph(new Run(code.Lines.ToString().TrimEnd('\r', '\n'))) {
                    Background = panel, BorderBrush = line, BorderThickness = new Thickness(1), Padding = new Thickness(9),
                    FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"), FontSize = size * 0.9, Margin = new Thickness(0, 3, 0, 9) };
            }

            if (block is ThematicBreakBlock) return new Paragraph { Margin = new Thickness(0, 4, 0, 9),
                FontSize = 1, BorderBrush = line, BorderThickness = new Thickness(0, 0, 0, 1) };

            var list = block as ListBlock;
            if (list != null) {
                var output = new List { MarkerStyle = list.IsOrdered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
                    Margin = new Thickness(0, 1, 0, 9), Padding = new Thickness(26, 0, 0, 0) };
                int start;
                if (int.TryParse(list.OrderedStart, out start) && start > 0) output.StartIndex = start;
                foreach (var item in list.OfType<ListItemBlock>()) {
                    var entry = new ListItem();
                    foreach (var child in item) {
                        var rendered = RenderBlock(child);
                        if (rendered is Paragraph) rendered.Margin = new Thickness(0, 1, 0, 2);
                        entry.Blocks.Add(rendered);
                    }
                    output.ListItems.Add(entry);
                }
                return output;
            }

            var table = block as Markdig.Extensions.Tables.Table;
            if (table != null) return RenderTable(table);

            var leaf = block as LeafBlock;
            if (leaf != null) return Paragraph(leaf);

            var section = new Section();
            if (block is QuoteBlock) {
                section.BorderBrush = accent;
                section.BorderThickness = new Thickness(2, 0, 0, 0);
                section.Padding = new Thickness(10, 3, 8, 2);
                section.Margin = new Thickness(0, 2, 0, 9);
                section.Background = panel;
                section.Foreground = muted;
            }
            var container = block as ContainerBlock;
            if (container != null)
                foreach (var nested in container) section.Blocks.Add(RenderBlock(nested));
            return section;
        }

        private DocBlock RenderTable(Markdig.Extensions.Tables.Table original)
        {
            var table = new System.Windows.Documents.Table { CellSpacing = 0, Margin = new Thickness(0, 3, 0, 9) };
            for (int i = 0; i < original.ColumnDefinitions.Count; i++) table.Columns.Add(new TableColumn());
            var group = new TableRowGroup();
            table.RowGroups.Add(group);
            foreach (var source in original.OfType<Markdig.Extensions.Tables.TableRow>()) {
                var row = new System.Windows.Documents.TableRow();
                if (source.IsHeader) { row.Background = panel; row.FontWeight = FontWeights.SemiBold; }
                foreach (var entry in source.OfType<Markdig.Extensions.Tables.TableCell>()) {
                    var cell = new System.Windows.Documents.TableCell { Padding = new Thickness(6, 5, 6, 5),
                        BorderBrush = line, BorderThickness = new Thickness(0.5) };
                    foreach (var child in entry) {
                        var content = RenderBlock(child);
                        content.Margin = new Thickness(0);
                        cell.Blocks.Add(content);
                    }
                    int column = row.Cells.Count;
                    if (column < original.ColumnDefinitions.Count) {
                        var alignment = original.ColumnDefinitions[column].Alignment;
                        if (alignment == TableColumnAlign.Center) cell.TextAlignment = TextAlignment.Center;
                        if (alignment == TableColumnAlign.Right) cell.TextAlignment = TextAlignment.Right;
                    }
                    row.Cells.Add(cell);
                }
                group.Rows.Add(row);
            }
            return table;
        }

        private Paragraph Paragraph(LeafBlock block)
        {
            var paragraph = new Paragraph { Margin = new Thickness(0, 0, 0, 9) };
            RenderInlines(block.Inline, paragraph.Inlines);
            return paragraph;
        }

        private void RenderInlines(ContainerInline source, InlineCollection result)
        {
            if (source == null) return;
            foreach (var item in source) {
                var literal = item as LiteralInline;
                var container = item as ContainerInline;
                var code = item as CodeInline;
                var lineBreak = item as LineBreakInline;
                var task = item as TaskList;
                var entity = item as HtmlEntityInline;
                if (literal != null) result.Add(new Run(literal.Content.ToString()));
                else if (entity != null) result.Add(new Run(entity.Transcoded.ToString()));
                else if (code != null) result.Add(new Run(code.Content) { Background = panel, FontFamily = new FontFamily("Consolas, Microsoft YaHei UI") });
                else if (lineBreak != null) result.Add(lineBreak.IsHard ? (System.Windows.Documents.Inline)new LineBreak() : new Run(" "));
                else if (task != null) result.Add(new Run(task.Checked ? "☑ " : "☐ ") { Foreground = accent });
                else if (container != null) {
                    var link = item as LinkInline;
                    Span span = link == null ? new Span() : Link(link.Url, link.IsImage);
                    var emphasis = item as EmphasisInline;
                    if (emphasis != null) {
                        if (emphasis.DelimiterChar == '~') span.TextDecorations = TextDecorations.Strikethrough;
                        else if (emphasis.DelimiterCount == 2) span.FontWeight = FontWeights.Bold;
                        else span.FontStyle = FontStyles.Italic;
                    }
                    RenderInlines(container, span.Inlines);
                    if (link != null && link.IsImage && span.Inlines.Count == 0) span.Inlines.Add(new Run("图片"));
                    result.Add(span);
                }
                else if (item is AutolinkInline) {
                    var auto = (AutolinkInline)item;
                    var span = Link(auto.IsEmail ? "mailto:" + auto.Url : auto.Url, false);
                    span.Inlines.Add(new Run(auto.Url));
                    result.Add(span);
                }
            }
        }

        private Span Link(string address, bool image)
        {
            Uri uri;
            if (!Uri.TryCreate(address, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeMailto))
                return new Span { Foreground = accent };
            var link = new Hyperlink { NavigateUri = uri, Foreground = accent, ToolTip = address };
            link.RequestNavigate += delegate {
                try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
                catch (Exception error) { NotesApp.Error(owner, "无法打开链接。", error); }
            };
            return link;
        }
    }
}
