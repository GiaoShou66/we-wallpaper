// What the user can ask for. Every function returns a line that says what happened.
import type { EngineInterface } from 'claude-code'

import { DOWNLOAD_PAGE } from './config'
import { isOpacity, look, readWallpapers, saveSettings } from './files'
import type { Look, Status, Wallpaper } from './files'
import { isRunning, start } from './program'

const HELP = 'Use the panel, or /wallpaper on, off, next, set <name>, opacity <40-100>.'

// isRunning needs half a second, too long for every press. Once it has seen the app, status.json is enough.
// shortcut: an app that was killed looks alive here, until /wallpaper opens the panel again.
let hasSeenApp = false

export async function runCommand($: EngineInterface, line: string): Promise<string> {
  const word = line.trim().split(/\s/, 1)[0] ?? ''
  const value = line.trim().slice(word.length).trim()
  const command = word.toLowerCase()
  if (command === 'on') return change($, { on: true }, 'The wallpaper is on.')
  if (command === 'off') return change($, { on: false }, 'The wallpaper is off.')
  if (command === 'next') return showNext($)
  if (command === 'set' && value !== '') return showNamed($, value)
  if (command === 'opacity' && isOpacity(Number(value))) return setOpacity($, Number(value))
  return HELP
}

// Before the panel opens.
export async function openApp($: EngineInterface): Promise<string> {
  const { problem, status } = await look($)
  if (problem !== '') return explain(problem)
  hasSeenApp = false
  return startApp($, status, HELP)
}

export async function change($: EngineInterface, changes: Record<string, unknown>, done: string): Promise<string> {
  const { problem, settingsFile, status } = await look($)
  if (problem !== '') return explain(problem)
  await saveSettings($, settingsFile, changes)
  if (changes.on === false) return done
  return startApp($, status, done)
}

export async function setOpacity($: EngineInterface, opacity: number): Promise<string> {
  return change($, { opacity }, `Opacity: ${opacity}%`)
}

export async function show($: EngineInterface, one: Wallpaper): Promise<string> {
  return change($, { on: true, wallpaper: one.file, followDesktop: false }, `Behind Claude: ${one.title}`)
}

export async function showNext($: EngineInterface): Promise<string> {
  const { problem, status } = await look($)
  if (problem !== '') return explain(problem)
  const all = await readWallpapers($)
  const now = all.findIndex(one => one.file.toLowerCase() === status.wallpaper.toLowerCase())
  const next = all[(now + 1) % all.length]
  if (next === undefined) return 'WeWallpaper has no wallpapers yet.'
  return show($, next)
}

export function explain(problem: Look['problem']): string {
  if (problem === 'missing') return `WeWallpaper is not installed. Get it for Windows: ${DOWNLOAD_PAGE}`
  if (problem === 'newer') return 'WeWallpaper is newer than this plugin. Please update the plugin.'
  return 'settings.json is broken, so nothing was changed. Change a setting in the app to repair it.'
}

// A failure becomes a line for the user.
export async function runSafely(action: () => Promise<string>): Promise<string> {
  try {
    return await action()
  } catch (error) {
    return `That did not work. ${String(error)}`
  }
}

async function startApp($: EngineInterface, { program, running }: Status, done: string): Promise<string> {
  if (running && hasSeenApp) return done
  hasSeenApp = await isRunning($)
  if (hasSeenApp) return done
  if (await start($, program)) return `${done} WeWallpaper is starting.`
  return 'WeWallpaper did not start. Open it from the Start menu.'
}

async function showNamed($: EngineInterface, name: string): Promise<string> {
  const { problem } = await look($)
  if (problem !== '') return explain(problem)
  const wanted = name.toLowerCase()
  const all = await readWallpapers($)
  const same = all.find(one => one.title.toLowerCase() === wanted)
  if (same !== undefined) return show($, same)
  const similar = all.filter(one => one.title.toLowerCase().includes(wanted))
  if (similar[0] === undefined) return `No wallpaper has this name: ${name}`
  if (similar.length === 1) return show($, similar[0])
  const titles = similar.slice(0, 5).map(one => one.title)
  return [`${similar.length} wallpapers match. Type more of the name:`, ...titles].join('\n')
}
