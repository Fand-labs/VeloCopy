using Microsoft.Win32;

namespace VeloCopy;

/// <summary>
/// Explorer integration via HKCU registry verbs (classic menu / Win11 "Show more options")
/// plus a "Send To" shortcut, which supports multiple selected items.
/// </summary>
internal static class ShellIntegration
{
    private const string CopyVerb = "VeloCopyCopy";
    private const string MoveVerb = "VeloCopyMove";

    private static string SendToDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "SendTo");

    public static bool IsInstalled()
    {
        using var k = Registry.CurrentUser.OpenSubKey($@"Software\Classes\*\shell\{CopyVerb}");
        return k != null;
    }

    public static void Install(string exePath)
    {
        Register(@"*", CopyVerb, "Copiar com VeloCopy", $"\"{exePath}\" --copy \"%1\"");
        Register(@"*", MoveVerb, "Mover com VeloCopy", $"\"{exePath}\" --move \"%1\"");
        Register("Directory", CopyVerb, "Copiar com VeloCopy", $"\"{exePath}\" --copy \"%1\"");
        Register("Directory", MoveVerb, "Mover com VeloCopy", $"\"{exePath}\" --move \"%1\"");
        Register(@"Directory\Background", CopyVerb, "Copiar esta pasta com VeloCopy", $"\"{exePath}\" --copy \"%V\"");
        Register(@"Directory\Background", MoveVerb, "Mover esta pasta com VeloCopy", $"\"{exePath}\" --move \"%V\"");

        try
        {
            Directory.CreateDirectory(SendToDir);
            foreach (var (name, mode) in new[] { ("VeloCopy - Copiar", "--copy"), ("VeloCopy - Mover", "--move") })
            {
                var lnk = Path.Combine(SendToDir, name + ".lnk");
                var shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType is null) continue;
                dynamic shell = Activator.CreateInstance(shellType)!;
                dynamic shortcut = shell.CreateShortcut(lnk);
                shortcut.TargetPath = exePath;
                shortcut.Arguments = mode;
                shortcut.WorkingDirectory = Path.GetDirectoryName(exePath);
                shortcut.Save();
            }
        }
        catch
        {
            // SendTo is a bonus; registry verbs are the core integration.
        }
    }

    public static void Uninstall()
    {
        foreach (var root in new[] { @"*", "Directory", @"Directory\Background" })
            foreach (var verb in new[] { CopyVerb, MoveVerb })
                try { Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{root}\shell\{verb}", false); } catch { }

        foreach (var name in new[] { "VeloCopy - Copiar.lnk", "VeloCopy - Mover.lnk" })
            try { File.Delete(Path.Combine(SendToDir, name)); } catch { }
    }

    private static void Register(string classRoot, string verb, string label, string command)
    {
        using var key = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{classRoot}\shell\{verb}");
        key.SetValue(null, label);
        key.SetValue("Icon", Application.ExecutablePath + ",0");
        using var cmd = key.CreateSubKey("command");
        cmd.SetValue(null, command);
    }
}
