import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { LanguageProvider } from '../../i18n/LanguageProvider'
import { applyLanguage, translate } from '../../i18n/store'
import { VoiceSearchButton } from './VoiceSearchButton'

// Minimal shape mirrors the one in VoiceSearchButton.tsx — just enough to drive its handlers from a
// test and inspect what the component passed to the Web Speech API.
interface FakeRecognition {
  lang: string
  interimResults: boolean
  continuous: boolean
  onresult: ((event: { results: ArrayLike<ArrayLike<{ transcript: string; confidence: number }> & { isFinal: boolean }> }) => void) | null
  onerror: ((event: { error: string }) => void) | null
  onend: (() => void) | null
  start: ReturnType<typeof vi.fn>
  stop: ReturnType<typeof vi.fn>
  abort: ReturnType<typeof vi.fn>
}

function makeRecognition(overrides: Partial<FakeRecognition> = {}): FakeRecognition {
  return {
    lang: '',
    interimResults: false,
    continuous: false,
    onresult: null,
    onerror: null,
    onend: null,
    start: vi.fn(),
    stop: vi.fn(),
    abort: vi.fn(),
    ...overrides,
  }
}

function makeResultsEvent(transcript: string, isFinal = true) {
  const result = Object.assign([{ transcript, confidence: 0.9 }], { isFinal }) as ArrayLike<{
    transcript: string
    confidence: number
  }> & { isFinal: boolean }
  const results = Object.assign([result], { length: 1 }) as ArrayLike<typeof result>
  return { results }
}

function installRecognition(ctor: new () => FakeRecognition, key: 'SpeechRecognition' | 'webkitSpeechRecognition' = 'SpeechRecognition') {
  const w = window as unknown as Record<string, unknown>
  w[key] = ctor as unknown as new () => unknown
  return () => {
    delete w[key]
  }
}

function renderButton(onTranscript = vi.fn()) {
  applyLanguage('en')
  return render(
    <LanguageProvider>
      <VoiceSearchButton onTranscript={onTranscript} />
    </LanguageProvider>,
  )
}

const label = () => translate('voiceSearch.start')
const stopLabel = () => translate('voiceSearch.stop')

let currentRecognition: FakeRecognition | null = null
let cleanupInstall: (() => void) | null = null

beforeEach(() => {
  applyLanguage('en')
  currentRecognition = null
})

afterEach(() => {
  cleanupInstall?.()
  cleanupInstall = null
  const w = window as unknown as Record<string, unknown>
  delete w.SpeechRecognition
  delete w.webkitSpeechRecognition
})

function setupSupport({
  throwOnStart = false,
  prefix = 'SpeechRecognition' as const,
}: { throwOnStart?: boolean; prefix?: 'SpeechRecognition' | 'webkitSpeechRecognition' } = {}) {
  cleanupInstall = installRecognition(
    class {
      lang = ''
      interimResults = false
      continuous = false
      onresult: FakeRecognition['onresult'] = null
      onerror: FakeRecognition['onerror'] = null
      onend: FakeRecognition['onend'] = null
      start = vi.fn(() => {
        if (throwOnStart) throw new Error('fail')
      })
      stop = vi.fn()
      abort = vi.fn()
      constructor() {
        currentRecognition = this as unknown as FakeRecognition
      }
    },
    prefix,
  )
}

