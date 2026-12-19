import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { SearchByPhotoDropzone } from './SearchByPhotoDropzone'

describe('SearchByPhotoDropzone', () => {
  it('given the idle state when rendered then shows the pick and camera buttons', () => {
    renderPage(<SearchByPhotoDropzone state={{ status: 'idle' }} onUpload={vi.fn()} onReset={vi.fn()} />)

    const pickButtons = screen.getAllByRole('button', { name: t('searchByPhoto.pickButton') })
    expect(pickButtons.length).toBeGreaterThan(0)
    expect(screen.getByRole('button', { name: t('searchByPhoto.cameraButton') })).toBeVisible()
    expect(screen.getByText(t('searchByPhoto.dropTitle'))).toBeVisible()
  })

  it('given the loading state when rendered then shows the preview image and the change button', () => {
    renderPage(<SearchByPhotoDropzone state={{ status: 'loading', previewUrl: 'blob:preview' }} onUpload={vi.fn()} onReset={vi.fn()} />)

    expect(screen.getByRole('img', { name: t('searchByPhoto.previewAlt') })).toHaveAttribute('src', 'blob:preview')
    expect(screen.getByRole('button', { name: t('searchByPhoto.changeButton') })).toBeVisible()
  })

  it('given the done state without preview when rendered then only shows the change button', () => {
    renderPage(<SearchByPhotoDropzone state={{ status: 'done', previewUrl: '', visualMatches: [], titleMatches: [] }} onUpload={vi.fn()} onReset={vi.fn()} />)

    expect(screen.getByRole('button', { name: t('searchByPhoto.changeButton') })).toBeVisible()
    expect(screen.queryByRole('img', { name: t('searchByPhoto.previewAlt') })).not.toBeInTheDocument()
  })

  it('when the user clicks the change button then onReset is called', async () => {
    const onReset = vi.fn()
    const { user } = renderPage(<SearchByPhotoDropzone state={{ status: 'loading', previewUrl: 'blob:p' }} onUpload={vi.fn()} onReset={onReset} />)

    await user.click(screen.getByRole('button', { name: t('searchByPhoto.changeButton') }))

    expect(onReset).toHaveBeenCalled()
  })

  it('when the user picks a file through the hidden input then onUpload is called with it', async () => {
    const onUpload = vi.fn()
    const { user, container } = renderPage(<SearchByPhotoDropzone state={{ status: 'idle' }} onUpload={onUpload} onReset={vi.fn()} />)
    const file = new File(['x'], 'photo.jpg', { type: 'image/jpeg' })
    const input = container.querySelector<HTMLInputElement>('input[type="file"]')!

    await user.upload(input, file)

    expect(onUpload).toHaveBeenCalledWith(file)
  })
})
