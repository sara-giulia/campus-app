import { act } from '@testing-library/react'
import { render } from '@testing-library/react'
import { Component, createElement, Suspense, type ReactNode } from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ChunkLoadError, lazyWithReload, reloadPage } from './lazyWithReload'

const RELOADED_KEY = 'campusmarket.chunkReloaded'

function LoadedComponent() {
  return createElement('div', null, 'loaded')
}

type CatcherState = { error: unknown }

class Catcher extends Component<{ children: ReactNode }, CatcherState> {
  constructor(props: { children: ReactNode }) {
    super(props)
    this.state = { error: null }
  }
  static getDerivedStateFromError(error: unknown): CatcherState {
    return { error }
  }
  render() {
    if (this.state.error instanceof ChunkLoadError) return createElement('p', null, 'chunk-caught')
    if (this.state.error !== null) return createElement('p', null, 'other-caught')
    return this.props.children
  }
}

function tree(children: ReactNode) {
  return createElement(Catcher, null, createElement(Suspense, { fallback: 'loading' }, children))
}

describe('lazyWithReload', () => {
  let reload: ReturnType<typeof vi.fn>
  let errorSpy: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    reload = vi.fn()
    Object.defineProperty(window, 'location', { value: { reload }, configurable: true })
    errorSpy = vi.spyOn(console, 'error').mockImplementation(() => {})
    sessionStorage.removeItem(RELOADED_KEY)
  })

  afterEach(() => {
    errorSpy.mockRestore()
  })

  it('given a module that loads when rendered then draws the component and clears the reloaded flag', async () => {
    sessionStorage.setItem(RELOADED_KEY, '1')
    const Lazy = lazyWithReload(() => Promise.resolve({ default: LoadedComponent }))

    const { container } = render(tree(createElement(Lazy)))

    await act(async () => {
      await Promise.resolve()
    })
    expect(container.textContent).toContain('loaded')
    expect(sessionStorage.getItem(RELOADED_KEY)).toBeNull()
  })

  it('given a chunk that fails and we have not reloaded yet when it fails then triggers window reload and marks the flag', async () => {
    const Lazy = lazyWithReload(() => Promise.reject(new Error('404')))

    render(tree(createElement(Lazy)))
    await act(async () => {
      await Promise.resolve()
      await Promise.resolve()
    })

    expect(reload).toHaveBeenCalledTimes(1)
    expect(sessionStorage.getItem(RELOADED_KEY)).toBe('1')
  })

  it('given a chunk that fails after a reload when it fails again then throws a ChunkLoadError caught by the boundary', async () => {
    sessionStorage.setItem(RELOADED_KEY, '1')
    const Lazy = lazyWithReload(() => Promise.reject(new Error('still broken')))

    const { container } = render(tree(createElement(Lazy)))
    await act(async () => {
      await Promise.resolve()
      await Promise.resolve()
      await Promise.resolve()
    })

    expect(container.textContent).toContain('chunk-caught')
    expect(reload).not.toHaveBeenCalled()
  })

  it('given sessionStorage getItem is blocked when a chunk fails then treats it as already reloaded and does not loop', async () => {
    const getItem = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    const Lazy = lazyWithReload(() => Promise.reject(new Error('boom')))

    const { container } = render(tree(createElement(Lazy)))
    await act(async () => {
      await Promise.resolve()
      await Promise.resolve()
      await Promise.resolve()
    })

    expect(reload).not.toHaveBeenCalled()
    expect(container.textContent).toContain('chunk-caught')
    getItem.mockRestore()
  })

  it('given sessionStorage setItem is blocked when a reload is needed then still triggers the reload', async () => {
    const setItem = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked')
    })
    const Lazy = lazyWithReload(() => Promise.reject(new Error('404')))

    render(tree(createElement(Lazy)))
    await act(async () => {
      await Promise.resolve()
      await Promise.resolve()
    })

    expect(reload).toHaveBeenCalledTimes(1)
    setItem.mockRestore()
  })
})

describe('ChunkLoadError', () => {
  it('when constructed then has the chunk load name and keeps the cause', () => {
    const cause = new Error('inner')

    const error = new ChunkLoadError(cause)

    expect(error.name).toBe('ChunkLoadError')
    expect(error.cause).toBe(cause)
  })
})

describe('reloadPage', () => {
  it('when called then reloads the window', () => {
    const reload = vi.fn()
    Object.defineProperty(window, 'location', { value: { reload }, configurable: true })

    reloadPage()

    expect(reload).toHaveBeenCalledTimes(1)
  })
})
