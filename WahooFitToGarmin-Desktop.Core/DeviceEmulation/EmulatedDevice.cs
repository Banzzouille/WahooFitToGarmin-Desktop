using System.IO.Compression;

using Dynastream.Fit;

using IoFile = System.IO.File;

namespace WahooFitToGarmin_Desktop.Core.DeviceEmulation
{
    /// <summary>
    /// The user's own Garmin device, as read from an activity it recorded.
    /// </summary>
    /// <remarks>
    /// Garmin Connect names the recording device only when the serial number
    /// belongs to a device registered on the account: a model alone, or a model
    /// with a foreign serial number, shows no device at all. So the identity is
    /// taken from a file the user's own device wrote rather than from a list.
    /// </remarks>
    /// <param name="ProductId">The FIT Garmin product identifier.</param>
    /// <param name="SerialNumber">The device's unit identifier.</param>
    /// <param name="SoftwareVersion">Firmware version times one hundred, as the
    /// file creator message stores it, or null when the file did not say.</param>
    public sealed record EmulatedDevice(ushort ProductId, uint SerialNumber, ushort? SoftwareVersion)
    {
        public string DisplayName =>
            $"{ProductName(ProductId)} (serial {SerialNumber})";

        private static string ProductName(ushort id) =>
            typeof(GarminProduct).GetFields()
                .FirstOrDefault(f => f.IsLiteral && f.GetRawConstantValue() is ushort value && value == id)
                ?.Name
            ?? $"Garmin product {id}";

        /// <summary>
        /// Reads the device from a FIT activity, or from the zip Garmin Connect
        /// exports it in.
        /// </summary>
        /// <exception cref="InvalidOperationException">The file is not an
        /// activity recorded by a Garmin device.</exception>
        public static EmulatedDevice ReadFrom(string path)
        {
            List<Mesg> messages;
            try
            {
                messages = FitCodec.Decode(ReadFitBytes(path));
            }
            catch (Exception ex) when (ex is not InvalidOperationException)
            {
                throw new InvalidOperationException($"{Path.GetFileName(path)} could not be read as a FIT file", ex);
            }

            var fileId = messages.FirstOrDefault(m => m.Num == MesgNum.FileId) is { } id ? new FileIdMesg(id) : null;
            if (fileId?.GetManufacturer() != Manufacturer.Garmin
                || fileId.GetGarminProduct() is not { } product
                || fileId.GetSerialNumber() is not { } serial
                || serial == 0)
            {
                throw new InvalidOperationException(
                    $"{Path.GetFileName(path)} was not recorded by a Garmin device");
            }

            var creator = messages.FirstOrDefault(m => m.Num == MesgNum.FileCreator) is { } c
                ? new FileCreatorMesg(c).GetSoftwareVersion()
                : null;

            return new EmulatedDevice(product, serial, creator);
        }

        private static byte[] ReadFitBytes(string path)
        {
            if (!string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase))
            {
                return IoFile.ReadAllBytes(path);
            }

            using var zip = ZipFile.OpenRead(path);
            var entry = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".fit", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"{Path.GetFileName(path)} contains no FIT file");

            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
    }
}
