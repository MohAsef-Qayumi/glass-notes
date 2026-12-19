# Glass Notes

<img src="assets/logo.png" width="96" alt="Glass Notes logo">

Sticky notes and daily goals with a live frosted-glass look. 

- **Size:** one ~240 KB `GlassNotes.exe`. There's nothing to install, because it uses the .NET Framework that comes with Windows.
- **Light:** about 9 MB of memory and under 1% CPU with stickies on the desktop. While the main window is open it uses more (roughly 100 MB). The memory is released when you close the window to the tray.
- **Your notes:** stored in `%APPDATA%\Glass Notes\glass-notes.json`, the same file the older Electron version used, so existing notes carry over.

## Get started

1. Download this repository (**Code › Download ZIP**) and unzip it.
2. In that folder, run `powershell -ExecutionPolicy Bypass -File .\build.ps1`. It creates `GlassNotes.exe` with the C# compiler that ships with Windows.
3. Run `GlassNotes.exe`.

## Shortcuts

| Action | Key |
|---|---|
| New sticky on the desktop, from anywhere | **Ctrl + Alt + N** |
| Open / hide the main window | **Ctrl + Alt + G**, or click the tray icon |
| New note (main window) | **Ctrl + N** |
| Search | **Ctrl + F** (Esc clears it) |
| Move a window | Drag any empty part of it |
| Resize | Drag the bottom-right corner |

## Features

- **Notes:** coloured glass cards you edit in place. Everything saves by itself. Star a note to keep it first, change its colour, or delete it (with Undo).
- **Desktop stickies:** frosted, tinted in the note's colour. They remember their place and size and come back after a restart. 📌 keeps one above other windows. Edits show up in both the sticky and the main window.
- **Goals:** daily habits with a 7-day history (click any dot to change that day), streaks, and a progress ring for today. One-time goals you tick off. Double-click a habit or goal to rename it.
- **Tray:** Open, New sticky, Bring stickies to front, Start with Windows, Quit.

**Note:** the windows are hidden from screen captures so the live glass never captures itself. They won't appear in your screenshots or screen recordings.

## For developers

```powershell
python tools\icon-from-image.py assets\icon-original.png  # make the icons in assets\ from a picture (needs Pillow)
powershell -ExecutionPolicy Bypass -File .\build.ps1      # build GlassNotes.exe
.\GlassNotes.exe --data C:\test --shot C:\shots           # test data + render windows to PNG, then exit
```

| File | Contents |
|---|---|
| `src/Program.cs` | startup, single instance, Windows helpers |
| `src/Store.cs` | notes and goals, saving, dates |
| `src/Glass.cs` | the frosted-glass window |
| `src/Ui.cs` | colours, icons, buttons and shared styles |
| `src/Hub.cs` | main window, tray icon, shortcuts |
| `src/Sticky.cs` | desktop sticky notes |

---

Designed & developed by Mohammad Asef
