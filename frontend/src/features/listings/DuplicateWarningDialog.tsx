import { useEffect, useRef, useState } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { Alert, Badge, Button } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { placeListingError } from './errors'
import { formatDate, formatPrice } from './publicTypes'
import { LISTING_STATUS_LABELS, type DuplicateListingItem, type ListingStatus } from './types'

// What the seller chose: publish the draft anyway, keep it as a draft, or renew the old expired
// listing instead (the draft then stays a draft).
export type PublishDecision = 'publish' | 'cancel' | 'renewed'

function statusTone(status: ListingStatus): 'success' | 'warning' | 'danger' | 'neutral' {
  if (status === 'Active') return 'success'
  if (status === 'Reserved') return 'warning'
  if (status === 'Expired') return 'danger'
  return 'neutral'
}

// The warning shown before publishing when the seller already has almost identical listings.
// A modal <dialog>: Esc counts as "Renunță". The links open in a new tab, so the draft stays here.
export function DuplicateWarningDialog({
  items,
  onDecide,
}: {
  items: DuplicateListingItem[]
  onDecide: (decision: PublishDecision) => void
}) {
  const t = useT()
  const dialogRef = useRef<HTMLDialogElement>(null)
  const [renewingId, setRenewingId] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const dialog = dialogRef.current
    if (dialog && !dialog.open) dialog.showModal()
    return () => dialog?.close()
  }, [])

  function renew(item: DuplicateListingItem) {
    setRenewingId(item.id)
    setError(null)
    api.post<void>(`/listings/${item.id}/renew`).then(
      () => onDecide('renewed'),
      (err: unknown) => {
        setError(err instanceof ApiError ? (placeListingError(err).form ?? err.message) : t('common.unexpectedError'))
        setRenewingId(null)
      },
    )
  }

  return (
    <dialog
      ref={dialogRef}
      className="duplicate-dialog"
      aria-labelledby="duplicate-dialog-title"
      onCancel={(e) => {
        e.preventDefault()
        if (renewingId === null) onDecide('cancel')
      }}
    >
      <h2 id="duplicate-dialog-title" className="duplicate-dialog__title">
        {t('listings.duplicate.title')}
      </h2>
      <p className="duplicate-dialog__lead">
        {items.length === 1 ? t('listings.duplicate.leadOne') : t('listings.duplicate.leadMany', { count: items.length })}
      </p>

      <ul className="duplicate-dialog__list">
        {items.map((item) => (
          <li key={item.id} className="duplicate-dialog__item">
            <div className="duplicate-dialog__info">
              <Link to={`/listings/${item.id}`} target="_blank" rel="noreferrer" className="duplicate-dialog__link">
                {item.title}
              </Link>
              <div className="duplicate-dialog__meta">
                <Badge tone={statusTone(item.status)}>{LISTING_STATUS_LABELS[item.status]}</Badge>
                <span>{formatPrice(item.price)}</span>
                <span>·</span>
                <span>{t('listings.duplicate.postedOn', { date: formatDate(item.createdAt) })}</span>
                <span>·</span>
                <span>{t('listings.duplicate.similarity', { percent: Math.round(item.similarity * 100) })}</span>
              </div>
              {item.status === 'Expired' && <p className="duplicate-dialog__hint">{t('listings.duplicate.expiredHint')}</p>}
            </div>
            {item.status === 'Expired' && (
              <Button
                size="sm"
                variant="secondary"
                loading={renewingId === item.id}
                disabled={renewingId !== null}
                onClick={() => renew(item)}
              >
                {renewingId === item.id ? t('listings.duplicate.renewing') : t('listings.duplicate.renew')}
              </Button>
            )}
          </li>
        ))}
      </ul>

      {error && <Alert tone="error">{error}</Alert>}

      <div className="duplicate-dialog__actions">
        <Button variant="secondary" disabled={renewingId !== null} onClick={() => onDecide('cancel')}>
          {t('listings.duplicate.cancel')}
        </Button>
        <Button disabled={renewingId !== null} onClick={() => onDecide('publish')}>
          {t('listings.duplicate.publishAnyway')}
        </Button>
      </div>
    </dialog>
  )
}
