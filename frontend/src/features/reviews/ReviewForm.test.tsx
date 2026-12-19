import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { ReviewForm } from './ReviewForm'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function open() {
  const onReviewed = vi.fn()
  const onCancel = vi.fn()
  return {
    onReviewed,
    onCancel,
    ...renderPage(<ReviewForm listingId="l-1" listingTitle="Algebra" onReviewed={onReviewed} onCancel={onCancel} />),
  }
}

describe('ReviewForm', () => {
  it('when rendered then shows the question with the listing title and the stars and the comment field', () => {
    open()

    expect(screen.getByText(t('reviews.form.question', { title: 'Algebra' }))).toBeVisible()
    expect(screen.getByLabelText(t('reviews.form.starsLabel', { value: 1 }))).toBeVisible()
    expect(screen.getByLabelText(t('reviews.form.starsLabel', { value: 5 }))).toBeVisible()
    expect(screen.getByRole('button', { name: t('reviews.form.submit') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('reviews.form.cancel') })).toBeVisible()
  })

  it('when the user clicks cancel then calls onCancel', async () => {
    const { user, onCancel } = open()

    await user.click(screen.getByRole('button', { name: t('reviews.form.cancel') }))

    expect(onCancel).toHaveBeenCalled()
  })

  it('given no rating when the user submits then shows the invalid rating error', async () => {
    const { user } = open()

    await user.click(screen.getByRole('button', { name: t('reviews.form.submit') }))

    expect(await screen.findByText(t('reviews.error.Review.InvalidRating'))).toBeVisible()
  })

  it('given a rating and comment when the user submits then calls the api and onReviewed', async () => {
    answer('post', { '/listings/l-1/reviews': undefined })
    const { user, onReviewed } = open()

    await user.click(screen.getByLabelText(t('reviews.form.starsLabel', { value: 5 })))
    await user.type(screen.getByLabelText(t('reviews.form.comment')), 'Super vânzător')
    await user.click(screen.getByRole('button', { name: t('reviews.form.submit') }))

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/reviews', { rating: 5, comment: 'Super vânzător' })
    expect(onReviewed).toHaveBeenCalled()
  })

  it('given no comment when the user submits then sends null for the comment', async () => {
    answer('post', { '/listings/l-1/reviews': undefined })
    const { user } = open()

    await user.click(screen.getByLabelText(t('reviews.form.starsLabel', { value: 4 })))
    await user.click(screen.getByRole('button', { name: t('reviews.form.submit') }))

    expect(api.post).toHaveBeenCalledWith('/listings/l-1/reviews', { rating: 4, comment: null })
  })

  it('given the review already exists when the user submits then calls onReviewed without error', async () => {
    answer('post', { '/listings/l-1/reviews': new ApiError(409, 'Review.AlreadyExists', '') })
    const { user, onReviewed } = open()

    await user.click(screen.getByLabelText(t('reviews.form.starsLabel', { value: 5 })))
    await user.click(screen.getByRole('button', { name: t('reviews.form.submit') }))

    await vi.waitFor(() => expect(onReviewed).toHaveBeenCalled())
  })

  it('given a known review error when the user submits then shows its translated text', async () => {
    answer('post', { '/listings/l-1/reviews': new ApiError(400, 'Review.NotBuyer', '') })
    const { user } = open()

    await user.click(screen.getByLabelText(t('reviews.form.starsLabel', { value: 5 })))
    await user.click(screen.getByRole('button', { name: t('reviews.form.submit') }))

    expect(await screen.findByText(t('reviews.error.Review.NotBuyer'))).toBeVisible()
  })

  it('given a long-comment error when the user submits then shows the translated text with the max length', async () => {
    answer('post', { '/listings/l-1/reviews': new ApiError(400, 'Review.CommentTooLong', '') })
    const { user } = open()

    await user.click(screen.getByLabelText(t('reviews.form.starsLabel', { value: 5 })))
    await user.click(screen.getByRole('button', { name: t('reviews.form.submit') }))

    expect(await screen.findByText(t('reviews.error.Review.CommentTooLong', { max: 500 }))).toBeVisible()
  })

  it('given an unknown ApiError when the user submits then shows its message', async () => {
    answer('post', { '/listings/l-1/reviews': new ApiError(500, 'Server.Oops', 'ceva nu a mers') })
    const { user } = open()

    await user.click(screen.getByLabelText(t('reviews.form.starsLabel', { value: 5 })))
    await user.click(screen.getByRole('button', { name: t('reviews.form.submit') }))

    expect(await screen.findByText('ceva nu a mers')).toBeVisible()
  })

  it('given a non-api error when the user submits then shows the unexpected error message', async () => {
    answer('post', { '/listings/l-1/reviews': new Error('boom') })
    const { user } = open()

    await user.click(screen.getByLabelText(t('reviews.form.starsLabel', { value: 5 })))
    await user.click(screen.getByRole('button', { name: t('reviews.form.submit') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })
})
