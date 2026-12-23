using System.Buffers;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Channels;

namespace VeloCopy;

public sealed record EngineOptions
{
    public bool Move { get; init; }
    public bool Verify { get; init; }
    public bool Overwrite { get; init; } = true;
    public int Workers { get; init; } = 2;
    public int BufferMB { get; init; } = 8;
}

public sealed class FileDoneEvent
{
    public required string Path { get; init; }
    public long Size { get; init; }
    public double MBps { get; init; }
    public TimeSpan Elapsed { get; init; }
    public bool IsError { get; init; }
    public bool IsRename { get; init; }
    public bool IsSkipped { get; init; }
    public string? Error { get; init; }
    public string? Hash { get; init; }
}

public sealed class ActiveFile
{
    public required string Path { get; init; }
    public long Size;
    public long Done;
}

public sealed class CopyResult
{
    public long Files;
    public long Dirs;
    public long Bytes;
    public long Errors;
    public long Skipped;
    public long Renamed;
    public TimeSpan Elapsed;
    public bool Canceled;
    public bool Stopped;
    public List<string> CreatedFiles = new();
    public List<string> CreatedDirs = new();
}

/// <summary>
/// Streaming copy/move engine: enumerates and copies at the same time (no pre-scan),
/// uses unbuffered I/O with parallel read/write for large files and a worker pool
/// for many files at once. Same-volume moves are instant renames.
/// </summary>
public sealed class CopyEngine
{
    private const long UnbufferedThreshold = 4L * 1024 * 1024;

    private long _bytesDone, _bytesDiscovered, _filesDone, _dirsDone, _errors, _skipped, _renamed;
    private volatile bool _stopRequested;
    private CancellationTokenSource? _stopCts;
    private readonly ConcurrentBag<string> _createdFiles = new();
    private readonly ConcurrentBag<string> _createdDirs = new();
    private readonly ConcurrentDictionary<string, byte> _skipPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ActiveFile> _active = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentQueue<FileDoneEvent> _events = new();
    private static readonly ConcurrentDictionary<string, int> SectorCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Graceful stop: finishes the files currently in flight, then stops.</summary>
    public void RequestStop()
    {
        _stopRequested = true;
        try { _stopCts?.Cancel(); } catch (ObjectDisposedException) { }
    }

    /// <summary>Skips one in-flight file (partial destination is discarded, source kept).</summary>
    public void RequestSkip(string filePath)
    {
        if (!string.IsNullOrEmpty(filePath)) _skipPaths[filePath] = 0;
    }

    private sealed class SkipFileException : Exception { }

    private void CheckSkip(string src)
    {
        if (_skipPaths.ContainsKey(src)) throw new SkipFileException();
    }

    public long BytesDone => Volatile.Read(ref _bytesDone);
    public long BytesDiscovered => Volatile.Read(ref _bytesDiscovered);
    public long FilesDone => Volatile.Read(ref _filesDone);
    public long DirsDone => Volatile.Read(ref _dirsDone);
    public long ErrorCount => Volatile.Read(ref _errors);
    public long Skipped => Volatile.Read(ref _skipped);
    public long Renamed => Volatile.Read(ref _renamed);

    public bool TryDequeueEvent(out FileDoneEvent evt) => _events.TryDequeue(out evt!);

    public ActiveFile[] ActiveSnapshot()
    {
        var arr = _active.Values.ToArray();
        Array.Sort(arr, (a, b) => b.Size.CompareTo(a.Size));
        return arr;
    }

