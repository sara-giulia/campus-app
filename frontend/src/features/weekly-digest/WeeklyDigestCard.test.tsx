import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { WeeklyDigestCard } from './WeeklyDigestCard'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function open(enabled: boolean) {
  const onChange = vi.fn()
  return { onChange, ...renderPage(<WeeklyDigestCard enabled={enabled} onChange={onChange} />) }
}

describe('WeeklyDigestCard', () => {
  it('given the digest is on when rendered then shows the on status and the disable button', () => {
    open(true)

    expect(screen.getByText(t('weeklyDigest.on'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('weeklyDigest.disable') })).toBeVisible()
  })

  it('given the digest is off when rendered then shows the off status and the enable button', () => {
    open(false)

    expect(screen.getByText(t('weeklyDigest.off'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('weeklyDigest.enable') })).toBeVisible()
  })

  it('given the digest is off when the user enables it then calls the api and tells the parent', async () => {
    answer('put', { '/members/me/weekly-digest': undefined })
    const { user, onChange } = open(false)

    await user.click(screen.getByRole('button', { name: t('weeklyDigest.enable') }))

    expect(api.put).toHaveBeenCalledWith('/members/me/weekly-digest', { enabled: true })
    expect(onChange).toHaveBeenCalledWith(true)
  })

  it('given the digest is on when the user disables it then calls the api with false', async () => {
    answer('put', { '/members/me/weekly-digest': undefined })
    const { user, onChange } = open(true)

    await user.click(screen.getByRole('button', { name: t('weeklyDigest.disable') }))

    expect(api.put).toHaveBeenCalledWith('/members/me/weekly-digest', { enabled: false })
    expect(onChange).toHaveBeenCalledWith(false)
  })

  it('given the api fails when toggling then shows the error message', async () => {
    answer('put', { '/members/me/weekly-digest': new ApiError(0, 'Network.Unreachable', '') })
    const { user, onChange } = open(false)

    await user.click(screen.getByRole('button', { name: t('weeklyDigest.enable') }))

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
    expect(onChange).not.toHaveBeenCalled()
  })
})
