using Microsoft.VisualStudio.TestTools.UnitTesting;

using WahooFitToGarmin_Desktop.Core.Platform;

namespace WahooFitToGarmin.Tests;

[TestClass]
public sealed class AutostartTests
{
    private string _folder = null!;
    private string _agent = null!;

    [TestInitialize]
    public void Setup()
    {
        _folder = Path.Combine(Path.GetTempPath(), "wftg-autostart", Guid.NewGuid().ToString("n"));
        _agent = Path.Combine(_folder, "LaunchAgents", LaunchAgentAutostart.Label + ".plist");
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [TestMethod]
    public void EnablingTwiceLeavesOneRegistrationForTheLatestPath()
    {
        new LaunchAgentAutostart(_agent, "/Applications/Old & Gone.app").Enable();
        var autostart = new LaunchAgentAutostart(_agent, "/Applications/Wahoo Fit To Garmin.app");
        autostart.Enable();

        Assert.IsTrue(autostart.IsEnabled);
        Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(_agent)!).Length);
        var plist = File.ReadAllText(_agent);
        StringAssert.Contains(plist, "<string>/Applications/Wahoo Fit To Garmin.app</string>");
        Assert.IsFalse(plist.Contains("Old"), "the stale path is replaced");
    }

    [TestMethod]
    public void DisablingLeavesNothingBehind()
    {
        var autostart = new LaunchAgentAutostart(_agent, "/Applications/Wahoo Fit To Garmin.app");
        autostart.Enable();
        autostart.Disable();
        autostart.Disable();

        Assert.IsFalse(autostart.IsEnabled);
        Assert.IsFalse(File.Exists(_agent));
    }

    [TestMethod]
    public void ThePathIsEscapedForThePropertyList()
    {
        new LaunchAgentAutostart(_agent, "/Applications/A & B.app").Enable();

        StringAssert.Contains(File.ReadAllText(_agent), "<string>/Applications/A &amp; B.app</string>");
    }
}
