using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

[assembly: AssemblyTitle("桌面便签")]
[assembly: AssemblyProduct("桌面便签")]
[assembly: AssemblyVersion("1.1.0.0")]

namespace DeskNotes
{
    [DataContract]
    internal sealed class Note
    {
        internal const int MaxTransparency = 90;

        [DataMember] public string Text = "";
        [DataMember] public string Name = "";
        [DataMember] public string Tint = "#C8EB98";
        [DataMember] public bool Light;
        [DataMember] public bool Pinned = true;
        [DataMember] public bool Visible = true;
        [DataMember] public bool Markdown;
        [DataMember] public bool Preview;
        [DataMember] public double Font = 16;
        [DataMember(EmitDefaultValue = false)] public int Transparency;
        [DataMember] public double X = double.NaN, Y = double.NaN, Width = 454, Height = 313;

        internal string Title
        {
            get {
                string value = Name;
                if (string.IsNullOrWhiteSpace(value)) {
                    using (var reader = new StringReader(Text)) {
                        do { value = reader.ReadLine(); } while (value != null && string.IsNullOrWhiteSpace(value));
                    }
                    value = value ?? "";
                    if (Markdown) value = value.TrimStart().TrimStart('#', ' ', '\t');
                }
                value = value.Trim();
                if (value.Length == 0) return "空白便签";
                return value.Length <= 64 ? value : value.Substring(0, 64) + "…";
            }
        }

        internal Color Color
        {
            get {
                try { return (Color)ColorConverter.ConvertFromString(Tint); }
                catch (FormatException) { return ((SolidColorBrush)UI.Lime).Color; }
            }
        }

        [OnDeserializing]
        private void Defaults(StreamingContext context)
        {
            Text = Name = "";
            Tint = "#C8EB98";
            X = Y = double.NaN;
            Width = 454;
            Height = 313;
            Font = 16;
            Pinned = true;
        }

        [OnDeserialized]
        private void Validate(StreamingContext context)
        {
            Transparency = Math.Max(0, Math.Min(MaxTransparency, Transparency));
        }
    }

    [DataContract]
    internal sealed class Notebook
    {
        [DataMember] public List<Note> Notes = new List<Note>();
    }

    internal sealed class NotesApp : Application
    {
        private readonly string localDirectory;
        private NoteStorage storage;
        private Notebook notebook;
        private readonly Dictionary<Note, NoteWindow> windows = new Dictionary<Note, NoteWindow>();
        private readonly DispatcherTimer saveTimer;
        private readonly LibraryWindow library;
        private bool exiting;
        private bool dirty;
        internal List<Note> Notes { get { return notebook.Notes; } }
        internal string WorkspaceError { get; private set; }

        internal NotesApp(string dataDirectory, string[] files)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            localDirectory = Path.GetFullPath(dataDirectory);
            storage = new NoteStorage(localDirectory);
            bool firstRun = false;
            try {
                var preferred = NoteStorage.ReadDirectoryPreference(localDirectory);
                storage = new NoteStorage(preferred);
                notebook = storage.Load(allowEmpty: SameDirectory(preferred, localDirectory));
                firstRun = notebook == null;
            }
            catch (Exception error) when (NoteStorage.IsFileError(error)) {
                WorkspaceError = error.Message;
            }
            if (notebook == null) notebook = new Notebook();
            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            saveTimer.Tick += delegate { saveTimer.Stop(); Save(library); };
            library = new LibraryWindow(this);
            MainWindow = library;
            if (files.Length == 0 && firstRun) {
                var note = new Note();
                notebook.Notes.Add(note);
                Changed();
            }
            Startup += delegate {
                ShowLibrary();
                foreach (var note in Notes.Where(note => note.Visible).ToArray()) ShowNote(note, false);
                if (WorkspaceError == null) ImportArguments(files);
            };
            SessionEnding += delegate { Save(library); };
        }

