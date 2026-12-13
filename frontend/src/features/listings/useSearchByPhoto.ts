import { useRef, useState } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { useLanguage } from '../../i18n/LanguageContext'
import type { SearchByPhotoResponse, SearchByPhotoState } from './searchByPhotoTypes'

// Upload a file to POST /listings/search/photo (multipart, "file"), which runs CLIP on the server
// and returns visual + title matches. An in-flight upload is aborted when a new one starts (so its
// answer never lands on top of the new one), and object URLs for the preview are revoked on reset
// to avoid leaks. On a 503 the view shows the "feature unavailable" line instead of the raw error.
export function useSearchByPhoto() {
  const { language } = useLanguage()
  const [state, setState] = useState<SearchByPhotoState>({ status: 'idle' })
  const controllerRef = useRef<AbortController | null>(null)

  function upload(file: File) {
    // Cancel an older upload so its answer does not land on top of the new one.
    controllerRef.current?.abort()
    const controller = new AbortController()
    controllerRef.current = controller

    const previewUrl = URL.createObjectURL(file)
    setState({ status: 'loading', previewUrl })

    const form = new FormData()
    form.append('file', file)
    const lang = language === 'en' ? '?lang=en' : ''
    api
      .post<SearchByPhotoResponse>(`/listings/search/photo${lang}`, form, { signal: controller.signal })
      .then((answer) =>
        setState({
          status: 'done',
          previewUrl,
          visualMatches: answer.visualMatches,
          titleMatches: answer.titleMatches,
        }),
      )
      .catch((err: unknown) => {
        if (isAbort(err)) return
        const unavailable = err instanceof ApiError && err.status === 503
        setState({ status: 'error', previewUrl, message: errorMessage(err), unavailable })
      })
  }

  function reset() {
    controllerRef.current?.abort()
    if (state.status !== 'idle' && state.previewUrl) URL.revokeObjectURL(state.previewUrl)
    setState({ status: 'idle' })
  }

  return { state, upload, reset }
}
