using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Avalonia.Threading;

using Microsoft.Extensions.Logging;

using WahooFitToGarmin_Desktop.Core.Platform;

namespace WahooFitToGarmin.UI.Services.Platform;

/// <summary>
/// Native Windows notifications, as a balloon on the application's tray icon.
/// </summary>
/// <remarks>
/// Windows 10 and 11 show a tray balloon as a toast, with the application's
/// name and icon, without the Windows Runtime projection the toast API needs.
///
/// The tray icon belongs to Avalonia, which registers it on its own message
/// window and does not expose either. Both are read here: the window through
/// reflection, the icon identifier because this application has exactly one.
/// A click on the balloon reaches that window, which Avalonia ignores, so the
/// window procedure is wrapped to catch it.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed unsafe class WindowsTrayNotifier : INotifier
{
    private const uint NimModify = 0x1;
    private const int NifInfo = 0x10;
    private const int NiifUser = 0x4;
    private const int GwlpWndProc = -4;

    // Avalonia's tray callback message, and the first identifier it hands out.
    // shortcut: tied to Avalonia's internals, check them when upgrading Avalonia.
    private const uint TrayMessage = 0x0400 + 1024;
    private const int TrayIconId = 1;
    private const int BalloonUserClick = 0x0400 + 5;

    private static Action? s_activated;
    private static IntPtr s_previousProcedure;

    private readonly ILogger<WindowsTrayNotifier> _logger;
    private IntPtr _window;
    private bool _initialised;

    public WindowsTrayNotifier(ILogger<WindowsTrayNotifier> logger, Action activated)
    {
        _logger = logger;
        s_activated = activated;
    }

    public void Notify(string title, string body)
    {
        _logger.LogInformation("{Title}: {Body}", title, body);

        // The window procedure can only be wrapped from the thread that owns it.
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                Deliver(title, body);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The notification for {Body} could not be shown", body);
            }
        });
    }

    private void Deliver(string title, string body)
    {
        if (!_initialised)
        {
            _initialised = true;
            _window = TrayWindow();
            if (_window == IntPtr.Zero)
            {
                _logger.LogError("The tray icon's window was not found, so notifications only go to the log");
                return;
            }

            s_previousProcedure = SetWindowLongPtrW(
                _window,
                GwlpWndProc,
                (IntPtr)(delegate* unmanaged<IntPtr, uint, IntPtr, IntPtr, IntPtr>)&WindowProcedure);
        }

        if (_window == IntPtr.Zero)
        {
            return;
        }

        var data = new NotifyIconData
        {
            Size = Marshal.SizeOf<NotifyIconData>(),
            Window = _window,
            Id = TrayIconId,
            Flags = NifInfo,
            Info = body,
            InfoTitle = title,
            InfoFlags = NiifUser,
        };

        if (!Shell_NotifyIconW(NimModify, ref data))
        {
            _logger.LogError("Windows refused the notification for {Body}", body);
        }
    }

    private static IntPtr TrayWindow()
    {
        var platform = Type.GetType("Avalonia.Win32.Win32Platform, Avalonia.Win32");
        var instance = platform?.GetProperty("Instance", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null);
        return instance?.GetType().GetProperty("Handle", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(instance) as IntPtr? ?? IntPtr.Zero;
    }

    [UnmanagedCallersOnly]
    private static IntPtr WindowProcedure(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == TrayMessage && (int)(lParam & 0xFFFF) == BalloonUserClick)
        {
            try
            {
                s_activated?.Invoke();
            }
            catch (Exception)
            {
                // Nothing may escape into the window procedure.
            }
        }

        return CallWindowProcW(s_previousProcedure, window, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int Size;
        public IntPtr Window;
        public int Id;
        public int Flags;
        public int CallbackMessage;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public int State;
        public int StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public int TimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public int InfoFlags;
        public Guid Item;
        public IntPtr BalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint message, ref NotifyIconData data);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowLongPtrW(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern IntPtr CallWindowProcW(IntPtr previous, IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
