using System.Text;

namespace VeloCopy;

/// <summary>Headless mode: VeloCopy.exe --cli [--move] [--verify] [--no-overwrite] --to=DEST [--log=file] origem...</summary>
internal static class CliRunner
{
    public static int Run(string[] args)
    {
        var sources = new List<string>();
        bool move = false, verify = false, overwrite = true;
        string? dest = null, logPath = null;
        int stopAfterMs = 0, skipAfterMs = 0;

        foreach (var a in args)
        {
            switch (a)
            {
                case "--cli": break;
                case "--move": move = true; break;
                case "--verify": verify = true; break;
                case "--no-overwrite": overwrite = false; break;
                default:
                    if (a.StartsWith("--to=")) dest = a["--to=".Length..];
                    else if (a.StartsWith("--log=")) logPath = a["--log=".Length..];
                    else if (a.StartsWith("--stop-after-ms=")) int.TryParse(a["--stop-after-ms=".Length..], out stopAfterMs);
                    else if (a.StartsWith("--skip-after-ms=")) int.TryParse(a["--skip-after-ms=".Length..], out skipAfterMs);
                    else if (!a.StartsWith("--")) sources.Add(a);
                    break;
            }
        }

        var sb = new StringBuilder();
        void Out(string line)
        {
            sb.AppendLine(line);
            try { Console.WriteLine(line); } catch { }
        }

        if (dest is null || sources.Count == 0)
        {
            Out("uso: VeloCopy.exe --cli [--move] [--verify] [--no-overwrite] --to=DESTINO origem1 [origem2...]");
            if (logPath is not null) File.WriteAllText(logPath, sb.ToString());
            return 2;
        }

        var engine = new CopyEngine();
        var run = engine.RunAsync(sources, dest, new EngineOptions
        {
            Move = move,
            Verify = verify,
            Overwrite = overwrite,
        }, CancellationToken.None);

        if (stopAfterMs > 0)
            _ = Task.Delay(stopAfterMs).ContinueWith(_ => engine.RequestStop());

        if (skipAfterMs > 0)
            _ = Task.Run(async () =>
            {
                await Task.Delay(skipAfterMs);
                var t0 = Environment.TickCount64;
                while (Environment.TickCount64 - t0 < 8000)
                {
                    var act = engine.ActiveSnapshot();
                    if (act.Length > 0)
                    {
                        engine.RequestSkip(act[0].Path);
                        return;
                    }
                    await Task.Delay(10);
                }
            });

        while (!run.IsCompleted)
        {
            Drain(engine, Out);
            Thread.Sleep(150);
        }

        CopyResult result;
        try
        {
            result = run.GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Out("FALHOU: " + ex.Message);
            if (logPath is not null) File.WriteAllText(logPath, sb.ToString());
            return 1;
        }

        Drain(engine, Out);
        double avg = result.Elapsed.TotalSeconds > 0 ? result.Bytes / 1048576.0 / result.Elapsed.TotalSeconds : 0;
        Out($"RESULTADO: {result.Files} arquivos, {result.Dirs} pastas, {Fmt.Size(result.Bytes)}, " +
            $"{result.Renamed} renomeados, {result.Skipped} pulados, {result.Errors} erros, " +
            $"{result.Elapsed.TotalSeconds:0.0}s ({avg:0.0} MB/s)" +
            (result.Canceled ? ", CANCELADO" : result.Stopped ? ", PARADO" : ""));
        if (logPath is not null) File.WriteAllText(logPath, sb.ToString());
        return result.Errors > 0 ? 1 : 0;
    }

    private static void Drain(CopyEngine engine, Action<string> outLine)
    {
        while (engine.TryDequeueEvent(out var e))
        {
            if (e.IsError) outLine($"  !! {Fmt.DisplayPath(e.Path)} -- {e.Error}");
            else if (e.IsSkipped) outLine($"  =  {Fmt.DisplayPath(e.Path)} (pulado)");
            else if (e.IsRename) outLine($"  -> {Fmt.DisplayPath(e.Path)} (renomeado, instantâneo)");
            else outLine($"  +  {Fmt.DisplayPath(e.Path)}  {Fmt.Size(e.Size)}  {e.MBps:0.0} MB/s" + (e.Hash is null ? "" : $"  xxh64:{e.Hash}"));
        }
    }
}
