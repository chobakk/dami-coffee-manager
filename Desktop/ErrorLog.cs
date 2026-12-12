using System.IO;
using Microsoft.Extensions.Logging;

namespace CafeDami.Desktop;

/// <summary>Writes errors (for example a failing page) to %LOCALAPPDATA%\Dami\error.log, since the desktop app has no console.</summary>
sealed class ErrorLogProvider : ILoggerProvider
{
    static readonly object Gate = new();
    public static string FilePath => Path.Combine(Program.DataDir, "error.log");

    public ILogger CreateLogger(string category) => new FileLogger(category);
    public void Dispose() { }

    sealed class FileLogger(string category) : ILogger
    {
        public IDisposable? BeginScope<T>(T state) where T : notnull => null;
        public bool IsEnabled(LogLevel level) => level >= LogLevel.Error;
        public void Log<T>(LogLevel level, EventId id, T state, Exception? ex, Func<T, Exception?, string> fmt)
        {
            if (!IsEnabled(level)) return;
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Program.DataDir);
                    var f = new FileInfo(FilePath);
                    if (f.Exists && f.Length > 2_000_000) f.Delete();
                    File.AppendAllText(FilePath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {level} {category}\n{fmt(state, ex)}\n{ex}\n\n");
                }
            }
            catch { }
        }
    }
}
