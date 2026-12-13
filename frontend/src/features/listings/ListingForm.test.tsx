import { screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer, pending } from '../../test/apiClient'
import { renderPage, STUDENT, t } from '../../test/render'
import type { GetPickupPointsResponse } from '../pickup-points/types'
import type { GetCategoriesResponse } from './categories'
import { placeListingError } from './errors'
import { ListingForm, type ListingFormAction, type ListingFormIntent, type ListingFormSubmitResult, type ListingFormValues } from './ListingForm'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const CATEGORIES: GetCategoriesResponse = {
  items: [
    { key: 'Textbook', displayName: 'Manuale', description: null, isActive: true },
    { key: 'Electronics', displayName: 'Electronice', description: null, isActive: true },
  ],
  count: 2,
}
const NO_POINTS: GetPickupPointsResponse = { items: [], count: 0 }
// The buttons of the create page: save a draft (title only) and publish (everything).
const ACTIONS: ListingFormAction[] = [
  { intent: 'save', label: 'listings.action.saveDraft', submittingLabel: 'listings.action.saving', requires: 'title' },
  { intent: 'publish', label: 'listings.action.publish', submittingLabel: 'listings.action.publishing', requires: 'all' },
]
const TITLE = 'Calculator Casio fx-991EX'
const DESCRIPTION = 'Folosit un semestru, cu husă.'

type Submit = (values: ListingFormValues, intent: ListingFormIntent) => Promise<ListingFormSubmitResult>

async function openForm(onSubmit = vi.fn<Submit>()) {
  answer('get', { '/categories': CATEGORIES, '/pickup-points': NO_POINTS })
  const rendered = renderPage(<ListingForm onSubmit={onSubmit} actions={ACTIONS} photos={[]} onPhotosChange={vi.fn()} cancelTo="/my/listings" />, {
    route: '/listings/new',
    member: STUDENT,
  })
  await screen.findByRole('option', { name: CATEGORIES.items[1].displayName })
  return { ...rendered, onSubmit }
}

function field(key: 'listingForm.title' | 'listingForm.description') {
  return screen.getByRole('textbox', { name: t(key) })
}

