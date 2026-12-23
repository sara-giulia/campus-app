import type { Category, Condition } from '../listings/types'

export interface HelpListing {
  id: string
  title: string
  category: Category
  condition: Condition
  price: number
}

export interface HelpAskResponse {
  text: string
  listings: HelpListing[]
}

export interface HelpAskHistoryTurn {
  role: 'User' | 'Assistant'
  text: string
}

export interface HelpAskRequest {
  message: string
  history: HelpAskHistoryTurn[]
  lang?: string
}

// Local chat state persisted in localStorage: ephemeral (no server-side thread), one browser.
export interface HelpChatMessage {
  id: string
  role: 'user' | 'assistant'
  text: string
  listings?: HelpListing[]
}
