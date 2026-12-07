using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class CompanionSetup
{
    [STAThread]
    static int Main(string[] args)
    {
        foreach (string component in args)
        {
            string file;
            if (component == "crystal") file = "CrystalCryInstaller.exe";
            else if (component == "windhawk") file = "WindhawkSetup.exe";
            else return 2;
            try
            {
                string directory = AppDomain.CurrentDomain.BaseDirectory;
                using (var process = Process.Start(new ProcessStartInfo(Path.Combine(directory,file))
                {
                    UseShellExecute = true, WorkingDirectory = directory
                }))
                {
                    process.WaitForExit();
                    if (process.ExitCode == 3010 || process.ExitCode == 1641)
                    {
                        MessageBox.Show("Установщик запросил перезагрузку компьютера.",file);
                        return 0;
                    }
                    if (process.ExitCode != 0)
                        throw new InvalidOperationException("Код завершения: " + process.ExitCode);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message,file,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return 1;
            }
        }
        return 0;
    }
}
