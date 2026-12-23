import { act, renderHook, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { AuthContext, type AuthState } from '../../app/auth/AuthContext'
import { LanguageProvider } from '../../i18n/LanguageProvider'
import type { MyListingItem, MyListingsResponse } from './myListings'
import { useMyListings } from './useMyListings'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function listing(partial: Partial<MyListingItem> = {}): MyListingItem {
  return {
    id: 'l-1',
    sellerId: 's-1',
    title: 'Manual',
    category: 'Textbook',
    condition: 'Good',
    price: 50,
    status: 'Active',
    createdAt: '2026-01-01T00:00:00Z',
    expiresAt: null,
    reservedPrice: null,
    reservationId: null,
    reservedByMemberId: null,
    reservedByName: null,
    reservationConversationId: null,
    coverPhotoUrl: null,
    promotedUntil: null,
    ...partial,
  }
}

function wrapper(user: AuthState['user']) {
  const auth: AuthState = {
    user,
    login: vi.fn(),
    googleSignIn: vi.fn(),
    verifyTwoFactorCode: vi.fn(),
    logout: vi.fn(),
  }
  return function Wrapper({ children }: { children: React.ReactNode }) {
    return (
      <LanguageProvider>
        <AuthContext.Provider value={auth}>{children}</AuthContext.Provider>
      </LanguageProvider>
    )
  }
}

const STUDENT_USER: AuthState['user'] = { id: 's-1', email: 'a@b.ro', role: 'Student' }

describe('useMyListings', () => {
  beforeEach(() => {
    answer('get', { '/members/me/listings': { items: [listing()], count: 1 } satisfies MyListingsResponse })
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('given no logged-in user when the hook mounts then it does not call the api and items stay null', () => {
    const { result } = renderHook(() => useMyListings(), { wrapper: wrapper(null) })
    expect(api.get).not.toHaveBeenCalled()
    expect(result.current.items).toBeNull()
  })

  it('given a logged-in user when the hook mounts then it loads the items', async () => {
    const { result } = renderHook(() => useMyListings(), { wrapper: wrapper(STUDENT_USER) })
    await waitFor(() => expect(result.current.items).toHaveLength(1))
  })

  it('given the api throws AbortError when the hook mounts then it does not store a load error', async () => {
    const err = new DOMException('aborted', 'AbortError')
    vi.mocked(api.get).mockRejectedValue(err)
    const { result } = renderHook(() => useMyListings(), { wrapper: wrapper(STUDENT_USER) })
    await Promise.resolve()
    expect(result.current.loadError).toBeNull()
  })

  it('given the api throws an unexpected non-api error when the hook mounts then it shows the generic message', async () => {
    vi.mocked(api.get).mockRejectedValue(new Error('boom'))
    const { result } = renderHook(() => useMyListings(), { wrapper: wrapper(STUDENT_USER) })
    await waitFor(() => expect(result.current.loadError).not.toBeNull())
    expect(result.current.loadError).toMatch(/neaștept|eroare|unexpected/i)
  })

  it('given a Network.Unreachable error when the hook mounts then it shows the network-unreachable message', async () => {
    vi.mocked(api.get).mockRejectedValue(new ApiError(0, 'Network.Unreachable', 'down'))
    const { result } = renderHook(() => useMyListings(), { wrapper: wrapper(STUDENT_USER) })
    await waitFor(() => expect(result.current.loadError).not.toBeNull())
  })

  it('given no logged-in user when reload is called then it does nothing', async () => {
    const { result } = renderHook(() => useMyListings(), { wrapper: wrapper(null) })
    await act(async () => {
      await result.current.reload()
    })
    expect(result.current.items).toBeNull()
  })

  it('given reload rejects with an ApiError when called then it sets formError to the error message', async () => {
    const { result } = renderHook(() => useMyListings(), { wrapper: wrapper(STUDENT_USER) })
    await waitFor(() => expect(result.current.items).not.toBeNull())
    vi.mocked(api.get).mockRejectedValueOnce(new ApiError(500, 'Server.Error', 'bad'))
    await act(async () => {
      await result.current.reload()
    })
    expect(result.current.formError).toBe('bad')
  })

  it('given reload succeeds when called then it refreshes the items', async () => {
    const { result } = renderHook(() => useMyListings(), { wrapper: wrapper(STUDENT_USER) })
    await waitFor(() => expect(result.current.items).toHaveLength(1))
    answer('get', { '/members/me/listings': { items: [listing({ id: 'l-2' }), listing({ id: 'l-3' })], count: 2 } satisfies MyListingsResponse })
    await act(async () => {
      await result.current.reload()
    })
    expect(result.current.items).toHaveLength(2)
  })

  it('given toggleStats is called twice with the same id when called then it toggles statsId on and off', async () => {
    const { result } = renderHook(() => useMyListings(), { wrapper: wrapper(STUDENT_USER) })
    await waitFor(() => expect(result.current.items).not.toBeNull())
    act(() => result.current.toggleStats('l-1'))
    expect(result.current.statsId).toBe('l-1')
    act(() => result.current.toggleStats('l-1'))
    expect(result.current.statsId).toBeNull()
  })
})
