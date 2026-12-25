// Names and limits. The app and the plugin use the same ones.
import { readFileSync } from 'node:fs'

// It has the version, and the name and description of every tool.
export const MANIFEST = JSON.parse(readFileSync(new URL('../manifest.json', import.meta.url), 'utf8'))

export const FOLDER = '.we-wallpaper'
export const PROGRAM = 'WeWallpaper.exe'
export const DOWNLOAD_PAGE = 'https://github.com/GiaoShou66/we-wallpaper/releases/latest'
export const KNOWN_SCHEMA = 1
export const LOWEST_OPACITY = 40
export const NORMAL_OPACITY = 85
export const READABLE_OPACITY = 60
export const MOST_NAMES = 200 // in one answer
