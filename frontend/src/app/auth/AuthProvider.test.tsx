import { render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { useAuth } from './AuthContext'
import { AuthProvider } from './AuthProvider'
import { refreshTokens } from '../../api/client'
import { setTokens, SESSION_KEY } from '../../api/tokens'
import { readUser } from '../../api/jwt'

vi.mock('../../api/client', () => ({ refreshTokens: vi.fn() }))
vi.mock('../../api/auth', () => ({
  login: vi.fn(),
  googleSignIn: vi.fn(),
  verifyTwoFactorCode: vi.fn(),
  logout: vi.fn(),
}))
vi.mock('../../api/jwt', () => ({ readUser: vi.fn() }))

function Probe() {
  const auth = useAuth()
  return <div data-testid="user">{auth.user ? auth.user.email : 'visitor'}</div>
}

describe('AuthProvider', () => {
  beforeEach(() => {
    setTokens(null)
    vi.mocked(refreshTokens).mockResolvedValue(true)
  })

  it('given no tokens and no marker when mounted then renders children immediately as a visitor', () => {
    render(
      <AuthProvider>
        <Probe />
      </AuthProvider>,
    )

    expect(screen.getByTestId('user')).toHaveTextContent('visitor')
    expect(refreshTokens).not.toHaveBeenCalled()
  })

  it('given a marker without tokens when mounted then runs restore and shows children after refresh', async () => {
    localStorage.setItem(SESSION_KEY, 'marker')
    vi.mocked(refreshTokens).mockImplementation(async () => {
      setTokens({ token: 'tk', expiresAt: '2999-01-01T00:00:00Z' })
      return true
    })
    vi.mocked(readUser).mockReturnValue({ id: 'u-1', email: 'a@b.c', role: 'Student' })

    render(
      <AuthProvider>
        <Probe />
      </AuthProvider>,
    )

    expect(refreshTokens).toHaveBeenCalledTimes(1)
    await waitFor(() => expect(screen.getByTestId('user')).toHaveTextContent('a@b.c'))
  })

  it('given a marker when restore fails then still renders children as a visitor', async () => {
    localStorage.setItem(SESSION_KEY, 'marker')
    vi.mocked(refreshTokens).mockRejectedValue(new Error('x'))

    render(
      <AuthProvider>
        <Probe />
      </AuthProvider>,
    )

    await waitFor(() => expect(screen.getByTestId('user')).toBeInTheDocument())
    expect(screen.getByTestId('user')).toHaveTextContent('visitor')
  })

  it('given tokens change when running then the user state follows the new token', async () => {
    vi.mocked(readUser).mockReturnValue({ id: 'u-1', email: 'first@x', role: 'Student' })
    setTokens({ token: 'a', expiresAt: '2999-01-01T00:00:00Z' })

    render(
      <AuthProvider>
        <Probe />
      </AuthProvider>,
    )

    expect(screen.getByTestId('user')).toHaveTextContent('first@x')

    vi.mocked(readUser).mockReturnValue({ id: 'u-2', email: 'second@x', role: 'Admin' })
    setTokens({ token: 'b', expiresAt: '2999-01-01T00:00:00Z' })

    await waitFor(() => expect(screen.getByTestId('user')).toHaveTextContent('second@x'))
  })

  it('given logout is dispatched when running then the user becomes null', async () => {
    vi.mocked(readUser).mockReturnValue({ id: 'u-1', email: 'first@x', role: 'Student' })
    setTokens({ token: 'a', expiresAt: '2999-01-01T00:00:00Z' })

    render(
      <AuthProvider>
        <Probe />
      </AuthProvider>,
    )
    expect(screen.getByTestId('user')).toHaveTextContent('first@x')

    setTokens(null)

    await waitFor(() => expect(screen.getByTestId('user')).toHaveTextContent('visitor'))
  })
})
