using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

using Microsoft.Extensions.Logging;

using WahooFitToGarmin_Desktop.Core.Platform;

namespace WahooFitToGarmin.UI.Services.Platform;

/// <summary>Dispatches onto the Avalonia user interface thread.</summary>
public sealed class AvaloniaUiDispatcher : IUiDispatcher
{
    public bool IsOnUiThread => Dispatcher.UIThread.CheckAccess();

    public void Post(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        Dispatcher.UIThread.Post(action);
    }
}

/// <summary>
/// Folder selection through the platform's own picker.
/// </summary>
/// <remarks>
/// Replaces the Windows Forms dialog, which was the last reason that reference
/// existed. The picker is reached from a top level, so this resolves the active
/// window rather than holding one.
/// </remarks>
public sealed class AvaloniaFolderPicker : IFolderPicker
{
    public async Task<string?> PickFolderAsync(string? initialPath = null)
    {
        var storage = TopLevel.GetTopLevel(MainWindow())?.StorageProvider;
        if (storage is null || !storage.CanPickFolder)
        {
            return null;
        }

        IStorageFolder? start = null;
        if (!string.IsNullOrWhiteSpace(initialPath) && Directory.Exists(initialPath))
        {
            start = await storage.TryGetFolderFromPathAsync(initialPath);
        }

        var chosen = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            AllowMultiple = false,
            SuggestedStartLocation = start,
        });

        return chosen.Count == 0 ? null : chosen[0].TryGetLocalPath();
    }

    private static Window? MainWindow() =>
        Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow
            : null;
}

/// <summary>
/// File selection through the platform's own picker.
/// </summary>
/// <remarks>
/// No type filter: FIT files have no macOS uniform type identifier, and the
/// caller validates what it is given anyway.
/// </remarks>
public sealed class AvaloniaFilePicker : IFilePicker
{
    public async Task<string?> PickFileAsync(string title)
    {
        var storage = Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop
            ? TopLevel.GetTopLevel(desktop.MainWindow)?.StorageProvider
            : null;
        if (storage is null || !storage.CanOpen)
        {
            return null;
        }

        var chosen = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
        });

        return chosen.Count == 0 ? null : chosen[0].TryGetLocalPath();
    }
}

/// <summary>
/// Reports activity to the log only, on platforms without a native notifier.
/// </summary>
/// <remarks>
/// Windows and macOS have their own, <see cref="WindowsTrayNotifier"/> and
/// <see cref="MacOsNotifier"/>. DesktopNotifications was rejected for them: no
/// macOS backend, and a transitive dependency with a high-severity advisory.
/// </remarks>
public sealed class LoggingNotifier : INotifier
{
    private readonly ILogger<LoggingNotifier> _logger;

    public LoggingNotifier(ILogger<LoggingNotifier> logger) => _logger = logger;

    public void Notify(string title, string body) =>
        _logger.LogInformation("{Title}: {Body}", title, body);
}
