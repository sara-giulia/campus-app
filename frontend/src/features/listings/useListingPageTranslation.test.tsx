import { act, renderHook, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { useListingPageTranslation } from './useListingPageTranslation'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('useListingPageTranslation', () => {
  it('given Romanian when initialized then does not call the api', () => {
    const { result } = renderHook(() => useListingPageTranslation('l-1', 'ro'))

    expect(result.current.translation).toBeNull()
    expect(result.current.showTranslated).toBe(false)
  })

  it('given English when initialized then auto-fetches and shows the translation', async () => {
    answer('get', { '/listings/l-1/translation?lang=en': { title: 'English title', description: null, source: 'en' } })

    const { result } = renderHook(() => useListingPageTranslation('l-1', 'en'))

    await waitFor(() => expect(result.current.showTranslated).toBe(true))
    expect(result.current.translation?.title).toBe('English title')
  })

  it('given the api fails for English when auto-fetched then keeps the original without error', async () => {
    answer('get', { '/listings/l-1/translation?lang=en': new ApiError(404, 'Not.Found', 'none') })

    const { result } = renderHook(() => useListingPageTranslation('l-1', 'en'))

    await new Promise((r) => setTimeout(r, 0))
    expect(result.current.translation).toBeNull()
  })

  it('given no cached translation when translateToEnglish is called then fetches and shows it', async () => {
    answer('get', { '/listings/l-1/translation?lang=en': { title: 'English', description: null, source: 'en' } })
    const { result } = renderHook(() => useListingPageTranslation('l-1', 'ro'))

    await act(async () => {
      await result.current.translateToEnglish()
    })

    expect(result.current.showTranslated).toBe(true)
    expect(result.current.translation?.title).toBe('English')
  })

  it('given a cached translation when translateToEnglish is called again then just shows it', async () => {
    answer('get', { '/listings/l-1/translation?lang=en': { title: 'English', description: null, source: 'en' } })
    const { result } = renderHook(() => useListingPageTranslation('l-1', 'ro'))
    await act(async () => {
      await result.current.translateToEnglish()
    })
    act(() => result.current.setShowTranslated(false))

    await act(async () => {
      await result.current.translateToEnglish()
    })

    expect(result.current.showTranslated).toBe(true)
  })

  it('given translateToEnglish fails when called then sets the translation error', async () => {
    answer('get', { '/listings/l-1/translation?lang=en': new ApiError(503, 'Translator.Unavailable', 'no') })
    const { result } = renderHook(() => useListingPageTranslation('l-1', 'ro'))

    await act(async () => {
      await result.current.translateToEnglish()
    })

    expect(result.current.translationError).not.toBeNull()
  })

  it('given the language changes when read then resets the cached translation', async () => {
    answer('get', { '/listings/l-1/translation?lang=en': { title: 'English', description: null, source: 'en' } })
    const { result, rerender } = renderHook(({ lang }: { lang: string }) => useListingPageTranslation('l-1', lang), { initialProps: { lang: 'en' } })
    await waitFor(() => expect(result.current.translation).not.toBeNull())

    rerender({ lang: 'ro' })

    expect(result.current.translation).toBeNull()
    expect(result.current.showTranslated).toBe(false)
  })
})
