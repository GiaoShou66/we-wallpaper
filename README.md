# WeWallpaper

**Unofficial. Not made or endorsed by Anthropic or Wallpaper Engine.**

Live wallpapers behind the Claude Desktop window on Windows 11. [繁體中文](README.zh-TW.md)

WeWallpaper keeps a Wallpaper Engine wallpaper (scene, video or web) or your own picture directly behind Claude, and makes the Claude window partly see-through. It works in Chat, in Claude Duet and in the Code tab. It does not change any file or code of Claude or Wallpaper Engine.

![The library with some pictures](docs/library.png)

![The settings](docs/settings.png)

## You need

- Windows 11 on a 64-bit PC, and Claude Desktop
- [Wallpaper Engine](https://www.wallpaperengine.io) for live wallpapers. Without it you can use your own jpg and png pictures.

## Install

1. Download `WeWallpaper-Setup-<version>.exe` from [Releases](https://github.com/GiaoShou66/we-wallpaper/releases/latest).
2. Start it. It needs no admin rights and installs to `%LOCALAPPDATA%\Programs\WeWallpaper`.
3. Follow the three steps in the window that opens.

### Windows may warn you

The installer has no code signature yet, so Windows does not know it and can show "Windows protected your PC". Before you go on, check that GitHub built the file from this source code. With [GitHub CLI](https://cli.github.com):

```powershell
gh attestation verify .\WeWallpaper-Setup-<version>.exe --repo GiaoShou66/we-wallpaper
```

If the check passes, "More info" and "Run anyway" start the installer. If it fails, delete the file.

Smart App Control can block the app completely. Then please wait for a signed version, and leave Smart App Control and Defender on.

### The plugin for the Code tab

The app works without it. The plugin adds the command `/wallpaper` to Claude Code. In a terminal:

```powershell
claude plugin install we-wallpaper --marketplace GiaoShou66/we-wallpaper
```

Claude Code may warn that a hook can approve or rewrite tool calls. It says this about any plugin with a hooks module that it cannot check. This plugin does not touch tool calls. It only listens to the start of a session, its own command and its own panel.

Then open a new session in the Code tab and type `/wallpaper`.

### The extension for Chat

With it, `/wallpaper` works in Chat too. You can also just say "next wallpaper".

1. Download `WeWallpaper-<version>.mcpb` from [Releases](https://github.com/GiaoShou66/we-wallpaper/releases/latest).
2. In Claude Desktop, open Settings > Desktop app and select Manage next to Extensions. If the settings menu has its own Extensions row, select that.
3. Drag the file onto the page and select Install.

Then send `/wallpaper next` in a chat. The list of commands does not show `/wallpaper`, but Claude understands it.

### Claude Duet

Duet runs in the cloud and cannot use the extension itself. It can pass your message on to a conversation in the Code tab, which can.

1. Install the extension.
2. In Claude, open Settings > Code and turn on "Connect new sessions to Remote Control".
3. In the Code tab, start a new conversation, name it Wallpaper and write "next wallpaper". If Claude asks, allow the tool.
4. Tell Duet once: "When my message starts with /wallpaper, pass it on unchanged to my Claude Code conversation Wallpaper."

Then send `/wallpaper next` in Duet. It may ask you before it passes a message on. If it cannot reach the conversation, open the conversation in the Code tab and try again.

## Use

- **Library:** click a wallpaper, then Apply. "Add a picture…" adds your own pictures.
- **Settings:** opacity from 40 to 100%, sound, follow my desktop, readable theme, how many Claude windows get a wallpaper, hotkey, start with Windows.
- **Status:** what runs, the last error, and "Reset Claude window" when something looks wrong.
- **Ctrl+Alt+B** turns the wallpaper on or off.
- Closing the window keeps the app in the tray. Exit in the tray menu stops it and sets Claude back to 100%.
- The commands of the plugin are in [its README](plugin/README.md). The extension knows `/wallpaper` alone, or with `on`, `off`, `next`, `set <name>` or `opacity <40-100>`.

If the wallpaper freezes when Claude is maximized: in Wallpaper Engine, open Settings > Performance and set "Other application maximized" to "Keep running".

## Update

- **App:** download and start the new installer. It closes the running app, replaces it and starts it again. Your settings stay. The app never goes online, so "Check for updates" only opens the Releases page in your browser.
- **Extension:** download the new file, drag it onto the Extensions page of Claude and select Update.
- **Plugin:**

```powershell
claude plugin marketplace update giaoshou66
claude plugin update we-wallpaper@giaoshou66
```

## Uninstall

- **App:** Windows Settings > Apps > Installed apps > WeWallpaper > Uninstall. This sets Claude back to 100%, stops the app and removes its startup entry. It asks if it should delete your settings too.
- **Extension:** on the Extensions page of Claude, open the menu (…) of WeWallpaper and select Uninstall.
- **Plugin:**

```powershell
claude plugin uninstall we-wallpaper@giaoshou66
claude plugin marketplace remove giaoshou66
```

If Claude stays see-through after the app was killed, start the app again. It repairs the window when it starts.

## Limits

- Windows fades the whole Claude window, so the text fades too. A higher opacity helps, and so does the readable theme in the Code tab. Chat and Claude Duet have only Claude's own colors: in Claude, open Settings > General, set Theme to Dark and Contrast to Increased.
- Wallpaper Engine must be running to show its wallpapers. Application wallpapers do not work.
- When sound is off, web wallpapers are muted in the volume mixer of Windows. A web wallpaper that starts on your desktop at the same time is muted too, until the one behind Claude closes.
- The plugin works in the Code tab, but not in WSL and SSH sessions. The extension works in Chat and in the Code tab. Claude Duet can use it only through a conversation in the Code tab. The app itself works everywhere, with its hotkey and its tray icon.
- Only tested on Windows 11 with one monitor so far.

## What it touches

- **Claude:** only the opacity of its window, and its animation when you maximize, restore or minimize it. The animation is off while a wallpaper shows, so the wallpaper keeps up. Both are normal Windows functions, and both go back when you turn the wallpaper off. No injected code, no changed files, no debugging port.
- **Files:** settings, status, log and small previews in `%USERPROFILE%\.we-wallpaper`.
- **Network:** nothing. No telemetry.
- **What Claude sees:** when Claude uses the extension, the names of your wallpapers become part of the chat. File paths do not.

**Why the plugin uses WMI:** programs that Claude Code starts run inside the package of Claude Desktop. There they see their own copy of AppData and the registry, and an update of Claude can close them. So the plugin asks Windows to start the app outside of the package, with WMI (`Win32_Process.Create`). Security tools may ask you about this, because malware uses WMI too. The plugin only starts a file named `WeWallpaper.exe`, and only when you use `/wallpaper` while the app is not running.

## Build it yourself

You need the .NET 10 SDK, Claude Code, Node.js and [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
dotnet build app/WeWallpaper.slnx -c Release
dotnet run --project app/tests/WeWallpaper.Tests -c Release
claude plugin validate --strict .
claude plugin test ./plugin
node --test extension/tests/extension.test.js
npx @anthropic-ai/mcpb pack extension app/installer/Output/WeWallpaper.mcpb
```

`app/installer/WeWallpaper.iss` shows how to make the installer. `app/tests/WindowTest` runs the real app on stand-in windows. It moves the mouse, so do not touch the PC for a minute.

## Credits

These projects showed how to keep a wallpaper behind Claude. All of them use the MIT License, and the app shows their notices under About > Licenses:

- [ClaudeWEBg](https://github.com/GenjiM1n4moto/ClaudeWEBg), (c) 2026 NQK923 and ClaudeWEBg contributors
- [live-backdrop](https://github.com/marcossimo/live-backdrop), (c) 2026 marcossimo and Live Backdrop contributors
- [Claude-Wallpaper](https://github.com/Youzi0821/Claude-Wallpaper), (c) 2026 Youzi0821

## License

[MIT](LICENSE)
