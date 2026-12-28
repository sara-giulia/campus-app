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

interface SpeechRecognitionResultEventLike {
  results: ArrayLike<ArrayLike<{ transcript: string; confidence: number }> & { isFinal: boolean }>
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

  const Ctor = getRecognitionCtor()
  if (!Ctor) return null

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

  function start() {
    setErrorKey(null)
    const recognition = new Ctor()
    recognition.lang = locale
    recognition.interimResults = false
    recognition.continuous = false
    recognition.onresult = (event) => {
      const results = Array.from({ length: event.results.length }, (_, i) => event.results[i])
      const final = results.find((r) => r.isFinal) ?? results[0]
      const transcript = final[0].transcript.trim()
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
