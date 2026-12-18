using System.Runtime.Versioning;
using System.Security;

using Microsoft.Win32;

namespace WahooFitToGarmin_Desktop.Core.Platform
{
    /// <summary>
    /// Starts the application when the user signs in, for this user only and
    /// without elevation.
    /// </summary>
    public interface IAutostart
    {
        /// <summary>Whether a registration exists, wherever it points.</summary>
        bool IsEnabled { get; }

        /// <summary>Registers the running application, replacing any older registration.</summary>
        void Enable();

        /// <summary>Removes the registration and leaves nothing behind.</summary>
        void Disable();
    }

    /// <summary>
    /// A launch agent in the user's library, run once at login.
    /// </summary>
    /// <remarks>
    /// Goes through <c>open</c> so the application starts as an application,
    /// with its bundle, rather than as a bare process launchd would own.
    /// </remarks>
    public sealed class LaunchAgentAutostart : IAutostart
    {
        public const string Label = "com.banzzouille.wahoofittogarmin";

        private readonly string _agentPath;
        private readonly string _application;

        public LaunchAgentAutostart(string agentPath, string application)
        {
            _agentPath = agentPath;
            _application = application;
        }

        /// <summary>The agent for the running application, in the user's library.</summary>
        public static LaunchAgentAutostart ForCurrentUser() => new(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", Label + ".plist"),
            RunningApplication());

        public bool IsEnabled => File.Exists(_agentPath);

        public void Enable()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_agentPath)!);
            File.WriteAllText(_agentPath, $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
                <plist version="1.0">
                <dict>
                    <key>Label</key>
                    <string>{Label}</string>
                    <key>ProgramArguments</key>
                    <array>
                        <string>/usr/bin/open</string>
                        <string>{SecurityElement.Escape(_application)}</string>
                    </array>
                    <key>RunAtLoad</key>
                    <true/>
                </dict>
                </plist>
                """);
        }

        public void Disable() => File.Delete(_agentPath);

        /// <summary>The enclosing <c>.app</c> bundle, or the executable when run outside one.</summary>
        private static string RunningApplication()
        {
            var macOs = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
            var bundle = macOs.Parent?.Parent;
            return bundle is not null && bundle.Name.EndsWith(".app", StringComparison.Ordinal)
                ? bundle.FullName
                : Environment.ProcessPath!;
        }
    }

    /// <summary>
    /// A value under the user's Run key, the per-user startup list Windows
    /// shows in Task Manager.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public sealed class RunKeyAutostart : IAutostart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "WahooFitToGarmin";

        public bool IsEnabled
        {
            get
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is not null;
            }
        }

        public void Enable()
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
        }

        public void Disable()
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
