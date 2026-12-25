export type Panel = {
  search: string
  page: number
  message: string
  seen: string // what the shared files said at the last look
  isReadable: boolean // this session has the readable theme
}

declare module 'claude-code' {
  interface PluginState {
    'we-wallpaper': { panel: Shaped<Panel> }
  }
}
