import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '../../test/apiClient'
import { checkPhotoFile, loadServerPhotos, localEntry, releasePreview, serverEntry, syncPhotos, uploadPending, type PhotoEntry } from './photoEntries'
import type { PhotoItem } from './publicTypes'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function photo(overrides: Partial<PhotoItem> = {}): PhotoItem {
  return {
    id: 'ph-1',
    url: 'https://cdn.test/u.webp',
    thumbnailUrl: 'https://cdn.test/t.webp',
    isGenerated: false,
    ...overrides,
  } as PhotoItem
}

function pngFile(name = 'ok.png', size = 100) {
  const blob = new Blob([new Uint8Array(size)], { type: 'image/png' })
  return new File([blob], name, { type: 'image/png' })
}

beforeEach(() => {
  vi.resetAllMocks()
  if (!(URL as unknown as { createObjectURL?: typeof URL.createObjectURL }).createObjectURL) {
    Object.defineProperty(URL, 'createObjectURL', { value: () => 'blob:mock', configurable: true })
  }
  if (!(URL as unknown as { revokeObjectURL?: typeof URL.revokeObjectURL }).revokeObjectURL) {
    Object.defineProperty(URL, 'revokeObjectURL', { value: () => {}, configurable: true })
  }
  if (typeof globalThis.crypto?.randomUUID !== 'function') {
    Object.defineProperty(globalThis, 'crypto', { value: { randomUUID: () => 'u-' + Math.random() }, configurable: true })
  }
})

describe('serverEntry', () => {
  it('maps a PhotoItem to a server entry with the id as key', () => {
    const entry = serverEntry(photo({ id: 'ph-9', thumbnailUrl: 'https://cdn.test/thumb.webp' }))
    expect(entry).toMatchObject({ key: 'ph-9', kind: 'server', id: 'ph-9' })
  })
})

describe('localEntry', () => {
  it('wraps a File as a local entry with a preview URL', () => {
    const entry = localEntry(pngFile())
    expect(entry.kind).toBe('local')
    expect(entry.previewUrl).toMatch(/^blob:/)
  })
})

describe('releasePreview', () => {
  it('given a local entry when called then revokes the object URL', () => {
    const revoke = vi.fn()
    Object.defineProperty(URL, 'revokeObjectURL', { value: revoke, configurable: true })
    const entry = localEntry(pngFile())

    releasePreview(entry)

    expect(revoke).toHaveBeenCalledWith(entry.previewUrl)
  })

  it('given a server entry when called then does nothing', () => {
    const revoke = vi.fn()
    Object.defineProperty(URL, 'revokeObjectURL', { value: revoke, configurable: true })
    const entry = serverEntry(photo())

    releasePreview(entry)

    expect(revoke).not.toHaveBeenCalled()
  })
})

describe('checkPhotoFile', () => {
  it('given a valid png when checked then returns null', () => {
    expect(checkPhotoFile(pngFile())).toBeNull()
  })

  it('given an invalid type when checked then returns an error message', () => {
    const blob = new Blob(['x'], { type: 'image/svg+xml' })
    const file = new File([blob], 'bad.svg', { type: 'image/svg+xml' })
    expect(checkPhotoFile(file)).not.toBeNull()
  })

  it('given a file over the size limit when checked then returns an error message', () => {
    const large = pngFile('big.png', 20 * 1024 * 1024)
    Object.defineProperty(large, 'size', { value: 20 * 1024 * 1024 })
    expect(checkPhotoFile(large)).not.toBeNull()
  })
})

describe('loadServerPhotos', () => {
  it('skips the generated preview and returns server entries', async () => {
    vi.mocked(api.get).mockResolvedValue({
      items: [photo({ id: 'ph-1' }), photo({ id: 'ph-2', isGenerated: true })],
    })

    const result = await loadServerPhotos('l-1')

    expect(result).toHaveLength(1)
    expect(result[0]!.key).toBe('ph-1')
  })
})

describe('uploadPending', () => {
  it('given a list with one local entry when it succeeds then uploads it and marks it server', async () => {
    const entries: PhotoEntry[] = [serverEntry(photo({ id: 'ph-1' })), localEntry(pngFile())]
    vi.mocked(api.post).mockResolvedValue(photo({ id: 'ph-new' }))
    const setPhotos = vi.fn()

    const result = await uploadPending('l-1', entries, setPhotos)

    expect(result.error).toBeNull()
    expect(result.photos[1]!.kind).toBe('server')
    expect(setPhotos).toHaveBeenCalled()
  })

  it('given an upload that fails when called then stops and returns a message', async () => {
    const local = localEntry(pngFile('p.png'))
    vi.mocked(api.post).mockRejectedValue(new Error('boom'))
    const setPhotos = vi.fn()

    const result = await uploadPending('l-1', [local], setPhotos)

    expect(result.error).not.toBeNull()
    expect(result.photos[0]!.kind).toBe('local')
    expect((result.photos[0] as PhotoEntry & { error?: string }).error).toBeDefined()
  })
})

describe('syncPhotos', () => {
  it('given photos removed from the form when synced then deletes them from the server', async () => {
    const photos: PhotoEntry[] = [serverEntry(photo({ id: 'ph-1' }))]
    const serverIds = { current: ['ph-1', 'ph-2'] }
    vi.mocked(api.delete).mockResolvedValue(undefined)

    const err = await syncPhotos('l-1', photos, serverIds, vi.fn())

    expect(err).toBeNull()
    expect(api.delete).toHaveBeenCalledWith('/listings/l-1/photos/ph-2')
    expect(serverIds.current).toEqual(['ph-1'])
  })

  it('given a new order when more than one server photo differs then PUTs the order', async () => {
    const photos: PhotoEntry[] = [serverEntry(photo({ id: 'ph-2' })), serverEntry(photo({ id: 'ph-1' }))]
    const serverIds = { current: ['ph-1', 'ph-2'] }
    vi.mocked(api.delete).mockResolvedValue(undefined)
    vi.mocked(api.put).mockResolvedValue(undefined)

    const err = await syncPhotos('l-1', photos, serverIds, vi.fn())

    expect(err).toBeNull()
    expect(api.put).toHaveBeenCalledWith('/listings/l-1/photos/order', { photoIds: ['ph-2', 'ph-1'] })
  })

  it('given an upload error when uploading then returns the error and does not call put', async () => {
    const local = localEntry(pngFile('fail.png'))
    const photos: PhotoEntry[] = [local]
    const serverIds = { current: [] }
    vi.mocked(api.post).mockRejectedValue(new Error('boom'))

    const err = await syncPhotos('l-1', photos, serverIds, vi.fn())

    expect(err).not.toBeNull()
    expect(api.put).not.toHaveBeenCalled()
  })

  it('given a single server photo when synced then does not call PUT for order', async () => {
    const photos: PhotoEntry[] = [serverEntry(photo({ id: 'ph-1' }))]
    const serverIds = { current: ['ph-1'] }

    const err = await syncPhotos('l-1', photos, serverIds, vi.fn())

    expect(err).toBeNull()
    expect(api.put).not.toHaveBeenCalled()
  })
})
