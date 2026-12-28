import { useEffect, useRef, useState } from 'react'
import { useLanguage, useT } from '../../i18n/LanguageContext'

// Minimal shape of the Web Speech API we actually use. The type lives inline so the file does not depend
// on the DOM-lib-included SpeechRecognition typings that are not shipped by default in TypeScript 7.
interface SpeechRecognitionLike {
  lang: string
  interimResults: boolean
  continuous: boolean
  onresult: ((event: SpeechRecognitionResultEventLike) => void) | null
  onerror: ((event: { error: string }) => void) | null
  onend: (() => void) | null
  start: () => void
  stop: () => void
  abort: () => void
}

interface SpeechRecognitionAlternativeLike {
  transcript: string
  confidence: number
}

interface SpeechRecognitionResultLike {
  [index: number]: SpeechRecognitionAlternativeLike
  length: number
  isFinal: boolean
}

interface SpeechRecognitionResultEventLike {
  results: { [index: number]: SpeechRecognitionResultLike; length: number }
}

type SpeechRecognitionCtor = new () => SpeechRecognitionLike

// `webkitSpeechRecognition` is still the only name Chrome publishes (Safari too); the unprefixed
// `SpeechRecognition` is in the spec but no browser ships it unprefixed yet. We accept either.
function getRecognitionCtor(): SpeechRecognitionCtor | null {
  const w = window as unknown as {
    SpeechRecognition?: SpeechRecognitionCtor
    webkitSpeechRecognition?: SpeechRecognitionCtor
  }
  return w.SpeechRecognition ?? w.webkitSpeechRecognition ?? null
}

type Props = {
  // Called with the final transcript once the user stops speaking. The parent typically fills the search
  // box with it and submits the form.
  onTranscript: (text: string) => void
}

// Microphone button that fills the browse search box with what the user says. Hidden entirely on
// browsers that do not expose the Web Speech API (Firefox today), so the UI stays clean there — the
// typed search keeps working. On a supported browser the button cycles through idle → listening → idle;
// a second click while listening cancels. Errors (no mic, permission denied, no speech) are shown in a
// small inline hint that clears when the user tries again.
export function VoiceSearchButton({ onTranscript }: Props) {
  const t = useT()
  const { locale } = useLanguage()
  const recognitionRef = useRef<SpeechRecognitionLike | null>(null)
  const [listening, setListening] = useState(false)
  const [errorKey, setErrorKey] = useState<string | null>(null)

  useEffect(
    () => () => {
      recognitionRef.current?.abort()
      recognitionRef.current = null
    },
    [],
  )

  const ctor = getRecognitionCtor()
  if (!ctor) return null

  // Narrowed-and-re-exported to a const whose type is no longer nullable, so TypeScript keeps it
  // non-null inside the closures below. The inner functions do not re-narrow outer closure variables
  // under strict mode, so the alias is the simplest fix that avoids a `!` non-null assertion.
  const Ctor: SpeechRecognitionCtor = ctor

  function errorLabelFromCode(code: string): string {
    switch (code) {
      case 'not-allowed':
      case 'service-not-allowed':
        return 'voiceSearch.error.notAllowed'
      case 'no-speech':
        return 'voiceSearch.error.noSpeech'
      case 'audio-capture':
        return 'voiceSearch.error.audioCapture'
      default:
        return 'voiceSearch.error.generic'
    }
  }

  // Picks the final result if any, otherwise the first partial. The SpeechRecognition result list is
  // non-empty whenever onresult fires, but noUncheckedIndexedAccess treats indexing as nullable, so the
  // defensive early return keeps strict TS happy and also covers the (never seen in practice) empty
  // event; an empty return string falls through to "no transcript" in the caller.
  function extractTranscript(event: SpeechRecognitionResultEventLike): string {
    let chosen: SpeechRecognitionResultLike | undefined
    for (let i = 0; i < event.results.length; i++) {
      const result = event.results[i]
      if (!result) continue
      if (result.isFinal) {
        chosen = result
        break
      }
      chosen ??= result
    }
    const alternative = chosen?.[0]
    return alternative ? alternative.transcript.trim() : ''
  }

  function start() {
    setErrorKey(null)
    const recognition = new Ctor()
    recognition.lang = locale
    recognition.interimResults = false
    recognition.continuous = false
    recognition.onresult = (event) => {
      const transcript = extractTranscript(event)
      if (transcript) onTranscript(transcript)
    }
    recognition.onerror = (event) => {
      setErrorKey(errorLabelFromCode(event.error))
    }
    recognition.onend = () => {
      setListening(false)
      recognitionRef.current = null
    }
    recognitionRef.current = recognition
    try {
      recognition.start()
      setListening(true)
    } catch {
      setErrorKey('voiceSearch.error.generic')
      recognitionRef.current = null
    }
  }

  function stop() {
    recognitionRef.current?.stop()
  }

  const label = listening ? t('voiceSearch.stop') : t('voiceSearch.start')

  return (
    <span className="voice-search">
      <button
        type="button"
        className={`voice-search__btn${listening ? ' voice-search__btn--listening' : ''}`}
        onClick={() => (listening ? stop() : start())}
        aria-pressed={listening}
        aria-label={label}
        title={label}
      >
        <svg
          viewBox="0 0 24 24"
          width="18"
          height="18"
          fill="none"
          stroke="currentColor"
          strokeWidth="2"
          strokeLinecap="round"
          strokeLinejoin="round"
          aria-hidden="true"
        >
          <rect x="9" y="3" width="6" height="12" rx="3" />
          <path d="M5 11a7 7 0 0 0 14 0" />
          <line x1="12" y1="19" x2="12" y2="22" />
        </svg>
      </button>
      {errorKey && (
        <span className="voice-search__error" role="status">
          {t(errorKey as Parameters<typeof t>[0])}
        </span>
      )}
    </span>
  )
}
