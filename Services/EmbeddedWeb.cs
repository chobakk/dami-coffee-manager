using System.Reflection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace CafeDami.Services;

/// <summary>
/// Serves the web files (css, js, fonts) from inside DamiCafe.exe, so the release is a single file.
/// The release build embeds the published wwwroot as resources named "web/&lt;path&gt;".
/// </summary>
public sealed class EmbeddedWeb : IFileProvider
{
    readonly Assembly _asm = typeof(EmbeddedWeb).Assembly;
    readonly Dictionary<string, string> _map;
    readonly DateTimeOffset _stamp = File.GetLastWriteTimeUtc(Environment.ProcessPath ?? AppContext.BaseDirectory);

    public EmbeddedWeb()
    {
        _map = _asm.GetManifestResourceNames().Where(n => n.StartsWith("web/") || n.StartsWith("web\\"))
            .ToDictionary(n => n[4..].Replace('\\', '/'), n => n, StringComparer.OrdinalIgnoreCase);
    }

    public bool HasFiles => _map.Count > 0;

    public IFileInfo GetFileInfo(string subpath)
    {
        var key = subpath.TrimStart('/');
        return _map.TryGetValue(key, out var res) ? new Entry(_asm, res, Path.GetFileName(key), _stamp) : new NotFoundFileInfo(subpath);
    }

    public IDirectoryContents GetDirectoryContents(string subpath) => NotFoundDirectoryContents.Singleton;
    public IChangeToken Watch(string filter) => NullChangeToken.Singleton;

    sealed class Entry(Assembly asm, string res, string name, DateTimeOffset stamp) : IFileInfo
    {
        public bool Exists => true;
        public long Length { get; } = asm.GetManifestResourceStream(res)!.Length;
        public string? PhysicalPath => null;
        public string Name => name;
        public DateTimeOffset LastModified => stamp;
        public bool IsDirectory => false;
        public Stream CreateReadStream() => asm.GetManifestResourceStream(res)!;
    }
}
