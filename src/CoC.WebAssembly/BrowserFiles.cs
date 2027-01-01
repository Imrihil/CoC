using Microsoft.JSInterop;

namespace CoC.WebAssembly;

/// <summary>
/// The files of the games live in the memory of the page. This keeps a copy of each in the browser's database
/// (storage.js) and brings them back when the page is opened again. Other tabs of the app are told of every change and
/// take it over, so that none of them writes an older game over a newer one.
/// </summary>
internal sealed class BrowserFiles(IJSRuntime js, string folder, ILogger<BrowserFiles> logger) : IDisposable
{
    // the calls return at once: the database takes the file in on its own
    private readonly IJSInProcessRuntime _js = (IJSInProcessRuntime)js;
    private DotNetObjectReference<BrowserFiles>? _self;
    private bool _lost;

    /// <summary>The browser has refused to keep a file.</summary>
    public event Action? Failed;

    /// <summary>Another tab has written or removed files, which are now here too.</summary>
    public event Action? ChangedElsewhere;

    /// <summary>Puts back the files kept in the browser.</summary>
    public async Task RestoreAsync()
    {
        _self = DotNetObjectReference.Create(this);
        try
        {
            foreach (var file in await _js.InvokeAsync<StoredFile[]>("cocStorage.load", _self))
            {
                Apply(file);
            }
        }
        catch (JSException e)
        {
            Lose(e.Message);
        }
    }

    /// <summary>A file has been written or removed: the browser is given it as it is now.</summary>
    public void Touched(string path)
    {
        var key = Path.GetRelativePath(folder, path).Replace('\\', '/');
        try
        {
            _js.InvokeVoid("cocStorage.put", key, File.Exists(path) ? File.ReadAllBytes(path) : null);
        }
        catch (JSException e)
        {
            Lose(e.Message);
        }
    }

    [JSInvokable]
    public void WriteFailed(string why) => Lose(why);

    [JSInvokable]
    public void TakeOver(StoredFile[] changed)
    {
        foreach (var file in changed)
        {
            Apply(file);
        }

        ChangedElsewhere?.Invoke();
    }

    public void Dispose() => _self?.Dispose();

    // told once: everything written after the first failure goes the same way
    private void Lose(string why)
    {
        logger.LogError("The browser does not keep the games: {Why}", why);
        if (!_lost)
        {
            _lost = true;
            Failed?.Invoke();
        }
    }

    // a file with no content is one that was removed
    private void Apply(StoredFile file)
    {
        var path = Path.Combine(folder, file.Path);
        if (file.Data is null)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, file.Data);
    }

    internal sealed record StoredFile(string Path, byte[]? Data);
}
