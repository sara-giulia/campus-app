import type { TKey } from '../ro/index.ts'
import { enCommon } from './common.ts'
import { enMenu } from './menu.ts'
import { enAuth } from './auth.ts'
import { enListings } from './listings.ts'
import { enMessages } from './messages.ts'
import { enModeration } from './moderation.ts'
import { enUi } from './ui.ts'
import { enMl } from './ml.ts'
import { enSaved } from './saved.ts'
import { enHelp } from './help.ts'

// English texts. Same keys as ro, grouped across en/*.ts.
export const en: Record<TKey, string> = {
  ...enCommon,
  ...enMenu,
  ...enAuth,
  ...enListings,
  ...enMessages,
  ...enModeration,
  ...enUi,
  ...enMl,
  ...enSaved,
  ...enHelp,
}
