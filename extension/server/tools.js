// What Claude can do with the app. Every tool answers with a line that says what happened.
import { LOWEST_OPACITY, MANIFEST, MOST_NAMES } from './config.js'
import { isOpacity, look, opacityOf, Problem, readWallpapers, saveSettings, textOf } from './files.js'

const NO_INPUT = { type: 'object', properties: {} }
const CHANGES = { readOnlyHint: false, destructiveHint: false, openWorldHint: false }

const DETAILS = {
  list_wallpapers: {
    title: 'List wallpapers',
    inputSchema: { type: 'object', properties: { search: { type: 'string', description: 'Only names with this text' } } },
    annotations: { readOnlyHint: true, openWorldHint: false },
    run: listWallpapers,
  },
  set_wallpaper: {
    title: 'Set wallpaper',
    inputSchema: {
      type: 'object',
      properties: { name: { type: 'string', description: 'The name, or a part of it' } },
      required: ['name'],
    },
    annotations: CHANGES,
    run: setWallpaper,
  },
  next_wallpaper: { title: 'Next wallpaper', inputSchema: NO_INPUT, annotations: CHANGES, run: showNext },
  set_opacity: {
    title: 'Set opacity',
    inputSchema: {
      type: 'object',
      properties: { opacity: { type: 'integer', minimum: LOWEST_OPACITY, maximum: 100 } },
      required: ['opacity'],
    },
    annotations: CHANGES,
    run: setOpacity,
  },
  turn_on: { title: 'Turn on', inputSchema: NO_INPUT, annotations: CHANGES, run: turnOn },
  turn_off: { title: 'Turn off', inputSchema: NO_INPUT, annotations: CHANGES, run: turnOff },
}

export const tools = MANIFEST.tools.map(tool => ({ ...tool, ...DETAILS[tool.name] }))

export async function runTool(tool, input) {
  try {
    return { content: [{ type: 'text', text: await tool.run(input) }] }
  } catch (error) {
    return { content: [{ type: 'text', text: explain(error) }], isError: true }
  }
}

function explain(error) {
  if (error instanceof Problem) return error.message
  return `That did not work (${error.code ?? error.name}).` // its message can have the user's name in a path
}

// As JSON, so a strange name stays inside its quotes.
async function listWallpapers({ search }) {
  const { settings, status } = await look()
  const found = withText(await readWallpapers(), textOf(search))
  return JSON.stringify({
    on: settings.on !== false,
    opacity: opacityOf(settings),
    appIsRunning: status.running === true,
    now: textOf(status.title),
    wallpapers: found.slice(0, MOST_NAMES).map(one => one.title),
    notShown: Math.max(0, found.length - MOST_NAMES),
  })
}

async function setWallpaper({ name }) {
  await look() // else a missing app would look like a wrong name
  const wanted = textOf(name).trim()
  if (wanted === '') throw new Problem('Which wallpaper? Give its name or a part of it.')
  const all = await readWallpapers()
  const same = all.find(one => one.title.toLowerCase() === wanted.toLowerCase())
  if (same !== undefined) return show(same)
  const similar = withText(all, wanted)
  if (similar.length === 0) throw new Problem(`No wallpaper has this name: ${wanted}`)
  if (similar.length === 1) return show(similar[0])
  const names = JSON.stringify(similar.slice(0, MOST_NAMES).map(one => one.title))
  throw new Problem(`${similar.length} wallpapers match. Use the full name of one: ${names}`)
}

async function showNext() {
  const { status } = await look()
  const all = await readWallpapers()
  const now = all.findIndex(one => one.file.toLowerCase() === textOf(status.wallpaper).toLowerCase())
  const next = all[(now + 1) % all.length]
  if (next === undefined) throw new Problem('WeWallpaper has no wallpapers yet.')
  return show(next)
}

function setOpacity({ opacity }) {
  if (!isOpacity(opacity)) throw new Problem(`The opacity is a whole number from ${LOWEST_OPACITY} to 100.`)
  return change({ opacity }, `Opacity: ${opacity}%`)
}

function turnOn() {
  return change({ on: true }, 'The wallpaper is on.')
}

function turnOff() {
  return change({ on: false }, 'The wallpaper is off.')
}

function show({ file, title }) {
  return change({ on: true, wallpaper: file, followDesktop: false }, `Behind Claude: ${JSON.stringify(title)}`)
}

// The app sees the new file and does the rest.
// shortcut: after a power cut the app looks alive here, until it starts again.
async function change(changes, done) {
  const { settings, status } = await look()
  await saveSettings(settings, changes)
  if (changes.on === false || status.running === true) return done
  return `${done} But WeWallpaper is not running. Open it from the Start menu.`
}

function withText(all, text) {
  return all.filter(one => one.title.toLowerCase().includes(text.toLowerCase()))
}
