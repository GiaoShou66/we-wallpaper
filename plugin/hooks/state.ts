// What this session remembers, and how it follows the files that the app writes.
import { atom, read, update } from 'claude-code'
import type { EngineInterface } from 'claude-code'

import type { Panel } from '../types'
import { CHECK_EVERY } from './config'
import { look } from './files'
import { READABLE } from './theme'

const EMPTY: Panel = { search: '', page: 0, message: '', seen: '', isReadable: false }
const panel = atom({ plugin: 'we-wallpaper', key: 'panel' } as const, EMPTY, { shape: 'panel-1' })

export async function recall($: EngineInterface): Promise<Panel> {
  return read($, panel)
}

export async function remember($: EngineInterface, changes: Partial<Panel>): Promise<void> {
  await update($, panel, old => ({ ...old, ...changes }))
}

// Claude Code cannot watch a file for a plugin, so this looks every few seconds.
export async function startFollowing($: EngineInterface): Promise<void> {
  await remember($, { seen: '', isReadable: false }) // a session that starts again has lost the theme
  await follow($)
  $.clock.every(CHECK_EVERY, () => void follow($))
}

// A change in the files draws the panel again. The theme is cleared only when the user turned it off.
export async function follow($: EngineInterface): Promise<void> {
  const files = await look($)
  const seen = JSON.stringify(files)
  const before = await recall($)
  if (seen === before.seen) return
  let isReadable = before.isReadable
  if (files.problem === '') isReadable = files.settings.readableTheme
  if (isReadable && !before.isReadable) await $.theme.set(READABLE)
  if (!isReadable && before.isReadable) await $.theme.clear()
  await remember($, { seen, isReadable })
}
