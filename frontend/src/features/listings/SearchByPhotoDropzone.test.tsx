import { fireEvent, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { SearchByPhotoDropzone } from './SearchByPhotoDropzone'
import type { SearchByPhotoState } from './searchByPhotoTypes'

function pngFile(name = 'photo.png') {
  return new File([new Uint8Array(10)], name, { type: 'image/png' })
}

function idleState(): SearchByPhotoState {
  return { status: 'idle', previewUrl: null, uploadId: null, error: null } as unknown as SearchByPhotoState
}

function readyState(): SearchByPhotoState {
  return { status: 'ready', previewUrl: 'blob:preview', uploadId: 'u-1', error: null } as unknown as SearchByPhotoState
}

describe('SearchByPhotoDropzone', () => {
  it('given the idle state when rendered then shows the empty content', () => {
    renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={vi.fn()} onReset={vi.fn()} />)

    expect(screen.getByText(t('searchByPhoto.dropTitle'))).toBeInTheDocument()
    expect(screen.getByText(t('searchByPhoto.cameraButton'))).toBeInTheDocument()
  })

  it('given ready state when rendered then shows the preview image and the change button', () => {
    renderPage(<SearchByPhotoDropzone state={readyState()} onUpload={vi.fn()} onReset={vi.fn()} />)

    expect(screen.getByRole('img', { name: t('searchByPhoto.previewAlt') })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: t('searchByPhoto.changeButton') })).toBeInTheDocument()
  })

  it('given a file is dropped on the zone when fired then calls onUpload', async () => {
    const onUpload = vi.fn()
    const { container } = renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={onUpload} onReset={vi.fn()} />)

    const zone = container.querySelector('.search-photo__dropzone') as HTMLDivElement
    fireEvent.drop(zone, { dataTransfer: { files: [pngFile()] } })

    expect(onUpload).toHaveBeenCalled()
  })

  it('given a dragover event when fired then toggles the active state', () => {
    const { container } = renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={vi.fn()} onReset={vi.fn()} />)

    const zone = container.querySelector('.search-photo__dropzone') as HTMLDivElement
    fireEvent.dragOver(zone)
    expect(zone).toHaveClass('search-photo__dropzone--active')
    fireEvent.dragLeave(zone)
    expect(zone).not.toHaveClass('search-photo__dropzone--active')
  })

  it('given Enter or Space is pressed on the zone when fired then opens the picker', () => {
    const { container } = renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={vi.fn()} onReset={vi.fn()} />)

    const zone = container.querySelector('.search-photo__dropzone') as HTMLDivElement
    const input = container.querySelector('input[type=file]') as HTMLInputElement
    const clickSpy = vi.spyOn(input, 'click')

    fireEvent.keyDown(zone, { key: 'Enter' })
    const afterEnter = clickSpy.mock.calls.length
    expect(afterEnter).toBeGreaterThan(0)

    fireEvent.keyDown(zone, { key: ' ' })
    expect(clickSpy.mock.calls.length).toBeGreaterThan(afterEnter)
  })

  it('given the picker input receives a file when changed then calls onUpload', () => {
    const onUpload = vi.fn()
    const { container } = renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={onUpload} onReset={vi.fn()} />)

    const input = container.querySelector('input[type=file]') as HTMLInputElement
    const file = pngFile()
    Object.defineProperty(input, 'files', { value: [file], configurable: true })
    fireEvent.change(input)

    expect(onUpload).toHaveBeenCalledWith(file)
  })

  it('given the camera button when clicked then creates a camera input', async () => {
    const createElementSpy = vi.spyOn(document, 'createElement')
    const { user } = renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={vi.fn()} onReset={vi.fn()} />)

    await user.click(screen.getByRole('button', { name: t('searchByPhoto.cameraButton') }))

    const inputCreations = createElementSpy.mock.calls.filter((c) => c[0] === 'input')
    expect(inputCreations.length).toBeGreaterThan(0)
  })

  it('given the change button when clicked then calls onReset', async () => {
    const onReset = vi.fn()
    const { user } = renderPage(<SearchByPhotoDropzone state={readyState()} onUpload={vi.fn()} onReset={onReset} />)

    await user.click(screen.getByRole('button', { name: t('searchByPhoto.changeButton') }))

    expect(onReset).toHaveBeenCalled()
  })

  it('given a drop without files when fired then does not call onUpload', () => {
    const onUpload = vi.fn()
    const { container } = renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={onUpload} onReset={vi.fn()} />)

    const zone = container.querySelector('.search-photo__dropzone') as HTMLDivElement
    fireEvent.drop(zone, { dataTransfer: { files: [] } })

    expect(onUpload).not.toHaveBeenCalled()
  })

  it('given a file input change without files when fired then does not call onUpload', () => {
    const onUpload = vi.fn()
    const { container } = renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={onUpload} onReset={vi.fn()} />)

    const input = container.querySelector('input[type=file]') as HTMLInputElement
    Object.defineProperty(input, 'files', { value: [], configurable: true })
    fireEvent.change(input)

    expect(onUpload).not.toHaveBeenCalled()
  })

  it('given a key other than Enter or Space when pressed then does not open the picker', () => {
    const { container } = renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={vi.fn()} onReset={vi.fn()} />)

    const zone = container.querySelector('.search-photo__dropzone') as HTMLDivElement
    const input = container.querySelector('input[type=file]') as HTMLInputElement
    const clickSpy = vi.spyOn(input, 'click')

    fireEvent.keyDown(zone, { key: 'a' })
    expect(clickSpy).not.toHaveBeenCalled()
  })

  it('given the pick button when clicked then triggers the file input click', async () => {
    const { container, user } = renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={vi.fn()} onReset={vi.fn()} />)

    const input = container.querySelector('input[type=file]') as HTMLInputElement
    const clickSpy = vi.spyOn(input, 'click')

    // The dropzone container also has role="button" with the same aria-label as the pick button
    // ("Alege o poză"). Pick the actual <button> element.
    const buttons = screen.getAllByRole('button', { name: t('searchByPhoto.pickButton') })
    const realButton = buttons.find((b) => b.tagName === 'BUTTON')!
    await user.click(realButton)

    expect(clickSpy).toHaveBeenCalled()
  })

  it('given the camera input receives a file when onchange fires then calls onUpload', () => {
    const onUpload = vi.fn()
    const realCreate = document.createElement.bind(document)
    // Spy on createElement; the dropzone creates the camera input through it.
    const cameraInput = realCreate('input') as HTMLInputElement
    const clickSpy = vi.spyOn(cameraInput, 'click').mockImplementation(() => {})
    vi.spyOn(document, 'createElement').mockImplementation(((tag: string) => {
      if (tag === 'input') return cameraInput
      return realCreate(tag)
    }) as typeof document.createElement)

    renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={onUpload} onReset={vi.fn()} />)

    // Simulate the user clicking the camera button via its onClick -> openCamera()
    fireEvent.click(screen.getByRole('button', { name: t('searchByPhoto.cameraButton') }))

    // Attach a file and fire the onchange handler installed by openCamera().
    const file = pngFile()
    Object.defineProperty(cameraInput, 'files', { value: [file], configurable: true })
    cameraInput.onchange?.(new Event('change'))

    expect(clickSpy).toHaveBeenCalled()
    expect(onUpload).toHaveBeenCalledWith(file)
  })

  it('given the camera input has no files when onchange fires then does not call onUpload', () => {
    const onUpload = vi.fn()
    const realCreate = document.createElement.bind(document)
    const cameraInput = realCreate('input') as HTMLInputElement
    vi.spyOn(cameraInput, 'click').mockImplementation(() => {})
    vi.spyOn(document, 'createElement').mockImplementation(((tag: string) => {
      if (tag === 'input') return cameraInput
      return realCreate(tag)
    }) as typeof document.createElement)

    renderPage(<SearchByPhotoDropzone state={idleState()} onUpload={onUpload} onReset={vi.fn()} />)
    fireEvent.click(screen.getByRole('button', { name: t('searchByPhoto.cameraButton') }))

    Object.defineProperty(cameraInput, 'files', { value: [], configurable: true })
    cameraInput.onchange?.(new Event('change'))

    expect(onUpload).not.toHaveBeenCalled()
  })

  it('given the ready state has no previewUrl when rendered then does not show the image', () => {
    const state = { status: 'ready', previewUrl: null, uploadId: 'u-1', error: null } as unknown as SearchByPhotoState
    renderPage(<SearchByPhotoDropzone state={state} onUpload={vi.fn()} onReset={vi.fn()} />)

    expect(screen.queryByRole('img', { name: t('searchByPhoto.previewAlt') })).not.toBeInTheDocument()
  })
})
