using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IslandEditor.Core.Common;

/// <summary>
/// Keeps the diagnostics sessions folder bounded. Only direct child session folders that carry a diagnostics
/// marker are considered, and the current session is never removed. User projects and save data live elsewhere
/// and are not touched.
/// </summary>
internal static class DiagnosticsRetention
{
    internal const int KeepSessions = 8;

    internal const long SizeCapBytes = 256L * 1024 * 1024;

    internal sealed record Result(int RemovedSessions, int RemovedFiles, long RemovedBytes, int FailedSessions, int KeptSessions, long RemainingBytes)
    {
        internal string Summary
        {
            get
            {
                string removed = ((RemovedSessions == 0)
                    ? "nothing removed"
                    : $"{RemovedSessions} old session(s) removed: {RemovedFiles:N0} file(s), {FormatBytes(RemovedBytes)}");
                string failed = ((FailedSessions == 0) ? string.Empty : $"; {FailedSessions} session(s) could not be removed");
                return $"{removed}; {KeptSessions} session(s), {FormatBytes(RemainingBytes)} kept (limits: {KeepSessions} sessions / {SizeCapBytes / (1024 * 1024)} MB){failed}";
            }
        }
    }

    private sealed class SessionFolder(string path, long bytes, int files, DateTime lastWriteUtc, bool isCurrent)
    {
        public string Path { get; } = path;

        public long Bytes { get; } = bytes;

        public int Files { get; } = files;

        public DateTime LastWriteUtc { get; } = lastWriteUtc;

        public bool IsCurrent { get; } = isCurrent;

        public string Name => System.IO.Path.GetFileName(Path);
    }

    internal static Result Apply(string sessionsRoot, string currentSession, int keepSessions = KeepSessions, long sizeCapBytes = SizeCapBytes)
    {
        if (string.IsNullOrWhiteSpace(sessionsRoot) || !Directory.Exists(sessionsRoot))
        {
            return new Result(0, 0, 0L, 0, 0, 0L);
        }
        string root = System.IO.Path.GetFullPath(sessionsRoot);
        string current = System.IO.Path.GetFullPath(currentSession);
        string[] directories;
        try
        {
            directories = Directory.GetDirectories(root);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return new Result(0, 0, 0L, 1, 0, 0L);
        }
        List<SessionFolder> sessions = new List<SessionFolder>();
        foreach (string directory in directories)
        {
            string path = System.IO.Path.GetFullPath(directory);
            if (!string.Equals(System.IO.Path.GetDirectoryName(path), root, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            bool isCurrent = string.Equals(path, current, StringComparison.OrdinalIgnoreCase);
            if (!isCurrent && !LooksLikeSessionFolder(path))
            {
                continue;
            }
            (long Bytes, int Files) size = Measure(path);
            DateTime lastWriteUtc;
            try
            {
                lastWriteUtc = Directory.GetLastWriteTimeUtc(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                lastWriteUtc = DateTime.MinValue;
            }
            sessions.Add(new SessionFolder(path, size.Bytes, size.Files, lastWriteUtc, isCurrent));
        }
        sessions.Sort(delegate(SessionFolder left, SessionFolder right)
        {
            int order = right.LastWriteUtc.CompareTo(left.LastWriteUtc);
            return ((order != 0) ? order : string.Compare(right.Name, left.Name, StringComparison.OrdinalIgnoreCase));
        });
        HashSet<string> keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < sessions.Count; i++)
        {
            if (i < Math.Max(1, keepSessions) || sessions[i].IsCurrent)
            {
                keep.Add(sessions[i].Path);
            }
        }
        int removedSessions = 0;
        int removedFiles = 0;
        int failedSessions = 0;
        long removedBytes = 0L;
        HashSet<string> removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (SessionFolder session in sessions.Where((SessionFolder session) => !keep.Contains(session.Path)))
        {
            if (TryDelete(session, current))
            {
                removed.Add(session.Path);
                removedSessions++;
                removedFiles += session.Files;
                removedBytes += session.Bytes;
            }
            else
            {
                failedSessions++;
            }
        }
        List<SessionFolder> survivors = sessions.Where((SessionFolder session) => !removed.Contains(session.Path)).ToList();
        HashSet<string> undeletable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            long totalBytes = survivors.Where((SessionFolder session) => !undeletable.Contains(session.Path)).Sum((SessionFolder session) => session.Bytes);
            if (totalBytes <= sizeCapBytes)
            {
                break;
            }
            SessionFolder? victim = survivors.Where((SessionFolder session) => !session.IsCurrent && !undeletable.Contains(session.Path))
                .OrderBy((SessionFolder session) => session.LastWriteUtc)
                .ThenBy((SessionFolder session) => session.Name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
            if (victim == null)
            {
                break;
            }
            if (TryDelete(victim, current))
            {
                survivors.Remove(victim);
                removedSessions++;
                removedFiles += victim.Files;
                removedBytes += victim.Bytes;
            }
            else
            {
                failedSessions++;
                undeletable.Add(victim.Path);
            }
        }
        long remainingBytes = survivors.Sum((SessionFolder session) => session.Bytes);
        return new Result(removedSessions, removedFiles, removedBytes, failedSessions, survivors.Count, remainingBytes);
    }

    private static bool LooksLikeSessionFolder(string path)
    {
        if (!System.IO.Path.GetFileName(path).StartsWith("session-", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        if (Directory.Exists(System.IO.Path.Combine(path, "logs")))
        {
            return true;
        }
        return File.Exists(System.IO.Path.Combine(path, "README.md")) || File.Exists(System.IO.Path.Combine(path, "summary.md")) || File.Exists(System.IO.Path.Combine(path, "diagnostics.json"));
    }

    private static (long Bytes, int Files) Measure(string path)
    {
        long bytes = 0L;
        int files = 0;
        try
        {
            EnumerationOptions options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            };
            foreach (string file in Directory.EnumerateFiles(path, "*", options))
            {
                try
                {
                    bytes += new FileInfo(file).Length;
                    files++;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
        }
        return (bytes, files);
    }

    private static bool TryDelete(SessionFolder session, string current)
    {
        if (session.IsCurrent || string.Equals(session.Path, current, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        try
        {
            Directory.Delete(session.Path, recursive: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024L)
        {
            return (bytes / (1024.0 * 1024.0)).ToString("F1") + " MB";
        }
        if (bytes >= 1024L)
        {
            return (bytes / 1024.0).ToString("F1") + " KB";
        }
        return bytes.ToString("N0") + " bytes";
    }
}
