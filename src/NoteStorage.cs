using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace DeskNotes
{
    internal sealed class NoteStorage
    {
        private readonly string file;
        internal string DirectoryPath { get; private set; }

        internal NoteStorage(string directory)
        {
            DirectoryPath = Path.GetFullPath(directory);
            file = Path.Combine(DirectoryPath, "notes.json");
        }

        internal Notebook Load(bool allowEmpty)
        {
            try { return Read(file); }
            catch (Exception primary) when (IsFileError(primary)) {
                try { return Read(file + ".bak"); }
                catch (Exception backup) when (IsFileError(backup)) {
                    if (allowEmpty && IsMissing(primary) && IsMissing(backup)) return null;
                    if (IsMissing(primary) && !IsMissing(backup)) throw;
                }
                throw;
            }
        }

        internal void Save(Notebook notebook, bool createOnly = false)
        {
            WriteAtomic(file, stream => new DataContractJsonSerializer(typeof(Notebook)).WriteObject(stream, notebook),
                backup: file + ".bak", createOnly: createOnly);
        }

        internal static string ReadDirectoryPreference(string localDirectory)
        {
            try { return Path.GetFullPath(File.ReadAllText(PreferencePath(localDirectory))); }
            catch (Exception error) when (IsMissing(error)) { return localDirectory; }
        }

        internal static void SaveDirectoryPreference(string localDirectory, string directory)
        {
            var bytes = Encoding.UTF8.GetBytes(directory);
            WriteAtomic(PreferencePath(localDirectory), stream => stream.Write(bytes, 0, bytes.Length));
        }

        internal static bool IsFileError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is SerializationException || error is ArgumentException;
        }

        private static bool IsMissing(Exception error)
        {
            return error is FileNotFoundException || error is DirectoryNotFoundException;
        }

        private static string PreferencePath(string localDirectory)
        {
            return Path.Combine(localDirectory, "workspace.txt");
        }

        private static Notebook Read(string path)
        {
            using (var stream = File.OpenRead(path)) {
                var result = (Notebook)new DataContractJsonSerializer(typeof(Notebook)).ReadObject(stream);
                if (result == null || result.Notes == null) throw new SerializationException("便签数据格式无效。");
                return result;
            }
        }

        private static void WriteAtomic(string path, Action<FileStream> write, string backup = null, bool createOnly = false)
        {
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temporary = Path.Combine(directory, ".desknotes-" + Guid.NewGuid().ToString("N") + ".tmp");
            try {
                using (var stream = File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                    write(stream);
                    stream.Flush(true);
                }
                if (!createOnly && File.Exists(path)) File.Replace(temporary, path, backup);
                else File.Move(temporary, path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
