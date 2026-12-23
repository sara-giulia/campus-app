import type { HelpChatMessage } from './types'

// Chat history lives only in this browser's localStorage. Clearing site data wipes it; the
// server never sees a thread id. Capped at the last MAX_PERSISTED turns so an endless
// conversation cannot blow up localStorage.
const STORAGE_KEY = 'campusmarket-help-chat-v1'
const MAX_PERSISTED = 30

export function loadMessages(): HelpChatMessage[] {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY)
    if (!raw) return []
    const parsed = JSON.parse(raw) as HelpChatMessage[]
    if (!Array.isArray(parsed)) return []
    return parsed.filter(isMessage).slice(-MAX_PERSISTED)
  } catch {
    return []
  }
}

export function saveMessages(messages: HelpChatMessage[]): void {
  try {
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(messages.slice(-MAX_PERSISTED)))
  } catch {
    // Quota or private-mode error: keep the in-memory state, drop the persistence.
  }
}

export function clearMessages(): void {
  try {
    window.localStorage.removeItem(STORAGE_KEY)
  } catch {
    // Nothing to do if the storage is unavailable.
  }
}

function isMessage(value: unknown): value is HelpChatMessage {
  if (!value || typeof value !== 'object') return false
  const m = value as Partial<HelpChatMessage>
  return typeof m.id === 'string' && (m.role === 'user' || m.role === 'assistant') && typeof m.text === 'string'
}
