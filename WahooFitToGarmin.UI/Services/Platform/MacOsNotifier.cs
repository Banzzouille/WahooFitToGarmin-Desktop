using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Avalonia.Threading;

using Microsoft.Extensions.Logging;

using WahooFitToGarmin_Desktop.Core.Platform;

namespace WahooFitToGarmin.UI.Services.Platform;

/// <summary>
/// Native macOS notifications through the user notification framework.
/// </summary>
/// <remarks>
/// Called through the Objective-C runtime directly, as <see cref="MacOsDockVisibility"/>
/// does, because no notification package has a macOS backend worth its
/// dependencies.
///
/// The framework only works from an application bundle: run from the build
/// output, there is no bundle identifier and asking for the notification centre
/// raises an Objective-C exception that would end the process. So without one,
/// notifications stay in the log. macOS may also refuse them from an ad-hoc
/// signed bundle; that refusal is logged and nothing else depends on delivery.
/// </remarks>
[SupportedOSPlatform("macos")]
public sealed unsafe class MacOsNotifier : INotifier
{
    private const string ObjC = "/usr/lib/libobjc.dylib";
    private const string UserNotifications = "/System/Library/Frameworks/UserNotifications.framework/UserNotifications";

    private const nint AuthorizationAlert = 1 << 2;
    private const nint PresentListAndBanner = (1 << 3) | (1 << 4);

    // The framework calls back into static methods, so what they need is static too.
    private static Action? s_activated;
    private static ILogger? s_logger;

    private readonly ILogger<MacOsNotifier> _logger;
    private IntPtr _center;
    private IntPtr _addCompleted;
    private bool _initialised;

    public MacOsNotifier(ILogger<MacOsNotifier> logger, Action activated)
    {
        _logger = logger;
        s_logger = logger;
        s_activated = activated;

        // Asked at start, so the permission prompt does not swallow the first notification.
        Dispatcher.UIThread.Post(() => Run(() => { }, "start"));
    }

    public void Notify(string title, string body)
    {
        _logger.LogInformation("{Title}: {Body}", title, body);

        // The framework's objects are autoreleased: the user interface thread
        // has the pool that collects them, a watcher thread has none.
        Dispatcher.UIThread.Post(() => Run(() => Deliver(title, body), body));
    }