    public async Task<CopyResult> RunAsync(IReadOnlyList<string> sources, string destDir, EngineOptions opt, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        bool canceled = false, stopped = false;
        destDir = Path.GetFullPath(destDir);
        Directory.CreateDirectory(destDir);

        using var stopCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _stopCts = stopCts;
        var stopToken = stopCts.Token;

        var jobs = Channel.CreateBounded<(string Src, string Dst)>(
            new BoundedChannelOptions(2048) { SingleWriter = true, SingleReader = false, FullMode = BoundedChannelFullMode.Wait });

        var workers = new Task[Math.Max(1, opt.Workers)];
        for (int i = 0; i < workers.Length; i++)
            workers[i] = Task.Run(() => WorkerLoopAsync(jobs.Reader, opt, ct, stopToken), CancellationToken.None);

        var dirsToCleanup = new ConcurrentBag<string>();

        try
        {
            foreach (var raw in sources)
            {
                ct.ThrowIfCancellationRequested();
                if (_stopRequested) break;
                var src = Path.GetFullPath(Path.TrimEndingDirectorySeparator(raw));

                if (destDir.StartsWith(src + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(destDir, src, StringComparison.OrdinalIgnoreCase))
                {
                    ReportError(src, "Destino está dentro da origem.");
                    continue;
                }

                bool isFile = File.Exists(Long(src));
                bool isDir = !isFile && Directory.Exists(Long(src));
                if (!isFile && !isDir)
                {
                    ReportError(src, "Origem não encontrada.");
                    continue;
                }

                var leaf = Path.GetFileName(src);
                var baseDest = Path.Combine(destDir, leaf);

                // Same-volume move: pure rename, instant even for huge trees.
                if (opt.Move && IsSameVolume(src, destDir))
                {
                    try
                    {
                        if (isFile)
                        {
                            if (File.Exists(Long(baseDest)) && !opt.Overwrite)
                                ReportSkip(src);
                            else
                            {
                                File.Move(Long(src), Long(baseDest), opt.Overwrite);
                                ReportRename(src, new FileInfo(Long(baseDest)).Length);
                            }
                        }
                        else
                        {
                            if (Directory.Exists(Long(baseDest)) || File.Exists(Long(baseDest)))
                                throw new IOException("Destino já existe: " + baseDest);
                            Directory.Move(Long(src), Long(baseDest));
                            ReportRename(src, 0);
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        ReportError(src, ex.Message);
                    }
                    continue;
                }

                if (opt.Move && isDir) dirsToCleanup.Add(src);

                if (isFile)
                {
                    var fi = new FileInfo(Long(src));
                    Interlocked.Add(ref _bytesDiscovered, fi.Length);
                    await jobs.Writer.WriteAsync((src, baseDest), stopToken).ConfigureAwait(false);
                    continue;
                }

                Directory.CreateDirectory(Long(baseDest));
                _createdDirs.Add(baseDest);
                Interlocked.Increment(ref _dirsDone);
                try
                {
                    var eo = new EnumerationOptions
                    {
                        RecurseSubdirectories = true,
                        IgnoreInaccessible = true,
                        AttributesToSkip = FileAttributes.ReparsePoint,
                        ReturnSpecialDirectories = false,
                    };
                    var rootFull = Long(src);
                    foreach (var entry in new DirectoryInfo(rootFull).EnumerateFileSystemInfos("*", eo))
                    {
                        ct.ThrowIfCancellationRequested();
                        if (_stopRequested) break;
                        // entry.FullName is prefixed with \\?\ (rootFull); strip it to build a relative path.
                        var rel = entry.FullName.Length > rootFull.Length
                            ? entry.FullName[rootFull.Length..].TrimStart(Path.DirectorySeparatorChar)
                            : Path.GetFileName(entry.FullName);
                        var dst = Path.Combine(baseDest, rel);
                        if (entry is DirectoryInfo)
                        {
                            Directory.CreateDirectory(Long(dst));
                            _createdDirs.Add(dst);
                            Interlocked.Increment(ref _dirsDone);
                        }
                        else if (entry is FileInfo f)
                        {
                            Interlocked.Add(ref _bytesDiscovered, f.Length);
                            await jobs.Writer.WriteAsync((f.FullName, dst), stopToken).ConfigureAwait(false);
                        }
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    ReportError(src, "Falha ao enumerar: " + ex.Message);
                }
            }

            jobs.Writer.Complete();
            await Task.WhenAll(workers).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            jobs.Writer.TryComplete();
            if (ct.IsCancellationRequested) canceled = true; else stopped = true;
            try { await Task.WhenAll(workers).ConfigureAwait(false); } catch { /* workers canceling */ }
        }
        _stopCts = null;

        if (opt.Move && !canceled)
            foreach (var root in dirsToCleanup)
                TryDeleteEmptyTree(root);

        return new CopyResult
        {
            Files = FilesDone,
            Dirs = DirsDone,
            Bytes = BytesDone,
            Errors = ErrorCount,
            Skipped = Skipped,
            Renamed = Renamed,
            Elapsed = sw.Elapsed,
            Canceled = canceled,
            Stopped = stopped,
            CreatedFiles = _createdFiles.ToList(),
            CreatedDirs = _createdDirs.ToList(),
        };
    }

    private async Task WorkerLoopAsync(ChannelReader<(string Src, string Dst)> reader, EngineOptions opt, CancellationToken ct, CancellationToken stopToken)
    {
        await foreach (var (src, dst) in reader.ReadAllAsync(stopToken).ConfigureAwait(false))
        {
            if (_stopRequested) break;
            ct.ThrowIfCancellationRequested();
            var active = new ActiveFile { Path = src };
            _active[src] = active;
            var fileSw = Stopwatch.StartNew();
            try
            {
                if (IsSamePath(src, dst))
                    throw new IOException("Destino igual à origem: " + src);
                var fi = new FileInfo(Long(src));
                active.Size = fi.Length;
                var dstDir = Path.GetDirectoryName(Long(dst))!;
                Directory.CreateDirectory(dstDir);
                _createdDirs.Add(dstDir);

                if (File.Exists(Long(dst)) && !opt.Overwrite)
                {
                    Interlocked.Increment(ref _skipped);
                    _events.Enqueue(new FileDoneEvent { Path = src, Size = active.Size, IsSkipped = true, Elapsed = fileSw.Elapsed });
                    continue;
                }

                CopyOneFile(src, dst, active, opt, ct);

                string? hash = null;
                if (opt.Verify)
                    hash = VerifyFile(src, dst, ct);

                _createdFiles.Add(dst);
                _skipPaths.TryRemove(src, out _);

                if (opt.Move)
                {
                    var at = File.GetAttributes(Long(src));
                    if (at.HasFlag(FileAttributes.ReadOnly))
                        File.SetAttributes(Long(src), at & ~FileAttributes.ReadOnly);
                    File.Delete(Long(src));
                }

                double mbps = fileSw.Elapsed.TotalSeconds > 0.001 ? active.Size / 1048576.0 / fileSw.Elapsed.TotalSeconds : 0;
                _events.Enqueue(new FileDoneEvent { Path = src, Size = active.Size, MBps = mbps, Elapsed = fileSw.Elapsed, Hash = hash });
                Interlocked.Increment(ref _filesDone);
            }
            catch (OperationCanceledException)
            {
                TryDelete(dst);
                throw;
            }
            catch (SkipFileException)
            {
                TryDelete(dst);
                _skipPaths.TryRemove(src, out _);
                Interlocked.Increment(ref _skipped);
                _events.Enqueue(new FileDoneEvent { Path = src, IsSkipped = true, Size = active.Size, Elapsed = fileSw.Elapsed });
            }
            catch (Exception ex)
            {
                Interlocked.Increment(ref _errors);
                _events.Enqueue(new FileDoneEvent { Path = src, IsError = true, Error = ex.Message, Size = active.Size, Elapsed = fileSw.Elapsed });
                TryDelete(dst);
            }
            finally
            {
                _active.TryRemove(src, out _);
            }
        }
    }

    private void CopyOneFile(string src, string dst, ActiveFile active, EngineOptions opt, CancellationToken ct)
    {
        long size = new FileInfo(Long(src)).Length;
        if (size >= UnbufferedThreshold)
            CopyUnbuffered(src, dst, size, active, opt, ct);
        else
            CopyBuffered(src, dst, active, ct);

        try
        {
            File.SetCreationTimeUtc(Long(dst), File.GetCreationTimeUtc(Long(src)));
            File.SetLastWriteTimeUtc(Long(dst), File.GetLastWriteTimeUtc(Long(src)));
            var at = File.GetAttributes(Long(src));
            File.SetAttributes(Long(dst), at);
        }
        catch
        {
            // Metadata preservation is best-effort.
        }
    }

    private void CopyBuffered(string src, string dst, ActiveFile active, CancellationToken ct)
    {
        const int BufSize = 1 << 20;
        using var s = new FileStream(Long(src), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, BufSize, FileOptions.SequentialScan);
        using var d = new FileStream(Long(dst), FileMode.Create, FileAccess.Write, FileShare.None, BufSize, FileOptions.SequentialScan);
        var buf = ArrayPool<byte>.Shared.Rent(BufSize);
        try
        {
            int n;
            while ((n = s.Read(buf, 0, BufSize)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                CheckSkip(src);
                d.Write(buf, 0, n);
                AddProgress(active, n);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buf);
        }
    }

    /// <summary>
    /// Double-buffered unbuffered copy: a reader thread fills buffers while a writer
    /// thread drains them, so read and write overlap (SSD -> HDD pipeline).
    /// </summary>
    private void CopyUnbuffered(string src, string dst, long size, ActiveFile active, EngineOptions opt, CancellationToken ct)
    {
        int align = Math.Max(GetSectorSize(src), GetSectorSize(dst));
        if (align <= 0) align = 4096;
        int chunk = Math.Max(align, (opt.BufferMB * 1024 * 1024) / align * align);
        long main = size / align * align;

        if (main == 0)
        {
            CopyBuffered(src, dst, active, ct);
            return;
        }

        var buffers = new List<AlignedBuffer>(3);
        using (var srcH = Open(src, NativeIo.GENERIC_READ, NativeIo.OPEN_EXISTING,
                   NativeIo.FILE_FLAG_NO_BUFFERING | NativeIo.FILE_FLAG_SEQUENTIAL_SCAN))
        using (var dstH = Open(dst, NativeIo.GENERIC_WRITE, NativeIo.CREATE_ALWAYS,
                   NativeIo.FILE_FLAG_NO_BUFFERING | NativeIo.FILE_FLAG_SEQUENTIAL_SCAN))
        {
            var full = new BlockingCollection<(AlignedBuffer Buf, int Len)>(3);
            var free = new BlockingCollection<AlignedBuffer>(3);
            for (int i = 0; i < 3; i++)
            {
                var b = new AlignedBuffer(chunk, align);
                buffers.Add(b);
                free.Add(b);
            }

            using var innerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var token = innerCts.Token;
            Exception? readerEx = null, writerEx = null;

            var reader = Task.Factory.StartNew(() =>
            {
                try
                {
                    long remaining = main;
                    while (remaining > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        CheckSkip(src);
                        var b = free.Take(token);
                        int want = (int)Math.Min(chunk, remaining);
                        if (!NativeIo.ReadFile(srcH, b.Ptr, want, out int got, IntPtr.Zero))
                            throw new Win32Exception(Marshal.GetLastWin32Error(), "ReadFile: " + src);
                        if (got <= 0) throw new IOException("Fim inesperado: " + src);
                        full.Add((b, got), token);
                        remaining -= got;
                    }
                }
                catch (Exception ex) { readerEx = ex; innerCts.Cancel(); }
                finally { full.CompleteAdding(); }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            var writer = Task.Factory.StartNew(() =>
            {
                try
                {
                    foreach (var (buf, len) in full.GetConsumingEnumerable(token))
                    {
                        token.ThrowIfCancellationRequested();
                        CheckSkip(src);
                        if (!NativeIo.WriteFile(dstH, buf.Ptr, len, out int wrote, IntPtr.Zero) || wrote != len)
                            throw new Win32Exception(Marshal.GetLastWin32Error(), "WriteFile: " + dst);
                        AddProgress(active, wrote);
                        free.Add(buf, token);
                    }
                }
                catch (Exception ex) { writerEx = ex; innerCts.Cancel(); }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            try { Task.WaitAll(reader, writer); }
            catch (AggregateException) { /* surfaced below */ }

            // Libera os buffers nativos antes de qualquer exceção (o pipeline já terminou).
            foreach (var b in buffers) b.Dispose();
            buffers.Clear();

            if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
            if (readerEx is OperationCanceledException && writerEx is not null) readerEx = null;
            if (writerEx is OperationCanceledException && readerEx is not null) writerEx = null;
            if (readerEx is not null and not OperationCanceledException) throw readerEx;
            if (writerEx is not null and not OperationCanceledException) throw writerEx;
            if (readerEx is OperationCanceledException || writerEx is OperationCanceledException)
                throw new OperationCanceledException(ct);
        }

        foreach (var b in buffers) b.Dispose();

        // Tail (less than one sector) with a buffered handle.
        long tail = size - main;
        if (tail > 0)
        {
            using var s = new FileStream(Long(src), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var d = new FileStream(Long(dst), FileMode.Open, FileAccess.Write, FileShare.None);
            s.Seek(main, SeekOrigin.Begin);
            d.Seek(main, SeekOrigin.Begin);
            int tailLen = (int)tail;
            var buf = new byte[tailLen];
            int read = 0;
            while (read < tailLen)
            {
                CheckSkip(src);
                int n = s.Read(buf, read, tailLen - read);
                if (n <= 0) throw new IOException("Fim inesperado (tail): " + src);
                read += n;
            }
            ct.ThrowIfCancellationRequested();
            d.Write(buf, 0, tailLen);
            AddProgress(active, tailLen);
        }
    }

    /// <summary>Verifies src and dst by size + xxHash64. Returns the hash (hex).</summary>
    private static string VerifyFile(string src, string dst, CancellationToken ct)
    {
        var a = new FileInfo(Long(src));
        var b = new FileInfo(Long(dst));
        if (a.Length != b.Length) throw new IOException("Verificação falhou: tamanho diferente");
        ulong h1 = HashFile(src, ct);
        ulong h2 = HashFile(dst, ct);
        if (h1 != h2)
            throw new IOException($"Verificação falhou: hash diferente (origem {h1:x16}, destino {h2:x16})");
        return h1.ToString("x16");
    }

    private static ulong HashFile(string path, CancellationToken ct)
    {
        using var s = new FileStream(Long(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20, FileOptions.SequentialScan);
        var hasher = new System.IO.Hashing.XxHash64();
        var buf = ArrayPool<byte>.Shared.Rent(1 << 20);
        try
        {
            int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                hasher.Append(buf.AsSpan(0, n));
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buf);
        }
        return hasher.GetCurrentHashAsUInt64();
    }

    private void AddProgress(ActiveFile active, int bytes)
    {
        Interlocked.Add(ref _bytesDone, bytes);
        Interlocked.Add(ref active.Done, bytes);
    }

    private void ReportError(string path, string message)
    {
        Interlocked.Increment(ref _errors);
        _events.Enqueue(new FileDoneEvent { Path = path, IsError = true, Error = message });
    }

    private void ReportSkip(string path)
    {
        Interlocked.Increment(ref _skipped);
        _events.Enqueue(new FileDoneEvent { Path = path, IsSkipped = true });
    }

    private void ReportRename(string path, long size)
    {
        Interlocked.Increment(ref _renamed);
        _events.Enqueue(new FileDoneEvent { Path = path, IsRename = true, Size = size });
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(Long(path))) File.Delete(Long(path)); } catch { }
    }

    /// <summary>Deletes the files/dirs created by a run (used after a hard cancel, with user confirmation).</summary>
    public static void DeleteCreated(IReadOnlyCollection<string> files, IReadOnlyCollection<string> dirs)
    {
        foreach (var f in files) TryDelete(f);
        foreach (var d in dirs.OrderByDescending(x => x.Length))
            try { if (Directory.Exists(Long(d))) Directory.Delete(Long(d), false); } catch { }
    }

    private static void TryDeleteEmptyTree(string root)
    {
        try
        {
            foreach (var d in Directory.EnumerateDirectories(Long(root), "*", SearchOption.AllDirectories)
                         .OrderByDescending(p => p.Length))
                try { Directory.Delete(d, false); } catch { }
            try { Directory.Delete(Long(root), false); } catch { }
        }
        catch { }
    }

    private static bool IsSameVolume(string a, string b) =>
        string.Equals(Path.GetPathRoot(Path.GetFullPath(a)), Path.GetPathRoot(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    private static bool IsSamePath(string a, string b) =>
        string.Equals(Long(a).TrimEnd('\\'), Long(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

    private static int GetSectorSize(string path)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(path)) ?? "C:\\";
        return SectorCache.GetOrAdd(root, r =>
        {
            try
            {
                if (NativeIo.GetDiskFreeSpaceW(r, out _, out uint bytesPerSector, out _, out _) && bytesPerSector > 0)
                    return (int)bytesPerSector;
            }
            catch { }
            return 4096;
        });
    }

    private static Microsoft.Win32.SafeHandles.SafeFileHandle Open(string path, uint access, uint disposition, uint flags)
    {
        var h = NativeIo.CreateFileW(Long(path), access,
            NativeIo.FILE_SHARE_READ | NativeIo.FILE_SHARE_WRITE | NativeIo.FILE_SHARE_DELETE,
            IntPtr.Zero, disposition, flags | NativeIo.FILE_ATTRIBUTE_NORMAL, IntPtr.Zero);
        if (h.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateFile: " + path);
        return h;
    }

    /// <summary>Prefixes the path for long-path (MAX_PATH+) support.</summary>
    internal static string Long(string path)
    {
        if (path.StartsWith(@"\\?\")) return path;
        var full = Path.GetFullPath(path);
        return full.StartsWith(@"\\") ? @"\\?\UNC\" + full[2..] : @"\\?\" + full;
    }
}
