// Connects the plugin to Claude Code: the command, the panel and the readable theme.
import type { Register } from 'claude-code'

import { openApp, runCommand, runSafely } from './commands'
import { addPanel, PANE } from './panel'
import { startFollowing } from './state'

export const register: Register = on => {
  on('session.start', async ($, e, next) => {
    await $.command.register({
      name: 'wallpaper',
      description: 'Change the wallpaper behind Claude',
      argumentHint: '[on | off | next | set <name> | opacity <40-100>]',
      immediate: true,
    })
    await startFollowing($)
    return next(e)
  })

  on('command.run', { command: 'wallpaper' }, async ($, e) => {
    if (e.args.trim() !== '') {
      return { text: await runSafely(() => runCommand($, e.args)), isTextDisplayOnly: true }
    }
    const text = await runSafely(() => openApp($))
    await $.ui.open({ id: PANE, title: 'Wallpaper', focus: true, closeOnEscape: true })
    return { text, isTextDisplayOnly: true }
  })

  addPanel(on)
}
