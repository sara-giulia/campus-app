import { screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer, pending } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { PickupQrDialog } from './PickupQrDialog'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const toCanvasSpy = vi.fn().mockResolvedValue(undefined)
vi.mock('qrcode', () => ({
  default: {
    toCanvas: (...args: unknown[]) => toCanvasSpy(...args),
  },
}))

const TOKEN_PATH = '/listings/l-1/reservations/r-1/pickup-token'

function open() {
  return renderPage(<PickupQrDialog listingId="l-1" reservationId="r-1" onClose={vi.fn()} />)
}

beforeEach(() => {
  toCanvasSpy.mockClear()
  toCanvasSpy.mockResolvedValue(undefined)
})

afterEach(() => {
  vi.useRealTimers()
})

describe('PickupQrDialog', () => {
  it('given a successful token fetch when rendered then paints the QR on the canvas', async () => {
    answer('get', { [TOKEN_PATH]: { token: 'abc.123', expiresAt: new Date(Date.now() + 15 * 60 * 1000).toISOString() } })

    open()

    await waitFor(() => expect(toCanvasSpy).toHaveBeenCalled())
    expect(toCanvasSpy).toHaveBeenCalledWith(
      expect.any(HTMLCanvasElement),
      expect.stringContaining('/pickup/confirm?token=abc.123'),
      expect.objectContaining({ width: 280 }),
    )
  })

  it('given a pending fetch when rendered then shows the loading hint', () => {
    answer('get', { [TOKEN_PATH]: pending() })

    open()

    expect(screen.getByText(t('pickupQr.loading'))).toBeVisible()
  })

  it('given the fetch fails when rendered then shows the error and a refresh button', async () => {
    answer('get', { [TOKEN_PATH]: new ApiError(500, 'Http.500', 'down') })

    open()

    expect(await screen.findByText('down')).toBeVisible()
    expect(screen.getByRole('button', { name: t('pickupQr.refresh') })).toBeVisible()
  })

  it('given refresh is pressed after an error then issues a second token request', async () => {
    vi.mocked(api.get)
      .mockImplementationOnce(() => Promise.reject(new ApiError(500, 'Http.500', 'down')))
      .mockImplementationOnce(() => Promise.resolve({ token: 'abc.123', expiresAt: new Date(Date.now() + 15 * 60 * 1000).toISOString() }))
    const { user } = open()

    await user.click(await screen.findByRole('button', { name: t('pickupQr.refresh') }))

    await waitFor(() => expect(toCanvasSpy).toHaveBeenCalled())
    expect(api.get).toHaveBeenCalledTimes(2)
  })

  it('given a token that already expired when rendered then shows the "expired" hint and a refresh button', async () => {
    answer('get', { [TOKEN_PATH]: { token: 'abc.123', expiresAt: new Date(Date.now() - 1000).toISOString() } })

    open()

    await waitFor(() => expect(toCanvasSpy).toHaveBeenCalled())
    expect(await screen.findByText(t('pickupQr.expired'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('pickupQr.refresh') })).toBeVisible()
  })

  it('given a running countdown when it ticks then shows the remaining seconds', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    const expiresAt = new Date(Date.now() + 30_000).toISOString()
    answer('get', { [TOKEN_PATH]: { token: 'abc.123', expiresAt } })

    open()

    await waitFor(() => expect(toCanvasSpy).toHaveBeenCalled())
    await vi.advanceTimersByTimeAsync(5_000)
    expect(screen.getByText(t('pickupQr.expiresIn', { hours: 0, minutes: 0, seconds: 25 }))).toBeInTheDocument()
  })

  it('given more than an hour left when rendered then shows hours, minutes and seconds', async () => {
    const expiresAt = new Date(Date.now() + (3600 + 2 * 60 + 15) * 1000).toISOString()
    answer('get', { [TOKEN_PATH]: { token: 'abc.123', expiresAt } })

    open()

    await waitFor(() => expect(toCanvasSpy).toHaveBeenCalled())
    expect(screen.getByText(t('pickupQr.expiresIn', { hours: 1, minutes: 2, seconds: 15 }))).toBeInTheDocument()
  })

  it('given the close button when it is pressed then calls onClose', async () => {
    answer('get', { [TOKEN_PATH]: { token: 'abc.123', expiresAt: new Date(Date.now() + 60_000).toISOString() } })
    const onClose = vi.fn()
    const { user } = renderPage(<PickupQrDialog listingId="l-1" reservationId="r-1" onClose={onClose} />)

    await user.click(screen.getByRole('button', { name: t('pickupQr.close') }))

    expect(onClose).toHaveBeenCalledTimes(1)
  })

  it('given QRCode.toCanvas rejects when the token loads then shows the unexpected error', async () => {
    toCanvasSpy.mockRejectedValueOnce(new Error('canvas boom'))
    answer('get', { [TOKEN_PATH]: { token: 'abc.123', expiresAt: new Date(Date.now() + 60_000).toISOString() } })

    open()

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given the fetch aborts when the dialog unmounts then no error shows', async () => {
    const abort = new DOMException('aborted', 'AbortError')
    answer('get', { [TOKEN_PATH]: abort })

    open()

    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })
})
