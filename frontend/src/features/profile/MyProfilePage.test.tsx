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
  AvatarCard: ({ avatarUrl, onChange }: { avatarUrl: string | null; onChange: (avatarUrl: string | null) => void }) => (
    <div>
      <span data-testid="mock-avatar-url">avatar={avatarUrl ?? 'none'}</span>
      <button type="button" onClick={() => onChange('https://new-avatar.test/x.png')}>
        mock-avatar-change
      </button>
    </div>
  ),
}))
vi.mock('./DetailsForm', () => ({
  DetailsForm: ({ name, onChange }: { name: string; onChange: (name: string) => void }) => (
    <div>
      <span data-testid="mock-details-name">details-name={name}</span>
      <button type="button" onClick={() => onChange('New Name')}>
        mock-details-change
      </button>
    </div>
  ),
}))
vi.mock('./TwoFactorCard', () => ({
  TwoFactorCard: ({ enabled, onToggled }: { enabled: boolean; onToggled: (enabled: boolean, required: boolean) => void }) => (
    <div>
      <span data-testid="mock-tf-enabled">tf={String(enabled)}</span>
      <button type="button" onClick={() => onToggled(true, false)}>
        mock-tf-toggle
      </button>
    </div>
  ),
}))
vi.mock('../weekly-digest/WeeklyDigestCard', () => ({
  WeeklyDigestCard: ({ enabled, onChange }: { enabled: boolean; onChange: (enabled: boolean) => void }) => (
    <div>
      <span data-testid="mock-digest-enabled">digest={String(enabled)}</span>
      <button type="button" onClick={() => onChange(true)}>
        mock-digest-change
      </button>
    </div>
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
    expect(screen.getByTestId('mock-avatar-url')).toHaveTextContent('https://new-avatar.test/x.png')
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
    expect(screen.getByTestId('mock-details-name')).toHaveTextContent('New Name')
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
    expect(screen.getByTestId('mock-tf-enabled')).toHaveTextContent('true')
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
    expect(screen.getByTestId('mock-digest-enabled')).toHaveTextContent('true')
  })

  it('given studentVerified is true when loaded then shows the verified badge', async () => {
    answer('get', {
      '/members/me': { ...PROFILE, studentVerified: true },
      '/members/me/favorites/saved-searches': { items: [] },
      '/members/me/blocks': { items: [] },
    })

    open()

    expect(await screen.findByText(t('profile.studentVerified.label'))).toBeVisible()
  })

  it('given studentVerified is false when loaded then does not show the verified badge', async () => {
    answer('get', {
      '/members/me': { ...PROFILE, studentVerified: false },
      '/members/me/favorites/saved-searches': { items: [] },
      '/members/me/blocks': { items: [] },
    })

    open()

    await screen.findByText('Ana')
    expect(screen.queryByText(t('profile.studentVerified.label'))).not.toBeInTheDocument()
  })
})
