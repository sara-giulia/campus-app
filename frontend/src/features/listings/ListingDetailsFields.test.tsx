import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ListingDetailsFields } from './ListingDetailsFields'
import type { FieldErrors } from './errors'

function openFields(
  overrides: {
    title?: string
    description?: string
    fieldErrors?: FieldErrors
  } = {},
) {
  const onTitleChange = vi.fn<(value: string) => void>()
  const onDescriptionChange = vi.fn<(value: string) => void>()
  const rendered = renderPage(
    <ListingDetailsFields
      title={overrides.title ?? ''}
      onTitleChange={onTitleChange}
      description={overrides.description ?? ''}
      onDescriptionChange={onDescriptionChange}
      fieldErrors={overrides.fieldErrors ?? {}}
    />,
  )
  return { ...rendered, onTitleChange, onDescriptionChange }
}

describe('ListingDetailsFields', () => {
  it('given a title when the form opens then shows it in the title input', () => {
    openFields({ title: 'Manual de algebră' })

    expect(screen.getByRole('textbox', { name: t('listingForm.title') })).toHaveValue('Manual de algebră')
  })

  it('given a description when the form opens then shows it in the description textarea', () => {
    openFields({ description: 'Folosit un semestru.' })

    expect(screen.getByRole('textbox', { name: t('listingForm.description') })).toHaveValue('Folosit un semestru.')
  })

  it('given the title is empty when the seller types a letter then sends each keystroke up', async () => {
    const { user, onTitleChange } = openFields()

    await user.type(screen.getByRole('textbox', { name: t('listingForm.title') }), 'A')

    expect(onTitleChange).toHaveBeenCalledWith('A')
  })

  it('given the description is empty when the seller types a letter then sends each keystroke up', async () => {
    const { user, onDescriptionChange } = openFields()

    await user.type(screen.getByRole('textbox', { name: t('listingForm.description') }), 'B')

    expect(onDescriptionChange).toHaveBeenCalledWith('B')
  })

  it('given a title error when the form opens then shows it under the title input', () => {
    openFields({ fieldErrors: { title: t('listings.error.TitleEmpty') } })

    expect(screen.getByRole('textbox', { name: t('listingForm.title') })).toHaveAccessibleDescription(t('listings.error.TitleEmpty'))
  })

  it('given a description error when the form opens then shows it under the description and hides the hint', () => {
    openFields({ fieldErrors: { description: t('listings.error.DescriptionTooLong') } })

    const textarea = screen.getByRole('textbox', { name: t('listingForm.description') })
    expect(textarea).toHaveAccessibleDescription(t('listings.error.DescriptionTooLong'))
    expect(textarea).toHaveAttribute('aria-invalid', 'true')
    expect(screen.queryByText(t('listingForm.descriptionHint'))).not.toBeInTheDocument()
  })

  it('given no description error when the form opens then shows the hint', () => {
    openFields()

    expect(screen.getByText(t('listingForm.descriptionHint'))).toBeVisible()
  })
})
