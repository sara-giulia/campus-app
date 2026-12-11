import { useSearchParams } from 'react-router'
import { Alert, Button } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'

// Stripe Checkout redirects back to /my/listings?promoted=1 (success) or ?promoted=0 (cancel);
// the paid promotion is actually applied by the Stripe webhook a few seconds later, so the success
// text says "pending" rather than "done".
export function PromotedBanner() {
  const t = useT()
  const [searchParams, setSearchParams] = useSearchParams()
  const promoted = searchParams.get('promoted')
  if (promoted !== '1' && promoted !== '0') return null

  function dismiss() {
    const next = new URLSearchParams(searchParams)
    next.delete('promoted')
    setSearchParams(next, { replace: true })
  }

  return (
    <div className="listing-row__banner">
      {promoted === '1' ? (
        <Alert tone="success">{t('myListings.promoteSuccess')}</Alert>
      ) : (
        <Alert tone="info">{t('myListings.promoteCancelled')}</Alert>
      )}
      <Button variant="secondary" size="sm" onClick={dismiss}>
        {t('myListings.dismissBanner')}
      </Button>
    </div>
  )
}
