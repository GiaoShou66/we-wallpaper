// Draws the panel. Every button saves at once.
import type { ElementTable, EngineInterface, On } from 'claude-code'

import type { Panel } from '../types'
import { change, explain, runSafely, setOpacity, show, showNext } from './commands'
import { DOWNLOAD_PAGE, LOWEST_OPACITY, PAGE_SIZE } from './config'
import { look, readPicture, readWallpapers } from './files'
import type { Look, Settings, Wallpaper } from './files'
import { follow, recall, remember } from './state'

export const PANE = 'we-wallpaper'

export function addPanel(on: On): void {
  on('ui.render', { component: 'Pane', requestId: PANE }, async ($, e) => {
    const ui = $.ui.resolve(e)
    const { Box, Link, Text } = ui
    const now = await recall($)
    const files = await look($)
    if (files.problem === 'missing') {
      return (
        <Box flexDirection="column" gap={1}>
          <Text>WeWallpaper is not installed.</Text>
          <Link href={DOWNLOAD_PAGE} label="Get WeWallpaper for Windows" />
        </Box>
      )
    }
    if (files.problem !== '') return <Text>{explain(files.problem)}</Text>
    return (
      <Box flexDirection="column" gap={1}>
        <Text bold>{describe(files)}</Text>
        {files.status.lastError !== '' && <Text dimColor>Last error: {files.status.lastError}</Text>}
        {drawSettings($, ui, files.settings)}
        {now.message !== '' && <Text dimColor>{now.message}</Text>}
        {await drawWallpapers($, ui, now)}
      </Box>
    )
  })
}

function describe({ settings, status }: Look): string {
  if (!status.running) return 'WeWallpaper is not running. A change here starts it.'
  if (!settings.on) return 'The wallpaper is off.'
  if (status.title === '') return 'Pick a wallpaper.'
  return `Behind Claude: ${status.title}`
}

function drawSettings($: EngineInterface, ui: ElementTable, settings: Settings) {
  const { Box, Button, Select } = ui
  const { on, opacity, readableTheme, sound } = settings
  const wallpaperLabel = switchLabel('Wallpaper', on)
  const soundLabel = switchLabel('Sound', sound)
  const themeLabel = switchLabel('Readable theme', readableTheme)
  return (
    <Box flexDirection="column" gap={1}>
      <Box flexWrap="wrap" gap={1}>
        <Button key="on" label={wallpaperLabel} onPress={() => save($, { on: !on })} />
        <Button key="next" label="Next wallpaper" onPress={() => press($, () => showNext($))} />
        <Button key="sound" label={soundLabel} onPress={() => save($, { sound: !sound })} />
        <Button key="theme" label={themeLabel} onPress={() => save($, { readableTheme: !readableTheme })} />
      </Box>
      <Select
        key="opacity"
        label="Opacity of Claude"
        options={opacityOptions(opacity)}
        value={String(opacity)}
        onSelect={value => press($, () => setOpacity($, Number(value)))}
      />
    </Box>
  )
}

async function drawWallpapers($: EngineInterface, ui: ElementTable, { page, search }: Panel) {
  const { Box, Button, Input, Text } = ui
  const all = await readWallpapers($)
  const found = all.filter(one => one.title.toLowerCase().includes(search.toLowerCase()))
  const first = page * PAGE_SIZE
  const shown = found.slice(first, first + PAGE_SIZE)
  const pictures = await Promise.all(shown.map(one => readPicture($, one.thumbnail)))
  return (
    <Box flexDirection="column" gap={1}>
      <Input
        key="search"
        label="Search"
        value={search}
        submitLabel="search"
        onSubmit={text => remember($, { search: text.trim(), page: 0 })}
      />
      {shown.map((one, index) => drawWallpaper($, ui, one, pictures[index]))}
      <Box gap={1}>
        {page > 0 && <Button key="back" label="Back" onPress={() => remember($, { page: page - 1 })} />}
        {found.length > first + PAGE_SIZE && (
          <Button key="more" label="More" onPress={() => remember($, { page: page + 1 })} />
        )}
        <Text dimColor>
          {first + shown.length} of {found.length}
        </Text>
      </Box>
    </Box>
  )
}

function drawWallpaper($: EngineInterface, ui: ElementTable, one: Wallpaper, picture: string | undefined) {
  const { Box, Button, Image } = ui // older versions of Claude Code have no Image
  return (
    <Box key={one.file} alignItems="center" gap={1}>
      {Image !== undefined && picture !== undefined && (
        <Image source={{ png: picture }} columns={16} rows={4} alt=" " />
      )}
      <Button key={one.file} label={one.title} onPress={() => press($, () => show($, one))} />
    </Box>
  )
}

function save($: EngineInterface, changes: Partial<Settings>): Promise<void> {
  return press($, () => change($, changes, ''))
}

async function press($: EngineInterface, action: () => Promise<string>): Promise<void> {
  await remember($, { message: await runSafely(action) })
  await follow($)
}

function switchLabel(name: string, isOn: boolean): string {
  if (isOn) return `${name}: on`
  return `${name}: off`
}

function opacityOptions(now: number) {
  const levels = new Set([now])
  for (let level = LOWEST_OPACITY; level <= 100; level += 5) levels.add(level)
  return [...levels].sort((a, b) => a - b).map(level => ({ value: String(level), label: `${level}%` }))
}
