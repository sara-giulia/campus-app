import { describe, expect, it, vi } from 'vitest'
import { api } from '../api/client'
import { answer } from '../test/apiClient'
import { pushBackend } from './backend'

vi.mock('../api/client', () => import('../test/apiClient'))

describe('pushBackend', () => {
  it('when publicKey is called then returns the public key from the api', async () => {
    answer('get', { '/push/public-key': { publicKey: 'VAPID-KEY' } })

    expect(await pushBackend.publicKey()).toBe('VAPID-KEY')
  })

  it('when save is called then posts the subscription to the api', async () => {
    answer('post', { '/push/subscriptions': undefined })
    const sub = { endpoint: 'e', p256dh: 'p', auth: 'a' }

    await pushBackend.save(sub)

    expect(api.post).toHaveBeenCalledWith('/push/subscriptions', sub)
  })

  it('when remove is called then deletes the subscription with the endpoint in the body', async () => {
    answer('delete', { '/push/subscriptions': undefined })

    await pushBackend.remove('endpoint-x')

    expect(api.delete).toHaveBeenCalledWith('/push/subscriptions', { body: { endpoint: 'endpoint-x' } })
  })
})
