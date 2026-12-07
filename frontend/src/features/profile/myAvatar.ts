import { useEffect, useSyncExternalStore } from 'react'
import { api } from '../../api/client'

// The signed-in member's picture, shared by the header and the profile page, so a change shows at once.
let current: { userId: string; url: string | null } | null = null
const listeners = new Set<() => void>()

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export function setMyAvatar(userId: string, url: string | null) {
  current = { userId, url }
  listeners.forEach((listener) => listener())
}

export function useMyAvatar(userId: string | undefined): string | null {
  const value = useSyncExternalStore(subscribe, () => current)

  useEffect(() => {
    if (!userId) return
    const controller = new AbortController()
    api
      .get<{ avatarUrl: string | null }>('/members/me', { signal: controller.signal })
      .then((data) => setMyAvatar(userId, data.avatarUrl))
      .catch(() => {
        // The initials stay.
      })
    return () => controller.abort()
  }, [userId])

  return value && value.userId === userId ? value.url : null
}
