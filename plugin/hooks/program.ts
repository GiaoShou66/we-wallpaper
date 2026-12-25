// Finds and starts the app. These are the only programs that this plugin runs.
import type { EngineInterface } from 'claude-code'

import { PROGRAM } from './config'

// WMI starts the app outside of Claude. If Claude started it, an update of Claude would close it.
// The path comes in a variable, so nothing in it can become a command.
const START = [
  '$quote = [string][char]34',
  "$line = $quote + $env:WE_WALLPAPER_PROGRAM + $quote + ' --tray'",
  '$made = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $line } -ErrorAction Stop',
  'exit $made.ReturnValue',
].join('; ')

// status.json can be wrong after a power cut, so this asks Windows.
export async function isRunning($: EngineInterface): Promise<boolean> {
  const list = await $.process.run(['tasklist.exe', '/FI', `IMAGENAME eq ${PROGRAM}`, '/FO', 'CSV', '/NH'])
  return list.stdout.toLowerCase().includes(PROGRAM.toLowerCase())
}

export async function start($: EngineInterface, program: string): Promise<boolean> {
  const command = ['powershell.exe', '-NoProfile', '-NonInteractive', '-Command', START]
  const result = await $.process.run(command, { env: { WE_WALLPAPER_PROGRAM: program } })
  return result.exitCode === 0
}
