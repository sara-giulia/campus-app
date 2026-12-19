import { act, renderHook, waitFor } from '@testing-library/react'
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { api } from '../../test/apiClient'
import { LanguageProvider } from '../../i18n/LanguageProvider'
import { useDuplicateCheck } from './useDuplicateCheck'
import type { DuplicateListingItem } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

vi.mock('./DuplicateWarningDialog', () => ({
  DuplicateWarningDialog: ({ onDecide }: { onDecide: (d: 'publish' | 'cancel') => void }) => (
    <div data-testid="duplicate-dialog">
      <button type="button" onClick={() => onDecide('publish')}>
        continue
      </button>
      <button type="button" onClick={() => onDecide('cancel')}>
        cancel
      </button>
    </div>
  ),
}))

const DUPLICATE: DuplicateListingItem = {
  id: 'dup-1',
  title: 'Algebra',
  price: 90,
  coverPhotoUrl: null,
  similarity: 0.9,
  slug: 'algebra',
} as unknown as DuplicateListingItem

const wrapper = ({ children }: { children: React.ReactNode }) => <LanguageProvider>{children}</LanguageProvider>

beforeEach(() => {
  vi.resetAllMocks()
})

describe('useDuplicateCheck', () => {
  it('given no duplicates (checked, empty list) when confirmPublish runs then returns "publish"', async () => {
    vi.mocked(api.get).mockResolvedValue({ checked: true, items: [] })

    const { result } = renderHook(() => useDuplicateCheck(), { wrapper })
    const decision = await act(async () => await result.current.confirmPublish('l-1'))

    expect(decision).toBe('publish')
  })

  it('given the duplicate check was skipped (checked: false) then returns "publish"', async () => {
    vi.mocked(api.get).mockResolvedValue({ checked: false, items: [] })

    const { result } = renderHook(() => useDuplicateCheck(), { wrapper })
    const decision = await act(async () => await result.current.confirmPublish('l-1'))

    expect(decision).toBe('publish')
  })

  it('given the api fails when calling confirmPublish then returns "publish" (never blocks a publish)', async () => {
    vi.mocked(api.get).mockRejectedValue(new Error('boom'))

    const { result } = renderHook(() => useDuplicateCheck(), { wrapper })
    const decision = await act(async () => await result.current.confirmPublish('l-1'))

    expect(decision).toBe('publish')
  })

  it('given duplicates when confirmPublish runs then shows the dialog and resolves on "publish"', async () => {
    vi.mocked(api.get).mockResolvedValue({ checked: true, items: [DUPLICATE] })

    const { result } = renderHook(() => useDuplicateCheck(), { wrapper })
    let pending: Promise<'publish' | 'cancel' | 'renewed'> | null = null
    act(() => {
      pending = result.current.confirmPublish('l-1')
    })

    await waitFor(() => expect(result.current.dialog).toBeTruthy())

    const dialogNode = result.current.dialog as React.ReactElement<{ onDecide: (d: 'publish' | 'cancel') => void }>
    act(() => {
      dialogNode.props.onDecide('publish')
    })
    await expect(pending!).resolves.toBe('publish')
  })

  it('given duplicates when the seller cancels in the dialog then resolves with "cancel"', async () => {
    vi.mocked(api.get).mockResolvedValue({ checked: true, items: [DUPLICATE] })

    const { result } = renderHook(() => useDuplicateCheck(), { wrapper })
    let pending: Promise<'publish' | 'cancel' | 'renewed'> | null = null
    act(() => {
      pending = result.current.confirmPublish('l-1')
    })

    await waitFor(() => expect(result.current.dialog).toBeTruthy())

    const dialogNode = result.current.dialog as React.ReactElement<{ onDecide: (d: 'publish' | 'cancel') => void }>
    act(() => {
      dialogNode.props.onDecide('cancel')
    })
    await expect(pending!).resolves.toBe('cancel')
  })

  it('given a decision when fired then clears the dialog', async () => {
    vi.mocked(api.get).mockResolvedValue({ checked: true, items: [DUPLICATE] })

    const { result } = renderHook(() => useDuplicateCheck(), { wrapper })
    act(() => {
      void result.current.confirmPublish('l-1')
    })

    await waitFor(() => expect(result.current.dialog).toBeTruthy())
    const dialogNode = result.current.dialog as React.ReactElement<{ onDecide: (d: 'publish' | 'cancel') => void }>
    act(() => {
      dialogNode.props.onDecide('publish')
    })

    await waitFor(() => expect(result.current.dialog).toBeNull())
  })
})
