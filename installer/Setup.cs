using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("Мастер установки WinTune")]
[assembly: AssemblyProduct("WinTune")]
[assembly: AssemblyVersion("0.1.0.0")]

internal sealed class Setup : Form
{
    readonly Label heading = new Label();
    readonly Label message = new Label();
    readonly CheckBox crystal = new CheckBox();
    readonly CheckBox windhawk = new CheckBox();
    readonly Label core = new Label();
    readonly ProgressBar progress = new ProgressBar();
    readonly Button next = new Button();
    readonly Button back = new Button();
    readonly Button cancel = new Button();
    readonly BackgroundWorker worker = new BackgroundWorker();
    readonly string[] names = { "WinTune Dark", "CrystalCry", "Windhawk" };
    readonly string[] files = { "WinTune.Dark.msi", "CrystalCryInstaller.exe", "WindhawkSetup.exe" };
    readonly bool[] completed = new bool[3];
    bool[] selected;
    bool reboot;
    int page;

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Setup());
    }

    static bool Present(string folder, string name)
    {
        foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetEnvironmentVariable("ProgramW6432") })
            if (!String.IsNullOrEmpty(root) && File.Exists(Path.Combine(root,folder,name))) return true;
        return false;
    }

    static bool IsX64()
    {
        string arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ?? Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE");
        return String.Equals(arch,"AMD64",StringComparison.OrdinalIgnoreCase);
    }

    public Setup()
    {
        Text = "Мастер установки WinTune";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Font = new Font("Tahoma",9);
        AutoScaleMode = AutoScaleMode.Font;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(570,370);
        var body = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        var rail = new Panel { Dock = DockStyle.Left, Width = 98, BackColor = Color.FromArgb(30,52,87) };
        rail.Controls.Add(new PictureBox { Image = Icon.ToBitmap(), Location = new Point(22,28), Size = new Size(52,52), SizeMode = PictureBoxSizeMode.Zoom });
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 53, BorderStyle = BorderStyle.FixedSingle };
        Controls.Add(body);
        Controls.Add(rail);
        Controls.Add(footer);
        heading.SetBounds(22,24,425,65);
        heading.Font = new Font(Font.FontFamily,16,FontStyle.Bold);
        message.SetBounds(24,100,420,62);
        core.SetBounds(24,170,415,24);
        crystal.SetBounds(24,200,415,26);
        windhawk.SetBounds(24,230,415,26);
        progress.SetBounds(24,230,410,18);
        body.Controls.AddRange(new Control[] { heading,message,core,crystal,windhawk,progress });
        core.Text = "WinTune Dark   ·   основной компонент";
        crystal.Enabled = IsX64();
        bool hasCrystal = Present("CrystalCry","CrystalCry.exe");
        bool hasWindhawk = Present("Windhawk","windhawk.exe");
        crystal.Text = "CrystalCry" + (!crystal.Enabled ? "   (требуется Windows x64)" : hasCrystal ? "   (уже установлен)" : "");
        windhawk.Text = "Windhawk 1.7.3" + (hasWindhawk ? "   (уже установлен)" : "");
        crystal.Checked = crystal.Enabled && !hasCrystal;
        windhawk.Checked = !hasWindhawk;
        back.SetBounds(275,11,88,27);
        next.SetBounds(365,11,93,27);
        cancel.SetBounds(470,11,88,27);
        back.Text = "< Назад";
        cancel.Text = "Отмена";
        footer.Controls.AddRange(new Control[] { back,next,cancel });
        AcceptButton = next;
        CancelButton = cancel;
        next.Click += delegate { if (page == 0) ShowPage(1); else if (page == 1) StartInstall(); else if (page == 3) Close(); };
        back.Click += delegate { ShowPage(0); };
        cancel.Click += delegate { Close(); };
        FormClosing += delegate(object sender,FormClosingEventArgs e) { if (worker.IsBusy) e.Cancel = true; };
        worker.WorkerReportsProgress = true;
        worker.DoWork += Install;
        worker.ProgressChanged += delegate(object sender,ProgressChangedEventArgs e) { message.Text = (string)e.UserState; };
        worker.RunWorkerCompleted += Finished;
        ShowPage(0);
    }

    void ShowPage(int value)
    {
        page = value;
        bool options = page == 1;
        core.Visible = crystal.Visible = windhawk.Visible = options;
        progress.Visible = page == 2;
        back.Enabled = options;
        next.Enabled = cancel.Enabled = page != 2;
        cancel.Visible = page != 3;
        next.Text = page == 3 ? "Готово" : options ? "Установить" : "Далее >";
        if (page == 0)
        {
            heading.Text = "Добро пожаловать в мастер установки WinTune";
            message.Text = "Мастер установит WinTune Dark в Program Files для всех пользователей. Windows запросит разрешение администратора.";
        }
        else if (options)
        {
            heading.Text = "Выбор компонентов";
            message.Text = "Для выбранных программ откроются их мастера установки. Оставьте стандартные папки. Для CrystalCry может понадобиться интернет.";
        }
        else heading.Text = page == 2 ? "Установка компонентов" : "Работа мастера завершена";
    }

    void StartInstall()
    {
        selected = new[] { true,crystal.Checked,windhawk.Checked };
        ShowPage(2);
        progress.Style = ProgressBarStyle.Marquee;
        worker.RunWorkerAsync();
    }

    void Install(object sender,DoWorkEventArgs e)
    {
        string folder = Path.Combine(Path.GetTempPath(),"WinTuneSetup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            for (int i=0;i<files.Length;i++)
            {
                if (!selected[i] || completed[i]) continue;
                worker.ReportProgress(0,"Подготовка " + names[i] + "…");
                string path = Path.Combine(folder,files[i]);
                string resource = i == 0 && !IsX64() ? "WinTune.Dark.x86.msi" : files[i];
                using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                using (var output = new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    input.CopyTo(output);
                worker.ReportProgress(0,"Дождитесь завершения установки " + names[i] + ".");
                var start = i == 0 ? new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/i \"" + path + "\" /qb /norestart") : new ProcessStartInfo(path);
                start.UseShellExecute = true;
                if (i == 0) start.Verb = "runas";
                start.WorkingDirectory = folder;
                using (var process = Process.Start(start))
                {
                    process.WaitForExit();
                    int code = process.ExitCode;
                    if (code == 3010 || code == 1641) reboot = true;
                    else if (code != 0) throw new InvalidOperationException(names[i] + ": установщик вернул код " + code + ".");
                }
                completed[i] = true;
            }
        }
        finally
        {
            foreach (string file in files)
                try { File.Delete(Path.Combine(folder,file)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { Directory.Delete(folder); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    void Finished(object sender,RunWorkerCompletedEventArgs e)
    {
        if (e.Error != null)
        {
            ShowPage(1);
            if (completed[1]) crystal.Enabled = false;
            if (completed[2]) windhawk.Enabled = false;
            MessageBox.Show(this,e.Error.GetBaseException().Message,"Установка прервана",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return;
        }
        ShowPage(3);
        message.Text = "WinTune доступен в меню «Пуск»." + (reboot ? " Для завершения установки перезагрузите компьютер." : "");
    }
}
