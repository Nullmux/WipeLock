<img src="icon-preview.png" width="96" align="right" alt="WipeLock icon">

# WipeLock

WipeLock locks your keyboard and mouse so you can wipe them down, and the screen, without typing or clicking anything by accident. To unlock, type a word.

It's a single portable `.exe`. You don't install it, and it doesn't need admin rights or any runtime beyond what ships with Windows 10 and 11.

| Red light | Green light | Wipe away |
|---|---|---|
| ![Countdown](docs/red.png) | ![Clean!](docs/green.png) | ![Locked](docs/black.png) |

1. **Red light (3 seconds):** a countdown while you take your hands off.
2. **Green light, "Clean!":** every key, click, scroll and mouse move is now blocked, on all monitors.
3. **Fade to black:** a black screen makes smudges and dust easy to spot.
4. **Unlock:** type `unlock`. The letters fill in on screen as you type them.

## Download

Get `WipeLock-portable.zip` from [Releases](../../releases), unzip it anywhere, and double-click `WipeLock.exe`.

Windows SmartScreen may warn you because the exe isn't signed. Click **More info**, then **Run anyway**. Some antivirus tools also flag any app that blocks keyboard input, since keyloggers do the same thing. You can read the whole source in [`WipeLock.cs`](WipeLock.cs) and build it yourself.

## Options

```
WipeLock.exe [unlockWord] [autoUnlockMinutes] [--demo]
```

| Example | What it does |
|---|---|
| `WipeLock.exe` | Unlock word `unlock`, auto-unlock after 10 minutes |
| `WipeLock.exe shiny 5` | Unlock word `shiny`, auto-unlock after 5 minutes |
| `WipeLock.exe --demo` | Plays the screens without blocking anything. Press any key or click to close it |

The unlock word can use letters and numbers only, and needs at least 3 of them. To keep a setting, make a shortcut to the exe and add the options to its **Target** field.

## If you get stuck

- **Auto-unlock:** WipeLock always unlocks by itself after the set time (10 minutes by default), and the screen shows the countdown.
- **Ctrl+Alt+Del** still works, because Windows doesn't let any app block it. From there you can open Task Manager and end WipeLock.

## Build it yourself

```powershell
.\build.ps1
```

This uses the C# compiler that comes with Windows (`csc.exe` from .NET Framework 4), so you don't need an SDK. It writes `WipeLock.exe` and `dist\WipeLock-portable.zip`. `make-icon.ps1` redraws the icon.

## How it works

Windows low-level keyboard and mouse hooks (`WH_KEYBOARD_LL`, `WH_MOUSE_LL`) swallow every input event while a borderless, topmost window covers each screen. The hooks watch keypresses only for the unlock word, and nothing is saved or sent anywhere.

## Licence

MIT