        private static bool SameDirectory(string left, string right)
        {
            return string.Equals(left.TrimEnd('\\', '/'), right.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }

        private bool Save(Window owner)
        {
            if (!dirty) return true;
            try {
                storage.Save(notebook);
                dirty = false;
                return true;
            }
            catch (Exception error) when (NoteStorage.IsFileError(error)) {
                if (owner == null || !owner.IsVisible)
                    MessageBox.Show("无法保存便签。\n" + error.Message, "桌面便签", MessageBoxButton.OK, MessageBoxImage.Error);
                else Error(owner, "无法保存便签。", error);
                return false;
            }
        }

        internal void Changed(bool refresh = true)
        {
            if (exiting) return;
            dirty = true;
            saveTimer.Stop();
            saveTimer.Start();
            if (refresh && library != null && library.IsVisible) library.Refresh();
        }

        internal void ShowLibrary()
        {
            if (!library.IsVisible) library.Show();
            if (library.WindowState == WindowState.Minimized) library.WindowState = WindowState.Normal;
            library.Refresh();
            library.Activate();
        }

        internal void CloseLibrary()
        {
            if (windows.Count == 0) Quit(library);
            else library.Hide();
        }

        internal void Create(Window owner, string path = null)
        {
            if (WorkspaceError != null) return;
            var note = new Note();
            if (path != null) {
                try {
                    try { note.Text = File.ReadAllText(path, new UTF8Encoding(false, true)); }
                    catch (DecoderFallbackException) { note.Text = File.ReadAllText(path, Encoding.GetEncoding(54936)); }
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException) {
                    Error(owner, "无法打开文件。", error);
                    return;
                }
                note.Name = Path.GetFileNameWithoutExtension(path);
                note.Markdown = string.Equals(Path.GetExtension(path), ".md", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(Path.GetExtension(path), ".markdown", StringComparison.OrdinalIgnoreCase);
                note.Preview = note.Markdown;
            }
            Notes.Add(note);
            ShowNote(note, true);
            Changed();
        }

        private void ImportArguments(string[] files)
        {
            foreach (var path in files.Where(File.Exists)) Create(library, path);
        }

        internal void Import(Window owner)
        {
            if (WorkspaceError != null) return;
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = "打开为便签", Multiselect = true,
                Filter = "TXT 和 Markdown|*.txt;*.md;*.markdown|所有文件|*.*" };
            if (dialog.ShowDialog(owner) == true) foreach (var path in dialog.FileNames) Create(owner, path);
        }

        internal void OpenDataDirectory(Window owner)
        {
            if (!Save(owner)) return;
            try {
                if (WorkspaceError == null) Directory.CreateDirectory(storage.DirectoryPath);
                Process.Start(new ProcessStartInfo(storage.DirectoryPath) { UseShellExecute = true });
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is Win32Exception) {
                Error(owner, "无法打开工作目录。", error);
            }
        }

        internal void ChooseDataDirectory(Window owner)
        {
            var dialog = new Window { Title = "设置工作目录", Owner = owner, ShowInTaskbar = false,
                Width = 500, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = UI.Font, Background = UI.Shell };
            var body = new Grid { Margin = new Thickness(15) };
            UI.Rows(body, 24, 37, 37);
            body.ColumnDefinitions.Add(new ColumnDefinition());
            UI.AutoColumns(body, 1);
            var label = UI.Text("便签工作目录", 13, UI.Ink, true);
            UI.Put(body, label, 0);
            var path = new TextBox { Text = storage.DirectoryPath, FontSize = 13, Padding = new Thickness(6, 0, 6, 0),
                VerticalContentAlignment = VerticalAlignment.Center, Height = 30, Background = UI.Card, Foreground = UI.Ink,
                BorderBrush = UI.Line, CaretBrush = UI.Ink };
            UI.Name(path, "工作目录路径");
            UI.Put(body, path, 1);
            var browse = UI.Button("浏览…", "浏览工作目录", () => {
                using (var picker = new System.Windows.Forms.FolderBrowserDialog {
                    Description = "选择便签工作目录", SelectedPath = storage.DirectoryPath, ShowNewFolderButton = true }) {
                    if (picker.ShowDialog(new UI.DialogOwner(dialog)) == System.Windows.Forms.DialogResult.OK) path.Text = picker.SelectedPath;
                }
            }, 65);
            browse.Margin = new Thickness(7, 0, 0, 0);
            browse.Background = UI.Card;
            UI.Put(body, browse, 1, 1);
            var defaults = UI.Button("使用默认目录", "使用默认工作目录", () => path.Text = localDirectory);
            defaults.HorizontalAlignment = HorizontalAlignment.Left;
            UI.Put(body, defaults, 2);
            var save = UI.Button("确认", "确认工作目录", () => {
                if (ChangeDataDirectory(dialog, path.Text)) dialog.DialogResult = true;
            }, 65);
            save.IsDefault = true;
            save.Background = UI.Lime;
            save.Foreground = UI.DarkInk;
            save.Margin = new Thickness(7, 0, 0, 0);
            UI.Put(body, save, 2, 1);
            dialog.Content = body;
            dialog.Loaded += delegate { path.Focus(); path.SelectAll(); };
            dialog.ShowDialog();
        }

        private bool ChangeDataDirectory(Window owner, string directory)
        {
            NoteStorage destination;
            Notebook next;
            try {
                directory = Environment.ExpandEnvironmentVariables(directory.Trim().Trim('"'));
                var root = Path.GetPathRoot(directory);
                if (root == null || root.Length < 3) throw new ArgumentException("请输入完整路径，例如 D:\\BaiduSyncdisk\\sticker。");
                destination = new NoteStorage(directory);
                bool same = SameDirectory(destination.DirectoryPath, storage.DirectoryPath);
                if (WorkspaceError == null && same) return true;
                if (!Save(owner)) return false;
                bool retrying = WorkspaceError != null && same;
                next = destination.Load(allowEmpty: !retrying);
                if (next == null) {
                    next = notebook;
                    destination.Save(next, createOnly: true);
                }
                NoteStorage.SaveDirectoryPreference(localDirectory, destination.DirectoryPath);
            }
            catch (Exception error) when (NoteStorage.IsFileError(error)) {
                Error(owner, "无法切换工作目录。", error);
                return false;
            }

            saveTimer.Stop();
            foreach (var window in windows.Values) window.CloseNote();
            windows.Clear();
            notebook = next;
            storage = destination;
            WorkspaceError = null;
            foreach (var note in Notes.Where(note => note.Visible)) ShowNote(note, false);
            library.Refresh();
            return true;
        }

        internal void ShowNote(Note note, bool activate)
        {
            NoteWindow window;
            if (!windows.TryGetValue(note, out window)) {
                window = new NoteWindow(this, note, windows.Count, library);
                windows.Add(note, window);
                bool wasVisible = note.Visible;
                note.Visible = true;
                window.ShowActivated = activate;
                window.Show();
                if (!wasVisible) Changed();
            }
            if (activate) {
                if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                window.Activate();
            }
        }

        internal void HideNote(Note note)
        {
            NoteWindow window;
            if (!windows.TryGetValue(note, out window)) return;
            windows.Remove(note);
            note.Visible = false;
            window.CloseNote();
            Changed();
            if (windows.Count == 0 && !library.IsVisible) ShowLibrary();
        }

        internal void SetAllVisible(bool visible)
        {
            foreach (var note in Notes.ToArray()) {
                if (visible) ShowNote(note, false);
                else HideNote(note);
            }
        }

        internal void Delete(Window owner, Note note)
        {
            if (MessageBox.Show(owner, "要删除「" + note.Title + "」吗？", "删除便签",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            HideNote(note);
            Notes.Remove(note);
            Changed();
        }

        internal void Quit(Window owner)
        {
            if (exiting) return;
            if (library.IsExporting) { ShowLibrary(); return; }
            if (!Save(owner)) return;
            exiting = true;
            foreach (var window in windows.Values.ToArray()) window.CloseNote();
            library.CloseLibrary();
            Shutdown();
        }

        internal static void Error(Window owner, string message, Exception error)
        {
            MessageBox.Show(owner, message + "\n" + error.Message, "桌面便签", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        internal static string ResourceText(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
            var data = Environment.GetEnvironmentVariable("DESKNOTES_DATA_DIRECTORY");
            bool isolated = !string.IsNullOrWhiteSpace(data);
            if (!isolated) data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DeskNotes");
            string instance = "Local\\DeskNotes-8b9803-" + (isolated ? data.GetHashCode().ToString("X8") : "desktop");
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, instance + "-show")) {
                bool first;
                using (var mutex = new Mutex(true, instance, out first)) {
                    if (!first) {
                        signal.Set();
                        return;
                    }
                    var app = new NotesApp(data, args);
                    var wait = ThreadPool.RegisterWaitForSingleObject(signal,
                        delegate { if (!app.Dispatcher.HasShutdownStarted) app.Dispatcher.BeginInvoke(new Action(app.ShowLibrary)); },
                        null, Timeout.Infinite, false);
                    try { app.Run(); }
                    finally { wait.Unregister(null); mutex.ReleaseMutex(); }
                }
            }
        }

        private static Assembly ResolveAssembly(object sender, ResolveEventArgs args)
        {
            var name = new AssemblyName(args.Name).Name;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Deps." + name + ".dll")) {
                if (stream == null) return null;
                using (var data = new MemoryStream()) {
                    stream.CopyTo(data);
                    return Assembly.Load(data.ToArray());
                }
            }
        }
    }
}
