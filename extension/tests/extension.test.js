// Starts the real server with a data folder of its own and talks to it like Claude Desktop does.
import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import { after, test } from 'node:test'
import { fileURLToPath } from 'node:url'

const SERVER = fileURLToPath(new URL('../server/index.js', import.meta.url))
const MANIFEST = JSON.parse(readFileSync(new URL('../manifest.json', import.meta.url), 'utf8'))
const CITY = { file: 'D:\\WE\\1\\project.json', title: 'City "at night"' }
const SEA = { file: 'D:\\WE\\2\\project.json', title: '海 Sea & sky' }
const LAKE = { file: 'D:\\Pictures\\lake.png', title: 'Sea of clouds' }
const SETTINGS = { schemaVersion: 1, on: true, wallpaper: CITY.file, followDesktop: true, hotkey: 'Ctrl+Alt+B' }

const root = mkdtempSync(join(tmpdir(), "It's 測試 "))
after(() => rmSync(root, { recursive: true }))

// A user folder. Nothing here touches the real one.
function makePc({ settings = SETTINGS, status = {}, wallpapers = [CITY, SEA, LAKE] } = {}) {
  const home = mkdtempSync(join(root, 'pc '))
  const program = join(home, 'WeWallpaper.exe')
  const path = name => join(home, '.we-wallpaper', name)
  const write = (name, value) => writeFileSync(path(name), `\uFEFF${JSON.stringify(value)}`)
  mkdirSync(path(''))
  writeFileSync(program, '')
  write('settings.json', settings)
  write('status.json', { schemaVersion: 1, program, running: true, wallpaper: CITY.file, title: CITY.title, ...status })
  write('wallpapers.json', { schemaVersion: 1, wallpapers })
  const saved = () => JSON.parse(readFileSync(path('settings.json'), 'utf8').replace(/^\uFEFF/, ''))
  return { home, path, saved }
}

// Sends all lines at once. The server stops when there are no more.
function send(pc, ...lines) {
  const env = { ...process.env, USERPROFILE: pc.home }
  const input = `${lines.join('\n')}\n`
  const { status, stderr, stdout } = spawnSync(process.execPath, [SERVER], { env, input, encoding: 'utf8' })
  assert.deepEqual({ status, stderr }, { status: 0, stderr: '' })
  return stdout.split('\n').filter(line => line !== '').map(line => JSON.parse(line))
}

function request(id, method, params) {
  return JSON.stringify({ jsonrpc: '2.0', id, method, params })
}

// The text of every answer. A failure starts with "!".
function use(pc, ...calls) {
  const lines = calls.map(([name, input], id) => request(id, 'tools/call', { name, arguments: input }))
  return send(pc, ...lines).map(({ result }) => {
    if (result.isError) return `!${result.content[0].text}`
    return result.content[0].text
  })
}

test('it introduces itself and its tools', () => {
  const versions = ['2025-06-18', '2099-01-01']
  const asked = versions.map(version => request(version, 'initialize', { protocolVersion: version }))
  const [known, unknown, list] = send(makePc(), ...asked, request('list', 'tools/list'))
  assert.equal(known.result.protocolVersion, '2025-06-18')
  assert.equal(unknown.result.protocolVersion, '2025-11-25')
  assert.deepEqual(known.result.serverInfo, { name: 'we-wallpaper', version: MANIFEST.version })
  assert.deepEqual(list.result.tools.map(tool => tool.name), MANIFEST.tools.map(tool => tool.name))
  for (const tool of list.result.tools) {
    assert.match(tool.description, /\/wallpaper/)
    assert.equal(tool.inputSchema.type, 'object')
    assert.equal(typeof tool.annotations.readOnlyHint, 'boolean')
  }
})

test('it answers only what needs an answer', () => {
  const answers = send(
    makePc(),
    'not JSON',
    '5',
    JSON.stringify({ jsonrpc: '2.0', method: 'notifications/initialized' }),
    JSON.stringify({ jsonrpc: '2.0', id: 1, result: {} }),
    request(2, 'server/discover'),
    request(3, 'tools/call', { name: 'constructor' }),
    request(4, 'ping'),
  )
  assert.deepEqual(answers.map(({ id, error }) => [id, error?.code]), [[2, -32601], [3, -32602], [4, undefined]])
})

