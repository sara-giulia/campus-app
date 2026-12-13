import { waitFor } from '@testing-library/react'
import { useState } from 'react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/errors'
import { api } from '../api/client'
import { answer, pending } from '../test/apiClient'
import { renderPage } from '../test/render'
import { useListQuery } from './useListQuery'

vi.mock('../api/client', () => import('../test/apiClient'))

interface Thing {
  id: string
}

interface ProbeProps {
  initialPath: string
  togglePath?: string
}

// A tiny probe component: it calls the hook and prints the state so the test can assert on text.
function Probe({ initialPath, togglePath }: ProbeProps) {
  const [path, setPath] = useState(initialPath)
  const { data, error, reload, setError } = useListQuery<{ items: Thing[] }>(path, [path])
  return (
    <div>
      <output aria-label="count">{data ? String(data.items.length) : 'null'}</output>
      <output aria-label="error">{error ?? 'none'}</output>
      <button type="button" onClick={reload}>
        reload
      </button>
      <button type="button" onClick={() => setError('boom')}>
        poke
      </button>
      {togglePath && (
        <button type="button" onClick={() => setPath(togglePath)}>
          switch
        </button>
      )}
    </div>
  )
}

describe('useListQuery', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('given a path when it answers then exposes the data and no error', async () => {
    answer('get', { '/x?page=1': { items: [{ id: 'a' }, { id: 'b' }] } })

    const { getByLabelText } = renderPage(<Probe initialPath="/x?page=1" />)

    await waitFor(() => expect(getByLabelText('count').textContent).toBe('2'))
    expect(getByLabelText('error').textContent).toBe('none')
  })

  it('given a failing fetch when read then exposes the translated error', async () => {
    answer('get', { '/x?page=1': new ApiError(500, 'Unknown.Oops', 'raw') })

    const { getByLabelText } = renderPage(<Probe initialPath="/x?page=1" />)

    await waitFor(() => expect(getByLabelText('error').textContent).toBe('raw'))
    expect(getByLabelText('count').textContent).toBe('null')
  })

  it('given an aborted fetch when the component tears down then no error leaks', async () => {
    answer('get', { '/x?page=1': pending() })

    const { getByLabelText, unmount } = renderPage(<Probe initialPath="/x?page=1" />)

    expect(getByLabelText('error').textContent).toBe('none')
    unmount()
    // No error: the hook called controller.abort(); the pending promise never resolves.
  })

  it('given a fetch that rejects with an AbortError when read then the error is ignored', async () => {
    const abort = new DOMException('aborted', 'AbortError')
    answer('get', { '/x?page=1': abort })

    const { getByLabelText } = renderPage(<Probe initialPath="/x?page=1" />)

    // Wait a tick so the catch runs, then assert the error state is still clean.
    await new Promise((resolve) => setTimeout(resolve, 0))
    expect(getByLabelText('error').textContent).toBe('none')
    expect(getByLabelText('count').textContent).toBe('null')
  })

  it('given reload called when the data changed then fetches again', async () => {
    const first = { items: [{ id: 'a' }] }
    const second = { items: [{ id: 'a' }, { id: 'b' }] }
    let hit = 0
    vi.mocked(api.get).mockImplementation(() => Promise.resolve(++hit === 1 ? first : second))

    const { getByLabelText, getByText, user } = renderPage(<Probe initialPath="/x?page=1" />)
    await waitFor(() => expect(getByLabelText('count').textContent).toBe('1'))

    await user.click(getByText('reload'))

    await waitFor(() => expect(getByLabelText('count').textContent).toBe('2'))
  })

  it('given setError called when a mutation fails then the banner shows it', async () => {
    answer('get', { '/x?page=1': { items: [] } })

    const { getByLabelText, getByText, user } = renderPage(<Probe initialPath="/x?page=1" />)
    await waitFor(() => expect(getByLabelText('count').textContent).toBe('0'))

    await user.click(getByText('poke'))

    expect(getByLabelText('error').textContent).toBe('boom')
  })

  it('given the path changes when the deps update then a new fetch is made', async () => {
    answer('get', {
      '/x?page=1': { items: [{ id: 'a' }] },
      '/x?page=2': { items: [{ id: 'a' }, { id: 'b' }, { id: 'c' }] },
    })

    const { getByLabelText, getByText, user } = renderPage(<Probe initialPath="/x?page=1" togglePath="/x?page=2" />)
    await waitFor(() => expect(getByLabelText('count').textContent).toBe('1'))

    await user.click(getByText('switch'))

    await waitFor(() => expect(getByLabelText('count').textContent).toBe('3'))
  })
})
