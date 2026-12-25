// Reads and writes the files that the app and this plugin share. Everything in them is checked before use.
import type { EngineInterface } from 'claude-code'

import {
  FOLDER,
  KNOWN_SCHEMA,
  LARGEST_PICTURE,
  LOWEST_OPACITY,
  NORMAL_OPACITY,
  PNG_START,
  PROGRAM,
  READABLE_OPACITY,
} from './config'

type Fields = Record<string, unknown>

export type Settings = { on: boolean; opacity: number; sound: boolean; readableTheme: boolean }
export type Status = { program: string; running: boolean; wallpaper: string; title: string; lastError: string }
export type Wallpaper = { file: string; title: string; thumbnail: string }
export type Look = {
  problem: '' | 'missing' | 'broken' | 'newer'
  settings: Settings
  settingsFile: Fields // all fields, also the ones that this plugin does not know
  status: Status
}

export async function look($: EngineInterface): Promise<Look> {
  const settingsFile = await readFields($, 'settings.json')
  const statusFile = (await readFields($, 'status.json')) ?? {}
  const status = checkStatus(statusFile)
  let problem: Look['problem'] = ''
  if (!(await isInstalled($, status.program))) problem = 'missing'
  else if (settingsFile === undefined && (await $.fs.exists(await pathOf($, 'settings.json')))) problem = 'broken'
  else if (isNewer(statusFile) || isNewer(settingsFile ?? {})) problem = 'newer'
  return { problem, settings: checkSettings(settingsFile ?? {}), settingsFile: settingsFile ?? {}, status }
}

export async function readWallpapers($: EngineInterface): Promise<Wallpaper[]> {
  const file = (await readFields($, 'wallpapers.json')) ?? {}
  const found: Wallpaper[] = []
  if (!Array.isArray(file.wallpapers)) return found
  for (const one of file.wallpapers) {
    if (!isFields(one) || textOf(one.file) === '' || textOf(one.title) === '') continue
    found.push({ file: textOf(one.file), title: textOf(one.title), thumbnail: textOf(one.thumbnail) })
  }
  return found
}

// The small picture of a wallpaper as base64. Undefined when there is none.
export async function readPicture($: EngineInterface, name: string): Promise<string | undefined> {
  if (!/^[0-9a-f]{32}\.png$/i.test(name)) return undefined // the path must stay inside of thumbs
  try {
    const { base64 } = await $.fs.read(await pathOf($, `thumbs\\${name}`), { as: 'bytes' })
    // Claude Code refuses the whole panel when one picture is not a PNG.
    if (base64.startsWith(PNG_START) && base64.length <= LARGEST_PICTURE) return base64
  } catch {
    // The app has not made it yet.
  }
  return undefined
}

export async function saveSettings($: EngineInterface, old: Fields, changes: Fields): Promise<void> {
  const path = await pathOf($, 'settings.json')
  await $.fs.write(`${path}.plugin`, JSON.stringify({ schemaVersion: KNOWN_SCHEMA, ...old, ...changes }, null, 2))
  await $.fs.rename(`${path}.plugin`, path) // in one step, so the app never reads half of it
}

export function isOpacity(value: number): boolean {
  return Number.isInteger(value) && value >= LOWEST_OPACITY && value <= 100
}

async function pathOf($: EngineInterface, name: string): Promise<string> {
  const home = await $.env.get('USERPROFILE')
  if (home === undefined) throw new Error('WeWallpaper needs Windows.')
  return `${home}\\${FOLDER}\\${name}`
}

// Undefined when the file is missing or broken.
async function readFields($: EngineInterface, name: string): Promise<Fields | undefined> {
  try {
    const text = await $.fs.read(await pathOf($, name))
    const value: unknown = JSON.parse(text.replace(/^\uFEFF/, ''))
    if (isFields(value)) return value
  } catch {
    // The caller decides what this means.
  }
  return undefined
}

async function isInstalled($: EngineInterface, program: string): Promise<boolean> {
  if (!/^[a-z]:\\[^"<>|?*]+$/i.test(program)) return false
  if (!program.toLowerCase().endsWith(`\\${PROGRAM.toLowerCase()}`)) return false
  return await $.fs.exists(program)
}

function checkSettings(file: Fields): Settings {
  const readableTheme = file.readableTheme === true
  let opacity = NORMAL_OPACITY
  if (readableTheme) opacity = READABLE_OPACITY
  if (typeof file.opacity === 'number' && isOpacity(file.opacity)) opacity = file.opacity
  return { on: file.on !== false, opacity, sound: file.sound === true, readableTheme }
}

function checkStatus(file: Fields): Status {
  return {
    program: textOf(file.program),
    running: file.running === true,
    wallpaper: textOf(file.wallpaper),
    title: textOf(file.title),
    lastError: textOf(file.lastError),
  }
}

function isNewer(file: Fields): boolean {
  return typeof file.schemaVersion === 'number' && file.schemaVersion > KNOWN_SCHEMA
}

function isFields(value: unknown): value is Fields {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}

function textOf(value: unknown): string {
  if (typeof value === 'string') return value
  return ''
}
