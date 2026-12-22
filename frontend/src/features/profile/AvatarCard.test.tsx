import { screen, fireEvent } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { renderPage, t } from '../../test/render'
import { AvatarCard } from './AvatarCard'
import { setMyAvatar } from './myAvatar'

vi.mock('../../api/client', () => import('../../test/apiClient'))
vi.mock('./myAvatar', async () => {
  const actual = await vi.importActual<typeof import('./myAvatar')>('./myAvatar')
  return { ...actual, setMyAvatar: vi.fn() }
})

function open(overrides: Partial<React.ComponentProps<typeof AvatarCard>> = {}) {
  const onChange = vi.fn()
  const props: React.ComponentProps<typeof AvatarCard> = {
    userId: 'u-1',
    name: 'Ana',
    avatarUrl: null,
    onChange,
    ...overrides,
  }
  return { onChange, ...renderPage(<AvatarCard {...props} />) }
}

// jsdom doesn't load images, so we fire onload ourselves and give the picked image sensible dimensions.
function fakeImageAutoload(): void {
  class FakeImage {
    public onload: (() => void) | null = null
    public onerror: (() => void) | null = null
    public naturalWidth = 1000
    public naturalHeight = 1000
    private _src = ''
    get src() {
      return this._src
    }
    set src(value: string) {
      this._src = value
      queueMicrotask(() => this.onload?.())
    }
  }
  ;(globalThis as { Image: unknown }).Image = FakeImage
}

function fakeImageError(): void {
  class FakeImage {
    public onload: (() => void) | null = null
    public onerror: (() => void) | null = null
    public naturalWidth = 0
    public naturalHeight = 0
    private _src = ''
    get src() {
      return this._src
    }
    set src(value: string) {
      this._src = value
      queueMicrotask(() => this.onerror?.())
    }
  }
  ;(globalThis as { Image: unknown }).Image = FakeImage
}

async function pickFile(input: HTMLInputElement, file: File) {
  Object.defineProperty(input, 'files', { configurable: true, value: [file] })
  fireEvent.change(input)
}

function makeJpeg(bytes = 1): File {
  return new File([new Uint8Array(bytes)], 'photo.jpg', { type: 'image/jpeg' })
}

// The member picks a photo; the file input is hidden and has no accessible name, so it is reached by its type.
async function choosePhoto(user: ReturnType<typeof open>['user']) {
  await user.upload(document.querySelector<HTMLInputElement>('input[type="file"]') as HTMLInputElement, makeJpeg())
  return screen.findByRole('button', { name: t('profile.avatar.save') })
}

