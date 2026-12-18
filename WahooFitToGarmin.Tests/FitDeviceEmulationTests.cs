using Dynastream.Fit;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

using Moq;

using WahooFitToGarmin_Desktop.Core.DeviceEmulation;

using IoFile = System.IO.File;
using SysDateTime = System.DateTime;

namespace WahooFitToGarmin.Tests;

/// <summary>
/// Exercised against real Wahoo exports. The fixtures are an ELEMNT BOLT ride
/// and the same ride already converted to a Forerunner 910XT by another tool —
/// a conversion the service accepted and credited with an exercise load, which
/// is what this transformation reproduces.
/// </summary>
[TestClass]
public sealed class FitDeviceEmulationTests
{
    private const string WahooExport = "2022-06-21-193152-ELEMNT BOLT 9635-282-0.fit";
    private const string ReferenceConversion = "22 june 2022 fit file changed to xt910.fit";

    private static string FixturePath(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "Wahoo")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory!.FullName, "Wahoo", name);
    }

    private static byte[] Fixture(string name) => IoFile.ReadAllBytes(FixturePath(name));

    private static readonly EmulatedDevice Device = new(GarminProduct.EpixGen2, 1234567890, 1622);

    private static Mock<IEmulationSettings> Settings(bool enabled = true) => Settings(Device, enabled);

    private static Mock<IEmulationSettings> Settings(EmulatedDevice? device, bool enabled = true)
    {
        var mock = new Mock<IEmulationSettings>(MockBehavior.Strict);
        mock.SetupGet(x => x.IsEnabled).Returns(enabled);
        mock.SetupGet(x => x.SelectedDevice).Returns(device);
        return mock;
    }

    private static FitDeviceEmulation Create(Mock<IEmulationSettings> settings) =>
        new(settings.Object, NullLogger.Instance);

    // ------------------------------------------------------------- round trip

    [TestMethod]
    public void RoundTrip_PreservesTheMessageInventory()
    {
        var source = Fixture(WahooExport);

        var messages = FitCodec.Decode(source);
        var back = FitCodec.Decode(FitCodec.Encode(messages));

        Assert.AreEqual(messages.Count, back.Count, "messages were lost or gained");
        CollectionAssert.AreEqual(
            messages.GroupBy(m => m.Num).OrderBy(g => g.Key).Select(g => g.Count()).ToList(),
            back.GroupBy(m => m.Num).OrderBy(g => g.Key).Select(g => g.Count()).ToList(),
            "the mix of message types changed");
    }

    [TestMethod]
    public void RoundTrip_PreservesMessagesTheDecoderDoesNotRecognise()
    {
        // A real export carries hundreds of Wahoo's own message types. A decoder
        // that drops what it does not understand would discard them silently.
        var messages = FitCodec.Decode(Fixture(WahooExport));
        var unknownBefore = messages.Count(m => m.Name == "unknown");

        var back = FitCodec.Decode(FitCodec.Encode(messages));

        Assert.IsTrue(unknownBefore > 0, "the fixture no longer exercises this path");
        Assert.AreEqual(unknownBefore, back.Count(m => m.Name == "unknown"));
    }

    [TestMethod]
    public void RoundTrip_PreservesDeveloperFields()
    {
        var source = Fixture(WahooExport);
        var before = FitCodec.Decode(source).Sum(m => m.DeveloperFields.Count());

        var after = FitCodec.Decode(FitCodec.Encode(FitCodec.Decode(source)))
            .Sum(m => m.DeveloperFields.Count());

        Assert.IsTrue(before > 10_000, "the fixture no longer exercises this path");
        Assert.IsTrue(after >= before, $"developer fields were lost: {before} became {after}");
    }

    // --------------------------------------------------------------- identity

    [TestMethod]
    public void TheProducedFileReportsTheSelectedDevice()
    {
        var produced = Create(Settings()).Apply(Fixture(WahooExport), WahooExport);

        var fileId = new FileIdMesg(FitCodec.Decode(produced).First(m => m.Num == MesgNum.FileId));

        Assert.AreEqual(Manufacturer.Garmin, fileId.GetManufacturer());
        Assert.AreEqual(GarminProduct.EpixGen2, fileId.GetProduct());
        Assert.AreEqual(Device.SerialNumber, fileId.GetSerialNumber());
    }

    [TestMethod]
    public void EveryDeviceRecordReportsTheSelectedDevice()
    {
        var produced = Create(Settings()).Apply(Fixture(WahooExport), WahooExport);

        var records = FitCodec.Decode(produced)
            .Where(m => m.Num == MesgNum.DeviceInfo)
            .Select(m => new DeviceInfoMesg(m))
            .ToList();

        Assert.IsTrue(records.Count > 1, "the fixture no longer exercises this path");
        Assert.IsTrue(
            records.All(r => r.GetManufacturer() == Manufacturer.Garmin),
            "a device record still reports its original manufacturer");
    }

    [TestMethod]
    public void TheCreatorCarriesTheDevicesSerialAndSensorsKeepTheirs()
    {
        var source = Fixture(WahooExport);
        var produced = Create(Settings()).Apply(source, WahooExport);

        static List<(byte? Index, uint? Serial)> Serials(byte[] content) => FitCodec.Decode(content)
            .Where(m => m.Num == MesgNum.DeviceInfo)
            .Select(m => new DeviceInfoMesg(m))
            .Select(d => (d.GetDeviceIndex(), d.GetSerialNumber()))
            .ToList();

        var expected = Serials(source)
            .Select(s => s.Index == DeviceIndex.Creator ? (s.Index, (uint?)Device.SerialNumber) : s)
            .ToList();

        CollectionAssert.AreEqual(expected, Serials(produced));
    }

    [TestMethod]
    public void NoWahooModelNameRemains()
    {
        var produced = Create(Settings()).Apply(Fixture(WahooExport), WahooExport);

        var names = FitCodec.Decode(produced)
            .Where(m => m.Num == MesgNum.DeviceInfo)
            .Select(m => new DeviceInfoMesg(m))
            .Where(d => Named(d.GetProductNameAsString()) || Named(d.GetDescriptorAsString()))
            .ToList();

        // The encoder pads a reused definition with invalid values, which for a
        // string is all zero bytes: absent, as far as a reader is concerned.
        static bool Named(string? value) => !string.IsNullOrEmpty(value?.Trim('\0'));

        Assert.AreEqual(0, names.Count, "a device record still names the Wahoo hardware");
    }

    [TestMethod]
    public void SensorsKeepWhatIdentifiesThem()
    {
        var source = Fixture(WahooExport);
        var produced = Create(Settings()).Apply(source, WahooExport);

        static List<(byte? Index, byte? Type, byte? Source)> Sensors(byte[] content) =>
            FitCodec.Decode(content)
                .Where(m => m.Num == MesgNum.DeviceInfo)
                .Select(m => new DeviceInfoMesg(m))
                .Select(d => (d.GetDeviceIndex(), d.GetDeviceType(), (byte?)d.GetSourceType()))
                .ToList();

        CollectionAssert.AreEqual(Sensors(source), Sensors(produced),
            "a device index, device type or source type changed");
    }

    [TestMethod]
    public void TheActivityTimestampIsUntouched()
    {
        var source = Fixture(WahooExport);
        var produced = Create(Settings()).Apply(source, WahooExport);

        static SysDateTime? Created(byte[] content) =>
            new FileIdMesg(FitCodec.Decode(content).First(m => m.Num == MesgNum.FileId))
                .GetTimeCreated()?.GetDateTime();

        Assert.AreEqual(Created(source), Created(produced), "the activity was moved in time");
    }

    [TestMethod]
    public void AFileCreatorRecordCarriesTheFirmwareVersion()
    {
        var source = Fixture(WahooExport);
        Assert.AreEqual(0, FitCodec.Decode(source).Count(m => m.Num == MesgNum.FileCreator),
            "the fixture no longer exercises this path");

        var produced = FitCodec.Decode(Create(Settings()).Apply(source, WahooExport));

        Assert.AreEqual(MesgNum.FileCreator, produced[1].Num, "the file creator should follow the file identification");
        Assert.AreEqual(Device.SoftwareVersion, new FileCreatorMesg(produced[1]).GetSoftwareVersion());
    }

    [TestMethod]
    public void AnUnknownFirmwareVersionAddsNoFileCreator()
    {
        var produced = Create(Settings(Device with { SoftwareVersion = null })).Apply(Fixture(WahooExport), WahooExport);

        Assert.AreEqual(0, FitCodec.Decode(produced).Count(m => m.Num == MesgNum.FileCreator));
    }

    // ------------------------------------------------------------- preserving

    [TestMethod]
    public void TheRideItselfSurvivesTheTransformation()
    {
        var source = Fixture(WahooExport);
        var produced = Create(Settings()).Apply(source, WahooExport);

        var before = FitCodec.Decode(source);
        var after = FitCodec.Decode(produced);

        Assert.AreEqual(before.Count + 1, after.Count, "only the file creator should be added");
        Assert.AreEqual(
            before.Count(m => m.Num == MesgNum.Record),
            after.Count(m => m.Num == MesgNum.Record),
            "data records were lost");
        Assert.AreEqual(
            before.Count(m => m.Name == "unknown"),
            after.Count(m => m.Name == "unknown"),
            "unrecognised messages were lost");
    }

    [TestMethod]
    public void TheSourceContentIsNotModified()
    {
        var source = Fixture(WahooExport);
        var copy = source.ToArray();

        Create(Settings()).Apply(source, WahooExport);

        CollectionAssert.AreEqual(copy, source, "the transformation mutated its input");
    }

    // ----------------------------------------------------------- pass-through

    [TestMethod]
    public void DisabledEmulationReturnsTheOriginalBytes()
    {
        var source = Fixture(WahooExport);

        var produced = Create(Settings(enabled: false)).Apply(source, WahooExport);

        Assert.AreSame(source, produced);
    }

    [TestMethod]
    public void NoChosenDeviceReturnsTheOriginalBytes()
    {
        var source = Fixture(WahooExport);

        var produced = Create(Settings(null)).Apply(source, WahooExport);

        Assert.AreSame(source, produced);
    }

    // ------------------------------------------------------------- comparison

    [TestMethod]
    public void OurOutputMatchesTheShapeOfTheConversionTheServiceAccepted()
    {
        // The reference file was uploaded and credited with an exercise load.
        // Ours differs from it in which device is named, its serial number, and
        // the file creator record.
        var ours = Create(Settings()).Apply(Fixture(WahooExport), WahooExport);

        var reference = FitCodec.Decode(Fixture(ReferenceConversion));
        var produced = FitCodec.Decode(ours);

        Assert.AreEqual(reference.Count + 1, produced.Count, "message count differs from the accepted conversion");

        var referenceFileId = new FileIdMesg(reference.First(m => m.Num == MesgNum.FileId));
        var producedFileId = new FileIdMesg(produced.First(m => m.Num == MesgNum.FileId));

        Assert.AreEqual(referenceFileId.GetManufacturer(), producedFileId.GetManufacturer());
        Assert.AreEqual(
            referenceFileId.GetTimeCreated()?.GetDateTime(),
            producedFileId.GetTimeCreated()?.GetDateTime());

        Assert.AreEqual(
            reference.Count(m => m.Num == MesgNum.DeviceInfo),
            produced.Count(m => m.Num == MesgNum.DeviceInfo));
    }

    // ------------------------------------------------------------ verification

    [TestMethod]
    public void AnEncoderThatLosesContentIsCaught()
    {
        // Proves the verification verifies. Without a test that damages the
        // output, a check that always passes looks identical to one that works.
        var source = Fixture(WahooExport);
        var messages = FitCodec.Decode(source);

        // Drop a hundred messages, as a broken transformation would.
        var truncated = FitCodec.Encode(messages.Take(messages.Count - 100));

        Assert.ThrowsExactly<InvalidOperationException>(
            () => VerifyLikeTheTransformationDoes(source, truncated),
            "verification accepted an output missing a hundred messages");
    }

    [TestMethod]
    public void AnOutputThatDropsUnrecognisedMessagesIsCaught()
    {
        var source = Fixture(WahooExport);
        var messages = FitCodec.Decode(source);

        // Exactly what a decoder that ignores what it does not model would do.
        var stripped = FitCodec.Encode(messages.Where(m => m.Name != "unknown"));

        Assert.ThrowsExactly<InvalidOperationException>(
            () => VerifyLikeTheTransformationDoes(source, stripped),
            "verification accepted an output with Wahoo's own messages removed");
    }

    [TestMethod]
    public void AnOutputThatIsNotAFitFileAtAllIsCaught()
    {
        var source = Fixture(WahooExport);

        Assert.ThrowsExactly<InvalidOperationException>(
            () => VerifyLikeTheTransformationDoes(source, [1, 2, 3, 4]),
            "verification accepted something that is not a FIT file");
    }

    /// <summary>
    /// Runs the transformation's own verification, reached through a
    /// transformation whose encoding step has been replaced by the caller's
    /// bytes.
    /// </summary>
    private static void VerifyLikeTheTransformationDoes(byte[] source, byte[] produced)
    {
        var method = typeof(FitDeviceEmulation).GetMethod(
            "Verify",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;

        try
        {
            method.Invoke(null, [source, produced, Device, 0, WahooExport]);
        }
        catch (System.Reflection.TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw ex.InnerException;
        }
    }

    [TestMethod]
    public void AFailingTransformationThrowsRatherThanReturningDamagedBytes()
    {
        // Not a FIT file at all: the transformation must refuse rather than
        // hand something unusable to the uploader.
        var notAFitFile = System.Text.Encoding.UTF8.GetBytes("this is not an activity");

        Assert.ThrowsExactly<InvalidOperationException>(
            () => Create(Settings()).Apply(notAFitFile, "broken.fit"));
    }

    [TestMethod]
    public void NoPerformanceValueIsAddedOrModified()
    {
        var source = Fixture(WahooExport);
        var produced = Create(Settings()).Apply(source, WahooExport);

        static List<string> SessionFields(byte[] content) => FitCodec.Decode(content)
            .Where(m => m.Num == MesgNum.Session)
            .SelectMany(m => m.Fields.Select(f => $"{f.Num}={f.GetValue(0)}"))
            .ToList();

        CollectionAssert.AreEqual(
            SessionFields(source), SessionFields(produced),
            "the session summary was altered");
    }

    // ------------------------------------------------------- non-activity file

    /// <summary>
    /// Builds a valid FIT file that is not an activity — a settings file, as a
    /// device would write. No such fixture was supplied, and constructing one is
    /// more honest than skipping the path.
    /// </summary>
    private static byte[] BuildNonActivityFile()
    {
        var fileId = new FileIdMesg();
        fileId.SetType(Dynastream.Fit.File.Settings);
        fileId.SetManufacturer(Manufacturer.WahooFitness);
        fileId.SetProduct(31);
        fileId.SetSerialNumber(2519185680);
        fileId.SetTimeCreated(new Dynastream.Fit.DateTime(SysDateTime.UtcNow));

        return FitCodec.Encode([fileId]);
    }

    [TestMethod]
    public void ANonActivityFileIsRecognisedAsSuch()
    {
        var content = BuildNonActivityFile();

        var type = new FileIdMesg(FitCodec.Decode(content).First(m => m.Num == MesgNum.FileId)).GetType();

        Assert.AreNotEqual(Dynastream.Fit.File.Activity, type, "the fixture is not what this test needs");
    }

    [TestMethod]
    public void ANonActivityFilePassesThroughUnchanged()
    {
        // A course, a workout or a settings export is a FIT file, but emulating
        // a recording device for it makes no sense. It is not an error either.
        var content = BuildNonActivityFile();

        var produced = Create(Settings()).Apply(content, "settings.fit");

        Assert.AreSame(content, produced, "a non-activity file was rewritten");
    }

    [TestMethod]
    public void ANonActivityFileKeepsItsOriginalManufacturer()
    {
        var content = BuildNonActivityFile();

        var produced = Create(Settings()).Apply(content, "settings.fit");
        var fileId = new FileIdMesg(FitCodec.Decode(produced).First(m => m.Num == MesgNum.FileId));

        Assert.AreEqual(Manufacturer.WahooFitness, fileId.GetManufacturer());
    }

    [TestMethod]
    public void TheSourceIsUntouchedWhenTheTransformationFails()
    {
        var source = System.Text.Encoding.UTF8.GetBytes("this is not an activity");
        var copy = source.ToArray();

        try
        {
            Create(Settings()).Apply(source, "broken.fit");
        }
        catch (InvalidOperationException)
        {
        }

        CollectionAssert.AreEqual(copy, source, "the transformation mutated its input while failing");
    }
}
