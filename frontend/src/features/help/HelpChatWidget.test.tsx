import { screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api, ApiError } from '../../api/client'
import { answer } from '../../test/apiClient'
import { renderPage, t } from '../../test/render'
import { HelpChatWidget } from './HelpChatWidget'
import type { HelpAskResponse, HelpChatMessage, HelpListing } from './types'

vi.mock('../../api/client', () => import('../../test/apiClient'))

const PHOTOS_EMPTY = { items: [], count: 0 }

const LISTING: HelpListing = {
  id: '11111111-1111-1111-1111-111111111111',
  title: 'iPhone 13 Pro',
  category: 'Electronics',
  condition: 'Good',
  price: 2000,
}

function openWidget() {
  return renderPage(<HelpChatWidget />, { route: '/' })
}

async function openPanel() {
  const result = openWidget()
  await result.user.click(screen.getByRole('button', { name: t('help.openBubble') }))
  return result
}

describe('HelpChatWidget', () => {
  beforeEach(() => {
    localStorage.clear()
    answer('get', { [`/listings/${LISTING.id}/photos`]: PHOTOS_EMPTY })
  })

  it('given the bubble is closed when the page opens then the panel is hidden', () => {
    openWidget()

    expect(screen.queryByText(t('help.welcome'))).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: t('help.openBubble') })).toBeVisible()
  })

  it('given the user clicks the bubble when the panel opens then it shows the welcome text', async () => {
    const { user } = openWidget()

    await user.click(screen.getByRole('button', { name: t('help.openBubble') }))

    expect(screen.getByText(t('help.welcome'))).toBeVisible()
    expect(screen.getByText(t('help.exampleBrowse'))).toBeVisible()
  })

  it('given the panel is open when the user clicks close then the panel goes away', async () => {
    const { user } = await openPanel()

    await user.click(screen.getByRole('button', { name: t('help.close') }))

    expect(screen.queryByText(t('help.welcome'))).not.toBeInTheDocument()
  })

  it('given a message when the user submits then shows the assistant reply', async () => {
    const response: HelpAskResponse = { text: 'Salut! Cum te ajut?', listings: [] }
    answer('post', { '/help/ask': response })
    const { user } = await openPanel()

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'Salut')
    await user.click(screen.getByRole('button', { name: t('help.send') }))

    expect(await screen.findByText('Salut! Cum te ajut?')).toBeVisible()
    expect(screen.getByText('Salut')).toBeVisible()
    expect(api.post).toHaveBeenCalledWith('/help/ask', { message: 'Salut', history: [], lang: 'ro' }, { signal: undefined })
  })

  it('given the assistant returns listings when the user asks then renders a card linking to the listing', async () => {
    const response: HelpAskResponse = { text: 'Am găsit:', listings: [LISTING] }
    answer('post', { '/help/ask': response })
    const { user } = await openPanel()

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'iPhone?')
    await user.click(screen.getByRole('button', { name: t('help.send') }))

    expect(await screen.findByRole('link', { name: new RegExp(LISTING.title) })).toHaveAttribute('href', `/listings/${LISTING.id}`)
  })

  it('given Enter without Shift when typing then submits the message', async () => {
    answer('post', { '/help/ask': { text: 'ok', listings: [] } satisfies HelpAskResponse })
    const { user } = await openPanel()

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'ping{Enter}')

    expect(await screen.findByText('ok')).toBeVisible()
  })

  it('given Shift+Enter when typing then does not submit the message', async () => {
    const { user } = await openPanel()

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'line1{Shift>}{Enter}{/Shift}line2')

    expect(screen.queryByText('line1')).not.toBeInTheDocument()
    expect(api.post).not.toHaveBeenCalled()
  })

  it('given an empty draft when sending then does not call the API', async () => {
    const { user } = await openPanel()

    await user.click(screen.getByRole('button', { name: t('help.send') }))

    expect(api.post).not.toHaveBeenCalled()
  })

  it('given a 429 response when sending then shows the rate-limited message', async () => {
    answer('post', { '/help/ask': new ApiError(429, 'Request.TooManyRequests', 'too many') })
    const { user } = await openPanel()

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'x')
    await user.click(screen.getByRole('button', { name: t('help.send') }))

    expect(await screen.findByRole('alert')).toHaveTextContent(t('help.rateLimited'))
  })

  it('given a 503 response when sending then shows the unavailable message', async () => {
    answer('post', { '/help/ask': new ApiError(503, 'Help.AgentUnavailable', 'down') })
    const { user } = await openPanel()

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'x')
    await user.click(screen.getByRole('button', { name: t('help.send') }))

    expect(await screen.findByRole('alert')).toHaveTextContent(t('help.unavailable'))
  })

  it('given another error response when sending then shows the generic error message', async () => {
    answer('post', { '/help/ask': new ApiError(500, 'Server.Error', 'boom') })
    const { user } = await openPanel()

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'x')
    await user.click(screen.getByRole('button', { name: t('help.send') }))

    expect(await screen.findByRole('alert')).toHaveTextContent(t('help.error'))
  })

  it('given a non-ApiError thrown by the API when sending then shows the generic error message', async () => {
    answer('post', { '/help/ask': new Error('boom') })
    const { user } = await openPanel()

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'x')
    await user.click(screen.getByRole('button', { name: t('help.send') }))

    expect(await screen.findByRole('alert')).toHaveTextContent(t('help.error'))
  })

  it('given one exchange when the user clicks clear then the messages are gone', async () => {
    answer('post', { '/help/ask': { text: 'raspuns', listings: [] } satisfies HelpAskResponse })
    const { user } = await openPanel()
    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'intrebare')
    await user.click(screen.getByRole('button', { name: t('help.send') }))
    await screen.findByText('raspuns')

    await user.click(screen.getByRole('button', { name: t('help.clear') }))

    await waitFor(() => {
      expect(screen.queryByText('raspuns')).not.toBeInTheDocument()
    })
    expect(screen.getByText(t('help.welcome'))).toBeVisible()
  })

  it('given saved messages in localStorage when the panel opens then renders them', async () => {
    const stored: HelpChatMessage[] = [
      { id: '1', role: 'user', text: 'intrebare veche' },
      { id: '2', role: 'assistant', text: 'raspuns vechi' },
    ]
    localStorage.setItem('campusmarket-help-chat-v1', JSON.stringify(stored))

    await openPanel()

    expect(screen.getByText('intrebare veche')).toBeVisible()
    expect(screen.getByText('raspuns vechi')).toBeVisible()
  })

  it('given two messages in history when the user asks a third time then sends the history to the API', async () => {
    const first: HelpAskResponse = { text: 'A1', listings: [] }
    const second: HelpAskResponse = { text: 'A2', listings: [] }
    answer('post', { '/help/ask': first })
    const { user } = await openPanel()

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'Q1')
    await user.click(screen.getByRole('button', { name: t('help.send') }))
    await screen.findByText('A1')

    answer('post', { '/help/ask': second })
    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'Q2')
    await user.click(screen.getByRole('button', { name: t('help.send') }))

    expect(await screen.findByText('A2')).toBeVisible()
    expect(api.post).toHaveBeenLastCalledWith(
      '/help/ask',
      {
        message: 'Q2',
        history: [
          { role: 'User', text: 'Q1' },
          { role: 'Assistant', text: 'A1' },
        ],
        lang: 'ro',
      },
      { signal: undefined },
    )
  })

  it('given the English language when the user asks then forwards lang=en to the API', async () => {
    answer('post', { '/help/ask': { text: 'ok', listings: [] } satisfies HelpAskResponse })
    const { user } = renderPage(<HelpChatWidget />, { route: '/', language: 'en' })
    await user.click(screen.getByRole('button', { name: t('help.openBubble') }))

    await user.type(screen.getByPlaceholderText(t('help.inputPlaceholder')), 'hi')
    await user.click(screen.getByRole('button', { name: t('help.send') }))

    expect(await screen.findByText('ok')).toBeVisible()
    expect(api.post).toHaveBeenCalledWith('/help/ask', { message: 'hi', history: [], lang: 'en' }, { signal: undefined })
  })
})
