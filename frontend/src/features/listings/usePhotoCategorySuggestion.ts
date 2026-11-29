import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { errorMessage } from '../../app/errorMessage'
import type { PhotoEntry } from './photoEntries'
import type { SuggestCategoryResponse } from './types'

export type PhotoCategoryState =
  | { status: 'idle' }
  | { status: 'loading' }
  | { status: 'done'; suggestion: SuggestCategoryResponse }
  | { status: 'error'; message: string }

// The answer of the server for one file; while it is for another file, the new one is still loading.
type Answer = { file: File; state: PhotoCategoryState }

// The category suggested from the first photo of the form (CLIP on the server), asked for as soon as the
// seller picks it, before the listing exists. Only a photo picked on this device is sent (not one the
// server already has). When the server has no photo model (503 PhotoCategory.Unavailable) nothing is shown.
export function usePhotoCategorySuggestion(photos: PhotoEntry[], enabled: boolean): PhotoCategoryState {
  const first = photos[0]
  const file = enabled && first?.kind === 'local' ? first.file : null
  const [answer, setAnswer] = useState<Answer | null>(null)

  useEffect(() => {
    if (file === null) return

    const controller = new AbortController()
    const form = new FormData()
    form.append('file', file)
    api
      .post<SuggestCategoryResponse>('/listings/category-suggestion/photo', form, { signal: controller.signal })
      .then((suggestion) => setAnswer({ file, state: { status: 'done', suggestion } }))
      .catch((err: unknown) => {
        if (controller.signal.aborted) return
        const unavailable = err instanceof ApiError && err.status === 503
        setAnswer({ file, state: unavailable ? { status: 'idle' } : { status: 'error', message: errorMessage(err) } })
      })
    return () => controller.abort()
  }, [file])

  if (file === null) return { status: 'idle' }
  return answer?.file === file ? answer.state : { status: 'loading' }
}
