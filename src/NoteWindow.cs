using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace DeskNotes
{
    internal sealed class NoteWindow : Window
    {
        private readonly NotesApp app;
        private readonly Note note;
        private readonly Grid layout = new Grid();
        private readonly Grid header = new Grid();
        private readonly Border frame = new Border();
        private readonly Border footer = new Border();
        private readonly TextBox editor;
        private readonly RichTextBox reader;
        private readonly TextBlock hint, caption;
        private readonly Button add, library, pin, more, close, txt, md, edit, preview, font;
        private readonly Border modes, views;
        private readonly Border grip;
        private Popup menu, fontMenu;
        private Slider fontScale;
        private TextBlock fontValue;
        private const double DefaultFont = 16, MinFont = 10, MaxFont = 48;
        private Brush ink, muted, panel, line, accent;
        private bool canClose;

        internal NoteWindow(NotesApp app, Note note, int offset, Window listWindow)
        {
            this.app = app;
            this.note = note;
            UI.Chrome(this, 7);
            AllowsTransparency = true;
            Opacity = 1 - note.Transparency / 100.0;
            MinWidth = 303;
            MinHeight = 169;
            var work = SystemParameters.WorkArea;
            Width = Math.Max(MinWidth, Math.Min(note.Width, work.Width));
            Height = Math.Max(MinHeight, Math.Min(note.Height, work.Height));
            var visible = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            if (!double.IsNaN(note.X) && !double.IsNaN(note.Y) &&
                visible.Contains(new Point(note.X + 40, note.Y + 20)) && visible.Contains(new Point(note.X + 80, note.Y + 20))) {
                Left = note.X;
                Top = note.Y;
            } else {
                var shift = (offset % 9) * 23;
                var desired = listWindow.Left + listWindow.Width + 17 + shift;
                Left = desired + Width < work.Right ? desired : Math.Max(work.Left, work.Right - Width - 22 - shift);
                Top = Math.Max(work.Top, Math.Min(listWindow.Top + 42 + shift, work.Bottom - Height));
            }
            Icon = listWindow.Icon;
            Topmost = note.Pinned;

            frame.BorderThickness = new Thickness(1);
            frame.Child = layout;
            Content = frame;
            UI.Rows(layout, 42, -1, 43);
            UI.AutoColumns(header, 1);
            header.ColumnDefinitions.Add(new ColumnDefinition());
            UI.AutoColumns(header, 4);
            var addNote = new Action(() => app.Create(this));
            add = UI.Button(null, "新建便签 (Ctrl+N)", addNote, 31, 27);
            add.Margin = new Thickness(7, 0, 5, 0);
            library = UI.Button(null, "便签列表 (Ctrl+L)", app.ShowLibrary, 29, 27);
            pin = UI.Button(null, "全局置顶 (Ctrl+P)", TogglePin, 29, 27);
            more = UI.Button(null, "便签选项和颜色", OpenMenu, 29, 27);
            close = UI.Button(null, "隐藏便签", () => app.HideNote(note), 29, 27);
            close.Margin = new Thickness(0, 0, 7, 0);
            caption = UI.Text("", 13.5, UI.DarkInk, true);
            caption.TextTrimming = TextTrimming.CharacterEllipsis;
            caption.Margin = new Thickness(3, 0, 8, 0);
            UI.Put(header, add, 0, 0);
            UI.Put(header, caption, 0, 1);
            UI.Put(header, library, 0, 2);
            UI.Put(header, pin, 0, 3);
            UI.Put(header, more, 0, 4);
            UI.Put(header, close, 0, 5);
            UI.Drag(this, header);
            UI.Put(layout, header, 0);

            var body = new Grid();
            editor = new TextBox { Text = note.Text, FontFamily = UI.Font, FontSize = note.Font,
                AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Padding = new Thickness(16, 13, 9, 12), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            UI.Name(editor, "便签正文");
            editor.ToolTip = null;
            reader = new RichTextBox { IsReadOnly = true, IsDocumentEnabled = true, Background = Brushes.Transparent,
                BorderThickness = new Thickness(0), Padding = new Thickness(11, 10, 7, 7), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            UI.Name(reader, "Markdown 预览");
            reader.ToolTip = null;
            hint = UI.Text("在这里写点什么…", note.Font, UI.Muted);
            hint.Margin = new Thickness(17, 13, 8, 0);
            hint.VerticalAlignment = VerticalAlignment.Top;
            hint.IsHitTestVisible = false;
            body.Children.Add(editor);
            body.Children.Add(reader);
            body.Children.Add(hint);
            UI.Put(layout, body, 1);

            var toolbar = new Grid { Margin = new Thickness(9, 0, 2, 0) };
            UI.AutoColumns(toolbar, 2);
            toolbar.ColumnDefinitions.Add(new ColumnDefinition());
            UI.AutoColumns(toolbar, 2);
            txt = UI.Button("TXT", "纯文本 (Ctrl+1)", () => SetMode(false), 39, 25);
            md = UI.Button("MD", "Markdown (Ctrl+2)", () => SetMode(true), 37, 25);
            edit = UI.Button("编辑", "编辑 Markdown (Ctrl+E)", () => SetPreview(false), 42, 25);
            preview = UI.Button("预览", "预览 Markdown (Ctrl+E)", () => SetPreview(true), 42, 25);
            modes = Pill(txt, md, 0);
            views = Pill(edit, preview, 8);
            font = UI.Button("", "调整字号 (Ctrl+鼠标滚轮)", OpenFontMenu, 40, 25);
            font.Padding = new Thickness(2, 0, 2, 0);
            grip = new Border { Width = 23, Height = 26, VerticalAlignment = VerticalAlignment.Bottom,
                Background = Brushes.Transparent, Cursor = Cursors.SizeNWSE, ToolTip = "拖拽调整便签大小" };
            WindowChrome.SetResizeGripDirection(grip, ResizeGripDirection.BottomRight);
            UI.Put(toolbar, modes, 0, 0);
            UI.Put(toolbar, views, 0, 1);
            UI.Put(toolbar, font, 0, 3);
            UI.Put(toolbar, grip, 0, 4);
            footer.Child = toolbar;
            footer.BorderThickness = new Thickness(0, 1, 0, 0);
            UI.Put(layout, footer, 2);

            editor.TextChanged += delegate {
                note.Text = editor.Text;
                RefreshTitle();
                RefreshHint();
                app.Changed();
            };
            LocationChanged += delegate { RecordBounds(); };
            SizeChanged += delegate { RecordBounds(); };
            Loaded += delegate { RecordBounds(); };
            PreviewKeyDown += KeyShortcut;
            PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs args) {
                if ((Keyboard.Modifiers & ModifierKeys.Control) == 0) return;
                UpdateFont(note.Font + (args.Delta > 0 ? 1 : -1));
                args.Handled = true;
            };
            RefreshTitle();
            ApplyColors();
            ApplyMode();
            if (!note.Markdown || !note.Preview) FocusManager.SetFocusedElement(this, editor);
        }

        private static Border Pill(Button first, Button second, int margin)
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(first);
            content.Children.Add(second);
            return new Border { Child = content, CornerRadius = new CornerRadius(8), Padding = new Thickness(2),
                Margin = new Thickness(margin, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        }

        private void RefreshTitle()
        {
            caption.Text = Title = note.Title;
            caption.ToolTip = Title;
        }

        private void RefreshHint()
        {
            hint.Visibility = string.IsNullOrWhiteSpace(note.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void RecordBounds()
        {
            if (!IsLoaded || WindowState != WindowState.Normal ||
                (note.X == Left && note.Y == Top && note.Width == ActualWidth && note.Height == ActualHeight)) return;
            note.X = Left;
            note.Y = Top;
            note.Width = ActualWidth;
            note.Height = ActualHeight;
            app.Changed(false);
        }

        private void KeyShortcut(object sender, KeyEventArgs args)
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            switch (args.Key) {
                case Key.N: app.Create(this); break;
                case Key.L: app.ShowLibrary(); break;
                case Key.P: TogglePin(); break;
                case Key.E: SetPreview(!note.Preview); break;
                case Key.D1: SetMode(false); break;
                case Key.D2: SetMode(true); break;
                case Key.D0: UpdateFont(DefaultFont); break;
                default: return;
            }
            args.Handled = true;
        }

        private void TogglePin()
        {
            note.Pinned = !note.Pinned;
            Topmost = note.Pinned;
            StylePin();
            app.Changed();
        }

        private void StylePin()
        {
            pin.Background = note.Pinned ? UI.Brush("#340E1910") : Brushes.Transparent;
            UI.Name(pin, note.Pinned ? "全局置顶已开启 · 单击关闭 (Ctrl+P)" : "全局置顶已关闭 · 单击开启 (Ctrl+P)");
        }

        private void SetMode(bool markdown)
        {
            if (note.Markdown == markdown) return;
            note.Markdown = markdown;
            if (markdown) note.Preview = !string.IsNullOrWhiteSpace(note.Text);
            ApplyMode();
            RefreshTitle();
            if (!markdown || !note.Preview) editor.Focus();
            app.Changed();
        }

        private void SetPreview(bool value)
        {
            if (!note.Markdown || value == note.Preview) return;
            note.Preview = value;
            ApplyMode();
            if (value) reader.Focus();
            else editor.Focus();
            app.Changed(false);
        }

        private void ApplyMode()
        {
            views.Visibility = note.Markdown ? Visibility.Visible : Visibility.Collapsed;
            bool show = note.Markdown && note.Preview;
            editor.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
            reader.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            Select(txt, !note.Markdown);
            Select(md, note.Markdown);
            Select(edit, !show);
            Select(preview, show);
            font.Content = "A " + (int)note.Font;
            RefreshHint();
            if (show) Render();
        }

        private void Select(Button button, bool selected)
        {
            button.Foreground = selected ? ink : muted;
            button.Background = selected ? UI.Brush(note.Light ? "#FFFFFF" : "#3D4741") : Brushes.Transparent;
            button.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }

        private void UpdateFont(double size)
        {
            size = Math.Max(MinFont, Math.Min(MaxFont, size));
            if (note.Font == size) return;
            note.Font = size;
            editor.FontSize = hint.FontSize = note.Font;
            font.Content = "A " + (int)note.Font;
            if (fontMenu != null && fontMenu.IsOpen) {
                fontValue.Text = ((int)note.Font).ToString();
                fontScale.Value = note.Font;
            }
            if (note.Markdown && note.Preview) Render();
            app.Changed(false);
        }

        private void OpenFontMenu()
        {
            if (fontMenu != null && fontMenu.IsOpen) { fontMenu.IsOpen = false; return; }
            var panel = new Grid { Width = 208, Margin = new Thickness(10, 7, 10, 10) };
            UI.Rows(panel, 28, 32);
            UI.AutoColumns(panel, 1);
            panel.ColumnDefinitions.Add(new ColumnDefinition());
            UI.AutoColumns(panel, 1);
            var label = UI.Text("字号", 13, UI.Ink, true);
            label.Margin = new Thickness(4, 0, 9, 0);
            fontValue = UI.Text(((int)note.Font).ToString(), 14, UI.Lime, true);
            var reset = UI.Button("恢复默认", "恢复默认字号 (Ctrl+0)", () => UpdateFont(DefaultFont), height: 25);
            reset.Foreground = UI.Muted;
            UI.Put(panel, label, 0, 0);
            UI.Put(panel, fontValue, 0, 1);
            UI.Put(panel, reset, 0, 2);

            var smaller = UI.Button("−", "减小字号", () => UpdateFont(note.Font - 1), 27, 25);
            var larger = UI.Button("+", "增大字号", () => UpdateFont(note.Font + 1), 27, 25);
            smaller.Background = larger.Background = UI.Shell;
            fontScale = new Slider { Minimum = MinFont, Maximum = MaxFont, Value = note.Font, TickFrequency = 1,
                SmallChange = 1, LargeChange = 4, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
            UI.Name(fontScale, "字号大小");
            fontScale.ValueChanged += delegate { UpdateFont(fontScale.Value); };
            UI.Put(panel, smaller, 1, 0);
            UI.Put(panel, fontScale, 1, 1);
            UI.Put(panel, larger, 1, 2);
            fontMenu = new Popup { PlacementTarget = font, Placement = PlacementMode.Top, HorizontalOffset = -190,
                VerticalOffset = -3, AllowsTransparency = true, StaysOpen = false, Child = new Border {
                    Background = UI.Card, BorderBrush = UI.Line, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10), Child = panel } };
            fontMenu.Opened += delegate { fontScale.Focus(); };
            fontMenu.IsOpen = true;
        }

        private void Render()
        {
            try { reader.Document = new MarkdownView(this, note.Font, ink, muted, panel, line, accent).Render(note.Text); }
            catch (InvalidOperationException) {
                reader.Document = new System.Windows.Documents.FlowDocument(
                    new System.Windows.Documents.Paragraph(new System.Windows.Documents.Run(note.Text))) {
                    FontFamily = UI.Font, FontSize = note.Font, Foreground = ink, PagePadding = new Thickness(1) };
            }
        }

        private void ApplyColors()
        {
            Color color = note.Color;
            Color pale = UI.Mix(Colors.White, color, 0.27);
            Color paper = note.Light ? UI.Mix(Colors.White, color, 0.13) : UI.Mix(Color.FromRgb(24, 27, 28), color, 0.045);
            Brush banner = UI.Brush(color);
            Brush bannerInk = (0.299 * color.R + 0.587 * color.G + 0.114 * color.B) > 140 ? UI.DarkInk : Brushes.White;
            ink = note.Light ? UI.Brush("#1C2621") : UI.Ink;
            muted = note.Light ? UI.Brush("#4C5B51") : UI.Muted;
            panel = UI.Brush(note.Light ? pale : UI.Mix(paper, color, 0.09));
            line = UI.Brush(UI.Mix(paper, note.Light ? Colors.Black : Colors.White, 0.13));
            accent = UI.Brush(note.Light ? UI.Mix(Color.FromRgb(16, 37, 25), color, 0.26) : UI.Mix(Colors.White, color, 0.70));
            frame.BorderBrush = line;
            layout.Background = UI.Brush(paper);
            header.Background = banner;
            caption.Foreground = bannerInk;
            add.Content = UI.Icon("add", bannerInk, 18);
            library.Content = UI.Icon("list", bannerInk);
            pin.Content = UI.Icon("pin", bannerInk);
            more.Content = UI.Icon("dots", bannerInk);
            close.Content = UI.Icon("close", bannerInk);
            StylePin();
            editor.Foreground = editor.CaretBrush = ink;
            editor.SelectionBrush = UI.Brush(note.Color);
            hint.Foreground = muted;
            footer.Background = UI.Brush(UI.Mix(paper, color, 0.04));
            footer.BorderBrush = line;
            modes.Background = views.Background = panel;
            font.Foreground = muted;
            grip.Child = UI.Icon("grip", muted, 17);
        }

        private void OpenMenu()
        {
            if (menu != null && menu.IsOpen) { menu.IsOpen = false; return; }
            var stack = new StackPanel { Width = 225, Margin = new Thickness(9) };
            var label = UI.Text("便签颜色", 12, UI.Muted, true);
            label.Margin = new Thickness(6, 2, 0, 6);
            stack.Children.Add(label);
            var swatches = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 8) };
            string[] names = { "青柠", "琥珀", "珊瑚", "雾蓝", "紫藤", "银灰" };
            string[] colors = { "#C8EB98", "#F2CD84", "#EFA89E", "#A8CCEF", "#D1B6EB", "#C4CCC8" };
            for (int i = 0; i < colors.Length; i++) {
                string current = colors[i];
                var plate = UI.Button(current == note.Tint ? UI.Icon("check", UI.DarkInk, 13) : null,
                    names[i], () => ChangeStyle(() => note.Tint = current), 26, 25);
                plate.Background = UI.Brush(current);
                plate.Padding = new Thickness(0);
                plate.Margin = new Thickness(0, 0, 8, 0);
                swatches.Children.Add(plate);
            }
            stack.Children.Add(swatches);
            MenuAction(stack, "自定义颜色…", PickColor);
            MenuAction(stack, note.Light ? "切换为深色纸面" : "切换为浅色纸面", () => ChangeStyle(() => note.Light = !note.Light));
            stack.Children.Add(TransparencyControl());
            stack.Children.Add(new Border { Height = 1, Background = UI.Line, Margin = new Thickness(3, 5, 3, 5) });
            MenuAction(stack, "重命名…", Rename);
            MenuAction(stack, "打开便签列表", app.ShowLibrary);
            MenuAction(stack, "删除便签…", () => app.Delete(this, note));
            menu = new Popup { PlacementTarget = more, Placement = PlacementMode.Bottom, HorizontalOffset = -171,
                AllowsTransparency = true, StaysOpen = false, Child = new Border { Background = UI.Card, BorderBrush = UI.Line,
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Child = stack } };
            menu.IsOpen = true;
        }

        private Grid TransparencyControl()
        {
            var settings = new Grid { Margin = new Thickness(7, 6, 7, 0) };
            UI.Rows(settings, 21, 25);
            UI.Put(settings, UI.Text("透明度", 12, UI.Muted, true), 0);
            var percent = UI.Text(note.Transparency + "%", 13, UI.Lime, true);
            percent.HorizontalAlignment = HorizontalAlignment.Right;
            UI.Put(settings, percent, 0);
            var slider = new Slider { Minimum = 0, Maximum = Note.MaxTransparency, Value = note.Transparency,
                TickFrequency = 1, SmallChange = 1, LargeChange = 10, IsSnapToTickEnabled = true,
                IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
            UI.Name(slider, "便签透明度");
            slider.ValueChanged += delegate {
                int value = (int)Math.Round(slider.Value);
                if (value == note.Transparency) return;
                note.Transparency = value;
                Opacity = 1 - value / 100.0;
                percent.Text = value + "%";
                app.Changed(false);
            };
            UI.Put(settings, slider, 1);
            return settings;
        }

        private void MenuAction(Panel stack, string caption, Action action)
        {
            var row = UI.Button(caption, caption, () => { menu.IsOpen = false; action(); }, height: 31);
            row.HorizontalContentAlignment = HorizontalAlignment.Left;
            stack.Children.Add(row);
        }

        private void ChangeStyle(Action update)
        {
            menu.IsOpen = false;
            update();
            ApplyColors();
            ApplyMode();
            app.Changed();
        }

        private void PickColor()
        {
            using (var dialog = new System.Windows.Forms.ColorDialog { FullOpen = true,
                Color = System.Drawing.Color.FromArgb(note.Color.R, note.Color.G, note.Color.B) }) {
                if (dialog.ShowDialog(new UI.DialogOwner(this)) == System.Windows.Forms.DialogResult.OK)
                    ChangeStyle(() => note.Tint = string.Format("#{0:X2}{1:X2}{2:X2}", dialog.Color.R, dialog.Color.G, dialog.Color.B));
            }
        }

        private void Rename()
        {
            var dialog = new Window { Title = "重命名便签", Owner = this, ShowInTaskbar = false,
                Width = 326, Height = 143, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = UI.Font };
            var stack = new StackPanel { Margin = new Thickness(12) };
            var input = new TextBox { Text = note.Name, FontFamily = UI.Font, FontSize = 15, MaxLength = 120, Margin = new Thickness(0, 0, 0, 10) };
            UI.Name(input, "便签名称（留空使用首行）");
            var save = new Button { Content = "确定", Width = 76, Height = 25, IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right };
            save.Click += delegate { dialog.DialogResult = true; };
            stack.Children.Add(input);
            stack.Children.Add(save);
            dialog.Content = stack;
            dialog.Loaded += delegate { input.Focus(); input.SelectAll(); };
            if (dialog.ShowDialog() == true) { note.Name = input.Text.Trim(); RefreshTitle(); app.Changed(); }
        }

        protected override void OnClosing(CancelEventArgs args)
        {
            if (!canClose) {
                args.Cancel = true;
                Dispatcher.BeginInvoke(new Action(() => app.HideNote(note)));
            }
            base.OnClosing(args);
        }

        internal void CloseNote()
        {
            canClose = true;
            if (menu != null) menu.IsOpen = false;
            if (fontMenu != null) fontMenu.IsOpen = false;
            Close();
        }
    }
}
