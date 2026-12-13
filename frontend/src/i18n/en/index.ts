import type { TKey } from '../ro'
import { enCommon } from './common'
import { enMenu } from './menu'
import { enAuth } from './auth'
import { enListings } from './listings'
import { enMessages } from './messages'
import { enModeration } from './moderation'
import { enUi } from './ui'
import { enMl } from './ml'
import { enSaved } from './saved'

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
}
