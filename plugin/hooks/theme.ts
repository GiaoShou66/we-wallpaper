// Black surfaces and white text, so Claude stays readable in front of a bright wallpaper.
import type { ThemeSetArgs } from 'claude-code'

import { COLORS } from './colors'

export const READABLE: ThemeSetArgs = {
  colors: COLORS,
  backdrop: { color: '#000000' },
  overrideColorScheme: 'dark',
}
