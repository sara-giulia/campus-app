import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { NotificationsCard } from './NotificationsCard'
import { disablePush, enablePush, readPushState } from '../../push/subscription'

vi.mock('../../push/subscription', () => ({
  readPushState: vi.fn(),
  enablePush: vi.fn(),
  disablePush: vi.fn(),
}))

function open() {
  return renderPage(<NotificationsCard />)
}

describe('NotificationsCard', () => {
  beforeEach(() => {
    vi.mocked(enablePush).mockResolvedValue('on')
    vi.mocked(disablePush).mockResolvedValue('off')
  })

  it('given readPushState returns unsupported when loaded then shows the unsupported info', async () => {
    vi.mocked(readPushState).mockResolvedValue('unsupported')

    open()

    expect(await screen.findByText(t('push.unsupported'))).toBeVisible()
  })

  it('given readPushState rejects when loaded then falls back to unsupported', async () => {
    vi.mocked(readPushState).mockRejectedValue(new Error('x'))

    open()

    expect(await screen.findByText(t('push.unsupported'))).toBeVisible()
  })

  it.each(['unavailable', 'denied'] as const)('given push state %s when loaded then shows that info', async (state) => {
    vi.mocked(readPushState).mockResolvedValue(state)

    open()

    expect(await screen.findByText(t(`push.${state}` as const))).toBeVisible()
  })

  it('given push is off when enable is clicked then calls enablePush and shows the on state', async () => {
    vi.mocked(readPushState).mockResolvedValue('off')
    const { user } = open()

    await user.click(await screen.findByRole('button', { name: t('push.enable') }))

    expect(enablePush).toHaveBeenCalledTimes(1)
    expect(await screen.findByRole('button', { name: t('push.disable') })).toBeVisible()
  })

  it('given push is on when disable is clicked then calls disablePush and shows the off state', async () => {
    vi.mocked(readPushState).mockResolvedValue('on')
    const { user } = open()

    await user.click(await screen.findByRole('button', { name: t('push.disable') }))

    expect(disablePush).toHaveBeenCalledTimes(1)
    expect(await screen.findByRole('button', { name: t('push.enable') })).toBeVisible()
  })

  it('given enablePush throws when toggle fails then shows the error and re-reads the state', async () => {
    vi.mocked(readPushState).mockResolvedValueOnce('off').mockResolvedValueOnce('denied')
    vi.mocked(enablePush).mockRejectedValue(new Error('denied by user'))
    const { user } = open()

    await user.click(await screen.findByRole('button', { name: t('push.enable') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
    expect(await screen.findByText(t('push.denied'))).toBeVisible()
  })
})
