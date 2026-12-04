using Microsoft.JSInterop;

namespace StrongholdTracker.Web;

/// <summary>Browser features used by the app: localStorage and the clipboard.</summary>
public sealed class BrowserServices
{
    private const string WorldKeyPrefix = "strongholdtracker.world.";
    private readonly IJSInProcessRuntime _js;

    public BrowserServices(IJSRuntime js)
    {
        _js = (IJSInProcessRuntime)js;
    }

    /// <summary>False if the browser blocks localStorage (e.g. private mode or a sandboxed frame).</summary>
    public bool StorageAvailable => _js.Invoke<bool>("stInterop.storageAvailable");

    /// <summary>All stored world files as JSON strings.</summary>
    public string[] LoadWorldJson() => _js.Invoke<string[]>("stInterop.loadAll", WorldKeyPrefix);

    public bool SaveWorldJson(Guid id, string json) =>
        _js.Invoke<bool>("stInterop.save", WorldKeyPrefix + id.ToString("N"), json);

    public void DeleteWorld(Guid id) => _js.InvokeVoid("stInterop.remove", WorldKeyPrefix + id.ToString("N"));

    public ValueTask<bool> CopyToClipboardAsync(string text) => _js.InvokeAsync<bool>("stInterop.copy", text);
}
