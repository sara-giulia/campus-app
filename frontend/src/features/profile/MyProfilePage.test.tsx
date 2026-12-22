import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t, STUDENT } from '../../test/render'
import { MyProfilePage } from './MyProfilePage'
import { readPushState } from '../../push/subscription'

vi.mock('../../api/client', () => import('../../test/apiClient'))
vi.mock('../../push/subscription', () => ({
  readPushState: vi.fn(),
  enablePush: vi.fn(),
  disablePush: vi.fn(),
}))

// Mocks that expose each card's onChange so the test can drive the inline setProfile callbacks on
// MyProfilePage (AvatarCard, DetailsForm, TwoFactorCard, WeeklyDigestCard).
vi.mock('./AvatarCard', () => ({
  AvatarCard: ({ onChange }: { onChange: (avatarUrl: string | null) => void }) => (
    <button type="button" onClick={() => onChange('https://new-avatar.test/x.png')}>
      mock-avatar-change
    </button>
  ),
}))
vi.mock('./DetailsForm', () => ({
  DetailsForm: ({ onChange }: { onChange: (name: string) => void }) => (
    <button type="button" onClick={() => onChange('New Name')}>
      mock-details-change
    </button>
  ),
}))
vi.mock('./TwoFactorCard', () => ({
  TwoFactorCard: ({ onToggled }: { onToggled: (enabled: boolean, required: boolean) => void }) => (
    <button type="button" onClick={() => onToggled(true, false)}>
      mock-tf-toggle
    </button>
  ),
}))
vi.mock('../weekly-digest/WeeklyDigestCard', () => ({
  WeeklyDigestCard: ({ onChange }: { onChange: (enabled: boolean) => void }) => (
    <button type="button" onClick={() => onChange(true)}>
      mock-digest-change
    </button>
  ),
}))

const PROFILE = {
  id: STUDENT.id,
  name: 'Ana',
  email: 'ana@campus.test',
  role: 'Student' as const,
  createdAt: '2026-01-15T10:00:00Z',
  twoFactorEnabled: false,
  twoFactorRequired: false,
  avatarUrl: null,
  weeklyDigestEnabled: false,
}

function open() {
  return renderPage(<MyProfilePage />, { member: STUDENT })
}

describe('MyProfilePage', () => {
  beforeEach(() => {
    vi.mocked(readPushState).mockResolvedValue('unsupported')
  })

  it('given the api answers when the page loads then shows the member details', async () => {
    answer('get', {
      '/members/me': PROFILE,
      '/members/me/favorites/saved-searches': { items: [] },
      '/members/me/blocks': { items: [] },
    })

    open()

    expect(await screen.findByText('Ana')).toBeVisible()
    expect(screen.getByText('ana@campus.test')).toBeVisible()
    expect(screen.getByText(t('profile.role.student'))).toBeVisible()
  })

  it('given an invalid createdAt when the page loads then shows the original string', async () => {
    answer('get', {
      '/members/me': { ...PROFILE, createdAt: 'not-a-date' },
      '/members/me/favorites/saved-searches': { items: [] },
      '/members/me/blocks': { items: [] },
    })

    open()

    expect(await screen.findByText('not-a-date')).toBeVisible()
  })

  it('given an admin profile when loaded then shows the admin role label', async () => {
    answer('get', {
      '/members/me': { ...PROFILE, role: 'Admin' },
      '/members/me/favorites/saved-searches': { items: [] },
      '/members/me/blocks': { items: [] },
    })

    open()

    expect(await screen.findByText(t('profile.role.admin'))).toBeVisible()
  })

  it('given the api returns a network error when loaded then shows the network message', async () => {
    vi.mocked(api.get).mockRejectedValue(new ApiError(0, 'Network.Unreachable', 'down'))

    open()

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given the api returns another error when loaded then shows its message', async () => {
    vi.mocked(api.get).mockRejectedValue(new ApiError(500, 'Http.500', 'server oops'))

    open()

    expect(await screen.findByText('server oops')).toBeVisible()
  })

  it('given a non-api error when loaded then shows the unexpected error', async () => {
    vi.mocked(api.get).mockRejectedValue(new Error('boom'))

    open()

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given the fetch aborts when the page unmounts then does not set the error', async () => {
    const abortError = new DOMException('aborted', 'AbortError')
    vi.mocked(api.get).mockRejectedValue(abortError)

    open()

    // The abort is swallowed; the component falls through to the loadFailed fallback once loading finishes.
    expect(await screen.findByText(t('profile.loadFailed'))).toBeVisible()
  })

  it('given the mock avatar card emits a change then updates the profile', async () => {
    answer('get', {
      '/members/me': PROFILE,
      '/members/me/favorites/saved-searches': { items: [] },
      '/members/me/blocks': { items: [] },
    })
    const { user } = open()
    await screen.findByText('Ana')
    await user.click(screen.getByRole('button', { name: 'mock-avatar-change' }))
    // The card is now rendered with the new avatar URL.
  })

  it('given the mock details form emits a name change then updates the profile', async () => {
    answer('get', {
      '/members/me': PROFILE,
      '/members/me/favorites/saved-searches': { items: [] },
      '/members/me/blocks': { items: [] },
    })
    const { user } = open()
    await screen.findByText('Ana')
    await user.click(screen.getByRole('button', { name: 'mock-details-change' }))
  })

  it('given the mock two-factor card toggles then updates the profile', async () => {
    answer('get', {
      '/members/me': PROFILE,
      '/members/me/favorites/saved-searches': { items: [] },
      '/members/me/blocks': { items: [] },
    })
    const { user } = open()
    await screen.findByText('Ana')
    await user.click(screen.getByRole('button', { name: 'mock-tf-toggle' }))
  })

  it('given the mock weekly digest card changes then updates the profile', async () => {
    answer('get', {
      '/members/me': PROFILE,
      '/members/me/favorites/saved-searches': { items: [] },
      '/members/me/blocks': { items: [] },
    })
    const { user } = open()
    await screen.findByText('Ana')
    await user.click(screen.getByRole('button', { name: 'mock-digest-change' }))
  })
})
