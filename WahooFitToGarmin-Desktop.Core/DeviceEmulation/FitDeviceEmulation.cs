using Dynastream.Fit;

using Microsoft.Extensions.Logging;

using WahooFitToGarmin_Desktop.Core.Activities;

using IoFile = System.IO.File;

namespace WahooFitToGarmin_Desktop.Core.DeviceEmulation
{
    /// <summary>
    /// Presents an activity as recorded by the user's own Garmin device.
    /// </summary>
    /// <remarks>
    /// The file identification message and every device information record
    /// name the device; the creator record also carries its serial number and
    /// firmware version, and a file creator record is added when the source has
    /// none. Wahoo's model names and the sensors' firmware versions are removed,
    /// as a Garmin device would not have written them. Everything else is passed
    /// through: timestamps, device indexes and types, sensor serial numbers,
    /// records, laps, sessions, and the messages the decoder does not recognise.
    ///
    /// That shape was tested by hand against Garmin Connect: the same ride with
    /// the Wahoo serial number showed no recording device, with the serial
    /// number of a watch registered on the account it showed that watch.
    /// </remarks>
    public sealed class FitDeviceEmulation : IActivityTransformation
    {
        private readonly IEmulationSettings _settings;
        private readonly ILogger _logger;

        public FitDeviceEmulation(IEmulationSettings settings, ILogger logger)
        {
            _settings = settings;
            _logger = logger;
        }

        public byte[] Apply(byte[] content, string fileName)
        {
            var device = _settings.SelectedDevice;

            if (!_settings.IsEnabled)
            {
                return content;
            }

            if (device is null)
            {
                // Switched on before a device was chosen. Uploading unchanged is
                // better than failing the activity.
                _logger.LogWarning(
                    "Device emulation is enabled but no device has been chosen; {FileName} is uploaded unchanged",
                    fileName);

                return content;
            }

            List<Mesg> messages;
            try
            {
                messages = FitCodec.Decode(content);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"{fileName} could not be read as a FIT file", ex);
            }

            if (!IsActivity(messages))
            {
                _logger.LogInformation(
                    "{FileName} is not an activity; device emulation does not apply and it is uploaded unchanged",
                    fileName);

                return content;
            }

            var rewritten = 0;

            foreach (var message in messages)
            {
                if (message.Num == MesgNum.FileId)
                {
                    ApplyToFileId(message, device);
                    rewritten++;
                }
                else if (message.Num == MesgNum.DeviceInfo)
                {
                    ApplyToDeviceInfo(message, device);
                    rewritten++;
                }
            }

            var added = 0;
            if (device.SoftwareVersion is { } version && !messages.Any(m => m.Num == MesgNum.FileCreator))
            {
                var creator = new FileCreatorMesg();
                creator.SetSoftwareVersion(version);
                messages.Insert(messages.FindIndex(m => m.Num == MesgNum.FileId) + 1, creator);
                added++;
            }

            var produced = FitCodec.Encode(messages);

            Verify(content, produced, device, added, fileName);

            _logger.LogInformation(
                "{FileName} presented as {Device}, {Count} identity records rewritten",
                fileName,
                device.DisplayName,
                rewritten);

            return produced;
        }

        private static bool IsActivity(IEnumerable<Mesg> messages)
        {
            var fileId = messages.FirstOrDefault(m => m.Num == MesgNum.FileId);

            return fileId is not null && new FileIdMesg(fileId).GetType() == Dynastream.Fit.File.Activity;
        }

        /// <remarks>
        /// The creation timestamp is deliberately left alone: it is the
        /// activity's identity in the service.
        /// </remarks>
        private static void ApplyToFileId(Mesg message, EmulatedDevice device)
        {
            // Removed before being set again, so it is written with the
            // device's own field definition rather than the source's.
            Remove(message, FileIdMesg.FieldDefNum.SerialNumber);

            var fileId = new FileIdMesg(message);

            fileId.SetManufacturer(Manufacturer.Garmin);
            fileId.SetProduct(device.ProductId);
            fileId.SetGarminProduct(device.ProductId);
            fileId.SetSerialNumber(device.SerialNumber);

            CopyInto(message, fileId);
        }

        /// <remarks>
        /// Every record, sensors included. What identifies an individual sensor —
        /// its serial number, index, device type and source type — is untouched,
        /// so the file still says which power meter was present.
        /// </remarks>
        private static void ApplyToDeviceInfo(Mesg message, EmulatedDevice device)
        {
            Remove(message, DeviceInfoMesg.FieldDefNum.ProductName);
            Remove(message, DeviceInfoMesg.FieldDefNum.Descriptor);
            Remove(message, DeviceInfoMesg.FieldDefNum.HardwareVersion);
            Remove(message, DeviceInfoMesg.FieldDefNum.SoftwareVersion);

            var isCreator = new DeviceInfoMesg(message).GetDeviceIndex() == DeviceIndex.Creator;
            if (isCreator)
            {
                Remove(message, DeviceInfoMesg.FieldDefNum.SerialNumber);
            }

            var info = new DeviceInfoMesg(message);

            info.SetManufacturer(Manufacturer.Garmin);
            info.SetProduct(device.ProductId);
            info.SetGarminProduct(device.ProductId);

            if (isCreator)
            {
                info.SetSerialNumber(device.SerialNumber);
                if (device.SoftwareVersion is { } version)
                {
                    info.SetSoftwareVersion(version / 100f);
                }
            }

            CopyInto(message, info);
        }

        private static void Remove(Mesg message, byte fieldNumber)
        {
            if (message.GetField(fieldNumber) is { } field)
            {
                message.RemoveField(field);
            }
        }

        /// <summary>
        /// Copies the typed message's fields back onto the original, so that
        /// developer fields and anything the typed view does not model survive.
        /// </summary>
        private static void CopyInto(Mesg target, Mesg source)
        {
            foreach (var field in source.Fields)
            {
                target.SetField(field);
            }
        }

        /// <summary>
        /// Decodes what was produced and checks it before it goes anywhere.
        /// </summary>
        /// <remarks>
        /// Silent corruption is the characteristic failure of rewriting files, so
        /// this runs on every transformation rather than only in tests. The files
        /// are small enough that the cost does not matter.
        /// </remarks>
        private static void Verify(byte[] source, byte[] produced, EmulatedDevice device, int added, string fileName)
        {
            List<Mesg> before, after;

            try
            {
                before = FitCodec.Decode(source);
                after = FitCodec.Decode(produced);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"the file produced for {fileName} could not be read back", ex);
            }

            if (before.Count + added != after.Count)
            {
                throw new InvalidOperationException(
                    $"the file produced for {fileName} has {after.Count} messages where {before.Count + added} were expected");
            }

            var lostUnknown = before.Count(m => m.Name == "unknown") - after.Count(m => m.Name == "unknown");
            if (lostUnknown != 0)
            {
                throw new InvalidOperationException(
                    $"the file produced for {fileName} lost {lostUnknown} messages the decoder does not recognise");
            }

            var identity = after.FirstOrDefault(m => m.Num == MesgNum.FileId);
            if (identity is null
                || new FileIdMesg(identity).GetProduct() != device.ProductId
                || new FileIdMesg(identity).GetSerialNumber() != device.SerialNumber)
            {
                throw new InvalidOperationException(
                    $"the file produced for {fileName} does not report {device.DisplayName}");
            }
        }
    }
}
