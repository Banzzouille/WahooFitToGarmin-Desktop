using System.Reflection;

using CommunityToolkit.Mvvm.Input;

using Microsoft.Extensions.Options;

using WahooFitToGarmin.UI.Models;
using WahooFitToGarmin.UI.Services;

using WahooFitToGarmin_Desktop.Core.DeviceEmulation;
using WahooFitToGarmin_Desktop.Core.Platform;
using WahooFitToGarmin_Desktop.Core.Settings;

namespace WahooFitToGarmin.UI.ViewModels;

/// <summary>
/// The settings page.
/// </summary>
/// <remarks>
/// Every value reads and writes straight through the settings store, which
/// persists on change. Nothing here needs the application restarted.
/// </remarks>
public sealed class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsStore _settings;
    private readonly IFolderPicker _folderPicker;
    private readonly IFilePicker _filePicker;
    private readonly IAutostart _autostart;
    private readonly ThemeService _theme;
    private readonly AppConfig _appConfig;

    public SettingsViewModel(
        ISettingsStore settings,
        IFolderPicker folderPicker,
        IFilePicker filePicker,
        IAutostart autostart,
        ThemeService theme,
        IOptions<AppConfig> appConfig)
    {
        _settings = settings;
        _folderPicker = folderPicker;
        _filePicker = filePicker;
        _autostart = autostart;
        _theme = theme;
        _appConfig = appConfig.Value;

        SelectFolderCommand = new AsyncRelayCommand(SelectFolderAsync);
        ChooseDeviceCommand = new AsyncRelayCommand(ChooseDeviceAsync);
        OpenProjectPageCommand = new RelayCommand(OpenProjectPage);
    }

    public IReadOnlyList<AppTheme> Themes { get; } = Enum.GetValues<AppTheme>();

    public AppTheme SelectedTheme
    {
        get => _theme.Current;
        set
        {
            if (value == _theme.Current)
            {
                return;
            }

            _theme.Set(value);
            OnPropertyChanged();
        }
    }

    public string? WatchedFolder => _settings.Current.WatchedFolder;

    public bool KeepUploadedActivityFile
    {
        get => _settings.Current.KeepUploadedActivityFile;
        set
        {
            if (value == _settings.Current.KeepUploadedActivityFile)
            {
                return;
            }

            _settings.Update(s => s with { KeepUploadedActivityFile = value });
            OnPropertyChanged();
        }
    }

    /// <summary>Read from the system each time, so it shows what will really happen at login.</summary>
    public bool StartAtLogin
    {
        get => _autostart.IsEnabled;
        set
        {
            try
            {
                if (value)
                {
                    _autostart.Enable();
                }
                else
                {
                    _autostart.Disable();
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // Refused: the toggle falls back to the real state below.
            }

            OnPropertyChanged();
        }
    }

    public bool EmulateDevice
    {
        get => _settings.Current.EmulateDevice;
        set
        {
            if (value == _settings.Current.EmulateDevice)
            {
                return;
            }

            _settings.Update(s => s with { EmulateDevice = value });
            OnPropertyChanged();
        }
    }

    public string EmulatedDevice =>
        _settings.Current.EmulatedDevice?.DisplayName ?? "No device chosen yet";

    private string? _deviceError;

    /// <summary>Why the last chosen file was refused, if it was.</summary>
    public string? DeviceError
    {
        get => _deviceError;
        private set => SetProperty(ref _deviceError, value);
    }

    public string? GarminLogin
    {
        get => _settings.Current.GarminLogin;
        set
        {
            if (value == _settings.Current.GarminLogin)
            {
                return;
            }

            _settings.Update(s => s with { GarminLogin = value });
            OnPropertyChanged();
        }
    }

    public string? GarminPassword
    {
        get => _settings.Current.GarminPassword;
        set
        {
            if (value == _settings.Current.GarminPassword)
            {
                return;
            }

            _settings.Update(s => s with { GarminPassword = value });
            OnPropertyChanged();
        }
    }

    /// <remarks>
    /// Read from assembly metadata rather than from the assembly's file path,
    /// which is empty under single-file publishing.
    /// </remarks>
    public string Version =>
        Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion.Split('+')[0]
        ?? "unknown";

    public AsyncRelayCommand SelectFolderCommand { get; }

    public RelayCommand OpenProjectPageCommand { get; }

    public AsyncRelayCommand ChooseDeviceCommand { get; }

    private async Task SelectFolderAsync()
    {
        var chosen = await _folderPicker.PickFolderAsync(_settings.Current.WatchedFolder);
        if (chosen is null)
        {
            // Cancelled: the configured folder is untouched.
            return;
        }

        _settings.Update(s => s with { WatchedFolder = chosen });
        OnPropertyChanged(nameof(WatchedFolder));
    }

    private async Task ChooseDeviceAsync()
    {
        var chosen = await _filePicker.PickFileAsync("Choose an activity recorded by your Garmin device");
        if (chosen is null)
        {
            return;
        }

        try
        {
            var device = WahooFitToGarmin_Desktop.Core.DeviceEmulation.EmulatedDevice.ReadFrom(chosen);
            _settings.Update(s => s with { EmulatedDevice = device });
            DeviceError = null;
            OnPropertyChanged(nameof(EmulatedDevice));
        }
        catch (InvalidOperationException ex)
        {
            DeviceError = ex.Message;
        }
    }

    private void OpenProjectPage()
    {
        if (string.IsNullOrWhiteSpace(_appConfig.GithubUrl))
        {
            return;
        }

        // Works on both platforms: the shell resolves the default browser.
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = _appConfig.GithubUrl,
            UseShellExecute = true,
        });
    }
}
