import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { renderPage, t } from '../../test/render'
import { DetailsForm } from './DetailsForm'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function open(name = 'Ana', onChange = vi.fn()) {
  return { onChange, ...renderPage(<DetailsForm name={name} onChange={onChange} />) }
}

describe('DetailsForm', () => {
  it('given the current name when the form opens then the save button is disabled', () => {
    open('Ana')

    expect(screen.getByRole('button', { name: t('profile.name.submit') })).toBeDisabled()
  })

  it('given a new name when saving succeeds then calls onChange and shows the success alert', async () => {
    vi.mocked(api.put).mockResolvedValue(undefined)
    const { user, onChange } = open('Ana')

    const field = screen.getByLabelText(t('profile.name.label'))
    await user.clear(field)
    await user.type(field, '  Maria  ')
    await user.click(screen.getByRole('button', { name: t('profile.name.submit') }))

    expect(api.put).toHaveBeenCalledWith('/members/me', { name: 'Maria' })
    expect(onChange).toHaveBeenCalledWith('Maria')
    expect(await screen.findByText(t('profile.name.updated'))).toBeVisible()
  })

  it('given typing after a success when the field changes then the success alert disappears', async () => {
    vi.mocked(api.put).mockResolvedValue(undefined)
    const { user } = open('Ana')

    const field = screen.getByLabelText(t('profile.name.label'))
    await user.clear(field)
    await user.type(field, 'Maria')
    await user.click(screen.getByRole('button', { name: t('profile.name.submit') }))
    await screen.findByText(t('profile.name.updated'))

    await user.type(field, 'x')

    expect(screen.queryByText(t('profile.name.updated'))).toBeNull()
  })

  it('given Member.InvalidName when saving fails then shows the field error', async () => {
    vi.mocked(api.put).mockRejectedValue(new ApiError(400, 'Member.InvalidName', 'bad'))
    const { user } = open('Ana')

    const field = screen.getByLabelText(t('profile.name.label'))
    await user.clear(field)
    await user.type(field, 'Maria')
    await user.click(screen.getByRole('button', { name: t('profile.name.submit') }))

    expect(await screen.findByText(t('profile.error.InvalidName'))).toBeVisible()
  })

  it('given Network.Unreachable when saving fails then shows the network message', async () => {
    vi.mocked(api.put).mockRejectedValue(new ApiError(0, 'Network.Unreachable', 'down'))
    const { user } = open('Ana')

    const field = screen.getByLabelText(t('profile.name.label'))
    await user.clear(field)
    await user.type(field, 'Maria')
    await user.click(screen.getByRole('button', { name: t('profile.name.submit') }))

    expect(await screen.findByText(t('common.networkUnreachable'))).toBeVisible()
  })

  it('given another api error when saving fails then shows its message in the form', async () => {
    vi.mocked(api.put).mockRejectedValue(new ApiError(500, 'Http.500', 'server oops'))
    const { user } = open('Ana')

    const field = screen.getByLabelText(t('profile.name.label'))
    await user.clear(field)
    await user.type(field, 'Maria')
    await user.click(screen.getByRole('button', { name: t('profile.name.submit') }))

    expect(await screen.findByText('server oops')).toBeVisible()
  })

  it('given a non-api error when saving fails then shows the unexpected error', async () => {
    vi.mocked(api.put).mockRejectedValue(new Error('boom'))
    const { user } = open('Ana')

    const field = screen.getByLabelText(t('profile.name.label'))
    await user.clear(field)
    await user.type(field, 'Maria')
    await user.click(screen.getByRole('button', { name: t('profile.name.submit') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })
})
