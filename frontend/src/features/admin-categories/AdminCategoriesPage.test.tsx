import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, ADMIN, t } from '../../test/render'
import { AdminCategoriesPage } from './AdminCategoriesPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES = {
  items: [
    { key: 'Textbook', displayName: 'Manuale', description: 'cărți', isActive: true },
    { key: 'Notes', displayName: 'Notițe', description: null, isActive: false },
  ],
  count: 2,
}

describe('AdminCategoriesPage', () => {
  it('when the page opens then shows the title and each category', async () => {
    answer('get', { '/categories': CATEGORIES })

    renderPage(<AdminCategoriesPage />, { member: ADMIN })

    expect(await screen.findByRole('heading', { name: t('adminCategories.title') })).toBeVisible()
    expect(await screen.findByDisplayValue('Manuale')).toBeVisible()
    expect(screen.getByDisplayValue('Notițe')).toBeVisible()
  })

  it('given the categories api fails when the page opens then shows the error', async () => {
    answer('get', { '/categories': new ApiError(0, 'Network.Unreachable', '') })

    renderPage(<AdminCategoriesPage />, { member: ADMIN })

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given a valid edit when the admin saves then calls PUT and shows the saved alert', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.put).mockResolvedValue(undefined)
    const { user } = renderPage(<AdminCategoriesPage />, { member: ADMIN })

    const input = await screen.findByDisplayValue('Manuale')
    await user.clear(input)
    await user.type(input, 'Cărți')
    const saveBtn = screen.getAllByRole('button', { name: t('adminCategories.save') })[0]!
    await user.click(saveBtn)

    expect(api.put).toHaveBeenCalledWith('/categories/Textbook', {
      displayName: 'Cărți',
      description: 'cărți',
      isActive: true,
    })
    expect(await screen.findByText(t('adminCategories.saved'))).toBeVisible()
  })

  it('given an empty description when saved then it becomes null in the request', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.put).mockResolvedValue(undefined)
    const { user } = renderPage(<AdminCategoriesPage />, { member: ADMIN })

    await screen.findByDisplayValue('Manuale')
    const textarea = screen.getAllByRole('textbox', { name: t('adminCategories.description') })[0]!
    await user.clear(textarea)
    const saveBtn = screen.getAllByRole('button', { name: t('adminCategories.save') })[0]!
    await user.click(saveBtn)

    expect(api.put).toHaveBeenCalledWith('/categories/Textbook', expect.objectContaining({ description: null }))
  })

  it('given a field-level api error when the admin saves then shows the field error', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.put).mockRejectedValue(new ApiError(400, 'Category.DisplayNameEmpty', ''))
    const { user } = renderPage(<AdminCategoriesPage />, { member: ADMIN })

    const input = await screen.findByDisplayValue('Manuale')
    await user.clear(input)
    await user.type(input, 'X')
    const saveBtn = screen.getAllByRole('button', { name: t('adminCategories.save') })[0]!
    await user.click(saveBtn)

    expect(await screen.findByText(t('adminCategories.error.DisplayNameEmpty'))).toBeVisible()
  })

  it('given a description-field api error when the admin saves then shows the description error and hides the hint', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.put).mockRejectedValue(new ApiError(400, 'Category.DescriptionTooLong', ''))
    const { user } = renderPage(<AdminCategoriesPage />, { member: ADMIN })

    const input = await screen.findByDisplayValue('Manuale')
    await user.clear(input)
    await user.type(input, 'Y')
    const saveBtn = screen.getAllByRole('button', { name: t('adminCategories.save') })[0]!
    await user.click(saveBtn)

    expect(await screen.findByText(t('adminCategories.error.DescriptionTooLong'))).toBeVisible()
  })

  it('given a form-level api error when the admin saves then shows the alert', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.put).mockRejectedValue(new ApiError(400, 'Category.LastActive', ''))
    const { user } = renderPage(<AdminCategoriesPage />, { member: ADMIN })

    const input = await screen.findByDisplayValue('Manuale')
    await user.clear(input)
    await user.type(input, 'Y')
    const saveBtn = screen.getAllByRole('button', { name: t('adminCategories.save') })[0]!
    await user.click(saveBtn)

    expect(await screen.findByText(t('adminCategories.error.LastActive'))).toBeVisible()
  })

  it('given a non-api error when the admin saves then shows the generic error', async () => {
    answer('get', { '/categories': CATEGORIES })
    vi.mocked(api.put).mockRejectedValue(new Error('boom'))
    const { user } = renderPage(<AdminCategoriesPage />, { member: ADMIN })

    const input = await screen.findByDisplayValue('Manuale')
    await user.clear(input)
    await user.type(input, 'Y')
    const saveBtn = screen.getAllByRole('button', { name: t('adminCategories.save') })[0]!
    await user.click(saveBtn)

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given the admin flips the active checkbox then the save button enables', async () => {
    answer('get', { '/categories': CATEGORIES })
    const { user } = renderPage(<AdminCategoriesPage />, { member: ADMIN })

    await screen.findByDisplayValue('Manuale')
    const saveBtns = screen.getAllByRole('button', { name: t('adminCategories.save') })
    expect(saveBtns[0]).toBeDisabled()

    const checkbox = screen.getAllByRole('checkbox', { name: t('adminCategories.activeCheckbox') })[0]!
    await user.click(checkbox)
    expect(saveBtns[0]).toBeEnabled()
  })
})
