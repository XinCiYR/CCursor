<p align="center">
  <img src="docs/media/icon.png" width="112" alt="CCursor">
</p>

<h1 align="center">CCursor</h1>

<p align="center">
  <b>See exactly where you click.</b><br>
  A colored halo for your Windows cursor.
</p>

<p align="center">
  <a href="README.zh-CN.md">中文说明</a> ·
  <a href="https://github.com/XinCiYR/CCursor/releases/latest/download/CCursor.exe">Download for Windows</a> ·
  <a href="#get-started">Get started</a> ·
  <a href="LICENSE">MIT</a>
</p>

<p align="center">
  <a href="https://github.com/XinCiYR/CCursor/releases/download/v1.10.0/CCursor-clean.mp4"><img src="docs/media/full-demo.webp" width="704" alt="Turning on the cursor halo, adjusting its appearance and using it to select text and copy code"></a>
</p>
<p align="center"><a href="https://github.com/XinCiYR/CCursor/releases/download/v1.10.0/CCursor-clean.mp4">Download demo · 40 seconds · 1080p MP4</a></p>

When you share your screen, a small pointer is easy to lose. CCursor centers a halo on the tip of the arrow. Select text or hover over a link and the halo stays on the click point as the pointer changes shape.

CCursor builds the halo into the Windows cursor itself. It works offline, without mouse hooks or administrator rights, and supports 15 static and two animated cursors.

## Get started

1. Download [CCursor.exe](https://github.com/XinCiYR/CCursor/releases/latest/download/CCursor.exe) for **Windows 11 x64**. Save it somewhere permanent. The executable is unsigned.
2. Run it and look for the yellow ring in the system tray. You may need to open the hidden icons.
3. Left-click the ring and turn on the switch. Right-click to adjust the halo.

The first manual launch adds CCursor to your account’s startup apps. At sign-in it runs in the tray and keeps the halo in its previous state. Disable it in **Settings → Apps → Startup**. The interface uses Simplified Chinese on Chinese Windows installations and English elsewhere.

## Tray controls

| Action | Result |
| --- | --- |
| Left-click | Open the switch. Turn it off to restore the original cursors. |
| Right-click | Adjust size, transparency and color, or open About, Privacy and License. |
| Drag a slider | Preview the change and release to save. You can also choose settings with the halo off. |
| Click the icon beside a slider | Reset that setting. The defaults are 82 px, 68% transparency and `#FFF500`. |
| Middle-click | Quit the tray app and keep the current cursors. |

Use Tab to move between controls, the arrow keys to adjust sliders, Space to toggle and Esc to close. Run `CCursor.exe --toggle` to switch the halo once and exit.

## Restore your cursors

**Turn off the halo and check that your original cursors are back before uninstalling.** Quitting the app or deleting the EXE leaves the current Windows cursors in place.

If CCursor cannot start, open `%LOCALAPPDATA%\CCursor\Native` in File Explorer and run `Restore Cursors.exe` or `一键恢复原指针.exe`. Keep `Original.dat`, `Original.copy` and the original cursor files until recovery is complete.

Before moving or deleting the app, run `.\CCursor.exe --remove-startup` in PowerShell from its current folder to remove the startup entry, then quit the tray app.

## How it works

On first use, CCursor backs up the original cursor scheme. It validates the generated files before updating `HKCU\Control Panel\Cursors` for your account. Cursor images, preferences and backups stay in `%LOCALAPPDATA%\CCursor`. CCursor never records mouse movements, captures your screen or uploads data.

Only the tray process stays resident at sign-in. Opening a panel can briefly show a second CCursor process in Task Manager. It exits after three idle seconds once all panels are closed and settings are saved.

Some custom themes may be incompatible. Apps and games that draw their own pointers may hide the halo.

## Build from source

Quit CCursor and run the following in PowerShell from the repository root on Windows 11 x64.

```powershell
.\build.ps1
```

The built-in .NET Framework 4.x C# compiler produces `dist\CCursor.exe` with the icon, recovery tool and license embedded. The tray app runs as a 32-bit process and the recovery tool runs as a 64-bit process. No downloads or cursor files are required.

## License

The code and original tray icon use the [MIT License](LICENSE). Windows and third-party cursor files belong to their respective owners and are excluded from this repository.

The demo illustrates the interactions. Its resource meter is an illustration, not a benchmark. [Sound credits](docs/media/FREESOUND-CREDITS.md).
