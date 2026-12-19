import { describe, expect, it } from 'vitest'
import { parseEvent } from './liveEvents'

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
