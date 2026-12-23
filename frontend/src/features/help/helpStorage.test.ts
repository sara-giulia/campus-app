import { beforeEach, describe, expect, it, vi } from 'vitest'
import { clearMessages, loadMessages, saveMessages } from './helpStorage'
import type { HelpChatMessage } from './types'

const KEY = 'campusmarket-help-chat-v1'

function message(overrides?: Partial<HelpChatMessage>): HelpChatMessage {
  return { id: 'id-1', role: 'user', text: 'salut', ...overrides }
}

describe('helpStorage', () => {
  beforeEach(() => {
    localStorage.clear()
  })

  it('given no stored messages when loading then returns an empty list', () => {
    const result = loadMessages()

    expect(result).toEqual([])
  })

  it('given saved messages when loading them again then returns the same list', () => {
    const messages: HelpChatMessage[] = [message(), message({ id: 'id-2', role: 'assistant', text: 'buna' })]

    saveMessages(messages)

    expect(loadMessages()).toEqual(messages)
  })

  it('given more than thirty messages when saving then keeps only the last thirty', () => {
    const many: HelpChatMessage[] = Array.from({ length: 35 }, (_, i) => message({ id: `id-${i}`, text: `t-${i}` }))

    saveMessages(many)

    const loaded = loadMessages()
    expect(loaded).toHaveLength(30)
    expect(loaded.map((m) => m.id)).toContain('id-5')
    expect(loaded.map((m) => m.id)).toContain('id-34')
    expect(loaded.map((m) => m.id)).not.toContain('id-4')
  })

  it('given invalid JSON in storage when loading then returns an empty list', () => {
    localStorage.setItem(KEY, 'not-json')

    expect(loadMessages()).toEqual([])
  })

  it('given a non-array JSON value in storage when loading then returns an empty list', () => {
    localStorage.setItem(KEY, '{"not":"array"}')

    expect(loadMessages()).toEqual([])
  })

  it('given an array with invalid entries when loading then drops those entries', () => {
    const validMessage = message()
    localStorage.setItem(
      KEY,
      JSON.stringify([validMessage, null, { id: 123, role: 'user', text: 'bad id' }, { id: 'x', role: 'other', text: 'bad role' }, { id: 'y', role: 'user' }]),
    )

    expect(loadMessages()).toEqual([validMessage])
  })

  it('given saved messages when clearing then the next load is empty', () => {
    saveMessages([message()])

    clearMessages()

    expect(loadMessages()).toEqual([])
  })

  it('given a storage that throws on getItem when loading then returns an empty list', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('denied')
    })

    expect(loadMessages()).toEqual([])
  })

  it('given a storage that throws on setItem when saving then does not throw', () => {
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('quota')
    })

    expect(() => saveMessages([message()])).not.toThrow()
  })

  it('given a storage that throws on removeItem when clearing then does not throw', () => {
    vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(() => {
      throw new Error('denied')
    })

    expect(() => clearMessages()).not.toThrow()
  })
})
