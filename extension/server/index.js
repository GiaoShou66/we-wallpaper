// The MCP server that Claude Desktop starts. It reads one JSON message per line from stdin and answers on stdout.
import { MANIFEST } from './config.js'
import { runTool, tools } from './tools.js'

const PROTOCOLS = ['2025-11-25', '2025-06-18', '2024-11-05'] // the newest first
const INSTRUCTIONS =
  'WeWallpaper shows a live wallpaper behind the Claude Desktop window on this PC. When the user types "/wallpaper", ' +
  'alone or with on, off, next, set <name> or opacity <40-100>, use these tools. It is not an unknown command.'

let rest = '' // a message can come in pieces
process.stdin.setEncoding('utf8')
for await (const text of process.stdin) {
  const lines = (rest + text).split('\n')
  rest = lines.pop()
  // One after the other, so two changes cannot overwrite each other.
  for (const line of lines) await answer(line)
}

async function answer(line) {
  const message = read(line)
  if (message === undefined || message.id === undefined) return // without an id, nobody waits for an answer
  const { id, method, params } = message
  process.stdout.write(`${JSON.stringify({ jsonrpc: '2.0', id, ...(await reply(method, params ?? {})) })}\n`)
}

// Undefined when it is not a message for us.
function read(line) {
  try {
    const message = JSON.parse(line)
    if (typeof message?.method === 'string') return message
  } catch {
    // It has no id, so there is nobody to tell.
  }
  return undefined
}

async function reply(method, params) {
  if (method === 'initialize') return { result: introduce(params.protocolVersion) }
  if (method === 'ping') return { result: {} }
  if (method === 'tools/list') return { result: { tools } }
  if (method === 'tools/call') {
    const tool = tools.find(one => one.name === params.name)
    if (tool !== undefined) return { result: await runTool(tool, params.arguments ?? {}) }
    return { error: { code: -32602, message: `Unknown tool: ${params.name}` } }
  }
  return { error: { code: -32601, message: `Unknown method: ${method}` } }
}

function introduce(wanted) {
  let protocolVersion = PROTOCOLS[0]
  if (PROTOCOLS.includes(wanted)) protocolVersion = wanted
  const serverInfo = { name: MANIFEST.name, version: MANIFEST.version }
  return { protocolVersion, capabilities: { tools: {} }, serverInfo, instructions: INSTRUCTIONS }
}
