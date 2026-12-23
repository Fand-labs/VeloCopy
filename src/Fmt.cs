namespace VeloCopy;

internal static class Fmt
{
    public static string Size(long bytes)
    {
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double v = bytes;
        int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return i == 0 ? $"{v:0} {u[i]}" : $"{v:0.#} {u[i]}";
    }

    public static string Speed(double mbps) => $"{mbps:0.0} MB/s";

    public static string Time(TimeSpan t) =>
        t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    public static string DisplayPath(string p) =>
        p.StartsWith(@"\\?\UNC\") ? @"\\" + p[8..] :
        p.StartsWith(@"\\?\") ? p[4..] : p;
}
