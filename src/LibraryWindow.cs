using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace DeskNotes
{
    internal sealed class LibraryWindow : Window
    {
        private readonly NotesApp app;
        private readonly StackPanel entries = new StackPanel();
        private readonly Dictionary<Note, Entry> rows = new Dictionary<Note, Entry>();
        private readonly TextBlock count, status, empty;
        private readonly Button newNote, showAll, hideAll, exportMarkdown, exportPdf;
        private Popup menu;
        private bool canClose, exporting;
        internal bool IsExporting { get { return exporting; } }

        internal LibraryWindow(NotesApp app)
        {
            this.app = app;
            Title = "桌面便签 · 便签列表";
            UI.Chrome(this, 7);
            using (var icon = typeof(LibraryWindow).Assembly.GetManifestResourceStream("DeskNotes.Icon")) {
                var decoder = new IconBitmapDecoder(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                Icon = decoder.Frames.OrderByDescending(frame => frame.PixelWidth).First();
            }
            Width = 432;
            Height = 469;
            MinWidth = 357;
            MinHeight = 317;
            var area = SystemParameters.WorkArea;
            Left = Math.Max(area.Left + 12, area.Left + (area.Width - 905) / 2);
            Top = Math.Max(area.Top + 12, area.Top + (area.Height - 477) / 2);
            var root = new Grid();
            UI.Rows(root, 67, 43, -1, 68);
            Content = new Border { Child = root, BorderBrush = UI.Line, BorderThickness = new Thickness(1) };

            var header = new Grid { Background = UI.Shell };
            UI.AutoColumns(header, 1);
            header.ColumnDefinitions.Add(new ColumnDefinition());
            UI.AutoColumns(header, 3);
            var brand = new Border { Background = UI.Lime, CornerRadius = new CornerRadius(11),
                Width = 35, Height = 35, Margin = new Thickness(17, 0, 11, 0), Child = UI.Icon("list", UI.DarkInk, 20) };
            UI.Put(header, brand, 0, 0);
            UI.Put(header, UI.Text("便签列表", 20, UI.Ink, true), 0, 1);
            newNote = UI.Button("＋ 新建", "新建便签 (Ctrl+N)", () => app.Create(this), 72, 31);
            newNote.Background = UI.Lime;
            newNote.Foreground = UI.DarkInk;
            newNote.FontWeight = FontWeights.SemiBold;
            newNote.Margin = new Thickness(4, 0, 7, 0);
            UI.Put(header, newNote, 0, 2);
            Button more = null;
            more = UI.Button(UI.Icon("dots", UI.Muted), "列表选项", () => OpenMenu(more), 29, 27);
            UI.Put(header, more, 0, 3);
            var close = UI.Button(UI.Icon("close", UI.Muted), "关闭便签列表", app.CloseLibrary, 29, 27);
            close.Margin = new Thickness(0, 0, 8, 0);
            UI.Put(header, close, 0, 4);
            UI.Drag(this, header);
            UI.Put(root, header, 0);

            var tools = new Grid { Margin = new Thickness(17, 0, 16, 0) };
            tools.ColumnDefinitions.Add(new ColumnDefinition());
            UI.AutoColumns(tools, 2);
            count = UI.Text("", 12, UI.Muted);
            showAll = UI.Button("全部显示", "显示全部便签", () => app.SetAllVisible(true), 65, 27);
            hideAll = UI.Button("全部隐藏", "隐藏全部便签", () => app.SetAllVisible(false), 65, 27);
            showAll.Foreground = hideAll.Foreground = UI.Muted;
            UI.Put(tools, count, 0, 0);
            UI.Put(tools, showAll, 0, 1);
            UI.Put(tools, hideAll, 0, 2);
            UI.Put(root, new Border { BorderBrush = UI.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = tools }, 1);

            var body = new Grid();
            var list = new ScrollViewer { Content = entries, Margin = new Thickness(16, 0, 9, 12),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            entries.Margin = new Thickness(0, 0, 7, 0);
            body.Children.Add(list);
            empty = UI.Text("还没有便签。点击「新建」开始。", 14, UI.Muted);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.TextWrapping = TextWrapping.Wrap;
            body.Children.Add(empty);
            UI.Put(root, body, 2);

            var bar = new Grid { Margin = new Thickness(16, 6, 16, 6) };
            UI.Rows(bar, 17, -1);
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            status = UI.Text("导出包含隐藏的便签", 11, UI.Muted);
            status.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumnSpan(status, 2);
            UI.Put(bar, status, 0);
            exportMarkdown = UI.Button("导出全部为 MD", "导出全部为 Markdown", () => Export(false), height: 29);
            exportPdf = UI.Button("导出全部为 PDF", "导出全部为 PDF", () => Export(true), height: 29);
            exportMarkdown.Background = exportPdf.Background = UI.Card;
            exportPdf.Margin = new Thickness(7, 0, 0, 0);
            UI.Put(bar, exportMarkdown, 1, 0);
            UI.Put(bar, exportPdf, 1, 1);
            UI.Put(root, new Border { BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = UI.Line, Child = bar }, 3);

            PreviewKeyDown += delegate(object sender, KeyEventArgs args) {
                if (Keyboard.Modifiers != ModifierKeys.Control) return;
                if (args.Key == Key.N) app.Create(this);
                else if (args.Key == Key.O) app.Import(this);
                else return;
                args.Handled = true;
            };
        }

        private void OpenMenu(Button anchor)
        {
            var stack = new StackPanel { Width = 163, Margin = new Thickness(7) };
            AddMenuAction(stack, "打开 TXT / Markdown…", () => app.Import(this));
            AddMenuAction(stack, "设置工作目录…", () => app.ChooseDataDirectory(this));
            AddMenuAction(stack, "打开工作目录", () => app.OpenDataDirectory(this));
            AddMenuAction(stack, "开源许可证…", ShowLicenses);
            AddMenuAction(stack, "退出桌面便签", () => app.Quit(this));
            menu = new Popup { PlacementTarget = anchor, Placement = PlacementMode.Bottom, HorizontalOffset = -138,
                AllowsTransparency = true, StaysOpen = false, Child = new Border { Background = UI.Card, BorderBrush = UI.Line,
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Child = stack } };
            menu.IsOpen = true;
        }

        private void AddMenuAction(Panel panel, string label, Action action)
        {
            var row = UI.Button(label, label, () => { menu.IsOpen = false; action(); });
            row.HorizontalContentAlignment = HorizontalAlignment.Left;
            panel.Children.Add(row);
        }

        private void ShowLicenses()
        {
            var window = new Window { Title = "开源许可证", Owner = this, Width = 615, Height = 475,
                FontFamily = UI.Font, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
            window.Content = new TextBox { Text = NotesApp.ResourceText("DeskNotes.Licenses"), IsReadOnly = true,
                Padding = new Thickness(13), TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            window.ShowDialog();
        }

        internal void Refresh()
        {
            int shown = app.Notes.Count(note => note.Visible);
            count.Text = app.Notes.Count + " 张便签  ·  " + shown + " 张显示中";
            showAll.IsEnabled = shown < app.Notes.Count;
            hideAll.IsEnabled = shown > 0;
            newNote.IsEnabled = app.WorkspaceError == null;
            empty.Text = app.WorkspaceError == null ? "还没有便签。点击「新建」开始。" :
                "暂时无法加载工作目录。\n请检查同步后，重新打开应用或在「…」中选择目录。";
            empty.ToolTip = app.WorkspaceError;
            empty.Visibility = app.Notes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            exportPdf.IsEnabled = exportMarkdown.IsEnabled = !exporting && app.Notes.Count > 0;
            foreach (var removed in rows.Keys.Where(note => !app.Notes.Contains(note)).ToArray()) {
                entries.Children.Remove(rows[removed].Card);
                rows.Remove(removed);
            }
            foreach (var note in app.Notes) {
                Entry row;
                if (!rows.TryGetValue(note, out row)) {
                    row = new Entry(app, note);
                    rows.Add(note, row);
                    entries.Children.Insert(0, row.Card);
                }
                row.Refresh();
            }
        }

        private async void Export(bool pdf)
        {
            string extension = pdf ? "pdf" : "md";
            var dialog = new Microsoft.Win32.SaveFileDialog { Title = "导出全部便签", DefaultExt = extension,
                FileName = "全部便签-" + DateTime.Now.ToString("yyyy-MM-dd"),
                Filter = pdf ? "PDF 文件|*.pdf" : "Markdown 文件|*.md", AddExtension = true, OverwritePrompt = true };
            if (dialog.ShowDialog(this) != true) return;
            exporting = true;
            Refresh();
            status.Text = "正在导出 " + extension.ToUpperInvariant() + "…";
            try {
                var notes = app.Notes.Select(note => new ExportNote(note)).ToArray();
                await Task.Run(() => Exporter.Write(dialog.FileName, notes, pdf));
                status.Text = "已导出 · " + System.IO.Path.GetFileName(dialog.FileName);
                status.ToolTip = dialog.FileName;
            }
            catch (Exception error) {
                status.Text = "导出失败";
                if (IsVisible) NotesApp.Error(this, "无法导出便签。", error);
                else MessageBox.Show(error.Message, "导出便签失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally { exporting = false; Refresh(); }
        }

        protected override void OnClosing(CancelEventArgs args)
        {
            if (!canClose) {
                args.Cancel = true;
                Dispatcher.BeginInvoke(new Action(app.CloseLibrary));
            }
            base.OnClosing(args);
        }

        internal void CloseLibrary()
        {
            canClose = true;
            if (menu != null) menu.IsOpen = false;
            Close();
        }

        private sealed class Entry
        {
            private readonly Note note;
            private readonly Button toggle;
            private readonly Border mark;
            private readonly TextBlock title, detail;
            internal Border Card { get; private set; }

            internal Entry(NotesApp app, Note note)
            {
                this.note = note;
                var grid = new Grid { Margin = new Thickness(10, 1, 8, 1) };
                UI.AutoColumns(grid, 2);
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                UI.AutoColumns(grid, 1);
                mark = new Border { Width = 4, Height = 29, CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Center };
                toggle = UI.Button(null, "", () => { if (note.Visible) app.HideNote(note); else app.ShowNote(note, false); }, 24, 24);
                toggle.Margin = new Thickness(10, 0, 8, 0);
                toggle.Padding = new Thickness(0);
                toggle.BorderThickness = new Thickness(1);
                title = UI.Text("", 13, UI.Ink, true);
                detail = UI.Text("", 11, UI.Muted);
                title.TextTrimming = detail.TextTrimming = TextTrimming.CharacterEllipsis;
                var label = new StackPanel();
                label.Children.Add(title);
                label.Children.Add(detail);
                var open = UI.Button(label, "", () => app.ShowNote(note, true), height: 47);
                open.Padding = new Thickness(3, 0, 6, 0);
                open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                open.GotKeyboardFocus += delegate { UI.Name(open, "打开「" + note.Title + "」"); };
                var remove = UI.Button(UI.Icon("close", UI.Muted, 13), "删除便签…", () => app.Delete(app.MainWindow, note), 25, 24);
                UI.Put(grid, mark, 0, 0);
                UI.Put(grid, toggle, 0, 1);
                UI.Put(grid, open, 0, 2);
                UI.Put(grid, remove, 0, 3);
                Card = new Border { Child = grid, Background = UI.Card, CornerRadius = new CornerRadius(10),
                    BorderBrush = UI.Line, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 7) };
            }

            internal void Refresh()
            {
                title.Text = note.Title;
                detail.Text = (note.Markdown ? "Markdown" : "TXT") + (note.Pinned ? "  ·  已置顶" : "");
                mark.Background = UI.Brush(note.Color);
                toggle.Background = note.Visible ? UI.Lime : UI.Shell;
                toggle.BorderBrush = note.Visible ? UI.Lime : UI.Muted;
                toggle.Content = note.Visible ? UI.Icon("check", UI.DarkInk, 15) : null;
                UI.Name(toggle, note.Visible ? "隐藏「" + note.Title + "」" : "显示「" + note.Title + "」");
            }
        }
    }
}
