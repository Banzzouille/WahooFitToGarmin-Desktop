# device-emulation Specification

## Purpose
Present an uploaded activity as recorded by a Garmin device the user owns, so Garmin Connect credits it like one of that device's own activities.

## Requirements

### Requirement: Device emulation is opt-in

The application SHALL NOT alter uploaded activity files unless the user has explicitly enabled device emulation. The feature SHALL be disabled by default, including for users upgrading from a version that did not have it.

#### Scenario: Disabled by default on a fresh installation

- **WHEN** the application is installed and started for the first time
- **THEN** device emulation is off and uploaded bytes are identical to the file's content

#### Scenario: Disabled by default after an upgrade

- **WHEN** a user upgrades from a version without this feature
- **THEN** device emulation is off and their uploads are unchanged

#### Scenario: Enabling takes effect on the next upload

- **WHEN** the user enables emulation and a new activity is detected
- **THEN** that activity is uploaded with the emulated device identity

#### Scenario: Disabling takes effect on the next upload

- **WHEN** the user disables emulation
- **THEN** subsequent uploads carry the file's original device identity

### Requirement: The device is read from an activity the user's own Garmin device recorded

The application SHALL let the user choose an activity file recorded by their own Garmin device, either a FIT file or the archive Garmin Connect exports, and SHALL read from it the product, the serial number and, when present, the software version. It SHALL refuse a file not recorded by a Garmin device. It SHALL NOT offer a list of models to pick from.

#### Scenario: A Garmin activity sets the device

- **WHEN** the user chooses a FIT file recorded by their Garmin watch
- **THEN** the settings show that watch's model and serial number

#### Scenario: A Garmin Connect export is accepted as is

- **WHEN** the user chooses the archive Garmin Connect exports for an activity
- **THEN** the device is read from the FIT file inside it

#### Scenario: A file from another manufacturer is refused

- **WHEN** the user chooses an activity recorded by a Wahoo unit
- **THEN** the application says the file was not recorded by a Garmin device and keeps the previous choice

#### Scenario: The chosen device is persisted

- **WHEN** the user chooses a device and restarts the application
- **THEN** the same device is still chosen

### Requirement: The recording device's identity is the chosen device's

The application SHALL write the chosen device's serial number into the file identification and the creator device record, and its software version into the creator record. Model names, descriptors and versions left by the original recording device SHALL be removed from every device record.

#### Scenario: The serial number is the chosen device's

- **WHEN** an emulated activity is produced
- **THEN** the file identification and the creator device record carry the chosen device's serial number

#### Scenario: No trace of the original model name remains

- **WHEN** an emulated activity is produced from a Wahoo file
- **THEN** no device record names the Wahoo unit or its sensors by product name

### Requirement: An unusable device selection degrades to no emulation

When emulation is enabled but no device has been chosen, the application SHALL upload the file unchanged, SHALL log the condition, and SHALL NOT fail the upload.

#### Scenario: Upload proceeds without emulation

- **WHEN** emulation is enabled and no device has been chosen
- **THEN** the activity is uploaded with its original content and the upload is not reported as a failure

#### Scenario: The condition is visible

- **WHEN** an upload proceeds without emulation for this reason
- **THEN** the log states that emulation was skipped and why

### Requirement: The emulated device identity is written consistently

When emulation applies, the application SHALL present the activity as recorded by the selected device: every statement of manufacturer and product in the file SHALL name Garmin and the selected model.

#### Scenario: The file identity states the selected device

- **WHEN** an emulated activity is produced
- **THEN** its file identification reports Garmin as the manufacturer and the selected model as the product

#### Scenario: Every device record agrees

- **WHEN** an emulated activity is produced
- **THEN** every device information record in it reports the same manufacturer and product as the file identification

#### Scenario: The file creator states the chosen device's software

- **WHEN** an emulated activity is produced from a file that had no file creator message and the chosen device's software version is known
- **THEN** the produced file has one, right after the file identification, with that version

### Requirement: What identifies a sensor is preserved

The application SHALL preserve everything that identifies an individual sensor: its serial number, its device index, its device type and its source type. Only the manufacturer and product, and the names and versions removed above, SHALL change.

#### Scenario: A sensor keeps its own serial number

- **WHEN** the source activity contains a power meter with its own serial number
- **THEN** that serial number is unchanged in the produced file

#### Scenario: A sensor keeps its type

- **WHEN** the source activity records a device as a power meter
- **THEN** the produced file still records it as a power meter, with the same device index

### Requirement: Activity timing is never altered

The application SHALL NOT change the activity's creation time or any timestamp within the file. Emulation changes who recorded the activity, never when.

#### Scenario: Creation time is preserved

- **WHEN** an emulated activity is produced
- **THEN** its creation time is identical to the source file's

#### Scenario: Record timestamps are preserved

- **WHEN** an emulated activity is produced
- **THEN** every timestamp in the activity's data is identical to the source

### Requirement: Performance values are not fabricated

The application SHALL NOT inject training load, training effect, recovery time, or any other computed physiological value into the file.

#### Scenario: No computed values are written

- **WHEN** an emulated activity is produced
- **THEN** any performance summary values it contains are those the source file already carried

### Requirement: The user is told what emulation does not guarantee

The interface SHALL state, alongside the setting, that selecting a device does not by itself produce recovery time or training load. It SHALL convey that the service applies its own calculations and that some metrics depend on the user's device syncing afterwards.

#### Scenario: Limits are stated where the feature is enabled

- **WHEN** the user views the emulation settings
- **THEN** the interface states that recovery time and training load depend on the service's own processing and on the user's device syncing, not on this setting alone

#### Scenario: The feature is not described as a guarantee

- **WHEN** the wording of the emulation settings is reviewed
- **THEN** it does not claim that enabling emulation will produce recovery time
