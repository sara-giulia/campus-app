import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { answer } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import { CreateListingPage } from './CreateListingPage'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES = {
  items: [{ key: 'Textbook', displayName: 'Manuale', description: null, isActive: true }],
  count: 1,
}

function open() {
  return renderPage(<CreateListingPage />, { route: '/listings/new', member: STUDENT })
}

describe('CreateListingPage', () => {
  it('when the page opens then shows the title and the form actions', async () => {
    answer('get', { '/categories': CATEGORIES })

    open()

    expect(await screen.findByRole('heading', { name: t('listings.create.title') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('listings.action.saveDraft') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('listings.action.publish') })).toBeVisible()
  })

  it('when the page opens then shows the lead', async () => {
    answer('get', { '/categories': CATEGORIES })

    open()

    expect(await screen.findByText(t('listings.create.lead'))).toBeVisible()
  })
})
