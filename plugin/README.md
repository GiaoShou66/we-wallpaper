# we-wallpaper

Controls [WeWallpaper](https://github.com/GiaoShou66/we-wallpaper) from Claude Code: a live wallpaper behind the Claude Desktop window on Windows.

Unofficial. Not made or endorsed by Anthropic or Wallpaper Engine.

## You need

- Windows 11 and Claude Desktop
- The WeWallpaper app from [Releases](https://github.com/GiaoShou66/we-wallpaper/releases/latest). This plugin does not download or install it.

## Install

```
claude plugin install we-wallpaper --marketplace GiaoShou66/we-wallpaper
```

Then open a new session.

Claude Code may warn that a hook can approve or rewrite tool calls. It says this about any plugin with a hooks module that it cannot check. This plugin does not touch tool calls. It only listens to the start of a session, its own command and its own panel.

## Use

| Command | What it does |
| --- | --- |
| `/wallpaper` | Opens the panel: on and off, next, sound, readable theme, opacity, search |
| `/wallpaper on` or `off` | Shows or hides the wallpaper |
| `/wallpaper next` | Goes to the next wallpaper in the library |
| `/wallpaper set <name>` | Shows the wallpaper with this name. A part of the name is enough |
| `/wallpaper opacity <40-100>` | Makes Claude more or less see-through |

The readable theme gives Claude black surfaces and white text, in the Code tab of this session. A session has one theme, so it replaces a theme from another plugin.

## What it touches

- Writes `settings.json` in `%USERPROFILE%\.we-wallpaper`, and only reads the other files there.
- Runs `tasklist.exe` to see whether the app runs. If it does not, Windows PowerShell starts `WeWallpaper.exe`.
- No network and no telemetry.

## License

MIT
