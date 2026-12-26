# Monitor Hub

Control all your screens from one place on Windows: turn them on or off, switch inputs, and change brightness, contrast and volume without reaching for the monitor's buttons.

![Monitor Hub with two monitors: one off, one showing this PC, and saved setups called Work and Home](docs/two-monitors.png)

## Download

Get `MonitorHub.exe` from the [latest release](../../releases/latest) and open it. There's nothing to install.

It needs Windows 11, or Windows 10 version 1803 or later. The app isn't signed, so Windows may warn that it's from an unknown publisher.

## What it does

- **Finds your monitors** and shows them as they sit on your desk.
- **Turns a monitor off for this PC** while leaving it powered, so a laptop can use it with no invisible screen left behind.
- **Switches inputs**, such as DisplayPort to HDMI.
- **Saves setups** to bring back in one click, from the tray, or with Ctrl+Alt+1 to 9.
- **Turns every screen off while the PC keeps running**, so downloads carry on. Move the mouse or press a key to bring them back. It can lock the PC too.
- **Undoes bigger changes** after 15 seconds unless you choose to keep them.

It handles more than two monitors, and follows Windows' light or dark theme. These are pretend ones from the demo:

![Monitor Hub showing five demo monitors](docs/screenshot.png)

## Themes

Pick one in Settings. **Match Windows**, **Light** and **Dark** keep it simple. The rest don't:

| Overdrive | Kawaii, with Moni-chan |
| --- | --- |
| ![Overdrive theme](docs/themes/overdrive.png) | ![Kawaii theme](docs/themes/kawaii.png) |

| RGB Gaming | Synthwave |
| --- | --- |
| ![RGB Gaming theme](docs/themes/rgb.png) | ![Synthwave theme](docs/themes/synthwave.png) |

| Terminal | Deep Sea |
| --- | --- |
| ![Terminal theme](docs/themes/terminal.png) | ![Deep Sea theme](docs/themes/sea.png) |

These have moving backgrounds and some flashes. You can turn animations off in Settings, and they pause while you use another window.

## If a monitor shows "On/off only"

Inputs, brightness, contrast and volume use a standard called DDC/CI. If a monitor isn't answering:

1. Turn on DDC/CI in the monitor's own menu.
2. Plug it straight into the PC. Docks, adapters and some cables block the commands.
3. Press **Check again**.

Some screens, especially TVs, don't support it. On/off still works, because Windows handles that.

If you ever lose a screen, press Windows+P and choose **Extend**.

## Reporting a problem

Open an issue with your monitor's model, how it's connected, and a screenshot of the window.

## Building it

No extra tools are needed. It uses the compiler that comes with Windows:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

| File | What's in it |
| --- | --- |
| `App.cs` | The window, tray icon and start-up |
| `Core.cs` | Saved setups, undo, safety checks and the screens-off rules |
| `RealScreens.cs` | Talking to Windows and real monitors |
| `Demo.cs` | Pretend monitors and the logic tests |
| `Theme.xaml` | How the controls look |
| `Themes.cs` | Theme colours, backgrounds and effects |
| `Mascot.cs` | How Moni-chan moves and reacts |
| `art/` | Pictures of Moni-chan and the sea creatures |

To try it without touching your monitors, run `MonitorHub.exe --demo`. To run the tests, which also use pretend monitors:

```powershell
.\MonitorHub.exe --selftest "$PWD\logic-results.txt"
.\MonitorHub.exe --uitest "$PWD\window-results.txt"
```

## Privacy

Monitor Hub doesn't use the internet. Settings are kept in `%APPDATA%\MonitorHub`.

## Licence

The code is under the [MIT licence](LICENSE). The pictures in `art/` were made with Canva's AI image generator and aren't covered by it.
