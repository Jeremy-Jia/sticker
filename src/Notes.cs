using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

[assembly: AssemblyTitle("桌面便签")]
[assembly: AssemblyProduct("桌面便签")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace DeskNotes
{
    [DataContract]
    internal sealed class Note
    {
        [DataMember] public string Text = "";
        [DataMember] public string Name = "";
        [DataMember] public string Tint = "#C8EB98";
        [DataMember] public bool Light;
        [DataMember] public bool Pinned = true;
        [DataMember] public bool Visible = true;
        [DataMember] public bool Markdown;
        [DataMember] public bool Preview;
        [DataMember] public double Font = 16;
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
    }

    [DataContract]
    internal sealed class Notebook
    {
        [DataMember] public List<Note> Notes = new List<Note>();
    }

    internal sealed class NotesApp : Application
    {
        private readonly string file;
        private readonly Notebook notebook;
        private readonly Dictionary<Note, NoteWindow> windows = new Dictionary<Note, NoteWindow>();
        private readonly DispatcherTimer saveTimer;
        private readonly LibraryWindow library;
        private bool exiting;
        private bool dirty;
        internal List<Note> Notes { get { return notebook.Notes; } }

        internal NotesApp(string dataDirectory, string[] files)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            file = Path.Combine(dataDirectory, "notes.json");
            notebook = Load(file);
            saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            saveTimer.Tick += delegate { saveTimer.Stop(); Save(library); };
            library = new LibraryWindow(this);
            MainWindow = library;
            if (files.Length == 0 && notebook.Notes.Count == 0 && !File.Exists(file)) {
                var note = new Note();
                notebook.Notes.Add(note);
                Changed();
            }
            Startup += delegate {
                ShowLibrary();
                foreach (var note in Notes.Where(note => note.Visible).ToArray()) ShowNote(note, false);
                ImportArguments(files);
            };
            SessionEnding += delegate { Save(library); };
        }

        private static Notebook Load(string file)
        {
            foreach (var candidate in new[] { file, file + ".bak" }) {
                try {
                    using (var stream = File.OpenRead(candidate))
                        return (Notebook)new DataContractJsonSerializer(typeof(Notebook)).ReadObject(stream);
                }
                catch (IOException) { }
                catch (SerializationException) { }
            }
            return new Notebook();
        }

        private bool Save(Window owner)
        {
            if (!dirty) return true;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var temporary = file + ".tmp";
                using (var stream = File.Create(temporary)) {
                    new DataContractJsonSerializer(typeof(Notebook)).WriteObject(stream, notebook);
                    stream.Flush(true);
                }
                if (File.Exists(file)) File.Replace(temporary, file, file + ".bak");
                else File.Move(temporary, file);
                dirty = false;
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is SerializationException) {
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
        }

        private void ImportArguments(string[] files)
        {
            foreach (var path in files.Where(File.Exists)) Create(library, path);
        }

        internal void Import(Window owner)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = "打开为便签", Multiselect = true,
                Filter = "TXT 和 Markdown|*.txt;*.md;*.markdown|所有文件|*.*" };
            if (dialog.ShowDialog(owner) == true) foreach (var path in dialog.FileNames) Create(owner, path);
        }

        internal void ShowNote(Note note, bool activate)
        {
            NoteWindow window;
            if (!windows.TryGetValue(note, out window)) {
                window = new NoteWindow(this, note, windows.Count, library);
                windows.Add(note, window);
                note.Visible = true;
                window.ShowActivated = activate;
                window.Show();
                Changed();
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
