import type { On } from 'claude-code'
import { expect, mock, test } from 'claude-code/testing'
import type { Engine } from 'claude-code/testing'

const HOME = 'C:\\Users\\A Student'
const DATA = `${HOME}\\.we-wallpaper`
const PROGRAM = "D:\\It's my 資料夾\\WeWallpaper.exe"
const CITY = { file: 'D:\\WE\\1\\project.json', title: 'City "at night"', type: 'video', thumbnail: `${'A'.repeat(32)}.png` }
const SEA = { file: 'D:\\WE\\2\\project.json', title: '海 Sea & sky', type: 'scene', thumbnail: '..\\..\\secret.png' }
const LAKE = { file: 'D:\\Pictures\\lake.png', title: 'Sea of clouds', type: 'picture', thumbnail: `${'B'.repeat(32)}.png` }
const SETTINGS = { schemaVersion: 1, on: true, wallpaper: CITY.file, followDesktop: true, sound: false, hotkey: 'Ctrl+Alt+B' }
const STATUS = { schemaVersion: 1, program: PROGRAM, running: true, wallpaper: CITY.file, title: CITY.title, lastError: '' }

const DOT = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=='

type Pc = { settings?: unknown; wallpapers?: unknown[]; isRunning?: boolean }

// A PC in memory. Nothing here touches the real one.
function makePc(on: On, { settings = SETTINGS, wallpapers = [CITY, SEA, LAKE], isRunning = true }: Pc = {}) {
  const files = new Map<string, string>()
  const started: { command: string; program: string | undefined }[] = []
  const themes: string[] = []
  const pictures: string[] = []
  const checks: string[] = []
  const write = (name: string, value: unknown) => files.set(`${DATA}\\${name}`, JSON.stringify(value))
  const saved = () => JSON.parse(files.get(`${DATA}\\settings.json`) ?? 'null')
  write('settings.json', settings)
  write('status.json', STATUS)
  write('wallpapers.json', { schemaVersion: 1, wallpapers })
  files.set(PROGRAM, '')

  mock.env(on, { USERPROFILE: HOME })
  const clock = mock.clock(on)
  on('fs.exists', (_, e) => ({ value: files.has(e.path) }))
  on('fs.read', (_, e) => {
    if (e.as === 'bytes') {
      pictures.push(e.path)
      if (e.path.endsWith(LAKE.thumbnail)) return { value: { base64: 'bm90IGEgcGljdHVyZQ==' } }
      return { value: { base64: DOT } }
    }
    const text = files.get(e.path)
    if (text === undefined) throw new Error(`no file ${e.path}`)
    return { value: text }
  })
  on('fs.write', (_, e) => {
    files.set(e.path, e.text)
    return { value: undefined }
  })
  on('fs.rename', (_, e) => {
    files.set(e.to, files.get(e.from) ?? '')
    files.delete(e.from)
    return { value: undefined }
  })
  on('process.run', (_, e) => {
    let stdout = 'INFO: No tasks are running which match the specified criteria.'
    if (isRunning) stdout = '"WeWallpaper.exe","468","Console","1","90,000 K"'
    if (e.argv[0] === 'tasklist.exe') {
      checks.push(e.argv.join(' '))
    } else {
      started.push({ command: e.argv.join(' '), program: e.init?.env?.WE_WALLPAPER_PROGRAM })
    }
    return { value: { exitCode: 0, stdout, stderr: '', isStdoutTruncated: false, isStderrTruncated: false } }
  })
  on('theme.set', (_, e) => {
    themes.push(`${e.overrideColorScheme} ${JSON.stringify(e.backdrop)}`)
    return { value: { isDrawn: true, requestId: 'theme' } }
  })
  on('theme.clear', () => {
    themes.push('clear')
    return { value: { isDrawn: true, requestId: 'theme' } }
  })
  on('command.register', () => ({ value: { command: 'wallpaper' } }))
  on('ui.open', () => ({ value: { isPlaced: true } }))
  on('session.start', (_, e) => ({ cwd: e.cwd }))
  return { checks, clock, files, pictures, saved, started, themes, write }
}

