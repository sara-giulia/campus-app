import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { SaveSearchButton } from './SaveSearchButton'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function params(query: Record<string, string>) {
  return new URLSearchParams(query)
}

describe('SaveSearchButton', () => {
  it('given a visitor when rendered then shows nothing', () => {
    const { container } = renderPage(<SaveSearchButton params={params({ search: 'algebra' })} />)

    expect(container.firstChild).toBeNull()
  })

  it('given no criteria when rendered then disables the save button and shows the hint', () => {
    renderPage(<SaveSearchButton params={params({})} />, { member: STUDENT })

    expect(screen.getByRole('button', { name: t('savedSearches.save') })).toBeDisabled()
    expect(screen.getByText(t('savedSearches.saveHint'))).toBeVisible()
  })

  it('given criteria when the user saves then calls the api and shows the saved alert with a manage link', async () => {
    answer('post', { '/members/me/saved-searches': undefined })
    const { user } = renderPage(<SaveSearchButton params={params({ search: 'algebra' })} />, {
      member: STUDENT,
      routes: [{ path: '/profile', element: <p>profile</p> }],
    })

    await user.click(screen.getByRole('button', { name: t('savedSearches.save') }))

    expect(await screen.findByText(t('savedSearches.saved'))).toBeVisible()
    expect(screen.getByRole('link', { name: t('savedSearches.manage') })).toHaveAttribute('href', '/profile')
    expect(api.post).toHaveBeenCalledWith('/members/me/saved-searches', {
      keyword: 'algebra',
      category: null,
      condition: null,
      minPrice: null,
      maxPrice: null,
    })
  })

  it('given the api fails when saving then shows the error message', async () => {
    answer('post', { '/members/me/saved-searches': new ApiError(0, 'Network.Unreachable', '') })
    const { user } = renderPage(<SaveSearchButton params={params({ search: 'algebra' })} />, { member: STUDENT })

    await user.click(screen.getByRole('button', { name: t('savedSearches.save') }))

    expect(await screen.findByText(t('error.Network.Unreachable'))).toBeVisible()
  })

  it('given no criteria when the save button is clicked via fireEvent then the save() guard returns without calling the api', async () => {
    const { fireEvent } = await import('@testing-library/react')
    renderPage(<SaveSearchButton params={params({})} />, { member: STUDENT })

    // The button is disabled when criteria is null; fireEvent.click bypasses the disabled gate
    // and reaches the save() function, whose "if (!criteria) return" guard then short-circuits.
    fireEvent.click(screen.getByRole('button', { name: t('savedSearches.save') }))

    expect(api.post).not.toHaveBeenCalled()
  })
})
