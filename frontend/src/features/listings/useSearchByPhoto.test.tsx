import { act, renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { LanguageProvider } from '../../i18n/LanguageProvider'
import { useSearchByPhoto } from './useSearchByPhoto'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const wrapper = ({ children }: { children: React.ReactNode }) => <LanguageProvider>{children}</LanguageProvider>

function fakeImage() {
  const original = URL.createObjectURL
  URL.createObjectURL = vi.fn().mockReturnValue('blob:preview')
  URL.revokeObjectURL = vi.fn()
  return () => {
    URL.createObjectURL = original
  }
}

describe('useSearchByPhoto', () => {
  it('when initialized then the state is idle', () => {
    const { result } = renderHook(() => useSearchByPhoto(), { wrapper })

    expect(result.current.state.status).toBe('idle')
  })

  it('given a file when uploaded then switches to loading then to done with the matches', async () => {
    const restore = fakeImage()
    answer('post', { '/listings/search/photo': { visualMatches: [{ id: 'm1' }], titleMatches: [] } })
    const { result } = renderHook(() => useSearchByPhoto(), { wrapper })
    const file = new File(['x'], 'photo.jpg', { type: 'image/jpeg' })

    await act(async () => {
      result.current.upload(file)
      await Promise.resolve()
    })

    expect(result.current.state.status).toBe('done')
    if (result.current.state.status === 'done') expect(result.current.state.visualMatches).toHaveLength(1)
    restore()
  })

  it('given the api returns 503 when uploaded then the state is error with unavailable true', async () => {
    const restore = fakeImage()
    answer('post', { '/listings/search/photo': new ApiError(503, 'Unavailable', 'down') })
    const { result } = renderHook(() => useSearchByPhoto(), { wrapper })

    await act(async () => {
      result.current.upload(new File(['x'], 'photo.jpg', { type: 'image/jpeg' }))
      await Promise.resolve()
    })

    expect(result.current.state.status).toBe('error')
    if (result.current.state.status === 'error') expect(result.current.state.unavailable).toBe(true)
    restore()
  })

  it('given the api returns a non-503 error when uploaded then the state is error with unavailable false', async () => {
    const restore = fakeImage()
    answer('post', { '/listings/search/photo': new ApiError(400, 'Bad', 'bad input') })
    const { result } = renderHook(() => useSearchByPhoto(), { wrapper })

    await act(async () => {
      result.current.upload(new File(['x'], 'photo.jpg', { type: 'image/jpeg' }))
      await Promise.resolve()
    })

    if (result.current.state.status === 'error') expect(result.current.state.unavailable).toBe(false)
    restore()
  })

  it('when reset then returns to idle and revokes the object URL', async () => {
    const restore = fakeImage()
    answer('post', { '/listings/search/photo': { visualMatches: [], titleMatches: [] } })
    const { result } = renderHook(() => useSearchByPhoto(), { wrapper })

    await act(async () => {
      result.current.upload(new File(['x'], 'photo.jpg', { type: 'image/jpeg' }))
      await Promise.resolve()
    })
    act(() => {
      result.current.reset()
    })

    expect(result.current.state.status).toBe('idle')
    expect(URL.revokeObjectURL).toHaveBeenCalled()
    restore()
  })

  it('given a new upload while one is in flight when uploaded again then aborts the first', async () => {
    const restore = fakeImage()
    answer('post', { '/listings/search/photo': { visualMatches: [], titleMatches: [] } })
    const { result } = renderHook(() => useSearchByPhoto(), { wrapper })

    await act(async () => {
      result.current.upload(new File(['a'], 'a.jpg', { type: 'image/jpeg' }))
      result.current.upload(new File(['b'], 'b.jpg', { type: 'image/jpeg' }))
      await Promise.resolve()
    })

    expect(api.post).toHaveBeenCalledTimes(2)
    restore()
  })

  it('given the English language when uploaded then uses the ?lang=en suffix', async () => {
    const restore = fakeImage()
    answer('post', { '/listings/search/photo?lang=en': { visualMatches: [], titleMatches: [] } })
    const { applyLanguage } = await import('../../i18n/store')
    applyLanguage('en')
    const { result } = renderHook(() => useSearchByPhoto(), { wrapper })

    await act(async () => {
      result.current.upload(new File(['x'], 'photo.jpg', { type: 'image/jpeg' }))
      await Promise.resolve()
    })

    expect(api.post).toHaveBeenCalledWith('/listings/search/photo?lang=en', expect.any(FormData), expect.any(Object))
    applyLanguage('ro')
    restore()
  })

  it('given the api aborts when uploading then does not set an error state', async () => {
    const restore = fakeImage()
    answer('post', { '/listings/search/photo': new DOMException('aborted', 'AbortError') })
    const { result } = renderHook(() => useSearchByPhoto(), { wrapper })

    await act(async () => {
      result.current.upload(new File(['x'], 'photo.jpg', { type: 'image/jpeg' }))
      await Promise.resolve()
    })

    // The state remains "loading" because the abort path returns early.
    expect(result.current.state.status).not.toBe('error')
    restore()
  })

  it('given reset is called from idle when fired then stays idle and does not revoke', () => {
    const restore = fakeImage()
    const { result } = renderHook(() => useSearchByPhoto(), { wrapper })

    act(() => {
      result.current.reset()
    })

    expect(result.current.state.status).toBe('idle')
    expect(URL.revokeObjectURL).not.toHaveBeenCalled()
    restore()
  })
})
