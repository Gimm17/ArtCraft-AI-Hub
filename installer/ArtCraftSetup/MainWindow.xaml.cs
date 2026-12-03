using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;

namespace ArtCraftSetup;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        var v = Assembly.GetExecutingAssembly().GetName().Version;
        string verStr = v == null ? "2.8.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
        Title = $"ArtCraft AI Hub Setup v{verStr}";
        TxtHeaderTitle.Text = $"ArtCraft AI Hub Setup v{verStr}";
        TxtInstallDir.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ArtCraftAIHub");
    }

    private void BtnBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Select ArtCraft AI Hub installation folder",
            InitialDirectory = Directory.Exists(TxtInstallDir.Text)
                ? TxtInstallDir.Text
                : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };
        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
        {
            TxtInstallDir.Text = dlg.FolderName;
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e) => Close();

    private async void BtnInstall_Click(object sender, RoutedEventArgs e)
    {
        string targetDir = TxtInstallDir.Text.Trim();
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            MessageBox.Show("Install location cannot be empty.", "ArtCraft Setup", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        bool makeDesktop = ChkDesktop.IsChecked == true;
        bool makeStartMenu = ChkStartMenu.IsChecked == true;
        bool launchAfter = ChkLaunch.IsChecked == true;

        BtnInstall.IsEnabled = false;
        BtnCancel.IsEnabled = false;
        ProgressBar.Visibility = Visibility.Visible;
        ProgressBar.Minimum = 0;
        ProgressBar.Maximum = 100;
        ProgressBar.Value = 5;
        TxtStatus.Text = "Preparing installation files...";

        try
        {
            await Task.Run(() =>
            {
                // Close running ArtCraftAIHub instances safely to prevent file-lock errors
                foreach (var p in Process.GetProcessesByName("ArtCraftAIHub"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                    finally { p.Dispose(); }
                }

                Directory.CreateDirectory(targetDir);

                using Stream? resStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip");
                if (resStream == null)
                {
                    throw new InvalidOperationException("Embedded payload.zip not found in installer package.");
                }

                using var archive = new ZipArchive(resStream, ZipArchiveMode.Read);
                int total = Math.Max(1, archive.Entries.Count);
                int done = 0;

                foreach (var entry in archive.Entries)
                {
                    done++;
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        Directory.CreateDirectory(Path.Combine(targetDir, entry.FullName));
                        continue;
                    }

                    string outPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
                    if (!outPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
                        continue;

                    Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
                    entry.ExtractToFile(outPath, overwrite: true);

                    int pct = Math.Min(90, 10 + (done * 80 / total));
                    Dispatcher.Invoke(() =>
                    {
                        ProgressBar.Value = pct;
                        TxtStatus.Text = $"Extracting: {entry.FullName}";
                    });
                }

                string exePath = Path.Combine(targetDir, "ArtCraftAIHub.exe");
                string icoPath = Path.Combine(targetDir, "icon.ico");
                string batPath = Path.Combine(targetDir, "Start_Gemini_Web_MCP.bat");

                if (makeDesktop)
                {
                    string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ArtCraft AI Hub.lnk");
                    CreateShortcut(lnk, exePath, targetDir, icoPath, "ArtCraft AI Hub — Studio Bridge & Skills Center");
                }

                if (makeStartMenu)
                {
                    string smDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ArtCraft AI Hub");
                    Directory.CreateDirectory(smDir);
                    CreateShortcut(Path.Combine(smDir, "ArtCraft AI Hub.lnk"), exePath, targetDir, icoPath, "ArtCraft AI Hub");
                    if (File.Exists(batPath))
                    {
                        CreateShortcut(Path.Combine(smDir, "Start Gemini Web MCP Proxy.lnk"), batPath, targetDir, icoPath, "Start Gemini Web MCP Proxy (:3006)");
                    }
                }

                RegisterUninstallEntry(targetDir, exePath, icoPath);
            });

            ProgressBar.Value = 100;
            TxtStatus.Text = "Installation complete!";

            string mainExe = Path.Combine(targetDir, "ArtCraftAIHub.exe");
            if (launchAfter && File.Exists(mainExe))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = mainExe,
                    WorkingDirectory = targetDir,
                    UseShellExecute = true
                });
            }
            else
            {
                MessageBox.Show($"ArtCraft AI Hub installed successfully to:\n{targetDir}", "Setup Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Installation failed:\n{ex.Message}", "Setup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            TxtStatus.Text = $"Error: {ex.Message}";
            BtnInstall.IsEnabled = true;
            BtnCancel.IsEnabled = true;
        }
    }

    private static void RegisterUninstallEntry(string installDir, string exePath, string icoPath)
    {
        try
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            string verStr = v == null ? "2.8.0" : $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\ArtCraftAIHub");
            key.SetValue("DisplayName", "ArtCraft AI Hub");
            key.SetValue("DisplayVersion", verStr);
            key.SetValue("Publisher", "Gimm17 / ArtCraft Studio");
            key.SetValue("InstallLocation", installDir);
            key.SetValue("DisplayIcon", File.Exists(icoPath) ? icoPath : exePath);
            key.SetValue("URLInfoAbout", "https://github.com/Gimm17/ArtCraft-AI-Hub");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        catch { }
    }

    private static void CreateShortcut(string lnkPath, string targetPath, string workingDir, string iconPath, string description)
    {
        string esc(string s) => s.Replace("'", "''");
        string iconArg = File.Exists(iconPath) ? $"$s.IconLocation = '{esc(iconPath)}'; " : "";
        string cmd = $"$ws = New-Object -ComObject WScript.Shell; $s = $ws.CreateShortcut('{esc(lnkPath)}'); $s.TargetPath = '{esc(targetPath)}'; $s.WorkingDirectory = '{esc(workingDir)}'; $s.Description = '{esc(description)}'; {iconArg}$s.Save()";
        var psi = new ProcessStartInfo
        {
            FileName = "powershell",
            Arguments = $"-NoProfile -WindowStyle Hidden -Command \"{cmd.Replace("\"", "\\\"")}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi);
        proc?.WaitForExit(4000);
    }
}