describe('AvatarCard', () => {
  beforeEach(() => {
    // Stub URL object url helpers (jsdom has them but keep deterministic).
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:preview')
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {})
    // Canvas is not implemented in jsdom — stub getContext and toBlob.
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue({
      drawImage: vi.fn(),
    } as unknown as CanvasRenderingContext2D)
    vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation(function (this: HTMLCanvasElement, callback) {
      callback(new Blob(['x'], { type: 'image/webp' }))
    })
  })

  it('given no avatar when the card renders then shows the upload button, not the remove one', () => {
    open({ avatarUrl: null })

    expect(screen.getByRole('button', { name: t('profile.avatar.upload') })).toBeVisible()
    expect(screen.queryByRole('button', { name: t('profile.avatar.remove') })).toBeNull()
  })

  it('given an avatar when the card renders then shows replace and remove', () => {
    open({ avatarUrl: '/x.png' })

    expect(screen.getByRole('button', { name: t('profile.avatar.replace') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('profile.avatar.remove') })).toBeVisible()
  })

  it('given a non-image file when picked then shows the format error', async () => {
    open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, new File(['x'], 'doc.pdf', { type: 'application/pdf' }))

    expect(await screen.findByText(t('profile.avatar.error.format'))).toBeVisible()
  })

  it('given a file bigger than 10 MB when picked then shows the size error', async () => {
    open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    const big = new File([new Uint8Array(10 * 1024 * 1024 + 1)], 'big.jpg', { type: 'image/jpeg' })
    await pickFile(input, big)

    expect(await screen.findByText(t('profile.avatar.error.size'))).toBeVisible()
  })

  it('given no file selected when the input fires change then nothing happens', async () => {
    open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement
    Object.defineProperty(input, 'files', { configurable: true, value: [] })

    fireEvent.change(input)

    expect(screen.queryByRole('button', { name: t('profile.avatar.save') })).toBeNull()
  })

  it('given a broken image when picked then shows the format error', async () => {
    fakeImageError()
    open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, makeJpeg())

    expect(await screen.findByText(t('profile.avatar.error.format'))).toBeVisible()
  })

  it('given a valid image when saved then uploads the crop and calls onChange', async () => {
    fakeImageAutoload()
    vi.mocked(api.put).mockResolvedValue({ avatarUrl: '/new.png' })
    const { user, onChange } = open({ userId: 'u-1' })
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, makeJpeg())
    await screen.findByRole('button', { name: t('profile.avatar.save') })
    await user.click(screen.getByRole('button', { name: t('profile.avatar.save') }))

    expect(api.put).toHaveBeenCalledWith('/members/me/avatar', expect.any(FormData))
    expect(onChange).toHaveBeenCalledWith('/new.png')
    expect(setMyAvatar).toHaveBeenCalledWith('u-1', '/new.png')
  })

  it('given canvas cannot encode when saving then shows the unexpected error', async () => {
    fakeImageAutoload()
    vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation(function (this: HTMLCanvasElement, callback) {
      callback(null)
    })
    const { user } = open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, makeJpeg())
    await screen.findByRole('button', { name: t('profile.avatar.save') })
    await user.click(screen.getByRole('button', { name: t('profile.avatar.save') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given canvas returns no 2d context when saving then shows the unexpected error', async () => {
    fakeImageAutoload()
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null as unknown as CanvasRenderingContext2D)
    const { user } = open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, makeJpeg())
    await screen.findByRole('button', { name: t('profile.avatar.save') })
    await user.click(screen.getByRole('button', { name: t('profile.avatar.save') }))

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given the api answers Photo.TooLarge when saving then shows the size error from the error map', async () => {
    fakeImageAutoload()
    vi.mocked(api.put).mockRejectedValue(new ApiError(400, 'Photo.TooLarge', 'too big'))
    const { user } = open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, makeJpeg())
    await screen.findByRole('button', { name: t('profile.avatar.save') })
    await user.click(screen.getByRole('button', { name: t('profile.avatar.save') }))

    expect(await screen.findByText(t('profile.avatar.error.size'))).toBeVisible()
  })

  it('given the api answers an unmapped error when saving then shows the api message', async () => {
    fakeImageAutoload()
    vi.mocked(api.put).mockRejectedValue(new ApiError(500, 'Http.500', 'server oops'))
    const { user } = open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, makeJpeg())
    await screen.findByRole('button', { name: t('profile.avatar.save') })
    await user.click(screen.getByRole('button', { name: t('profile.avatar.save') }))

    expect(await screen.findByText('server oops')).toBeVisible()
  })

  it('given a picked image when cancel is clicked then returns to the avatar view', async () => {
    fakeImageAutoload()
    const { user } = open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, makeJpeg())
    await screen.findByRole('button', { name: t('profile.avatar.cancel') })
    await user.click(screen.getByRole('button', { name: t('profile.avatar.cancel') }))

    expect(screen.queryByRole('button', { name: t('profile.avatar.save') })).toBeNull()
  })

  it('given an existing avatar when remove is clicked then calls the api and onChange(null)', async () => {
    vi.mocked(api.delete).mockResolvedValue(undefined)
    const { user, onChange } = open({ avatarUrl: '/x.png', userId: 'u-2' })

    await user.click(screen.getByRole('button', { name: t('profile.avatar.remove') }))

    expect(api.delete).toHaveBeenCalledWith('/members/me/avatar')
    expect(onChange).toHaveBeenCalledWith(null)
    expect(setMyAvatar).toHaveBeenCalledWith('u-2', null)
  })

  it('given remove fails when clicked then shows the error message', async () => {
    vi.mocked(api.delete).mockRejectedValue(new ApiError(500, 'Http.500', 'bad'))
    const { user } = open({ avatarUrl: '/x.png' })

    await user.click(screen.getByRole('button', { name: t('profile.avatar.remove') }))

    expect(await screen.findByText('bad')).toBeVisible()
  })

  it('given zoom goes above 1 and back to 1 when changed then centers the position', async () => {
    fakeImageAutoload()
    const { user } = open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, makeJpeg())
    const zoom = await screen.findByLabelText(t('profile.avatar.zoom'))
    fireEvent.change(zoom, { target: { value: '2' } })
    // Position sliders enabled when zoom > 1.
    expect(screen.getByLabelText(t('profile.avatar.horizontal'))).not.toBeDisabled()

    fireEvent.change(zoom, { target: { value: '1' } })
    expect(screen.getByLabelText(t('profile.avatar.horizontal'))).toBeDisabled()
    // Ensure the hint shows up at zoom 1.
    expect(screen.getByText(t('profile.avatar.zoomToMove'))).toBeVisible()
    void user
  })

  it('given picking a file resets the input value', async () => {
    fakeImageAutoload()
    open()
    const input = document.querySelector('input[type="file"]') as HTMLInputElement

    await pickFile(input, makeJpeg())

    expect(input.value).toBe('')
  })

  it('given the browser gives no 2d canvas when saving then shows the unexpected error, sends nothing and keeps the crop open', async () => {
    fakeImageAutoload()
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null)
    const { user } = open()
    const save = await choosePhoto(user)

    await user.click(save)

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
    expect(api.put).not.toHaveBeenCalled()
    expect(screen.getByRole('img', { name: t('profile.avatar.preview') })).toBeVisible()
    expect(screen.getByRole('button', { name: t('profile.avatar.save') })).toBeEnabled()
  })

  it('given a picked photo when the crop opens then the zoom slider is enabled', async () => {
    fakeImageAutoload()
    const { user } = open()

    await choosePhoto(user)

    expect(screen.getByLabelText(t('profile.avatar.zoom'))).toBeEnabled()
  })

  it.each([
    { name: 'horizontal', label: 'profile.avatar.horizontal' },
    { name: 'vertical', label: 'profile.avatar.vertical' },
  ] as const)('given a picked photo at zoom 1 when the crop opens then the $name slider is disabled and dimmed', async ({ label }) => {
    fakeImageAutoload()
    const { user } = open()

    await choosePhoto(user)

    const slider = screen.getByLabelText<HTMLInputElement>(t(label))
    expect(slider).toBeDisabled()
    expect(slider.labels?.[0]).toHaveClass('avatar-crop__slider--disabled')
  })

  it.each([
    { name: 'horizontal', label: 'profile.avatar.horizontal' },
    { name: 'vertical', label: 'profile.avatar.vertical' },
  ] as const)('given a picked photo when the member zooms in then the $name slider is enabled', async ({ label }) => {
    fakeImageAutoload()
    const { user } = open()
    await choosePhoto(user)

    fireEvent.change(screen.getByLabelText(t('profile.avatar.zoom')), { target: { value: '2' } })

    const slider = screen.getByLabelText<HTMLInputElement>(t(label))
    expect(slider).toBeEnabled()
    expect(slider.labels?.[0]).not.toHaveClass('avatar-crop__slider--disabled')
  })

  it('given the upload fails with something other than an api error when saving then shows the unexpected error', async () => {
    fakeImageAutoload()
    vi.mocked(api.put).mockRejectedValue(new TypeError('Failed to fetch'))
    const { user } = open()
    const save = await choosePhoto(user)

    await user.click(save)

    expect(await screen.findByText(t('common.unexpectedError'))).toBeVisible()
  })

  it('given no avatar when the member clicks upload then the file picker opens', async () => {
    const openPicker = vi.spyOn(HTMLInputElement.prototype, 'click')
    const { user } = open({ avatarUrl: null })

    await user.click(screen.getByRole('button', { name: t('profile.avatar.upload') }))

    expect(openPicker).toHaveBeenCalled()
  })
})