// What the user reads after /wallpaper <args>.
async function say($: Engine, args: string): Promise<string | undefined> {
  const presentation = { isFullscreen: false, columns: 80 }
  const { text } = await $.command.run({ command: 'wallpaper', args, origin: { kind: 'composer' }, presentation })
  return text
}

const SESSION = { cwd: '/', surface: 'desktop', isInteractive: true } as const
const PANEL = {
  plugin: 'we-wallpaper',
  component: 'Pane',
  requestId: 'we-wallpaper',
  props: {
    title: 'Wallpaper',
    isFocused: false,
    bodyColumns: 60,
    placement: 'dock',
    scroll: { offset: 0, bodyRows: 40 },
    view: {},
  },
} as const

test('a command changes one field and keeps the others', async ($, on) => {
  const pc = makePc(on)
  expect(await say($, 'off')).toBe('The wallpaper is off.')
  expect(pc.saved()).toEqual({ ...SETTINGS, on: false })
  await say($, 'On')
  await say($, 'opacity 40')
  expect(pc.saved()).toEqual({ ...SETTINGS, opacity: 40 })
  expect(pc.started).toEqual([])
})

test('next and set choose a wallpaper and stop following the desktop', async ($, on) => {
  const pc = makePc(on)
  await say($, 'next')
  expect(pc.saved()).toEqual({ ...SETTINGS, wallpaper: SEA.file, followDesktop: false })
  pc.write('status.json', { ...STATUS, wallpaper: LAKE.file })
  await say($, 'next')
  expect(pc.saved().wallpaper).toBe(CITY.file)
  await say($, 'set  sea OF')
  expect(pc.saved().wallpaper).toBe(LAKE.file)
  expect(await say($, 'set sea')).toMatch(/^2 wallpapers match/)
  expect(await say($, 'set "x')).toBe('No wallpaper has this name: "x')
  expect(pc.saved().wallpaper).toBe(LAKE.file)
})

test('a wrong command or opacity changes nothing', async ($, on) => {
  const pc = makePc(on)
  for (const args of ['opacity 39', 'opacity 101', 'opacity 0', 'opacity', 'opacity 55.5', 'opacity x', 'set', 'delete']) {
    expect(await say($, args)).toMatch(/^Use the panel, or/)
  }
  expect(pc.saved()).toEqual(SETTINGS)
})

test('without the app there is a link, and nothing is written or started', async ($, on) => {
  const pc = makePc(on, { isRunning: false })
  const wrong = ['', 'WeWallpaper.exe', 'D:\\other.exe', 'D:\\WeWallpaper.exe.bat', '\\\\pc\\share\\WeWallpaper.exe']
  for (const program of wrong) {
    pc.files.set(program, '')
    pc.write('status.json', { ...STATUS, program })
    for (const args of ['', 'on', 'next', 'set sea', 'opacity 50']) {
      expect(await say($, args)).toMatch(/releases\/latest$/)
    }
  }
  pc.write('status.json', STATUS)
  pc.files.delete(PROGRAM)
  expect(await say($, 'on')).toMatch(/not installed/)
  expect(pc.saved()).toEqual(SETTINGS)
  expect(pc.started).toEqual([])
})

test('a stopped app is started, with its path outside of the command', async ($, on) => {
  const pc = makePc(on, { isRunning: false })
  await say($, 'off')
  expect(pc.started).toEqual([])
  expect(await say($, 'on')).toBe('The wallpaper is on. WeWallpaper is starting.')
  expect(pc.started.length).toBe(1)
  expect(pc.started[0]?.program).toBe(PROGRAM)
  expect(pc.started[0]?.command.includes('資料夾')).toBe(false)
  await say($, '')
  expect(pc.started.length).toBe(2)
})

test('Windows is asked for the app once, and again when the panel opens or the app has stopped', async ($, on) => {
  const pc = makePc(on)
  await say($, 'next')
  await say($, 'opacity 50')
  expect(pc.checks.length).toBe(1)
  await say($, '')
  expect(pc.checks.length).toBe(2)
  pc.write('status.json', { ...STATUS, running: false })
  await say($, 'on')
  expect(pc.checks.length).toBe(3)
})