test('two changes at once keep each other and the fields it does not know', () => {
  const pc = makePc()
  assert.deepEqual(use(pc, ['turn_off'], ['set_opacity', { opacity: 40 }]), ['The wallpaper is off.', 'Opacity: 40%'])
  assert.deepEqual(pc.saved(), { ...SETTINGS, on: false, opacity: 40 })
  use(pc, ['turn_on'])
  assert.equal(pc.saved().on, true)
  assert.equal(existsSync(pc.path('settings.json.extension')), false)
})

test('next and set choose a wallpaper and stop following the desktop', () => {
  const pc = makePc()
  assert.deepEqual(use(pc, ['next_wallpaper']), ['Behind Claude: "海 Sea & sky"'])
  assert.deepEqual(pc.saved(), { ...SETTINGS, wallpaper: SEA.file, followDesktop: false })
  const last = makePc({ status: { wallpaper: LAKE.file.toUpperCase() } })
  assert.deepEqual(use(last, ['next_wallpaper']), ['Behind Claude: "City \\"at night\\""'])
  use(pc, ['set_wallpaper', { name: ' sea OF ' }])
  assert.equal(pc.saved().wallpaper, LAKE.file)
  assert.match(use(pc, ['set_wallpaper', { name: 'sea' }])[0], /^!2 wallpapers match.*"海 Sea & sky","Sea of clouds"/)
  assert.equal(pc.saved().wallpaper, LAKE.file)
})

test('the list shows what is on and the names, and never a path', () => {
  const pc = makePc({ wallpapers: [CITY, null, { file: 'x' }, SEA, LAKE] })
  const [all, some] = use(pc, ['list_wallpapers'], ['list_wallpapers', { search: 'SEA' }]).map(text => JSON.parse(text))
  const state = { on: true, opacity: 85, appIsRunning: true, now: CITY.title }
  assert.deepEqual(all, { ...state, wallpapers: [CITY.title, SEA.title, LAKE.title], notShown: 0 })
  assert.deepEqual(some.wallpapers, [SEA.title, LAKE.title])

  const wallpapers = Array.from({ length: 203 }, (_, index) => ({ file: `D:\\${index}.png`, title: `Picture ${index}` }))
  const many = makePc({ settings: { readableTheme: true, on: false }, wallpapers })
  const long = JSON.parse(use(many, ['list_wallpapers'])[0])
  assert.deepEqual([long.on, long.opacity, long.wallpapers.length, long.notShown], [false, 60, 200, 3])
})

test('a wrong opacity or name changes nothing', () => {
  const pc = makePc()
  const wrong = [39, 101, 55.5, '70', null, undefined].map(opacity => ['set_opacity', { opacity }])
  for (const text of use(pc, ...wrong, ['set_opacity'])) assert.match(text, /^!The opacity is a whole number from 40/)
  const names = [{}, { name: '  ' }, { name: 'moon' }].map(input => ['set_wallpaper', input])
  assert.match(use(pc, ...names).join(), /^!Which.*!Which.*!No wallpaper has this name: moon$/)
  assert.deepEqual(use(makePc({ wallpapers: [] }), ['next_wallpaper']), ['!WeWallpaper has no wallpapers yet.'])
  assert.deepEqual(pc.saved(), SETTINGS)
})

test('without the app, or when it cannot understand the settings, it writes nothing', () => {
  const calls = [
    ['list_wallpapers'],
    ['set_wallpaper', { name: 'sea' }],
    ['next_wallpaper'],
    ['set_opacity', { opacity: 50 }],
    ['turn_on'],
  ]
  const check = (pc, reason) => {
    const before = readFileSync(pc.path('settings.json'), 'utf8')
    for (const text of use(pc, ...calls)) assert.match(text, reason)
    assert.equal(readFileSync(pc.path('settings.json'), 'utf8'), before)
  }
  const wrong = ['', 5, 'WeWallpaper.exe', 'D:\\gone\\WeWallpaper.exe', process.execPath, '\\\\pc\\share\\WeWallpaper.exe']
  for (const program of wrong) check(makePc({ status: { program } }), /^!WeWallpaper is not installed.*latest$/)
  check(makePc({ settings: [] }), /^!settings.json is broken/)
  check(makePc({ settings: { ...SETTINGS, schemaVersion: 2 } }), /^!WeWallpaper is newer/)
  check(makePc({ status: { schemaVersion: 2 } }), /^!WeWallpaper is newer/)
})

test('it says when the app is closed', () => {
  const [on, off] = use(makePc({ status: { running: false } }), ['turn_on'], ['turn_off'])
  assert.equal(on, 'The wallpaper is on. But WeWallpaper is not running. Open it from the Start menu.')
  assert.equal(off, 'The wallpaper is off.')
})