describe('ListingForm', () => {
  it('given an empty form when the seller publishes then shows every required field error and sends nothing', async () => {
    const { user, onSubmit } = await openForm()

    await user.click(screen.getByRole('button', { name: t('listings.action.publish') }))

    expect(field('listingForm.title')).toHaveAccessibleDescription(t('listings.error.TitleEmpty'))
    expect(screen.getByText(t('listings.error.CategoryRequired'))).toBeVisible()
    expect(screen.getByText(t('listings.error.ConditionRequired'))).toBeVisible()
    expect(screen.getByRole('spinbutton', { name: t('listingForm.price') })).toHaveAccessibleDescription(t('listings.error.PriceRequired'))
    expect(screen.getByRole('alert')).toHaveTextContent(t('listingForm.fixFields'))
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('given an empty form when the seller saves a draft then asks only for the title', async () => {
    const { user, onSubmit } = await openForm()

    await user.click(screen.getByRole('button', { name: t('listings.action.saveDraft') }))

    expect(field('listingForm.title')).toHaveAccessibleDescription(t('listings.error.TitleEmpty'))
    expect(screen.queryByText(t('listings.error.CategoryRequired'))).not.toBeInTheDocument()
    expect(screen.queryByText(t('listings.error.ConditionRequired'))).not.toBeInTheDocument()
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('given a complete form when the seller publishes then sends the trimmed values', async () => {
    const onSubmit = vi.fn<Submit>().mockResolvedValue({ ok: true })
    const { user } = await openForm(onSubmit)
    await user.type(field('listingForm.title'), `  ${TITLE}  `)
    await user.type(field('listingForm.description'), ` ${DESCRIPTION} `)
    await user.selectOptions(screen.getByRole('combobox', { name: t('listingForm.category') }), 'Electronics')
    await user.selectOptions(screen.getByRole('combobox', { name: t('listingForm.condition') }), 'Good')
    await user.type(screen.getByRole('spinbutton', { name: t('listingForm.price') }), '120.5')

    await user.click(screen.getByRole('button', { name: t('listings.action.publish') }))

    expect(onSubmit).toHaveBeenCalledWith(
      {
        title: TITLE,
        description: DESCRIPTION,
        category: 'Electronics',
        condition: 'Good',
        price: 120.5,
        pickupPointId: null,
        customPickup: null,
      },
      'publish',
    )
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('given only a title when the seller saves a draft then sends empty fields as null', async () => {
    const onSubmit = vi.fn<Submit>().mockResolvedValue({ ok: true })
    const { user } = await openForm(onSubmit)
    await user.type(field('listingForm.title'), TITLE)

    await user.click(screen.getByRole('button', { name: t('listings.action.saveDraft') }))

    expect(onSubmit).toHaveBeenCalledWith(
      { title: TITLE, description: null, category: null, condition: null, price: null, pickupPointId: null, customPickup: null },
      'save',
    )
  })

  it('given the api is still answering when the seller publishes then shows the busy label and blocks the buttons', async () => {
    const onSubmit = vi.fn<Submit>().mockReturnValue(pending())
    const { user } = await openForm(onSubmit)
    await user.type(field('listingForm.title'), TITLE)

    await user.click(screen.getByRole('button', { name: t('listings.action.saveDraft') }))

    expect(screen.getByRole('button', { name: t('listings.action.saving') })).toBeDisabled()
    expect(screen.getByRole('button', { name: t('listings.action.publish') })).toBeDisabled()
  })

  it('given the api rejects the title when the seller saves then shows the error under the title', async () => {
    const placed = placeListingError(new ApiError(400, 'Listing.TitleTooLong', 'Title too long.'))
    const onSubmit = vi.fn<Submit>().mockResolvedValue({ ok: false, fieldErrors: placed.fields, formError: placed.form })
    const { user } = await openForm(onSubmit)
    await user.type(field('listingForm.title'), TITLE)

    await user.click(screen.getByRole('button', { name: t('listings.action.saveDraft') }))

    expect(await screen.findByText(t('listings.error.TitleTooLong'))).toBeVisible()
    expect(field('listingForm.title')).toHaveAccessibleDescription(t('listings.error.TitleTooLong'))
    expect(screen.getByRole('button', { name: t('listings.action.saveDraft') })).toBeEnabled()
  })

  it('given the api refuses the listing when the seller saves then shows the error above the buttons', async () => {
    const placed = placeListingError(new ApiError(403, 'Listing.NotOwner', 'Not the owner.'))
    const onSubmit = vi.fn<Submit>().mockResolvedValue({ ok: false, fieldErrors: placed.fields, formError: placed.form })
    const { user } = await openForm(onSubmit)
    await user.type(field('listingForm.title'), TITLE)

    await user.click(screen.getByRole('button', { name: t('listings.action.saveDraft') }))

    expect(await screen.findByRole('alert')).toHaveTextContent(t('listings.error.NotOwner'))
  })

  it('given a listing to edit when the form opens then shows its values and a cancel link', async () => {
    answer('get', { '/categories': CATEGORIES, '/pickup-points': NO_POINTS })

    renderPage(
      <ListingForm
        initialValues={{ title: TITLE, description: DESCRIPTION, category: 'Textbook', condition: 'Worn', price: '35' }}
        onSubmit={vi.fn<Submit>()}
        actions={ACTIONS}
        photos={[]}
        onPhotosChange={vi.fn()}
        cancelTo="/my/listings"
      />,
      { route: '/listings/l-1/edit', member: STUDENT },
    )

    expect(await screen.findByRole('option', { name: CATEGORIES.items[0].displayName })).toBeInTheDocument()
    expect(field('listingForm.title')).toHaveValue(TITLE)
    expect(field('listingForm.description')).toHaveValue(DESCRIPTION)
    expect(screen.getByRole('combobox', { name: t('listingForm.category') })).toHaveValue('Textbook')
    expect(screen.getByRole('combobox', { name: t('listingForm.condition') })).toHaveValue('Worn')
    expect(screen.getByRole('spinbutton', { name: t('listingForm.price') })).toHaveValue(35)
    expect(screen.getByRole('link', { name: t('listingForm.cancel') })).toHaveAttribute('href', '/my/listings')
  })

  it('given a server failure without field or form error details when the seller saves then clears every placed error', async () => {
    const placed = placeListingError(new ApiError(400, 'Listing.TitleTooLong', 'Title too long.'))
    const first = vi.fn<Submit>().mockResolvedValueOnce({ ok: false, fieldErrors: placed.fields, formError: placed.form }).mockResolvedValueOnce({ ok: false })
    const { user } = await openForm(first)
    await user.type(field('listingForm.title'), TITLE)

    await user.click(screen.getByRole('button', { name: t('listings.action.saveDraft') }))
    expect(await screen.findByText(t('listings.error.TitleTooLong'))).toBeVisible()

    await user.click(screen.getByRole('button', { name: t('listings.action.saveDraft') }))

    await waitFor(() => expect(first).toHaveBeenCalledTimes(2))
    expect(screen.queryByText(t('listings.error.TitleTooLong'))).not.toBeInTheDocument()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('given a published listing and the "save changes" action when the seller submits then asks for every required field', async () => {
    const onSubmit = vi.fn<Submit>()
    const singleAction: ListingFormAction[] = [
      { intent: 'save', label: 'listings.action.saveChanges', submittingLabel: 'listings.action.saving', requires: 'all' },
    ]
    answer('get', { '/categories': CATEGORIES, '/pickup-points': NO_POINTS })
    const { user } = renderPage(<ListingForm onSubmit={onSubmit} actions={singleAction} photos={[]} onPhotosChange={vi.fn()} />, {
      route: '/listings/l-1/edit',
      member: STUDENT,
    })
    await screen.findByRole('option', { name: CATEGORIES.items[1].displayName })
    const { user } = renderPage(
      <ListingForm onSubmit={onSubmit} actions={singleAction} photos={[]} onPhotosChange={vi.fn()} />,
      { route: '/listings/l-1/edit', member: STUDENT },
    )
    await screen.findByRole('option', { name: CATEGORIES.items[1]!.displayName })

    await user.click(screen.getByRole('button', { name: t('listings.action.saveChanges') }))

    expect(screen.getByText(t('listings.error.CategoryRequired'))).toBeVisible()
    expect(screen.getByText(t('listings.error.ConditionRequired'))).toBeVisible()
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('given a category and condition error when the seller picks each one then clears its error next to its field', async () => {
    const onSubmit = vi.fn<Submit>().mockResolvedValue({ ok: true })
    const { user } = await openForm(onSubmit)
    await user.type(field('listingForm.title'), TITLE)
    await user.click(screen.getByRole('button', { name: t('listings.action.publish') }))
    expect(screen.getByText(t('listings.error.CategoryRequired'))).toBeVisible()

    await user.selectOptions(screen.getByRole('combobox', { name: t('listingForm.category') }), 'Electronics')
    await user.selectOptions(screen.getByRole('combobox', { name: t('listingForm.condition') }), 'Good')

    expect(screen.queryByText(t('listings.error.CategoryRequired'))).not.toBeInTheDocument()
    expect(screen.queryByText(t('listings.error.ConditionRequired'))).not.toBeInTheDocument()
  })

  it('given a draft loaded with an invalid price when the seller saves then flags the money error and sends nothing', async () => {
    // The price lives as a string in the form state; a non-numeric initial value
    // reaches parsePrice as a non-empty string and makes Number(...) return NaN.
    const onSubmit = vi.fn<Submit>()
    answer('get', { '/categories': CATEGORIES, '/pickup-points': NO_POINTS })
    const { user } = renderPage(
      <ListingForm initialValues={{ title: TITLE, price: 'not-a-number' }} onSubmit={onSubmit} actions={ACTIONS} photos={[]} onPhotosChange={vi.fn()} />,
      { route: '/listings/l-1/edit', member: STUDENT },
    )
    await screen.findByRole('option', { name: CATEGORIES.items[1]!.displayName })

    await user.click(screen.getByRole('button', { name: t('listings.action.saveDraft') }))

    expect(screen.getByRole('spinbutton', { name: t('listingForm.price') })).toHaveAccessibleDescription(t('listings.error.Money'))
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('given the seller presses Enter in the title when the browser implicitly submits then the form swallows the submit event', async () => {
    const onSubmit = vi.fn<Submit>()
    const { user } = await openForm(onSubmit)
    await user.type(field('listingForm.title'), TITLE)

    await user.type(field('listingForm.title'), '{Enter}')

    // Enter does not call the seller's onSubmit (that is wired to the buttons instead);
    // the form-level onSubmit only guards against a browser-triggered reload.
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('given the pickup location when the seller switches away from the default then the form keeps running without error', async () => {
    const onSubmit = vi.fn<Submit>().mockResolvedValue({ ok: true })
    const { user } = await openForm(onSubmit)
    await user.type(field('listingForm.title'), TITLE)

    await user.click(screen.getByRole('radio', { name: t('customPickup.toggleOfficial') }))
    await user.click(screen.getByRole('button', { name: t('listings.action.saveDraft') }))

    expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ pickupPointId: null, customPickup: null }), 'save')
  })

  it('given suggestions are shown when the seller accepts a category suggestion then sends that suggested key with the publish call', async () => {
    const onSubmit = vi.fn<Submit>().mockResolvedValue({ ok: true })
    answer('get', { '/categories': CATEGORIES, '/pickup-points': NO_POINTS })
    answer('post', { '/listings/category-suggestion': { category: 'Electronics', confidence: 0.8 } })

    const { user } = renderPage(<ListingForm onSubmit={onSubmit} actions={ACTIONS} photos={[]} onPhotosChange={vi.fn()} showSuggestions />, {
      route: '/listings/new',
      member: STUDENT,
    })
    await screen.findByRole('option', { name: CATEGORIES.items[1].displayName })
    const { user } = renderPage(
      <ListingForm
        onSubmit={onSubmit}
        actions={ACTIONS}
        photos={[]}
        onPhotosChange={vi.fn()}
        showSuggestions
      />,
      { route: '/listings/new', member: STUDENT },
    )
    await screen.findByRole('option', { name: CATEGORIES.items[1]!.displayName })
    await user.type(field('listingForm.title'), TITLE)

    await user.click(screen.getByRole('button', { name: t('listingForm.suggestCategory') }))
    // Applying the suggestion also stores it in suggestedCategoryRef for the submit payload.
    await user.click(await screen.findByRole('button', { name: t('listingForm.useCategory', { name: 'Electronice' }) }))
    await user.selectOptions(screen.getByRole('combobox', { name: t('listingForm.condition') }), 'Good')
    await user.type(screen.getByRole('spinbutton', { name: t('listingForm.price') }), '50')
    await user.click(screen.getByRole('button', { name: t('listings.action.publish') }))

    expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ suggestedCategory: 'Electronics', category: 'Electronics' }), 'publish')
  })
})
