// Reads and writes the files that the app, the plugin and this extension share. Everything in them is checked before use.
import { access, readFile, rename, writeFile } from 'node:fs/promises'
import { homedir } from 'node:os'
import { join } from 'node:path'

import {
  DOWNLOAD_PAGE,
  FOLDER,
  KNOWN_SCHEMA,
  LOWEST_OPACITY,
  NORMAL_OPACITY,
  PROGRAM,
  READABLE_OPACITY,
} from './config.js'

// Its message is for the user.
export class Problem extends Error {}

// Throws when the app is missing or its settings must not be changed.
export async function look() {
  const settings = await readFields('settings.json')
  const status = (await readFields('status.json')) ?? {}
  if (!(await isInstalled(textOf(status.program)))) {
    throw new Problem(`WeWallpaper is not installed. Get it for Windows: ${DOWNLOAD_PAGE}`)
  }
  if (settings === undefined && (await exists(pathOf('settings.json')))) {
    throw new Problem('settings.json is broken, so nothing was changed. Change a setting in the app to repair it.')
  }
  if (isNewer(status) || isNewer(settings ?? {})) {
    throw new Problem('WeWallpaper is newer than this extension. Please update the extension.')
  }
  return { settings: settings ?? {}, status }
}

export async function readWallpapers() {
  const { wallpapers } = (await readFields('wallpapers.json')) ?? {}
  if (!Array.isArray(wallpapers)) return []
  return wallpapers.filter(one => isFields(one) && textOf(one.file) !== '' && textOf(one.title) !== '')
}

// The old settings can have fields that this extension does not know. They stay.
export async function saveSettings(old, changes) {
  const path = pathOf('settings.json')
  await writeFile(`${path}.extension`, JSON.stringify({ schemaVersion: KNOWN_SCHEMA, ...old, ...changes }, null, 2))
  await rename(`${path}.extension`, path) // in one step, so the app never reads half of it
}

export function opacityOf({ opacity, readableTheme }) {
  if (isOpacity(opacity)) return opacity
  if (readableTheme === true) return READABLE_OPACITY
  return NORMAL_OPACITY
}

export function isOpacity(value) {
  return Number.isInteger(value) && value >= LOWEST_OPACITY && value <= 100
}

export function textOf(value) {
  if (typeof value === 'string') return value
  return ''
}

function pathOf(name) {
  return join(homedir(), FOLDER, name)
}

// Undefined when the file is missing or broken.
async function readFields(name) {
  try {
    const text = await readFile(pathOf(name), 'utf8')
    const value = JSON.parse(text.replace(/^\uFEFF/, ''))
    if (isFields(value)) return value
  } catch {
    // The caller decides what this means.
  }
  return undefined
}

async function isInstalled(program) {
  if (!/^[a-z]:\\[^"<>|?*]+$/i.test(program)) return false
  if (!program.toLowerCase().endsWith(`\\${PROGRAM.toLowerCase()}`)) return false
  return exists(program)
}

async function exists(path) {
  try {
    await access(path)
    return true
  } catch {
    return false
  }
}

function isNewer({ schemaVersion }) {
  return typeof schemaVersion === 'number' && schemaVersion > KNOWN_SCHEMA
}

function isFields(value) {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}
