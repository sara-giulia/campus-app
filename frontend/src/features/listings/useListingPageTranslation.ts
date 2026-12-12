import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { errorMessage } from '../../app/errorMessage'
import type { ListingTranslation } from './types'

// The English translation (DeepL, cached by the API). On the English site it is fetched at once
// and shown by default; on the Romanian site a button asks for it. Switching language resets both
// the cached translation and the "show translated" toggle, so the visitor never sees the previous
// language's output pinned on the new one.
export function useListingPageTranslation(id: string, language: string) {
  const [translation, setTranslation] = useState<ListingTranslation | null>(null)
  const [showTranslated, setShowTranslated] = useState(false)
  const [translating, setTranslating] = useState(false)
  const [translationError, setTranslationError] = useState<string | null>(null)

  // The translation is reset when the language changes (adjusting state while rendering, not in an effect).
  const [translationLanguage, setTranslationLanguage] = useState(language)
  if (translationLanguage !== language) {
    setTranslationLanguage(language)
    setTranslation(null)
    setShowTranslated(false)
    setTranslationError(null)
  }

  useEffect(() => {
    if (language !== 'en') return
    const controller = new AbortController()
    api
      .get<ListingTranslation>(`/listings/${id}/translation?lang=en`, { signal: controller.signal, auth: false })
      .then((data) => {
        setTranslation(data)
        setShowTranslated(true)
      })
      // No translation (DeepL not set up, quota used): the original stays, nothing to tell the visitor.
      .catch(() => {})
    return () => controller.abort()
  }, [id, language])

  async function translateToEnglish() {
    if (translation) {
      setShowTranslated(true)
      return
    }
    setTranslating(true)
    setTranslationError(null)
    try {
      setTranslation(await api.get<ListingTranslation>(`/listings/${id}/translation?lang=en`, { auth: false }))
      setShowTranslated(true)
    } catch (err) {
      setTranslationError(errorMessage(err))
    } finally {
      setTranslating(false)
    }
  }

  return {
    translation,
    showTranslated,
    setShowTranslated,
    translating,
    translationError,
    translateToEnglish,
  }
}