    private void Run(Action action, string body)
    {
        try
        {
            if (!_initialised)
            {
                _initialised = true;
                _center = CreateCenter();
            }

            if (_center != IntPtr.Zero)
            {
                action();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The notification for {Body} could not be shown", body);
        }
    }

    private void Deliver(string title, string body)
    {

        var content = Send(Send(Class("UNMutableNotificationContent"), Sel("alloc")), Sel("init"));
        Send(content, Sel("setTitle:"), NsString(title));
        Send(content, Sel("setBody:"), NsString(body));

        var request = Send(
            Class("UNNotificationRequest"),
            Sel("requestWithIdentifier:content:trigger:"),
            NsString(Guid.NewGuid().ToString()),
            content,
            IntPtr.Zero);
        Send(_center, Sel("addNotificationRequest:withCompletionHandler:"), request, _addCompleted);
        Send(content, Sel("release"));
    }

    private IntPtr CreateCenter()
    {
        NativeLibrary.Load(UserNotifications);

        var bundle = Send(Class("NSBundle"), Sel("mainBundle"));
        if (Send(bundle, Sel("bundleIdentifier")) == IntPtr.Zero)
        {
            _logger.LogWarning("Not running from the application bundle, so notifications only go to the log");
            return IntPtr.Zero;
        }

        var center = Send(Class("UNUserNotificationCenter"), Sel("currentNotificationCenter"));

        // Without a delegate macOS hides notifications while the application is
        // in front, and a click on one would not reach the application.
        var type = objc_allocateClassPair(Class("NSObject"), "WahooFitToGarminNotificationDelegate", 0);
        class_addMethod(
            type,
            Sel("userNotificationCenter:willPresentNotification:withCompletionHandler:"),
            (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr, void>)&WillPresent,
            "v@:@@@?");
        class_addMethod(
            type,
            Sel("userNotificationCenter:didReceiveNotificationResponse:withCompletionHandler:"),
            (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr, void>)&DidReceive,
            "v@:@@@?");
        objc_registerClassPair(type);

        // Never released: the centre holds its delegate weakly.
        Send(center, Sel("setDelegate:"), Send(Send(type, Sel("alloc")), Sel("init")));

        _addCompleted = GlobalBlock((IntPtr)(delegate* unmanaged<IntPtr, IntPtr, void>)&AddCompleted);
        Send(
            center,
            Sel("requestAuthorizationWithOptions:completionHandler:"),
            AuthorizationAlert,
            GlobalBlock((IntPtr)(delegate* unmanaged<IntPtr, byte, IntPtr, void>)&AuthorizationCompleted));

        return center;
    }

    [UnmanagedCallersOnly]
    private static void WillPresent(IntPtr self, IntPtr selector, IntPtr center, IntPtr notification, IntPtr completion)
    {
        try
        {
            ((delegate* unmanaged<IntPtr, nint, void>)Invoke(completion))(completion, PresentListAndBanner);
        }
        catch (Exception ex)
        {
            s_logger?.LogError(ex, "A notification could not be presented");
        }
    }

    [UnmanagedCallersOnly]
    private static void DidReceive(IntPtr self, IntPtr selector, IntPtr center, IntPtr response, IntPtr completion)
    {
        try
        {
            s_activated?.Invoke();
            ((delegate* unmanaged<IntPtr, void>)Invoke(completion))(completion);
        }
        catch (Exception ex)
        {
            s_logger?.LogError(ex, "A notification click could not be handled");
        }
    }

    [UnmanagedCallersOnly]
    private static void AuthorizationCompleted(IntPtr block, byte granted, IntPtr error)
    {
        if (granted == 0)
        {
            s_logger?.LogWarning("macOS did not allow notifications: {Reason}", Describe(error));
        }
    }

    [UnmanagedCallersOnly]
    private static void AddCompleted(IntPtr block, IntPtr error)
    {
        if (error != IntPtr.Zero)
        {
            s_logger?.LogError("macOS refused the notification: {Reason}", Describe(error));
        }
    }

    private static string Describe(IntPtr error) =>
        error == IntPtr.Zero
            ? "turned off in System Settings"
            : Marshal.PtrToStringUTF8(Send(Send(error, Sel("localizedDescription")), Sel("UTF8String"))) ?? "unknown";

    /// <summary>
    /// A block literal the runtime treats as global: never copied, never freed.
    /// Kept for the life of the process, like the callbacks it carries.
    /// </summary>
    private static IntPtr GlobalBlock(IntPtr invoke)
    {
        var descriptor = (long*)NativeMemory.Alloc(16);
        descriptor[0] = 0;
        descriptor[1] = 32;

        var block = (byte*)NativeMemory.Alloc(32);
        *(IntPtr*)block = NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.dylib"), "_NSConcreteGlobalBlock");
        *(int*)(block + 8) = 1 << 28;
        *(int*)(block + 12) = 0;
        *(IntPtr*)(block + 16) = invoke;
        *(long**)(block + 24) = descriptor;
        return (IntPtr)block;
    }

    private static IntPtr Invoke(IntPtr block) => *(IntPtr*)((byte*)block + 16);

    private static IntPtr NsString(string value)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(value);
        try
        {
            return Send(Class("NSString"), Sel("stringWithUTF8String:"), utf8);
        }
        finally
        {
            Marshal.FreeCoTaskMem(utf8);
        }
    }

    private static IntPtr Class(string name) => objc_getClass(name);

    private static IntPtr Sel(string name) => sel_registerName(name);

    [DllImport(ObjC)]
    private static extern IntPtr objc_getClass(string name);

    [DllImport(ObjC)]
    private static extern IntPtr sel_registerName(string name);

    [DllImport(ObjC)]
    private static extern IntPtr objc_allocateClassPair(IntPtr superclass, string name, nint extraBytes);

    [DllImport(ObjC)]
    private static extern void objc_registerClassPair(IntPtr type);

    [DllImport(ObjC)]
    private static extern bool class_addMethod(IntPtr type, IntPtr selector, IntPtr implementation, string types);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr a);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr a, IntPtr b);

    [DllImport(ObjC, EntryPoint = "objc_msgSend")]
    private static extern IntPtr Send(IntPtr receiver, IntPtr selector, IntPtr a, IntPtr b, IntPtr c);
}
