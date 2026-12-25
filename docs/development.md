# Development

Study Timer is a C# and WPF app. It has no dependencies, and you don't need Visual Studio or a .NET SDK: the build uses the C# compiler that is part of Windows 10 and 11.

## Build and test

```
build.cmd
```

This runs the tests, stops if one fails, and creates:

| File | What it is |
| --- | --- |
| `dist\StudyTimer.exe` | The app, which also works without installing |
| `dist\StudyTimerSetup.exe` | The installer, with the app inside it |
| `dist\Tests.exe` | The tests |

To try the app without touching your own history, give it another folder:

```
dist\StudyTimer.exe C:\Temp\study-test
```

That compiler only supports C# 5, so newer syntax such as `$"{text}"` and `?.` doesn't work.

## Where things are

| Path | What it holds |
| --- | --- |
| `src/Core.cs` | The clock, saving and loading, and reading missed time. No user interface, so the tests cover it. |
| `src/App.cs` | The app's windows and the taskbar request |
| `src/DoNotDisturb.cs` | Turning Do not disturb on and putting it back |
| `src/Installer.cs` | Copying files, shortcuts and Windows' list of installed apps |
| `src/Setup.cs` | The installer's window and the uninstaller |
| `src/*.xaml` | Window layouts. `Theme.xaml` has the colours and controls they share. |
| `src/Product.cs` | Name, version and app id |
| `tests/Tests.cs` | The tests |
| `assets/logo.svg` | The logo |

## Things worth knowing

- **The clock adds up small steps** instead of subtracting the start time from the end time. Any step longer than 30 seconds is dropped, which is how sleep is left out.
- **Saving replaces the whole file** with a finished copy, so a crash can't leave half a history behind. If saving fails, nothing in memory changes and the user can try again.
- **The session in progress** is written to `in-progress.csv` every 10 seconds. If that file exists when the app starts, the last run was cut short and the session is recovered.
- **Taskbar pinning** has to be requested by the app, not the installer. Windows only allows it when the app is in front and has a Start menu shortcut with the same app id (`Product.AppId`). Just after the shortcut is created Windows can refuse or return an error, so the app retries for 15 seconds before it explains how to pin by hand. See [Microsoft's documentation](https://learn.microsoft.com/windows/apps/develop/windows-integration/pin-to-taskbar).
- **Do not disturb** has no documented switch for ordinary apps. Microsoft's [FocusSessionManager](https://learn.microsoft.com/uwp/api/windows.ui.shell.focussessionmanager) only works for apps that Microsoft has given a token. The app uses the internal `IQuietHoursSettings` interface behind Windows' own button instead, as [described by Rafael Rivera](https://gist.github.com/riverar/085d98ffb1343e92225a10817109b2e3). A future version of Windows may remove it, in which case the tick box disappears and everything else keeps working. A file named `do-not-disturb-on` marks that the app turned it on, so that it can be put back after a crash.

## Change the logo

Edit `assets/logo.svg`, then recreate the icon and build again:

```
powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1
build.cmd
```

The script understands rectangles and stroked paths, which is all the logo uses.

## Release a version

1. Change `Version` in `src/Product.cs` and add the version to `CHANGELOG.md`.
2. Run `build.cmd`.
3. Commit, push, and create a GitHub release with a tag such as `v1.1.0`.
4. Attach `StudyTimerSetup.exe` and `StudyTimer.exe` from `dist`.
