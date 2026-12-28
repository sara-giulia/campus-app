import { act, fireEvent, screen } from '@testing-library/react'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { AUTO_ROTATE_MS, SWIPE_THRESHOLD, StackedCardDeck, type StackedCardDeckTile } from './StackedCardDeck'

const TILES: readonly StackedCardDeckTile[] = [
  { label: 'home.tile.books', category: 'Textbook', tone: 'blue' },
  { label: 'home.tile.electronics', category: 'Electronics', tone: 'yellow' },
  { label: 'home.tile.notes', category: 'Notes', tone: 'green' },
  { label: 'home.tile.lab', category: 'LabEquipment', tone: 'peach' },
]

function frontLabel(): string {
  const card = screen.getByTestId('home-deck').querySelector('[data-position="0"]')
  return card?.textContent ?? ''
}

function allLabels(): string[] {
  return [...screen.getByTestId('home-deck').children].map((card) => card.textContent ?? '')
}

describe('StackedCardDeck', () => {
  afterEach(() => {
    vi.useRealTimers()
  })

  it('renders every tile label and keeps them visible as a stack', () => {
    renderPage(<StackedCardDeck tiles={TILES} />)

    expect(screen.getByText(t('home.tile.books'))).toBeVisible()
    expect(screen.getByText(t('home.tile.electronics'))).toBeVisible()
    expect(screen.getByText(t('home.tile.notes'))).toBeVisible()
    expect(screen.getByText(t('home.tile.lab'))).toBeVisible()
    expect(allLabels()).toHaveLength(TILES.length)
  })

  it('shows the first tile at the front and places the rest behind with stacked transforms', () => {
    renderPage(<StackedCardDeck tiles={TILES} />)

    expect(frontLabel()).toContain(t('home.tile.books'))
    const second = screen.getByTestId('home-deck').querySelector('[data-position="1"]') as HTMLElement
    expect(second.style.transform).toMatch(/translate\(10px, 14px\)/)
    expect(second.style.transform).toMatch(/rotate\(2\.5deg\)/)
    expect(second.style.transform).toMatch(/scale\(0\.96\)/)
  })

  it('rotates the front card to the back every 3 seconds', () => {
    renderPage(<StackedCardDeck tiles={TILES} />, { fakeTimers: true })

    expect(frontLabel()).toContain(t('home.tile.books'))

    act(() => {
      vi.advanceTimersByTime(AUTO_ROTATE_MS)
    })
    expect(frontLabel()).toContain(t('home.tile.electronics'))

    act(() => {
      vi.advanceTimersByTime(AUTO_ROTATE_MS)
    })
    expect(frontLabel()).toContain(t('home.tile.notes'))
  })

  it('swipes the front card away when the drag passes the threshold to the right', () => {
    renderPage(<StackedCardDeck tiles={TILES} />)

    const front = screen.getByTestId('deck-card-home.tile.books')
    fireEvent.pointerDown(front, { pointerId: 1, clientX: 0 })
    fireEvent.pointerMove(front, { pointerId: 1, clientX: SWIPE_THRESHOLD + 5 })
    fireEvent.pointerUp(front, { pointerId: 1, clientX: SWIPE_THRESHOLD + 5 })

    expect(frontLabel()).toContain(t('home.tile.electronics'))
  })

  it('swipes the front card away when the drag passes the threshold to the left', () => {
    renderPage(<StackedCardDeck tiles={TILES} />)

    const front = screen.getByTestId('deck-card-home.tile.books')
    fireEvent.pointerDown(front, { pointerId: 2, clientX: 100 })
    fireEvent.pointerMove(front, { pointerId: 2, clientX: 100 - SWIPE_THRESHOLD - 1 })
    fireEvent.pointerUp(front, { pointerId: 2, clientX: 100 - SWIPE_THRESHOLD - 1 })

    expect(frontLabel()).toContain(t('home.tile.electronics'))
  })

  it('does not rotate when the drag ends before the swipe threshold', () => {
    renderPage(<StackedCardDeck tiles={TILES} />)

    const front = screen.getByTestId('deck-card-home.tile.books')
    fireEvent.pointerDown(front, { pointerId: 3, clientX: 0 })
    fireEvent.pointerMove(front, { pointerId: 3, clientX: SWIPE_THRESHOLD - 1 })
    fireEvent.pointerUp(front, { pointerId: 3, clientX: SWIPE_THRESHOLD - 1 })

    expect(frontLabel()).toContain(t('home.tile.books'))
  })

  it('tracks drag movement on the front card and clears it on release', () => {
    renderPage(<StackedCardDeck tiles={TILES} />)

    const front = screen.getByTestId('deck-card-home.tile.books')
    fireEvent.pointerDown(front, { pointerId: 4, clientX: 0 })
    fireEvent.pointerMove(front, { pointerId: 4, clientX: 30 })
    expect(front.style.transform).toContain('translate(30px)')
    expect(front.style.transform).toContain('rotate(1.5deg)')

    fireEvent.pointerUp(front, { pointerId: 4, clientX: 30 })
    expect(front.style.transform).toContain('translate(0px)')
  })

  it('pauses the auto-rotation while a pointer is down and resumes after release', () => {
    renderPage(<StackedCardDeck tiles={TILES} />, { fakeTimers: true })

    const front = screen.getByTestId('deck-card-home.tile.books')
    fireEvent.pointerDown(front, { pointerId: 5, clientX: 0 })

    act(() => {
      vi.advanceTimersByTime(AUTO_ROTATE_MS * 2)
    })
    expect(frontLabel()).toContain(t('home.tile.books'))

    fireEvent.pointerUp(front, { pointerId: 5, clientX: 10 })
    act(() => {
      vi.advanceTimersByTime(AUTO_ROTATE_MS)
    })
    expect(frontLabel()).toContain(t('home.tile.electronics'))
  })

  it('ignores pointer move and up events that do not match the active pointer id', () => {
    renderPage(<StackedCardDeck tiles={TILES} />)

    const front = screen.getByTestId('deck-card-home.tile.books')
    fireEvent.pointerDown(front, { pointerId: 10, clientX: 0 })
    fireEvent.pointerMove(front, { pointerId: 99, clientX: 500 })
    expect(front.style.transform).toContain('translate(0px)')
    fireEvent.pointerUp(front, { pointerId: 99, clientX: 500 })
    expect(frontLabel()).toContain(t('home.tile.books'))

    fireEvent.pointerUp(front, { pointerId: 10, clientX: 10 })
  })

  it('ignores pointer move and up events when no pointer is down', () => {
    renderPage(<StackedCardDeck tiles={TILES} />)

    const front = screen.getByTestId('deck-card-home.tile.books')
    fireEvent.pointerMove(front, { pointerId: 20, clientX: 300 })
    expect(front.style.transform).toContain('translate(0px)')
    fireEvent.pointerUp(front, { pointerId: 20, clientX: 300 })
    expect(frontLabel()).toContain(t('home.tile.books'))
  })

  it('cancels the drag when the pointer is cancelled past the threshold', () => {
    renderPage(<StackedCardDeck tiles={TILES} />)

    const front = screen.getByTestId('deck-card-home.tile.books')
    fireEvent.pointerDown(front, { pointerId: 30, clientX: 0 })
    fireEvent.pointerMove(front, { pointerId: 30, clientX: SWIPE_THRESHOLD + 2 })
    fireEvent.pointerCancel(front, { pointerId: 30, clientX: SWIPE_THRESHOLD + 2 })

    expect(frontLabel()).toContain(t('home.tile.electronics'))
  })
})
