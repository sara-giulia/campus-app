import { fireEvent, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { localEntry, MAX_PHOTOS, type PhotoEntry } from './photoEntries'
import { PhotoPicker } from './PhotoPicker'

function stubObjectUrl() {
  let counter = 0
  const create = vi.fn(() => `blob:preview-${++counter}`)
  const revoke = vi.fn()
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: create, revokeObjectURL: revoke }))
  return { create, revoke }
}

function jpegFile(name = 'camera.jpg', bytes = 1024): File {
  return new File([new Uint8Array(bytes)], name, { type: 'image/jpeg' })
}

function openPicker(overrides: { photos?: PhotoEntry[]; disabled?: boolean } = {}) {
  const onChange = vi.fn<(photos: PhotoEntry[]) => void>()
  const rendered = renderPage(<PhotoPicker photos={overrides.photos ?? []} onChange={onChange} disabled={overrides.disabled} />)
  return { ...rendered, onChange }
}

beforeEach(() => {
  stubObjectUrl()
})

describe('PhotoPicker', () => {
  it('given no photo when the picker opens then shows the zero-of-max counter and the add button', () => {
    openPicker()

    expect(screen.getByText(`0 / ${MAX_PHOTOS}`)).toBeVisible()
    expect(screen.getByText(t('listings.photo.add'))).toBeVisible()
    expect(screen.getByText(t('listings.photo.hint', { max: MAX_PHOTOS }))).toBeVisible()
  })

  it('given a jpeg file when the seller adds it then sends a local entry up', async () => {
    const { user, onChange } = openPicker()

    await user.upload(screen.getByLabelText(t('listings.photo.add')), jpegFile())

    expect(onChange).toHaveBeenCalledTimes(1)
    const next = onChange.mock.calls[0]![0]
    expect(next).toHaveLength(1)
    expect(next[0]!.kind).toBe('local')
  })

  it('given a text file when the seller picks it then shows the invalid type alert and sends nothing', async () => {
    const { onChange } = openPicker()
    // The hidden input has an `accept` attribute: a dedicated user-event setup with `applyAccept: false`
    // lets us test the component's own type check (checkPhotoFile) past the browser-level filter.
    const permissive = userEvent.setup({ applyAccept: false })

    await permissive.upload(screen.getByLabelText(t('listings.photo.add')), new File(['x'], 'note.txt', { type: 'text/plain' }))

    expect(screen.getByRole('alert')).toHaveTextContent(t('listings.photo.invalidType', { name: 'note.txt' }))
    expect(onChange).not.toHaveBeenCalled()
  })

  it('given a too-large file when the seller picks it then shows the too-large alert and sends nothing', async () => {
    const { user, onChange } = openPicker()

    const huge = new File([new Uint8Array(10 * 1024 * 1024 + 1)], 'big.jpg', { type: 'image/jpeg' })
    await user.upload(screen.getByLabelText(t('listings.photo.add')), huge)

    expect(screen.getByRole('alert')).toHaveTextContent(t('listings.photo.tooLarge', { name: 'big.jpg' }))
    expect(onChange).not.toHaveBeenCalled()
  })

  it('given the max photos already when the picker renders then hides the add button and shows the full counter', () => {
    const photos: PhotoEntry[] = Array.from({ length: MAX_PHOTOS }, (_, i) => localEntry(jpegFile(`p${i}.jpg`)))

    openPicker({ photos })

    expect(screen.queryByLabelText(t('listings.photo.add'))).not.toBeInTheDocument()
    expect(screen.getByText(`${MAX_PHOTOS} / ${MAX_PHOTOS}`)).toBeVisible()
    expect(screen.getByText(t('listings.photo.cover'))).toBeVisible()
  })

  it('given four photos when the seller picks two more then takes the first one and shows the limit alert', async () => {
    const photos: PhotoEntry[] = Array.from({ length: MAX_PHOTOS - 1 }, (_, i) => localEntry(jpegFile(`p${i}.jpg`)))
    const { user, onChange } = openPicker({ photos })

    await user.upload(screen.getByLabelText(t('listings.photo.add')), [jpegFile('extra1.jpg'), jpegFile('extra2.jpg')])

    expect(screen.getByRole('alert')).toHaveTextContent(t('listings.photo.limit', { max: MAX_PHOTOS }))
    const sent = onChange.mock.calls.at(-1)?.[0] ?? []
    expect(sent).toHaveLength(MAX_PHOTOS)
  })

  it('given one photo when the seller removes it then sends an empty list up', async () => {
    const photos = [localEntry(jpegFile('one.jpg'))]
    const { user, onChange } = openPicker({ photos })

    await user.click(screen.getByRole('button', { name: t('listings.photo.removeLabel', { number: 1 }) }))

    expect(onChange).toHaveBeenCalledWith([])
  })

  it('given two photos when the seller moves the second one up then swaps them in the sent list', async () => {
    const a = localEntry(jpegFile('a.jpg'))
    const b = localEntry(jpegFile('b.jpg'))
    const { user, onChange } = openPicker({ photos: [a, b] })

    await user.click(screen.getByRole('button', { name: t('listings.photo.moveUp', { number: 2 }) }))

    expect(onChange).toHaveBeenCalledWith([b, a])
  })

  it('given two photos when the seller moves the first one down then swaps them in the sent list', async () => {
    const a = localEntry(jpegFile('a.jpg'))
    const b = localEntry(jpegFile('b.jpg'))
    const { user, onChange } = openPicker({ photos: [a, b] })

    await user.click(screen.getByRole('button', { name: t('listings.photo.moveDown', { number: 1 }) }))

    expect(onChange).toHaveBeenCalledWith([b, a])
  })

  it('given the first photo when the picker renders then disables its move-up and shows the cover badge', () => {
    const a = localEntry(jpegFile('a.jpg'))
    const b = localEntry(jpegFile('b.jpg'))
    openPicker({ photos: [a, b] })

    expect(screen.getByRole('button', { name: t('listings.photo.moveUp', { number: 1 }) })).toBeDisabled()
    expect(screen.getByRole('button', { name: t('listings.photo.moveDown', { number: 2 }) })).toBeDisabled()
    expect(screen.getByText(t('listings.photo.cover'))).toBeVisible()
  })

  it('given a failed photo when the picker renders then shows its error message', () => {
    const failed: PhotoEntry = { ...localEntry(jpegFile('x.jpg')), error: 'boom' }
    openPicker({ photos: [failed] })

    expect(screen.getByText('boom')).toBeVisible()
  })

  it('given disabled when the picker renders then disables every row button', () => {
    const a = localEntry(jpegFile('a.jpg'))
    openPicker({ photos: [a], disabled: true })

    expect(screen.getByRole('button', { name: t('listings.photo.moveDown', { number: 1 }) })).toBeDisabled()
    expect(screen.getByRole('button', { name: t('listings.photo.removeLabel', { number: 1 }) })).toBeDisabled()
    expect(screen.getByLabelText(t('listings.photo.add'))).toBeDisabled()
  })

  it('given a change event with no files when fired then does not call onChange', () => {
    const { onChange } = openPicker()
    const input = screen.getByLabelText(t('listings.photo.add')) as HTMLInputElement
    // Fire change with files set to null to drive the nullish-coalescing branch.
    Object.defineProperty(input, 'files', { configurable: true, value: null })
    fireEvent.change(input)
    expect(onChange).not.toHaveBeenCalled()
  })

  it('given move clicked on a disabled first-up button when fired directly then does not reorder', async () => {
    const a = localEntry(jpegFile('a.jpg'))
    const b = localEntry(jpegFile('b.jpg'))
    const { onChange } = openPicker({ photos: [a, b] })
    // The move-up button of the first photo is disabled; fireEvent bypasses the disabled check so the
    // guard "target < 0" inside move() runs and returns early.
    const moveUp = screen.getByRole('button', { name: t('listings.photo.moveUp', { number: 1 }) })
    fireEvent.click(moveUp)
    expect(onChange).not.toHaveBeenCalled()
  })
})
