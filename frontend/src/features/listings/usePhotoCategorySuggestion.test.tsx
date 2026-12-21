import { renderHook, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import type { PhotoEntry } from './photoEntries'
import { usePhotoCategorySuggestion } from './usePhotoCategorySuggestion'

vi.mock('../../api/client', () => import('../../test/apiClient'))

function localPhoto(name = 'photo.jpg'): PhotoEntry {
  const file = new File(['x'], name, { type: 'image/jpeg' })
  return { key: 'k', kind: 'local', file, previewUrl: 'blob:p' }
}

function serverPhoto(): PhotoEntry {
  return { key: 'k', kind: 'server', id: 'p-1', previewUrl: '/p.webp' }
}

describe('usePhotoCategorySuggestion', () => {
  it('given no photos when called then returns idle', () => {
    const { result } = renderHook(() => usePhotoCategorySuggestion([], true))

    expect(result.current.status).toBe('idle')
  })

  it('given a server photo when called then returns idle without calling the api', () => {
    const { result } = renderHook(() => usePhotoCategorySuggestion([serverPhoto()], true))

    expect(result.current.status).toBe('idle')
  })

  it('given disabled when called then returns idle even with a local photo', () => {
    const { result } = renderHook(() => usePhotoCategorySuggestion([localPhoto()], false))

    expect(result.current.status).toBe('idle')
  })

  it('given a local photo when called then returns loading then done', async () => {
    answer('post', { '/listings/category-suggestion/photo': { category: 'Textbook', confidence: 0.9 } })
    const photos = [localPhoto()]

    const { result } = renderHook(() => usePhotoCategorySuggestion(photos, true))

    expect(result.current.status).toBe('loading')
    await waitFor(() => expect(result.current.status).toBe('done'))
  })

  it('given a 503 when called then returns idle silently', async () => {
    answer('post', { '/listings/category-suggestion/photo': new ApiError(503, 'PhotoCategory.Unavailable', '') })
    const photos = [localPhoto()]

    const { result } = renderHook(() => usePhotoCategorySuggestion(photos, true))

    await waitFor(() => expect(result.current.status).toBe('idle'))
  })

  it('given a non-503 error when called then returns the error state', async () => {
    answer('post', { '/listings/category-suggestion/photo': new ApiError(500, 'Server.Oops', 'boom') })
    const photos = [localPhoto()]

    const { result } = renderHook(() => usePhotoCategorySuggestion(photos, true))

    await waitFor(() => expect(result.current.status).toBe('error'))
  })
})
