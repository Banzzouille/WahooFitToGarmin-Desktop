using System.Reflection;

namespace WahooFitToGarmin.UI.ViewModels;

public sealed class AboutViewModel : ViewModelBase
{
    public string Version { get; } =
        "Version " + (typeof(AboutViewModel).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            .Split('+')[0] ?? "unknown");
}
