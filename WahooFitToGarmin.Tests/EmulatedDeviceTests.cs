using System.IO.Compression;

using Dynastream.Fit;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using WahooFitToGarmin_Desktop.Core.DeviceEmulation;

using IoFile = System.IO.File;

namespace WahooFitToGarmin.Tests;

[TestClass]
public sealed class EmulatedDeviceTests
{
    private string _folder = null!;

    [TestInitialize]
    public void Setup()
    {
        _folder = Path.Combine(Path.GetTempPath(), "wftg-device", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, ushort manufacturer, uint serial)
    {
        var fileId = new FileIdMesg();
        fileId.SetType(Dynastream.Fit.File.Activity);
        fileId.SetManufacturer(manufacturer);
        fileId.SetGarminProduct(GarminProduct.EpixGen2);
        fileId.SetSerialNumber(serial);
        var creator = new FileCreatorMesg();
        creator.SetSoftwareVersion(1622);

        var path = Path.Combine(_folder, name);
        IoFile.WriteAllBytes(path, FitCodec.Encode([fileId, creator]));
        return path;
    }

    [TestMethod]
    public void AGarminActivityYieldsItsDevice()
    {
        var device = EmulatedDevice.ReadFrom(Write("watch.fit", Manufacturer.Garmin, 3411140049));

        Assert.AreEqual(new EmulatedDevice(GarminProduct.EpixGen2, 3411140049, 1622), device);
        StringAssert.StartsWith(device.DisplayName, "EpixGen2");
    }

    [TestMethod]
    public void AGarminConnectExportZipIsReadDirectly()
    {
        var fit = Write("123_ACTIVITY.fit", Manufacturer.Garmin, 3411140049);
        var zip = Path.Combine(_folder, "123.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            archive.CreateEntryFromFile(fit, "123_ACTIVITY.fit");
        }

        Assert.AreEqual(3411140049u, EmulatedDevice.ReadFrom(zip).SerialNumber);
    }

    [TestMethod]
    public void AFileFromAnotherManufacturerIsRefused()
    {
        Assert.ThrowsExactly<InvalidOperationException>(
            () => EmulatedDevice.ReadFrom(Write("wahoo.fit", Manufacturer.WahooFitness, 2519185680)));
    }

    [TestMethod]
    public void SomethingThatIsNotAFitFileIsRefused()
    {
        var path = Path.Combine(_folder, "notes.fit");
        IoFile.WriteAllText(path, "not an activity");

        Assert.ThrowsExactly<InvalidOperationException>(() => EmulatedDevice.ReadFrom(path));
    }
}
