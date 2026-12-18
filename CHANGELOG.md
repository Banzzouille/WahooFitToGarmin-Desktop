# Changelog

## 2.0.0 (beta)

A rewrite: same job, now on Windows and macOS.

### New

- **macOS**, Apple Silicon and Intel, alongside Windows.
- **No .NET to install**: each download carries what it needs.
- **Device emulation** (optional): uploads appear in Garmin Connect as recorded
  by your own Garmin device, so they count towards training load. Choose any
  activity your device recorded (a `.fit` or a Garmin Connect `.zip` export).
- **Runs in the background**: closing the window keeps the folder watched; the
  tray (Windows) or menu bar (macOS) icon brings it back or quits.
- **Native notifications** when a new file is detected; click to open the app.
- **Start when I sign in**: a setting, instead of a shortcut to place by hand.
- **Log files** in the app's data folder, kept for 7 days.
- **About page**: a short how-to and links.

### Changed

- New interface, light and dark themes following the system.
- A file already uploaded is never uploaded twice, even if it reappears.
- Coming from 1.x: your watched folder and options are kept. Enter your Garmin
  password again.

### Known limitations

- **Garmin sign-in is unchanged from 1.x**: the password is stored in clear
  text in the settings file, and accounts with two-step verification are not
  supported. The new sign-in, which keeps only a token, is planned for a later
  release.
- The app is not signed by an Apple or Microsoft developer account: macOS and
  Windows warn on first launch.
- Only Wahoo files have been tested, though any `.fit` file should work.
