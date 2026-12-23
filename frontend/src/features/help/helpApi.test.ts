import { describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { answer } from '../../test/apiClient'
import { askHelp } from './helpApi'
import type { HelpAskRequest, HelpAskResponse } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const RESPONSE: HelpAskResponse = { text: 'salut', listings: [] }

describe('helpApi', () => {
  it('given a message when asking help then posts to /help/ask with the request', async () => {
    answer('post', { '/help/ask': RESPONSE })
    const request: HelpAskRequest = { message: 'salut', history: [], lang: 'ro' }

    const result = await askHelp(request)

    expect(result).toEqual(RESPONSE)
    expect(api.post).toHaveBeenCalledWith('/help/ask', request, { signal: undefined })
  })

  it('given an abort signal when asking help then forwards the signal to the API', async () => {
    answer('post', { '/help/ask': RESPONSE })
    const controller = new AbortController()

    await askHelp({ message: 'x', history: [] }, controller.signal)

    expect(api.post).toHaveBeenCalledWith('/help/ask', { message: 'x', history: [] }, { signal: controller.signal })
  })
})
