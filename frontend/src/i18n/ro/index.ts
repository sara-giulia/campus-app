// Romanian texts (the default language). Keys are grouped by feature across ro/*.ts.
// To add a text: add the key to the right ro/*.ts file, then the English text in en/*.ts.
import { roCommon } from './common.ts'
import { roMenu } from './menu.ts'
import { roAuth } from './auth.ts'
import { roListings } from './listings.ts'
import { roMessages } from './messages.ts'
import { roModeration } from './moderation.ts'
import { roUi } from './ui.ts'
import { roMl } from './ml.ts'
import { roSaved } from './saved.ts'
import { roHelp } from './help.ts'

export const ro = {
  ...roCommon,
  ...roMenu,
  ...roAuth,
  ...roListings,
  ...roMessages,
  ...roModeration,
  ...roUi,
  ...roMl,
  ...roSaved,
  ...roHelp,
}

export type TKey = keyof typeof ro