test('a newer or broken settings.json is left alone', async ($, on) => {
  const pc = makePc(on)
  pc.files.set(`${DATA}\\settings.json`, '{ "on": tr')
  expect(await say($, 'off')).toMatch(/is broken/)
  expect(pc.files.get(`${DATA}\\settings.json`)).toBe('{ "on": tr')
  pc.write('settings.json', { ...SETTINGS, schemaVersion: 2 })
  expect(await say($, 'off')).toMatch(/update the plugin/)
  expect(pc.saved()).toEqual({ ...SETTINGS, schemaVersion: 2 })
  pc.files.delete(`${DATA}\\settings.json`)
  await say($, 'off')
  expect(pc.saved()).toEqual({ schemaVersion: 1, on: false })
})

test('the panel works on every surface', async ($, on) => {
  const pc = makePc(on)
  await $.session.start(SESSION)
  for (const surface of ['terminal', 'desktop', 'vscode', 'mobile'] as const) {
    pc.write('settings.json', SETTINGS)
    const ui = await $.ui.mount({ ...PANEL, surface })
    expect(await ui.find({ type: 'Text', text: 'Behind Claude: City "at night"' })).toBeDefined()
    expect((await ui.findAll({ type: 'Image' })).length).toBe(1)
    await ui.press({ key: 'on' })
    expect(pc.saved()).toEqual({ ...SETTINGS, on: false })
    expect(await ui.find({ type: 'Text', text: 'The wallpaper is off.' })).toBeDefined()
    await ui.press({ key: SEA.file })
    expect(pc.saved()).toEqual({ ...SETTINGS, wallpaper: SEA.file, followDesktop: false })
    await ui.press({ key: 'sound' })
    await ui.select({ key: 'opacity', value: '55' })
    expect(pc.saved().sound).toBe(true)
    expect(pc.saved().opacity).toBe(55)
    await ui.input({ key: 'search', text: 'CLOUDS' })
    expect(await ui.find({ key: LAKE.file })).toBeDefined()
    expect(await ui.find({ key: CITY.file })).toBeUndefined()
    await ui.input({ key: 'search', text: '' })
    await ui.unmount()
  }
})

test('a page shows 6 pictures, and only from thumbs', async ($, on) => {
  const many = Array.from({ length: 13 }, (_, index) => ({ ...CITY, file: `D:\\${index}.png`, title: `Picture ${index}` }))
  const pc = makePc(on, { wallpapers: [SEA, ...many] })
  const ui = await $.ui.mount({ ...PANEL, surface: 'desktop' })
  expect((await ui.findAll({ type: 'Image' })).length).toBe(5)
  expect([...new Set(pc.pictures)]).toEqual([`${DATA}\\thumbs\\${CITY.thumbnail}`])
  expect(await ui.find({ key: 'back' })).toBeUndefined()
  await ui.press({ key: 'more' })
  expect((await ui.findAll({ type: 'Image' })).length).toBe(6)
  await ui.press({ key: 'more' })
  expect(await ui.find({ key: 'more' })).toBeUndefined()
  expect(await ui.find({ type: 'Text', text: '14 of 14' })).toBeDefined()
  await ui.unmount()
})

test('the readable theme follows the setting and nothing else clears it', async ($, on) => {
  const pc = makePc(on, { settings: { ...SETTINGS, readableTheme: true } })
  await $.session.start(SESSION)
  expect(pc.themes).toEqual(['dark {"color":"#000000"}'])
  await pc.clock.advance(3000)
  pc.files.set(`${DATA}\\settings.json`, '{')
  await pc.clock.advance(3000)
  pc.write('settings.json', { ...SETTINGS, readableTheme: true, sound: true })
  await pc.clock.advance(3000)
  expect(pc.themes.length).toBe(1)
  const ui = await $.ui.mount({ ...PANEL, surface: 'desktop' })
  await ui.press({ key: 'theme' })
  expect(pc.saved().readableTheme).toBe(false)
  expect(pc.themes.slice(1)).toEqual(['clear'])
  await ui.unmount()
})

test('without the setting the theme is not touched', async ($, on) => {
  const pc = makePc(on)
  await $.session.start(SESSION)
  await pc.clock.advance(9000)
  expect(pc.themes).toEqual([])
})
