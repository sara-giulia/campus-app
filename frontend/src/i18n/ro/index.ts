// Romanian texts (the default language). Keys are grouped by feature across ro/*.ts.
// To add a text: add the key to the right ro/*.ts file, then the English text in en/*.ts.
import { roCommon } from './common'
import { roMenu } from './menu'
import { roAuth } from './auth'
import { roListings } from './listings'
import { roMessages } from './messages'
import { roModeration } from './moderation'
import { roUi } from './ui'
import { roMl } from './ml'
import { roSaved } from './saved'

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
}

export type TKey = keyof typeof ro
