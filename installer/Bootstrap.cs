using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("ComicCut Setup")]
[assembly: AssemblyProduct("ComicCut")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]

internal static class Bootstrap
{
    internal static readonly string InstallDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "ComicCut");
    internal const string RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ComicCut";
    internal static string ShortcutPath
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ComicCut.lnk"); }
    }
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
#if UNINSTALLER
            if (args.Length == 2 && args[0] == "--worker")
            {
                try { using (var p = Process.GetProcessById(int.Parse(args[1]))) p.WaitForExit(); }
                catch (ArgumentException) { }
                if (Directory.Exists(InstallDir)) Directory.Delete(InstallDir, true);
                if (File.Exists(ShortcutPath)) File.Delete(ShortcutPath);
                using (var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) run.DeleteValue("ComicCut", false);
                Registry.CurrentUser.DeleteSubKeyTree(RegistryPath, false);
                MessageBox.Show("ComicCut was removed. Your captures and preferences were kept.", "ComicCut", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show("Remove ComicCut from this account? Your captures and preferences will be kept.", "Uninstall ComicCut", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (AppIsRunning()) { MessageBox.Show("Close ComicCut from its tray menu before uninstalling."); return; }
            string copy = Path.Combine(Path.GetTempPath(), "ComicCut-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Assembly.GetExecutingAssembly().Location, copy);
            Process.Start(copy, "--worker " + Process.GetCurrentProcess().Id);
#else
            Application.Run(new SetupForm());
#endif
        }
        catch (Exception e) { MessageBox.Show(e.Message, "ComicCut Setup", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    internal static bool AppIsRunning()
    {
        foreach (var p in Process.GetProcessesByName("ComicCut"))
        {
            try { if (p.MainModule.FileName.StartsWith(InstallDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return true; }
            catch (Exception) { }
            finally { p.Dispose(); }
        }
        return false;
    }
#if !UNINSTALLER
    internal static void Install()
    {
        if (AppIsRunning()) throw new Exception("Close ComicCut from its tray menu before installing an update.");
        Directory.CreateDirectory(InstallDir);
        using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("ComicCut.Payload.zip"))
        using (var zip = new ZipArchive(resource, ZipArchiveMode.Read))
        {
            string root = Path.GetFullPath(InstallDir) + Path.DirectorySeparatorChar;
            foreach (var entry in zip.Entries)
            {
                string path = Path.GetFullPath(Path.Combine(InstallDir, entry.FullName));
                if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid package path.");
                if (entry.FullName.EndsWith("/")) { Directory.CreateDirectory(path); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var input = entry.Open())
                using (var output = new FileStream(path, FileMode.Create, FileAccess.Write)) input.CopyTo(output);
            }
        }
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        dynamic shell = Activator.CreateInstance(shellType);
        dynamic shortcut = shell.CreateShortcut(ShortcutPath);
        shortcut.TargetPath = Path.Combine(InstallDir, "ComicCutLauncher.exe");
        shortcut.WorkingDirectory = InstallDir;
        shortcut.IconLocation = Path.Combine(InstallDir, "ComicCut.exe") + ",0";
        shortcut.Save();
        using (var key = Registry.CurrentUser.CreateSubKey(RegistryPath))
        {
            key.SetValue("DisplayName", "ComicCut");
            key.SetValue("DisplayVersion", "1.0.2");
            key.SetValue("Publisher", "ComicCut");
            key.SetValue("InstallLocation", InstallDir);
            key.SetValue("DisplayIcon", Path.Combine(InstallDir, "ComicCut.exe"));
            key.SetValue("UninstallString", "\"" + Path.Combine(InstallDir, "Uninstall.exe") + "\"");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }
#endif
}

#if !UNINSTALLER
internal sealed class SetupForm : Form
{
    private readonly Button install = new Button();
    private readonly Label status = new Label();
    private readonly CheckBox launch = new CheckBox();
    private bool complete;
    public SetupForm()
    {
        Text = "ComicCut Setup"; ClientSize = new Size(480, 255);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(23, 26, 35); ForeColor = Color.FromArgb(240, 241, 247);
        Font = new Font("Segoe UI", 10);
        var title = new Label { Text = "ComicCut", Font = new Font("Segoe UI Semibold", 25), AutoSize = true, Location = new Point(24, 20) };
        Controls.Add(title);
        var subtitle = new Label { Text = "Comic capture studio  ·  Windows x64", AutoSize = true, Location = new Point(27, 74), ForeColor = Color.Silver };
        Controls.Add(subtitle);
        status.Text = "Install locally for your Windows account."; status.AutoSize = true; status.Location = new Point(27, 121); Controls.Add(status);
        launch.Text = "Launch ComicCut when finished"; launch.Checked = true; launch.Visible = false;
        launch.AutoSize = true; launch.Location = new Point(27, 155); Controls.Add(launch);
        install.Text = "Install"; install.FlatStyle = FlatStyle.Flat; install.FlatAppearance.BorderSize = 0;
        install.BackColor = Color.FromArgb(165, 138, 255); install.ForeColor = Color.FromArgb(25, 19, 43);
        install.Size = new Size(110, 36); install.Location = new Point(345, 200); install.Click += InstallClick; Controls.Add(install);
        AcceptButton = install;
    }
    private void InstallClick(object sender, EventArgs e)
    {
        if (complete)
        {
            if (launch.Checked) Process.Start(Path.Combine(Bootstrap.InstallDir, "ComicCutLauncher.exe"));
            Close(); return;
        }
        try
        {
            install.Enabled = false; status.Text = "Installing…"; Refresh();
            Bootstrap.Install(); complete = true;
            status.Text = "Installation complete."; launch.Visible = true; install.Text = "Finish";
        }
        catch (Exception ex) { status.Text = "Installation could not finish."; MessageBox.Show(ex.Message, "ComicCut Setup"); }
        finally { install.Enabled = true; }
    }
}
#endif