describe('VoiceSearchButton', () => {
  it('given no SpeechRecognition on the window then renders nothing', () => {
    const { container } = renderButton()

    expect(container).toBeEmptyDOMElement()
  })

  it('given SpeechRecognition is available when the button is pressed then starts listening with the current locale', async () => {
    setupSupport()
    const onTranscript = vi.fn()
    renderButton(onTranscript)
    const user = userEvent.setup()

    await user.click(screen.getByRole('button', { name: label() }))

    expect(currentRecognition).not.toBeNull()
    expect(currentRecognition!.start).toHaveBeenCalledTimes(1)
    expect(currentRecognition!.lang.startsWith('en')).toBe(true)
    expect(currentRecognition!.interimResults).toBe(false)
    expect(currentRecognition!.continuous).toBe(false)
    expect(screen.getByRole('button', { name: stopLabel() })).toHaveAttribute('aria-pressed', 'true')
  })

  it('given listening is on when a final result arrives then fires onTranscript with the trimmed text', async () => {
    setupSupport()
    const onTranscript = vi.fn()
    renderButton(onTranscript)
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: label() }))

    act(() => {
      currentRecognition!.onresult!(makeResultsEvent('  casio calculator '))
    })

    expect(onTranscript).toHaveBeenCalledWith('casio calculator')
  })

  it('given a result with only whitespace when it arrives then does not fire onTranscript', async () => {
    setupSupport()
    const onTranscript = vi.fn()
    renderButton(onTranscript)
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: label() }))

    act(() => {
      currentRecognition!.onresult!(makeResultsEvent('   '))
    })

    expect(onTranscript).not.toHaveBeenCalled()
  })

  it('given a non-final result when it arrives then still falls back to the first alternative', async () => {
    setupSupport()
    const onTranscript = vi.fn()
    renderButton(onTranscript)
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: label() }))

    act(() => {
      currentRecognition!.onresult!(makeResultsEvent('casio', false))
    })

    expect(onTranscript).toHaveBeenCalledWith('casio')
  })

  it('given listening is on when the button is pressed again then stops', async () => {
    setupSupport()
    renderButton()
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: label() }))

    await user.click(screen.getByRole('button', { name: stopLabel() }))

    expect(currentRecognition!.stop).toHaveBeenCalledTimes(1)
  })

  it('given recognition ends when the onend fires then clears the listening state', async () => {
    setupSupport()
    renderButton()
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: label() }))

    act(() => currentRecognition!.onend!())

    expect(screen.getByRole('button', { name: label() })).toHaveAttribute('aria-pressed', 'false')
  })

  it.each([
    ['not-allowed', 'voiceSearch.error.notAllowed'],
    ['service-not-allowed', 'voiceSearch.error.notAllowed'],
    ['no-speech', 'voiceSearch.error.noSpeech'],
    ['audio-capture', 'voiceSearch.error.audioCapture'],
    ['aborted', 'voiceSearch.error.generic'],
  ] as const)('given recognition error %s when fired then shows the %s hint', async (code, key) => {
    setupSupport()
    renderButton()
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: label() }))

    act(() => currentRecognition!.onerror!({ error: code }))

    expect(screen.getByText(translate(key))).toBeVisible()
  })

  it('given start throws when the button is pressed then shows the generic error', async () => {
    setupSupport({ throwOnStart: true })
    renderButton()
    const user = userEvent.setup()

    await user.click(screen.getByRole('button', { name: label() }))

    expect(screen.getByText(translate('voiceSearch.error.generic'))).toBeVisible()
  })

  it('given only the webkit-prefixed name is defined then uses it and starts listening', async () => {
    setupSupport({ prefix: 'webkitSpeechRecognition' })
    renderButton()
    const user = userEvent.setup()

    await user.click(screen.getByRole('button', { name: label() }))

    expect(currentRecognition).not.toBeNull()
    expect(currentRecognition!.start).toHaveBeenCalled()
  })

  it('given the component unmounts while listening then aborts the recognition', async () => {
    setupSupport()
    const { unmount } = renderButton()
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: label() }))
    const recognition = currentRecognition!

    unmount()

    expect(recognition.abort).toHaveBeenCalled()
  })

  it('given a second start when a previous result cleared the error then the error stays hidden', async () => {
    setupSupport()
    renderButton()
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: label() }))
    act(() => currentRecognition!.onerror!({ error: 'no-speech' }))
    expect(screen.getByText(translate('voiceSearch.error.noSpeech'))).toBeVisible()
    act(() => currentRecognition!.onend!())

    await user.click(screen.getByRole('button', { name: label() }))

    expect(screen.queryByText(translate('voiceSearch.error.noSpeech'))).toBeNull()
  })
})
