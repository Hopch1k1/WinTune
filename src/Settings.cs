using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;

namespace WinTune
{
    public interface ISettings
    {
        string Read(Entry item);
        void Write(Entry item, string value);
    }

    public sealed class WindowsSettings : ISettings
    {
        static RegistryKey Root(Entry item)
        {
            return RegistryKey.OpenBaseKey(item.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
                Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32);
        }

        public string Read(Entry item)
        {
            using (var root = Root(item))
            using (var key = root.OpenSubKey(item.Key))
            {
                var value = key == null ? null : key.GetValue(item.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (value == null) return null;
                if (key.GetValueKind(item.Name) != item.Kind)
                    throw new InvalidOperationException("Тип значения отличается от ожидаемого. Изменение заблокировано.");
                return Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        public void Write(Entry item, string value)
        {
            using (var root = Root(item))
            using (var key = value == null ? root.OpenSubKey(item.Key, true) : root.CreateSubKey(item.Key))
            {
                if (value == null)
                {
                    if (key != null) key.DeleteValue(item.Name, false);
                }
                else
                {
                    object data = item.Kind == RegistryValueKind.DWord
                        ? (object)int.Parse(value, CultureInfo.InvariantCulture) : value;
                    key.SetValue(item.Name, data, item.Kind);
                }
                if (key != null) key.Flush();
            }
        }
    }

    public sealed class Changes
    {
        readonly string directory;
        readonly ISettings settings;
        public Changes(string directory, ISettings settings)
        {
            this.directory = directory;
            this.settings = settings;
        }

        string FileName(Entry e) { return Path.Combine(directory, e.Id + ".xml"); }
        public bool Saved(Entry e) { return File.Exists(FileName(e)); }

        FileStream Lock()
        {
            Directory.CreateDirectory(directory);
            return File.Open(Path.Combine(directory, "changes.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }

        void Save(Entry e, string value, string target)
        {
            var doc = new XElement("original", new XAttribute("present", value != null), new XAttribute("target",target),
                Convert.ToBase64String(Encoding.Unicode.GetBytes(value ?? "")));
            string path = FileName(e);
            string temporary = path + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                doc.Save(stream, SaveOptions.DisableFormatting);
                stream.Flush(true);
            }
            File.Move(temporary, path);
        }

        XElement Snapshot(Entry e)
        {
            return XElement.Load(FileName(e), LoadOptions.PreserveWhitespace);
        }

        static string Original(XElement doc)
        {
            return (bool)doc.Attribute("present") ? Encoding.Unicode.GetString(Convert.FromBase64String(doc.Value)) : null;
        }

        public string SavedTarget(Entry e) { return (string)Snapshot(e).Attribute("target"); }

        public void Apply(Entry e, int build, string chosen = null)
        {
            if (e.Action != "reg" || !e.Available(build)) throw new InvalidOperationException("Настройка недоступна.");
            using (Lock())
            {
                var doc = Saved(e) ? Snapshot(e) : null;
                string target = doc == null ? chosen ?? e.Value : (string)doc.Attribute("target");
                string current = settings.Read(e);
                if (current == target) return;
                if (doc == null) Save(e, current, target);
                else if (Original(doc) != current) throw Conflict();
                settings.Write(e, target);
                if (settings.Read(e) != target) throw new IOException("Windows не сохранила значение.");
            }
        }

        public void Restore(Entry e)
        {
            if (e.Action != "reg") throw new InvalidOperationException("Для этого действия нет записи.");
            using (Lock())
            {
                if (!Saved(e)) return;
                var doc = Snapshot(e);
                string old = Original(doc);
                string current = settings.Read(e);
                if (current != old)
                {
                    if (current != (string)doc.Attribute("target")) throw Conflict();
                    settings.Write(e, old);
                }
                if (settings.Read(e) != old) throw new IOException("Не удалось подтвердить восстановление.");
                File.Delete(FileName(e));
            }
        }

        static Exception Conflict()
        {
            return new InvalidOperationException("Значение изменилось вне WinTune. Сохранённая копия оставлена на месте.");
        }
    }
}

