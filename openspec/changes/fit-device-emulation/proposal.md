## Why

Activities uploaded from a Wahoo device arrive in Garmin Connect as third-party data. Garmin does not compute training load, training status, or recovery time for activities that did not come from one of its own devices or a certified partner, so a user who rides with Wahoo hardware but tracks their training on Garmin Connect sees an incomplete picture. The application currently uploads the file's bytes untouched, so there is nothing in the pipeline that could change that.

Rewriting the device identity inside the file before upload is what makes Garmin treat the activity as its own — and it is the feature that motivated this entire modernization.

## What Changes

- Add an optional transformation that rewrites the device identity inside the activity file before upload: the manufacturer and the product, in the file identifier and in every device information record.
- **Read the device from an activity the user's own Garmin device recorded** (a FIT file or a Garmin Connect export archive): its model, serial number and software version are written into the file. There is no list of models. This reverses an intermediate version that offered a catalogue and kept the Wahoo serial: Garmin Connect accepted those files and credited exercise load, but named no recording device; only the serial of a watch registered on the account made it appear (design D5b).
- Keep the feature **off by default**. An upgrading user's behaviour is unchanged until they opt in.
- Leave the file on disk untouched. Only the uploaded bytes are transformed.
- Produce a structurally valid file: every message the transformation does not target is preserved, the checksum is recomputed, and the result decodes cleanly.
- Refuse to upload rather than upload a corrupted file. If the transformation fails, the activity is reported as failed and the source file is retained.
- State the limits in the interface, not only in the documentation. Exercise load is confirmed to appear on a converted file, and the chosen watch is shown as the recording device when its own serial number is used (D5b). Recovery time was not observed, on a file three years old, and recovery time is a forward-looking figure the watch computes from recent training, so an old activity could not have produced one. Load is demonstrated; recovery time is untested, and the interface says so rather than implying both.

This change plugs into the transformation step that `extract-platform-agnostic-core` created for it. No pipeline restructuring is required.

## Capabilities

### New Capabilities

- `device-emulation`: which devices can be emulated, what the application writes into the file and what it leaves alone, the opt-in behaviour, and what the user is told about what the service will and will not compute.
- `fit-file-integrity`: the guarantees the transformation must preserve — a valid, decodable file, untargeted content unchanged, a correct checksum, and the source file on disk left alone.

### Modified Capabilities

None. `activity-watch-pipeline` already requires a transformation step and specifies that an empty set uploads the original bytes; this change supplies a member of that set without changing what the pipeline guarantees.

## Impact

**Core library — new**
- FIT decode, patch, and encode implementation satisfying the transformation abstraction
- Reading the device identity (product, serial number, software version) from a Garmin activity file or export archive

**Core library — modified**
- The typed settings object gains the emulation toggle and the chosen device

**Desktop project — modified**
- The settings page gains a file picker to choose an activity from the user's device, and the explanatory text about what the service computes

**Dependencies**
- Added: `Garmin.FIT.Sdk`, the official FIT software development kit. It targets .NET Standard 2.0, so it is consumable from the core library without a platform constraint, and it has no dependencies of its own.

**Users**
- Activities can be presented to Garmin Connect as coming from the user's own Garmin device.
- Doing so requires choosing one activity that device recorded, and nothing else.
- Nothing changes for users who leave the feature off.
- Emulated activities appear in Garmin Connect attributed to the user's device, provided it is registered on their account.

**Honesty constraint**
The feature must not be presented as guaranteeing recovery time. Exercise load is
demonstrated; recovery time is not. The application states what it changes in the
file and what depends on the service's own processing, so that a user whose
recovery time does not appear understands why rather than filing it as a defect.

**Downstream changes**
`avalonia-ui-port` ports the new settings fields. `documentation-overhaul` documents the feature, including its limits.
