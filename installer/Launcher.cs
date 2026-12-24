using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("ComicCut Launcher")]
[assembly: AssemblyProduct("ComicCut")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]

internal static class Launcher
{
    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            string runtime = Path.Combine(root, "runtime");
            var start = new ProcessStartInfo(Path.Combine(root, "ComicCut.exe"));
            start.UseShellExecute = false; start.WorkingDirectory = root;
            start.EnvironmentVariables["DOTNET_ROOT"] = runtime;
            start.EnvironmentVariables["DOTNET_ROOT_X64"] = runtime;
            start.EnvironmentVariables["DOTNET_MULTILEVEL_LOOKUP"] = "0";
            if (args.Length == 1 && args[0] == "--tray") start.Arguments = "--tray";
            Process.Start(start);
        }
        catch (Exception e) { MessageBox.Show(e.Message, "ComicCut"); }
    }
}
