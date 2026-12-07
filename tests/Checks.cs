using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using WinTune;

public static class Checks
{
    sealed class MemorySettings : ISettings
    {
        public string Current;
        public bool Fail;
        public string Read(Entry e) { return Current; }
        public void Write(Entry e,string value)
        {
            if (Fail) throw new IOException("Simulated write failure");
            Current = value;
        }
    }

    static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    static void Expect<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception("Expected " + typeof(T).Name);
    }

    static void CheckChanges(Catalog catalog, string scratch)
    {
        var e = catalog.Items.Single(i => i.Id == "extensions");
        var storage = new MemorySettings();
        var changes = new Changes(scratch,storage);
        foreach (string prior in new[] {null,"1","27"})
        {
            storage.Current = prior;
            changes.Apply(e,19045);
            changes.Apply(e,19045);
            Check(storage.Current == "0" && changes.Saved(e),"apply / retry");
            new Changes(scratch,storage).Restore(e);
            Check(storage.Current == prior && !changes.Saved(e),"restore after reopening");
        }
        storage.Current = "0";
        changes.Apply(e,19045);
        Check(!changes.Saved(e),"no backup for no-op");
        storage.Current = "1";
        storage.Fail = true;
        Expect<IOException>(() => changes.Apply(e,19045));
        Check(changes.Saved(e),"before-image survives write failure");
        storage.Fail = false;
        changes.Apply(e,19045);
        storage.Current = "2";
        Expect<InvalidOperationException>(() => changes.Restore(e));
        Expect<InvalidOperationException>(() => changes.Apply(e,19045));
        Check(storage.Current == "2" && changes.Saved(e),"drift protection");
        storage.Current = "0";
        storage.Fail = true;
        Expect<IOException>(() => changes.Restore(e));
        storage.Fail = false;
        changes.Restore(e);
        Check(storage.Current == "1","restore retry");
        using (File.Open(Path.Combine(scratch,"changes.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
            Expect<IOException>(() => changes.Apply(e,19045));
        var align = catalog.Items.Single(i => i.Id == "align");
        Check(!align.Available(10240) && !align.Available(19045) && align.Available(22000),"Windows 11 lower bound");
        Expect<InvalidOperationException>(() => changes.Apply(align,19045));
        var seconds = catalog.Items.Single(i => i.Id == "seconds");
        Check(!seconds.Available(10240) && seconds.Available(14393) && seconds.Available(19045),"Windows 10 clock range");
        Expect<InvalidOperationException>(() => changes.Apply(seconds,22631));
        var color = catalog.Items.Single(i => i.Id == "ColorTextSelection");
        storage.Current = "5 9 12";
        changes.Apply(color,22631,"18 25 31");
        Check(storage.Current == "18 25 31","custom color");
        Check(new Changes(scratch,storage).SavedTarget(color) == storage.Current,"color persists after reopening");
        new Changes(scratch,storage).Restore(color);
        Check(storage.Current == "5 9 12","restore custom color");
        Console.WriteLine("PASS backup, restore, retry, drift, concurrent writer, build gates");
    }

    static void CheckCatalog(Catalog catalog)
    {
        Check(catalog.Items.Select(i => i.Id).Distinct().Count() == catalog.Items.Count,"duplicate IDs");
        var registry = catalog.Items.Where(i => i.Action == "reg").ToList();
        Check(registry.All(i => !string.IsNullOrEmpty(i.Key) && !string.IsNullOrEmpty(i.Name) && i.Value != null),"registry catalog");
        Check(registry.Select(i => i.Machine + i.Key + "\\" + i.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == registry.Count,"duplicate target");
        Check(registry.All(i => i.Kind != RegistryValueKind.DWord || int.Parse(i.Value).ToString() == i.Value),"DWORD representation");
        foreach (var p in catalog.Items.Where(i => i.Action == "profile"))
            foreach (var id in p.Members) Check(registry.Any(i => i.Id == id && !i.Machine),"invalid profile member");
        Check(catalog.Items.Count(i => i.Source == "CrystalCry · реестр") == 43,"registry inventory");
        Check(catalog.Items.Count(i => i.Source == "CrystalCry · системные настройки") == 39,"system inventory");
        var services = SystemInfo.Services();
        Check(services.Count(i => i.Source == "Каталог CrystalCry") == 859,"service inventory");
        Check(services.Any(i => i.Key != null),"installed service detection");
        foreach (var mod in SystemInfo.InstalledMods()) Check(mod.Title.Length > 0 && mod.Detail.Contains("Версия"),"installed mod metadata");
        Console.WriteLine("PASS installed Windhawk mods: {0}",SystemInfo.InstalledMods().Count);
        Console.WriteLine("PASS catalog: {0} entries, {1} native registry settings, {2} service records on host",catalog.Items.Count,registry.Count,services.Count);
    }

    static void CheckWindow(string preview)
    {
        var window = new Dashboard().Window;
        var nav = (ListBox)window.FindName("Nav");
        var rows = (ListBox)window.FindName("Rows");
        var search = (TextBox)window.FindName("Search");
        var mode = (ComboBox)window.FindName("Mode");
        var title = (TextBlock)window.FindName("TitleText");
        var run = (Button)window.FindName("Run");
        Check(nav.SelectedIndex == 0 && rows.Items.Count > 80,"initial view");
        mode.SelectedItem = "Встроенные";
        search.Text = "extensions";
        Check(rows.Items.Count == 1 && title.Text.Contains("расширения"),"native search");
        search.Text = "zzzzzzzzzzz";
        Check(rows.Items.Count == 0,"empty results");
        nav.SelectedItem = "Подборки";
        Check(rows.Items.Count == 3 && run.Visibility == Visibility.Visible && run.Content.ToString().Contains("подборку"),"profile preview");
        nav.SelectedItem = "Службы";
        mode.SelectedItem = "На компьютере";
        Check(rows.Items.Count > 0 && rows.Items.Cast<Entry>().All(i => i.Key != null),"live services filter");
        nav.SelectedItem = "Windhawk";
        Check(rows.Items.Count >= 7,"Windhawk controls");
        nav.SelectedItem = "CrystalCry";
        Check(rows.Items.Count == 3,"CrystalCry controls");
        nav.SelectedItem = "Система";
        Check(((TextBlock)window.FindName("State")).Text.Contains("ГиБ"),"system report");
        nav.SelectedItem = "Изменённые";
        nav.SelectedItem = "Инструменты";
        Check(rows.Items.Count >= 10,"system tools");
        nav.SelectedItem = "Настройки";
        search.Text = "расширения файлов";
        Check(rows.Items.Count == 1,"localized search");
        search.Text = "";
        rows.SelectedItem = rows.Items.Cast<Entry>().Single(i => i.Id == "TrueThisPC");
        var grid = (FrameworkElement)window.Content;
        grid.Measure(new Size(1024,620));
        grid.Arrange(new Rect(0,0,1024,620));
        grid.UpdateLayout();
        if (preview != null)
        {
            var bitmap = new RenderTargetBitmap(1024,620,96,96,PixelFormats.Pbgra32);
            bitmap.Render(grid);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var output = File.Create(preview)) encoder.Save(output);
        }
        window.Close();
        Console.WriteLine("PASS WPF navigation, search, filters, inspector and layout");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        string scratch = Path.Combine(Path.GetTempPath(),"WinTune.Test." + Guid.NewGuid().ToString("N"));
        try
        {
            var catalog = new Catalog();
            CheckCatalog(catalog);
            CheckChanges(catalog,scratch);
            CheckWindow(args.Length == 1 ? args[0] : null);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally
        {
            if (Directory.Exists(scratch))
            {
                foreach (string file in Directory.GetFiles(scratch)) File.Delete(file);
                Directory.Delete(scratch);
            }
        }
    }
}

