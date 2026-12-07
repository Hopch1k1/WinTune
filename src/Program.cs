using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

[assembly: AssemblyTitle("WinTune")]
[assembly: AssemblyDescription("Настройки и диагностика Windows")]
[assembly: AssemblyProduct("WinTune")]
[assembly: AssemblyVersion("0.1.0.0")]

namespace WinTune
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                new Application().Run(new Dashboard().Window);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.GetBaseException().Message, "WinTune", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public sealed class Dashboard
    {
        public readonly Window Window;
        readonly Catalog catalog = new Catalog();
        readonly WindowsSettings registry = new WindowsSettings();
        readonly Changes changes;
        readonly ListBox nav, rows;
        readonly ComboBox mode;
        readonly TextBox search;
        readonly Button run, undo;
        List<Entry> services;
        List<Entry> mods;
        bool switching;
        readonly Entry overview = new Entry { Id="overview", Title="Состояние компьютера", Source="WinTune", Action="report", Detail="Снимок загрузки памяти и занятого места." };

        T Find<T>(string name) where T : FrameworkElement { return (T)Window.FindName(name); }
        void Text(string name,string value) { Find<TextBlock>(name).Text = value; }
        static Visibility Show(bool on) { return on ? Visibility.Visible : Visibility.Collapsed; }
        string Group { get { return (string)nav.SelectedItem; } }
        Entry Selected { get { return rows.SelectedItem as Entry; } }

        public Dashboard()
        {
            changes = new Changes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WinTune","Backups"),registry);
            using (var stream = SystemInfo.Resource("MainWindow.xaml")) Window = (Window)XamlReader.Load(stream);
            Window.Width = Math.Min(Window.Width, SystemParameters.WorkArea.Width);
            Window.Height = Math.Min(Window.Height, SystemParameters.WorkArea.Height);
            nav = Find<ListBox>("Nav");
            rows = Find<ListBox>("Rows");
            mode = Find<ComboBox>("Mode");
            search = Find<TextBox>("Search");
            run = Find<Button>("Run");
            undo = Find<Button>("Undo");
            nav.ItemsSource = new[] {"Настройки","Подборки","Изменённые","Службы","Инструменты","Windhawk","CrystalCry","Система"};
            Text("Platform", string.Format("Windows {0}   ·   сборка {1}   ·   {2}",SystemInfo.Build >= 22000 ? "11" : "10", SystemInfo.Build, Environment.Is64BitOperatingSystem ? "64 бита" : "32 бита"));
            nav.SelectionChanged += delegate { Guard(Switch); };
            rows.SelectionChanged += delegate { Guard(Inspect); };
            search.TextChanged += delegate { if (!switching) Guard(Filter); };
            mode.SelectionChanged += delegate { if (!switching) Guard(Filter); };
            run.Click += delegate { Guard(Execute); };
            undo.Click += delegate { Guard(Restore); };
            Find<Button>("Refresh").Click += delegate { Guard(delegate { services = null; mods = null; Filter(); Text("Status","Данные обновлены."); }); };
            nav.SelectedIndex = 0;
        }

        void Guard(Action action)
        {
            try { action(); }
            catch (Exception ex) { Text("Status", ex.GetBaseException().Message); }
        }

        void Switch()
        {
            switching = true;
            try
            {
                search.Text = "";
                if (Group == "Настройки") mode.ItemsSource = new[] {"Все действия","Встроенные","Только WinTune","Через приложение","Справочные"};
                else if (Group == "Службы") mode.ItemsSource = new[] {"Все записи","На компьютере","Производительность","Энергосбережение","Рискованный"};
                else mode.ItemsSource = new[] {"Все"};
                mode.SelectedIndex = 0;
                mode.Visibility = Show(mode.Items.Count > 1);
                Find<Grid>("Filters").Visibility = Show(Group != "Система");
                Text("Heading",Group);
                Text("Status",Group == "Изменённые" ? "Здесь хранятся настройки, для которых WinTune сохранил исходное значение." : "");
            }
            finally { switching = false; }
            Filter();
        }

        void Filter()
        {
            var previous = Selected;
            IEnumerable<Entry> items;
            switch (Group)
            {
                case "Службы": items = services ?? (services = SystemInfo.Services()); break;
                case "Система": items = new[] {overview}; break;
                case "Windhawk": items = catalog.Items.Where(i => i.Group == Group).Concat(mods ?? (mods = SystemInfo.InstalledMods())); break;
                case "Изменённые": items = catalog.Items.Where(i => i.Action == "reg" && changes.Saved(i)); break;
                default: items = catalog.Items.Where(i => i.Group == Group); break;
            }
            string filter = (string)mode.SelectedItem;
            if (filter == "Встроенные") items = items.Where(i => i.Action == "reg");
            if (filter == "Только WinTune") items = items.Where(i => i.Source == "WinTune");
            if (filter == "Через приложение") items = items.Where(i => i.Action == "crystal" || i.Action == "tool");
            if (filter == "Справочные") items = items.Where(i => i.Action == "info");
            if (Group == "Службы" && mode.SelectedIndex > 0)
                items = filter == "На компьютере" ? items.Where(i => i.Key != null) : items.Where(i => i.Detail.Contains(filter));
            string query = search.Text.Trim();
            if (query.Length > 0) items = items.Where(i => (i.Title + " " + i.Source + " " + i.Id + " " + i.Detail).IndexOf(query,StringComparison.CurrentCultureIgnoreCase) >= 0);
            var result = items.ToList();
            rows.ItemsSource = result;
            rows.SelectedItem = previous == null ? null : result.FirstOrDefault(i => i.Id == previous.Id);
            if (rows.SelectedItem == null && result.Count > 0) rows.SelectedIndex = 0;
            Text("Counter","Записей: " + result.Count);
            Find<TextBlock>("Empty").Visibility = Show(result.Count == 0);
            Inspect();
        }

        void Inspect()
        {
            Entry e = Selected;
            Find<StackPanel>("Inspector").Visibility = Show(e != null);
            if (e == null) return;
            run.Visibility = Visibility.Collapsed;
            undo.Visibility = Visibility.Collapsed;
            run.IsEnabled = true;
            Text("TitleText",e.Title);
            Text("Description",e.Detail);
            Text("Location","");
            Text("State","");
            Find<Border>("StateBox").Visibility = Visibility.Visible;
            Find<Grid>("Comparison").Visibility = Visibility.Collapsed;
            Text("Kind", e.Source);
            if (e.Action == "reg")
            {
                string current = registry.Read(e);
                bool saved = changes.Saved(e);
                string target = e.PickColor && saved ? changes.SavedTarget(e) : e.Value;
                bool choose = e.PickColor && !saved;
                bool permitted = !e.Machine || SystemInfo.Admin;
                string scope = e.Machine ? "Для всего компьютера" : "Для текущего пользователя";
                Text("Kind","Встроенная настройка · " + scope);
                Find<Grid>("Comparison").Visibility = Visibility.Visible;
                Text("CurrentValue",current ?? "Не задано");
                Text("NextValue",choose ? "Из палитры" : target);
                Text("State",((saved ? "Исходное значение сохранено.\n" : "") +
                    (permitted ? "" : "Для изменения запустите WinTune от администратора.")).TrimEnd());
                Find<Border>("StateBox").Visibility = Show(saved || !permitted);
                Text("Location",(e.Machine ? "HKLM\\" : "HKCU\\") + e.Key + "\n" + e.Name);
                run.Content = choose ? "Выбрать цвет…" : current == target ? "Уже задано" : "Применить";
                run.Visibility = Visibility.Visible;
                run.IsEnabled = (choose || current != target) && permitted && e.Available(SystemInfo.Build);
                undo.Visibility = Show(saved);
                undo.IsEnabled = permitted;
            }
            else if (e.Action == "report") Text("State",SystemInfo.Report());
            else if (e.Action == "profile")
            {
                var items = Members(e);
                var lines = items.Select(i => i.Title + "\n" + (!i.Available(SystemInfo.Build) ? "Недоступно на этой сборке" :
                    (registry.Read(i) ?? "Отсутствует") + " → " + i.Value));
                Text("State",string.Join("\n\n",lines));
                Text("Location","Исходные значения для каждой настройки будут доступны в разделе «Изменённые».");
                run.Content = "Применить подборку";
                run.IsEnabled = items.Any(i => i.Available(SystemInfo.Build) && registry.Read(i) != i.Value);
                run.Visibility = Visibility.Visible;
            }
            else if (e.Action == "info")
            {
                Text("Kind","Справка · " + e.Source);
                Find<Border>("StateBox").Visibility = Visibility.Collapsed;
            }
            else
            {
                bool service = e.Action == "service";
                if (service) Text("Description",SystemInfo.ServiceDetails(e));
                string target = SystemInfo.Target(e);
                bool crystal = e.Action == "crystal" || e.Target == "crystal";
                bool wh = e.Target == "windhawk";
                string verb = crystal ? "Открыть CrystalCry" : wh ? "Выполнить в Windhawk" :
                    service ? "Открыть диспетчер служб" : e.Target.StartsWith("https:") ? "Открыть сайт" : "Открыть в Windows";
                if (crystal) Text("State","Функцию нужно выбрать в окне CrystalCry.");
                else if (wh) Text("State",string.IsNullOrEmpty(e.Arguments) ? "Откроется главное окно Windhawk." : "Команда Windhawk: " + e.Arguments);
                else Find<Border>("StateBox").Visibility = Visibility.Collapsed;
                if (target == null)
                {
                    Find<Border>("StateBox").Visibility = Visibility.Visible;
                    Text("State","Приложение не найдено. Путь установки указан в README.");
                }
                Text("Location",target ?? "");
                run.Content = verb;
                run.IsEnabled = target != null && e.Available(SystemInfo.Build);
                run.Visibility = Visibility.Visible;
            }
            if (!e.Available(SystemInfo.Build))
            {
                Find<Border>("StateBox").Visibility = Visibility.Visible;
                Text("State","Недоступно на сборке " + SystemInfo.Build + ". Диапазон сборок: " + e.Min + "–" + (e.Max == int.MaxValue ? "новее" : e.Max.ToString()) + ".");
            }
        }

        void Execute()
        {
            var e = Selected;
            if (e == null || !run.IsEnabled) return;
            if (e.Action == "profile")
            {
                var selected = Members(e).Where(i => i.Available(SystemInfo.Build) && registry.Read(i) != i.Value).ToList();
                int completed = 0;
                try
                {
                    foreach (var item in selected) { changes.Apply(item,SystemInfo.Build); completed++; }
                }
                catch (Exception ex)
                {
                    Inspect();
                    Text("Status","Сохранено " + completed + " из " + selected.Count + ". " + ex.GetBaseException().Message);
                    return;
                }
                Inspect();
                Text("Status","Изменено настроек: " + completed + ". Для части настроек требуется повторный вход.");
            }
            else if (e.Action == "reg")
            {
                string chosen = null;
                if (e.PickColor && !changes.Saved(e))
                {
                    using (var picker = new System.Windows.Forms.ColorDialog { FullOpen = true })
                    {
                        var rgb = (registry.Read(e) ?? e.Value).Split(' ');
                        byte r, g, b;
                        if (rgb.Length == 3 && byte.TryParse(rgb[0],out r) && byte.TryParse(rgb[1],out g) && byte.TryParse(rgb[2],out b))
                            picker.Color = System.Drawing.Color.FromArgb(r,g,b);
                        if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                        chosen = string.Format("{0} {1} {2}",picker.Color.R,picker.Color.G,picker.Color.B);
                    }
                }
                changes.Apply(e,SystemInfo.Build,chosen);
                Inspect();
                Text("Status",e.Machine ? "Значение сохранено. Для части системных настроек требуется перезагрузка." :
                    "Значение сохранено. Для части настроек требуется повторный вход в Windows.");
            }
            else
            {
                SystemInfo.Launch(e);
                Text("Status","Команда передана приложению.");
            }
        }

        List<Entry> Members(Entry profile)
        {
            return profile.Members.Select(id => catalog.Items.Single(i => i.Id == id)).ToList();
        }

        void Restore()
        {
            var e = Selected;
            if (e == null) return;
            changes.Restore(e);
            Filter();
            Text("Status","Исходное значение восстановлено. Для части настроек требуется повторный вход.");
        }
    }
}

