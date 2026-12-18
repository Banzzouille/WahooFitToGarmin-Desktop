# Wahoo Fit To Garmin

A desktop app for Windows and macOS that uploads the activity files your Wahoo
device exports to Garmin Connect, automatically. It works with any watch, bike
computer or app that produces `.fit` files, not only Wahoo.

## Why

I used Garmin devices for a long time, then switched to a Wahoo bike computer
after my Edge 1030 died. There is no bridge from the Wahoo app to Garmin Connect.
I sync everything with Strava, but I use Garmin Connect to track the distance
done on each bike and its components, and I didn't want to copy every activity
by hand.

## How it works

The app watches a folder. Every `.fit` file that lands there is uploaded to your
Garmin Connect account. The Wahoo app can export each ride to Dropbox, and the
Dropbox client puts it in a folder on your computer, so the whole chain runs on
its own.

Nothing in the app is specific to Wahoo: any `.fit` activity file dropped in the
folder is uploaded, whatever device recorded it (Coros, Suunto, Polar, Hammerhead,
Bryton, a phone app…). Only the automatic export to Dropbox described below is
Wahoo's; with another brand, get its `.fit` files into the folder your own way.
So far only Wahoo files have been tested. Don't feed it files your Garmin device
already synced, or they will show up twice.

Optionally, the app can present each activity as recorded by your own Garmin
device (see [Device emulation](#device-emulation)).

## What you need

- A Dropbox account and the [Dropbox client](https://www.dropbox.com/downloading)
  on your computer.
- Windows (x64) or macOS (Apple Silicon or Intel). No .NET installation is
  needed: the app ships with its runtime.

## Step by step

### 1. Export from the Wahoo app to Dropbox

In the Wahoo app: Profile → Connected Apps → Dropbox, and sign in with your
Dropbox account.

![DropBox-Wahoo-App.jpg](https://i.postimg.cc/mknWL7pb/Drop-Box-Wahoo-App.jpg)

Each new activity is then sent to Dropbox. To send past activities, use
"Send training" in the history tab.

### 2. Install the app

Download the zip for your system from the
[Releases](https://github.com/Banzzouille/WahooFitToGarmin-Desktop/releases) page:

- `WahooFitToGarmin-<version>-win-x64.zip` for Windows
- `WahooFitToGarmin-<version>-osx-arm64.zip` for Macs with Apple Silicon
- `WahooFitToGarmin-<version>-osx-x64.zip` for Intel Macs

The app is free and not signed with a paid Apple or Microsoft developer
certificate, so both systems warn you the first time you open it. This is
expected; here is how to get past it once.

**Windows**: unzip it anywhere and start `WahooFitToGarmin.exe`. If SmartScreen
shows "Windows protected your PC", click "More info", then "Run anyway".

**macOS**: unzip it and move `Wahoo Fit To Garmin.app` to Applications. Open it
once: macOS refuses. Go to System Settings → Privacy & Security, scroll down and
click "Open Anyway", then confirm. If macOS instead says the app "is damaged",
run this in Terminal, then open it again:

```sh
xattr -dr com.apple.quarantine "/Applications/Wahoo Fit To Garmin.app"
```

### 3. Set it up

Open the Settings tab:

- **Watched folder**: the folder where Dropbox puts the Wahoo files.
- **Garmin Connect**: your Garmin email and password.
- **Device emulation**: optional, see below.

- **Start when I sign in**: optional, starts the app with your session.

Changes apply immediately, no restart needed. Closing the window keeps the app
running in the background; use the tray icon to show it again or quit.

When a new file shows up in the folder, the app shows a system notification.
Click it to bring the window back. On macOS, allow notifications the first time
you are asked.

## Device emulation

Garmin Connect computes training load only for activities recorded by a Garmin
device. With device emulation on, the app rewrites the identity of each activity
before uploading it, so Garmin Connect treats it as recorded by your own device.

Click "Choose an activity from your device…" and pick an activity your Garmin
watch or bike computer recorded: a `.fit` file, or the `.zip` you get from
"Export Original" in Garmin Connect. The app reads the model, serial number and
firmware version from it.

- Garmin Connect only shows the recording device when it is one registered on
  your account. A made-up or foreign serial number is not enough.
- The activity data (time, distance, power, heart rate…) is not changed.
- What Garmin recomputes on its side is decided by Garmin and may change.

### Changing the device

To present your activities as recorded by another device, for example a bike
computer instead of a watch, click "Choose an activity from your device…" again
and pick an activity that device recorded. Untick device emulation to upload
the files as they are.

The new choice applies to the next uploads only. Activities already uploaded
keep the device they were sent with. To send one again with the new device:

1. Delete the activity in Garmin Connect.
2. Quit the app and replace the content of
   `Configurations/ProcessedActivities.json` (see [Your data](#your-data)) with
   `[]`. The app remembers every file it has sent and skips it otherwise.
   This makes it re-send every file still in the watched folder.
3. Start the app and drop the file into the watched folder again.

## Your data

Data is stored in:

- Windows: `%LOCALAPPDATA%\WahooFitToGarmin_Desktop`
- macOS: `~/Library/Application Support/WahooFitToGarmin_Desktop`

Settings are in the `Configurations` folder, logs in `Logs`. Log files roll every
day and once a file reaches 10 MB; the seven most recent are kept.

**Your Garmin password is saved in the settings file in clear text.** If you
don't accept this, don't use this app.

## Star History

<a href="https://www.star-history.com/?repos=Banzzouille%2FWahooFitToGarmin-Desktop&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=Banzzouille/WahooFitToGarmin-Desktop&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=Banzzouille/WahooFitToGarmin-Desktop&type=date&legend=top-left" />
   <img alt="Star History Chart" src="https://api.star-history.com/chart?repos=Banzzouille/WahooFitToGarmin-Desktop&type=date&legend=top-left" />
 </picture>
</a>

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).
