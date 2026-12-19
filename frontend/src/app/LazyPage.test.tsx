import { screen } from '@testing-library/react'
import { Component, lazy, type ReactNode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../test/render'
import { LazyPage } from './LazyPage'
import { ChunkLoadError } from './lazyWithReload'

function ReadyPage() {
  return <p>ready</p>
}

class Catcher extends Component<{ children: ReactNode }, { error: unknown }> {
  constructor(props: { children: ReactNode }) {
    super(props)
    this.state = { error: null }
  }
  static getDerivedStateFromError(error: unknown) {
    return { error }
  }
  render() {
    if (this.state.error !== null) return <p>caught</p>
    return this.props.children
  }
}

describe('LazyPage', () => {
  let errorSpy: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    errorSpy = vi.spyOn(console, 'error').mockImplementation(() => {})
  })

  afterEach(() => {
    errorSpy.mockRestore()
  })

  it('given a lazy page that is still loading when rendered then shows the loading state', () => {
    const Ready = lazy(() => Promise.resolve({ default: ReadyPage }))

    renderPage(
      <LazyPage>
        <Ready />
      </LazyPage>,
    )

    expect(screen.getByText(t('common.loading'))).toBeVisible()
  })

  it('given a lazy page that loads when rendered then shows the page', async () => {
    const Ready = lazy(() => Promise.resolve({ default: ReadyPage }))

    renderPage(
      <LazyPage>
        <Ready />
      </LazyPage>,
    )

    expect(await screen.findByText('ready')).toBeVisible()
  })

  it('given a chunk load error when the page fails then shows the reload message and button', async () => {
    const ChunkFailed = lazy(() => Promise.reject(new ChunkLoadError(new Error('load'))))

    renderPage(
      <LazyPage>
        <ChunkFailed />
      </LazyPage>,
    )

    expect(await screen.findByText(t('common.chunkFailed'))).toBeVisible()
    expect(screen.getByRole('button', { name: t('common.reload') })).toBeVisible()
  })

  it('given a non-chunk error when the page fails then lets the error bubble up to the outer boundary', async () => {
    const Other = lazy(() => Promise.reject(new Error('other')))

    renderPage(
      <Catcher>
        <LazyPage>
          <Other />
        </LazyPage>
      </Catcher>,
    )

    expect(await screen.findByText('caught')).toBeVisible()
  })

  it('given the chunk fail message when the user clicks reload then triggers a window reload', async () => {
    const reload = vi.fn()
    Object.defineProperty(window, 'location', { value: { reload }, configurable: true })
    const ChunkFailed = lazy(() => Promise.reject(new ChunkLoadError(new Error('load'))))

    const { user } = renderPage(
      <LazyPage>
        <ChunkFailed />
      </LazyPage>,
    )

    await user.click(await screen.findByRole('button', { name: t('common.reload') }))
    expect(reload).toHaveBeenCalledTimes(1)
  })
})
