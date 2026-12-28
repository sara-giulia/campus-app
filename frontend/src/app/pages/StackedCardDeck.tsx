import { useCallback, useEffect, useRef, useState, type CSSProperties, type PointerEvent as ReactPointerEvent } from 'react'
import { useT } from '../../i18n/LanguageContext'
import type { TKey } from '../../i18n/ro'
import { categoryIllustration } from '../../shared/illustrations'

export interface StackedCardDeckTile {
  label: TKey
  category: string
  tone: string
}

export const AUTO_ROTATE_MS = 3000
export const SWIPE_THRESHOLD = 80

export function StackedCardDeck({ tiles }: { tiles: readonly StackedCardDeckTile[] }) {
  const t = useT()
  const [order, setOrder] = useState<readonly StackedCardDeckTile[]>(tiles)
  const [dragX, setDragX] = useState(0)
  const [dragging, setDragging] = useState(false)
  const pointer = useRef<{ id: number; startX: number } | null>(null)

  const rotate = useCallback(() => {
    setOrder((prev) => [...prev.slice(1), prev[0]!])
  }, [])

  useEffect(() => {
    if (dragging) return
    const id = window.setInterval(rotate, AUTO_ROTATE_MS)
    return () => window.clearInterval(id)
  }, [dragging, rotate])

  function onPointerDown(e: ReactPointerEvent<HTMLDivElement>) {
    pointer.current = { id: e.pointerId, startX: e.clientX }
    setDragging(true)
  }
  function onPointerMove(e: ReactPointerEvent<HTMLDivElement>) {
    const p = pointer.current
    if (!p || p.id !== e.pointerId) return
    setDragX(e.clientX - p.startX)
  }
  function onPointerEnd(e: ReactPointerEvent<HTMLDivElement>) {
    const p = pointer.current
    if (!p || p.id !== e.pointerId) return
    const passed = Math.abs(dragX) >= SWIPE_THRESHOLD
    pointer.current = null
    setDragging(false)
    setDragX(0)
    if (passed) rotate()
  }

  return (
    <div className="home__deck" aria-hidden="true" data-testid="home-deck">
      {order.map((tile, i) => {
        const front = i === 0
        const transform = front
          ? `translate(${dragX}px, 0) rotate(${dragX * 0.05}deg)`
          : `translate(${i * 10}px, ${i * 14}px) rotate(${i * 2.5}deg) scale(${1 - i * 0.04})`
        const style: CSSProperties = {
          transform,
          zIndex: order.length - i,
          transition: dragging && front ? 'none' : undefined,
        }
        return (
          <div
            key={tile.label}
            data-testid={`deck-card-${tile.label}`}
            data-position={i}
            className={`home__card home__card--${tile.tone}${front ? ' home__card--front' : ''}`}
            style={style}
            onPointerDown={front ? onPointerDown : undefined}
            onPointerMove={front ? onPointerMove : undefined}
            onPointerUp={front ? onPointerEnd : undefined}
            onPointerCancel={front ? onPointerEnd : undefined}
          >
            <img src={categoryIllustration(tile.category)} alt="" />
            <span>{t(tile.label)}</span>
          </div>
        )
      })}
    </div>
  )
}
