import { describe, expect, it, vi } from 'vitest'
import { api } from '../../api/client'
import { answer } from '../../test/apiClient'
import { recordListingView } from './views'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('recordListingView', () => {
  it('when called then posts to the listing views with a visitor id header', () => {
    answer('post', { '/listings/l-1/views': undefined })

    recordListingView('l-1')

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/views', undefined, expect.objectContaining({ headers: { 'X-Visitor-Id': expect.any(String) } }))
  })

  it('given localStorage has a visitor id when called then reuses it', () => {
    localStorage.setItem('campusmarket.visitorId', 'fixed-visitor')
    answer('post', { '/listings/l-1/views': undefined })

    recordListingView('l-1')

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/views', undefined, { headers: { 'X-Visitor-Id': 'fixed-visitor' } })
  })

  it('given localStorage is blocked when called then still posts with a generated visitor id', () => {
    const getItem = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    answer('post', { '/listings/l-1/views': undefined })

    recordListingView('l-1')

    expect(api.post).toHaveBeenCalled()
    getItem.mockRestore()
  })

  it('given the api fails when called then swallows the error', () => {
    answer('post', { '/listings/l-1/views': new Error('server down') })

    expect(() => recordListingView('l-1')).not.toThrow()
  })
})
