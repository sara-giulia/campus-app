import { describe, expect, it, vi } from 'vitest'
import { openStream } from '../../test/apiClient'
import { parseEvent, readLiveEvents, type LiveEvent } from './liveEvents'

vi.mock('../../api/client', () => import('../../test/apiClient'))

describe('parseEvent', () => {
  it('given a well-formed SSE block when parsed then returns the event', () => {
    const block = 'event: message\ndata: {"type":"message","conversationId":"c-1"}'

    expect(parseEvent(block)).toEqual({ type: 'message', conversationId: 'c-1' })
  })

  it('given a block without a data line when parsed then returns null', () => {
    expect(parseEvent('event: ping')).toBeNull()
  })

  it('given an empty data line when parsed then returns null', () => {
    expect(parseEvent('event: ping\ndata: ')).toBeNull()
  })

  it('given invalid JSON when parsed then returns null', () => {
    expect(parseEvent('data: not-json')).toBeNull()
  })
})

function makeStream(chunks: string[]): ReadableStream<Uint8Array> {
  const encoder = new TextEncoder()
  return new ReadableStream({
    start(controller) {
      for (const chunk of chunks) controller.enqueue(encoder.encode(chunk))
      controller.close()
    },
  })
}

describe('readLiveEvents', () => {
  it('given a stream without a body when read then returns without calling onOpen', async () => {
    vi.mocked(openStream).mockResolvedValue({ body: null } as Response)

    const onOpen = vi.fn()
    const onEvent = vi.fn()
    await readLiveEvents(onOpen, onEvent, new AbortController().signal)

    expect(onOpen).not.toHaveBeenCalled()
    expect(onEvent).not.toHaveBeenCalled()
  })

  it('given one event when read then calls onOpen first and then onEvent', async () => {
    const block = `data: ${JSON.stringify({ type: 'message', conversationId: 'c-1' })}\n\n`
    vi.mocked(openStream).mockResolvedValue({ body: makeStream([block]) } as Response)

    const onOpen = vi.fn()
    const onEvent = vi.fn()
    await readLiveEvents(onOpen, onEvent, new AbortController().signal)

    expect(onOpen).toHaveBeenCalledOnce()
    expect(onEvent).toHaveBeenCalledWith({ type: 'message', conversationId: 'c-1' } as LiveEvent)
  })

  it('given chunks that split one event when read then still parses it after the split', async () => {
    const event = { type: 'notification', conversationId: null } as LiveEvent
    const payload = `data: ${JSON.stringify(event)}\n\n`
    const half = Math.floor(payload.length / 2)
    vi.mocked(openStream).mockResolvedValue({ body: makeStream([payload.slice(0, half), payload.slice(half)]) } as Response)

    const onEvent = vi.fn()
    await readLiveEvents(vi.fn(), onEvent, new AbortController().signal)

    expect(onEvent).toHaveBeenCalledWith(event)
  })

  it('given CRLF line endings when read then still parses the events', async () => {
    const block = `data: ${JSON.stringify({ type: 'ping', conversationId: null })}\r\n\r\n`
    vi.mocked(openStream).mockResolvedValue({ body: makeStream([block]) } as Response)

    const onEvent = vi.fn()
    await readLiveEvents(vi.fn(), onEvent, new AbortController().signal)

    expect(onEvent).toHaveBeenCalled()
  })

  it('given an invalid data line when read then skips it and keeps the stream open', async () => {
    const good = `data: ${JSON.stringify({ type: 'message', conversationId: 'c-1' })}\n\n`
    const bad = 'data: not-json\n\n'
    vi.mocked(openStream).mockResolvedValue({ body: makeStream([bad, good]) } as Response)

    const onEvent = vi.fn()
    await readLiveEvents(vi.fn(), onEvent, new AbortController().signal)

    expect(onEvent).toHaveBeenCalledTimes(1)
  })
})
