import { api } from '../api/client'
import type { PushBackend } from './subscription'

export const pushBackend: PushBackend = {
  publicKey: async () => (await api.get<{ publicKey: string }>('/push/public-key')).publicKey,
  save: (subscription) => api.post<void>('/push/subscriptions', subscription),
  remove: (endpoint) => api.delete<void>('/push/subscriptions', { body: { endpoint } }),
}
