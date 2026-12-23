namespace VeloCopy;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Any(a => a.Equals("--cli", StringComparison.OrdinalIgnoreCase)))
            return CliRunner.Run(args);

        if (args.Any(a => a.Equals("--install-shell", StringComparison.OrdinalIgnoreCase)))
        {
            ShellIntegration.Install(Application.ExecutablePath);
            return 0;
        }

        if (args.Any(a => a.Equals("--uninstall-shell", StringComparison.OrdinalIgnoreCase)))
        {
            ShellIntegration.Uninstall();
            return 0;
        }

        ApplicationConfiguration.Initialize();

        if (args.Any(a => a.Equals("--uitest", StringComparison.OrdinalIgnoreCase)))
        {
            using var f = MainForm.FromArgs(Array.Empty<string>());
            _ = f.Handle;
            f.PerformLayout();
            Console.WriteLine("UI OK");
            return 0;
        }

        Application.Run(MainForm.FromArgs(args));
        return 0;
    }
}
