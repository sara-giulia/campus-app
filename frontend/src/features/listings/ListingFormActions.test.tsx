import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ListingFormActions } from './ListingFormActions'
import type { ListingFormAction, ListingFormIntent } from './ListingForm'

const SAVE: ListingFormAction = {
  intent: 'save',
  label: 'listings.action.saveDraft',
  submittingLabel: 'listings.action.saving',
  requires: 'title',
}
const PUBLISH: ListingFormAction = {
  intent: 'publish',
  label: 'listings.action.publish',
  submittingLabel: 'listings.action.publishing',
  requires: 'all',
}

function openActions(
  overrides: {
    actions?: ListingFormAction[]
    submitting?: ListingFormIntent | null
    formError?: string | null
    cancelTo?: string
    cancelLabel?: string
  } = {},
) {
  const onAction = vi.fn<(action: ListingFormAction) => void>()
  const rendered = renderPage(
    <ListingFormActions
      actions={overrides.actions ?? [SAVE, PUBLISH]}
      submitting={overrides.submitting ?? null}
      onAction={onAction}
      formError={overrides.formError ?? null}
      cancelTo={overrides.cancelTo}
      cancelLabel={overrides.cancelLabel}
    />,
    { route: '/listings/new' },
  )
  return { ...rendered, onAction }
}

describe('ListingFormActions', () => {
  it('given two actions when the row renders then shows a button for each', () => {
    openActions()

    expect(screen.getByRole('button', { name: t('listings.action.saveDraft') })).toBeEnabled()
    expect(screen.getByRole('button', { name: t('listings.action.publish') })).toBeEnabled()
  })

  it('given a cancel target when the row renders then shows a cancel link with the default label', () => {
    openActions({ cancelTo: '/my/listings' })

    expect(screen.getByRole('link', { name: t('listingForm.cancel') })).toHaveAttribute('href', '/my/listings')
  })

  it('given a cancel label when the row renders then shows that label on the link', () => {
    openActions({ cancelTo: '/my/listings', cancelLabel: 'Back home' })

    expect(screen.getByRole('link', { name: 'Back home' })).toHaveAttribute('href', '/my/listings')
  })

  it('given no cancel target when the row renders then shows no cancel link', () => {
    openActions()

    expect(screen.queryByRole('link', { name: t('listingForm.cancel') })).not.toBeInTheDocument()
  })

  it('given a saving intent when the row renders then shows the busy label on save and disables both buttons', () => {
    openActions({ submitting: 'save' })

    expect(screen.getByRole('button', { name: t('listings.action.saving') })).toBeDisabled()
    expect(screen.getByRole('button', { name: t('listings.action.publish') })).toBeDisabled()
  })

  it('given a publishing intent when the row renders then shows the busy label on publish', () => {
    openActions({ submitting: 'publish' })

    expect(screen.getByRole('button', { name: t('listings.action.publishing') })).toBeDisabled()
    expect(screen.getByRole('button', { name: t('listings.action.saveDraft') })).toBeDisabled()
  })

  it('given a form error when the row renders then shows it as an alert above the buttons', () => {
    openActions({ formError: t('listingForm.fixFields') })

    expect(screen.getByRole('alert')).toHaveTextContent(t('listingForm.fixFields'))
  })

  it('given no form error when the row renders then shows no alert', () => {
    openActions()

    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('given a button when the seller clicks it then sends its action up', async () => {
    const { user, onAction } = openActions()

    await user.click(screen.getByRole('button', { name: t('listings.action.publish') }))

    expect(onAction).toHaveBeenCalledWith(PUBLISH)
  })
})
