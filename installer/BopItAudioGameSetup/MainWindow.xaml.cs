using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using Microsoft.Win32;

namespace BopItAudioGameSetup;

public partial class MainWindow : Window
{
    private const string AppName = "Bop It Audio Game";
    private const string InstallFolderName = "Bop It Audio Game";
    private const string AppVersion = "1.0.0";

    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => InstallButton.Focus();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

    private async void OnInstallClick(object sender, RoutedEventArgs e)
    {
        InstallButton.IsEnabled = false;
        CancelButton.IsEnabled = false;
        SetStatus("Installing Bop It Audio Game. Please wait.");

        try
        {
            var installDir = await Task.Run(Install);
            SetStatus("Bop It Audio Game is installed. Starting it now.");
            Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(installDir, "BopItAudioGame.exe"),
                WorkingDirectory = installDir,
                UseShellExecute = true
            });
            await Task.Delay(1200);
            Close();
        }
        catch (Exception ex)
        {
            SetStatus($"Installation failed: {ex.Message}");
            InstallButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
            InstallButton.Focus();
        }
    }

    private void SetStatus(string message)
    {
        StatusText.Text = message;
        try
        {
    AutomationProperties.SetName(StatusText, message);
            var peer = FrameworkElementAutomationPeer.FromElement(StatusText)
                       ?? FrameworkElementAutomationPeer.CreatePeerForElement(StatusText);
            peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
        catch
        {
            // Announcement automation is best effort; never crash.
        }
    }

    private static string Install()
    {
        var installDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", InstallFolderName);
        Directory.CreateDirectory(installDir);

        using var payload = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("payload.zip")
            ?? throw new InvalidOperationException("Installer payload is missing.");
        using var archive = new ZipArchive(payload, ZipArchiveMode.Read);
        foreach (var entry in archive.Entries)
        {
            var destination = Path.GetFullPath(Path.Combine(installDir, entry.FullName));
            if (!destination.StartsWith(installDir, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(destination);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            entry.ExtractToFile(destination, overwrite: true);
        }

        var exePath = Path.Combine(installDir, "BopItAudioGame.exe");
        RemoveOldShortcuts();
        CreateShortcut(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Bop It Audio Game.lnk"),
            exePath, installDir);
        CreateShortcut(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Bop It Audio Game.lnk"),
            exePath, installDir);
        WriteUninstaller(installDir, exePath);
        return installDir;
    }

    // Remove the copy that used to live inside Network
    // Launcher (small-apps folder and old-name shortcut),
    // so only this separate app remains. Settings data in
    // Documents is kept and carried over by the game.
    private static void RemoveOldShortcuts()
    {
        foreach (var folder in new[]
                 {
                     Environment.GetFolderPath(
                         Environment.SpecialFolder.DesktopDirectory),
                     Environment.GetFolderPath(
                         Environment.SpecialFolder.Programs)
                 })
        {
            var path = Path.Combine(folder, "Bop It Game.lnk");
            if (File.Exists(path)) File.Delete(path);
        }

        var smallApps = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "Programs", "Network Launcher Small Apps");
        foreach (var name in new[]
                 { "Bop It Audio Game", "Bop It Game" })
        {
            var dir = Path.Combine(smallApps, name);
            try
            {
                if (Directory.Exists(dir))
                    Directory.Delete(dir, recursive: true);
            }
            catch { /* Launcher also cleans this up. */ }
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string workingDirectory)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("Windows Script Host is unavailable.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = targetPath;
        shortcut.WorkingDirectory = workingDirectory;
        shortcut.Description = "Bop It Audio Game";
        shortcut.Save();
    }

    private static void WriteUninstaller(string installDir, string exePath)
    {
        var uninstallScript = Path.Combine(installDir, "Uninstall Bop It Audio Game.bat");
        File.WriteAllText(uninstallScript, string.Join("\r\n",
            "@echo off",
            "echo Removing Bop It Audio Game...",
            $"del \"{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Bop It Audio Game.lnk")}\" 2>nul",
            $"del \"{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Bop It Audio Game.lnk")}\" 2>nul",
            $"del \"{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Bop It Game.lnk")}\" 2>nul",
            $"del \"{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Bop It Game.lnk")}\" 2>nul",
            $"del \"{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Bop It Game.lnk")}\" 2>nul",
            $"del \"{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Bop It Game.lnk")}\" 2>nul",
            "reg delete \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\AccessLauncher\" /f >nul 2>&1",
            $"cd /d \"{Path.GetTempPath()}\"",
            $"rmdir /s /q \"{installDir}\"",
            "echo Bop It Audio Game has been removed.",
            "pause",
            ""));

        using var key = Registry.CurrentUser.CreateSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Uninstall\BopItAudioGame");
        key.SetValue("DisplayName", AppName);
        key.SetValue("DisplayVersion", AppVersion);
        key.SetValue("Publisher", "BeyondSight22");
        key.SetValue("InstallLocation", installDir);
        key.SetValue("DisplayIcon", exePath);
        key.SetValue("UninstallString", $"\"{uninstallScript}\"");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }
}
