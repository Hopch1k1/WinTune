using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace WinTune
{
    public static class SystemInfo
    {
        public static readonly int Build = ReadBuild();
        public static readonly bool Admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);

        static int ReadBuild()
        {
            int n;
            var value = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "");
            return int.TryParse(Convert.ToString(value), out n) ? n : Environment.OSVersion.Version.Build;
        }

        public static Stream Resource(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        public static string CompanionPath(string id)
        {
            string folder = id == "crystal" ? "CrystalCry" : "Windhawk";
            string file = id == "crystal" ? "CrystalCry.exe" : "windhawk.exe";
            string app = AppDomain.CurrentDomain.BaseDirectory;
            var roots = new List<string> { app };
            if (new DirectoryInfo(app).Name.Equals("build", StringComparison.OrdinalIgnoreCase))
                roots.Add(Path.GetFullPath(Path.Combine(app, "..")));
            roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
            return roots.Where(r => !String.IsNullOrEmpty(r)).Select(r => Path.Combine(r, folder, file)).FirstOrDefault(File.Exists);
        }

        public static string Target(Entry e)
        {
            string t = e.Action == "crystal" ? "crystal" : e.Target;
            if (t == "crystal" || t == "windhawk") return CompanionPath(t);
            if (t.StartsWith("ms-settings:", StringComparison.Ordinal) || t.StartsWith("https://", StringComparison.Ordinal)) return t;
            string path = Path.Combine(Environment.SystemDirectory, t);
            return File.Exists(path) ? path : null;
        }

        public static void Launch(Entry e)
        {
            string path = Target(e);
            if (path == null) throw new FileNotFoundException("Приложение не найдено. Проверьте путь установки в README.");
            var info = new ProcessStartInfo(path, e.Arguments ?? "") { UseShellExecute = true };
            if (File.Exists(path)) info.WorkingDirectory = Path.GetDirectoryName(path);
            using (Process.Start(info)) { }
        }

        public static List<Entry> Services()
        {
            var result = new List<Entry>();
            var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
            using (var input = new StreamReader(Resource("services.tsv"), Encoding.UTF8))
            {
                string[] installed = key.GetSubKeyNames();
                var known = new HashSet<string>(installed, StringComparer.OrdinalIgnoreCase);
                var instances = installed.Where(s => s.LastIndexOf('_') > 0)
                    .ToLookup(s => s.Substring(0,s.LastIndexOf('_')),StringComparer.OrdinalIgnoreCase);
                string line;
                while ((line = input.ReadLine()) != null)
                {
                    string[] fields = line.Split('\t');
                    string name = fields[0];
                    string family = name.TrimEnd('*');
                    bool pattern = name.EndsWith("*", StringComparison.Ordinal);
                    var matches = pattern ? installed.Where(s => s.StartsWith(family,StringComparison.OrdinalIgnoreCase)).ToList()
                        : instances[name].ToList();
                    if (!pattern && known.Contains(name)) matches.Insert(0, name);
                    foreach (string s in matches) covered.Add(s);
                    string preset = fields[1].Replace("Performance","Производительность").Replace("Energy","Энергосбережение").Replace("Risky","Рискованный").Replace(",",", ");
                    var entry = ServiceEntry(name, matches, preset, true);
                    if (fields[2].Length > 0) entry.Detail += "\n\nГруппа\n" + fields[2];
                    if (fields[3].Length > 0) entry.Detail += "\n\nСвязанные функции\n" + fields[3];
                    result.Add(entry);
                }
                foreach (string s in installed.Where(s => !covered.Contains(s)))
                    result.Add(ServiceEntry(s, new List<string> { s }, "", false));
            }
            return result.OrderBy(e => e.Title, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static List<Entry> InstalledMods()
        {
            var result = new List<Entry>();
            string client = CompanionPath("windhawk");
            if (client != null)
            {
                string directory = Path.GetDirectoryName(client);
                string config = Path.Combine(directory,"windhawk.ini");
                if (IniValue(config,"Storage","Portable","0") == "1")
                {
                    string data = Environment.ExpandEnvironmentVariables(IniValue(config,"Storage","AppDataPath","AppData"));
                    string mods = Path.Combine(directory,data,@"Engine\Mods");
                    if (Directory.Exists(mods))
                        foreach (string file in Directory.GetFiles(mods,"*.ini").OrderBy(s => s,StringComparer.OrdinalIgnoreCase))
                            result.Add(ModEntry(Path.GetFileNameWithoutExtension(file),IniValue(file,"Mod","Version","не указана"),
                                IniValue(file,"Mod","Disabled","0") == "1"));
                    return result;
                }
            }
            using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,
                Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32))
            using (var mods = root.OpenSubKey(@"SOFTWARE\Windhawk\Engine\Mods"))
            {
                if (mods == null) return result;
                foreach (string id in mods.GetSubKeyNames().OrderBy(s => s,StringComparer.OrdinalIgnoreCase))
                using (var mod = mods.OpenSubKey(id))
                {
                    if (mod == null) continue;
                    string version = Convert.ToString(mod.GetValue("Version", "не указана"));
                    bool disabled = Convert.ToString(mod.GetValue("Disabled", 0)) == "1";
                    result.Add(ModEntry(id,version,disabled));
                }
            }
            return result;
        }

        static Entry ModEntry(string id,string version,bool disabled)
        {
            return new Entry { Id = "mod/" + id, Title = id, Group = "Windhawk", Source = "Установлен · " + (disabled ? "выключен" : "включён"),
                Action = "tool", Target = "windhawk", Detail = "Версия: " + version + ". Параметры и обновления этого мода доступны в разделе установленных модов Windhawk." };
        }

        [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
        static extern uint GetPrivateProfileString(string section,string key,string fallback,StringBuilder result,uint length,string path);

        static string IniValue(string file,string section,string key,string fallback)
        {
            var value = new StringBuilder(4096);
            GetPrivateProfileString(section,key,fallback,value,(uint)value.Capacity,file);
            return value.ToString();
        }

        static Entry ServiceEntry(string name, List<string> matches, string preset, bool catalog)
        {
            string text = matches.Count == 0 ? "На этом компьютере не обнаружено." : "В системе\n" + string.Join(", ", matches);
            if (catalog) text += "\n\nПрофили CrystalCry\n" + (preset == "" ? "В трёх профилях отсутствует." : preset);
            return new Entry { Id = name, Title = name, Group = "Службы", Source = catalog ? "Каталог CrystalCry" : "На этом компьютере",
                Action = "service", Key = matches.FirstOrDefault(), Detail = text, Target = "services.msc" };
        }

        public static string ServiceDetails(Entry e)
        {
            if (e.Key == null) return e.Detail;
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + e.Key))
            {
                if (key == null) return e.Detail;
                string[] starts = {"при загрузке ядра","системный","автоматически","вручную","отключён"};
                int n = Convert.ToInt32(key.GetValue("Start", -1));
                return e.Detail + "\n\nТип запуска (" + e.Key + ")\n" + (n >= 0 && n < starts.Length ? starts[n] : "не указан");
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Memory
        {
            public uint Size, Load;
            public ulong Total, Free, Page, FreePage, Virtual, FreeVirtual, Extended;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory status);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        public static string Report()
        {
            var memory = new Memory { Size = (uint)Marshal.SizeOf(typeof(Memory)) };
            var report = new StringBuilder();
            report.AppendLine("Память");
            if (GlobalMemoryStatusEx(ref memory))
                report.AppendFormat("Занято {0:N1} из {1:N1} ГиБ ({2}%)\n", (memory.Total-memory.Free)/1073741824d, memory.Total/1073741824d, memory.Load);
            var up = TimeSpan.FromMilliseconds(GetTickCount64());
            report.AppendFormat("\nВремя работы\n{0} дн. {1} ч. {2} мин.\n", up.Days, up.Hours, up.Minutes);
            report.AppendLine("\nЛокальные диски");
            foreach (var disk in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed))
            {
                try { if (disk.IsReady) report.AppendFormat("{0}   свободно {1:N1} из {2:N1} ГиБ\n",disk.Name,disk.AvailableFreeSpace/1073741824d,disk.TotalSize/1073741824d); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return report.ToString().TrimEnd();
        }
    }
}

