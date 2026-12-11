import type { ReactNode } from 'react'
import { Alert, Button, ButtonLink } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import type { ListingFormAction, ListingFormIntent } from './ListingForm'

interface Props {
  actions: ListingFormAction[]
  submitting: ListingFormIntent | null
  onAction: (action: ListingFormAction) => void
  formError: string | null
  cancelTo?: string
  cancelLabel?: string
}

export function ListingFormActions({
  actions,
  submitting,
  onAction,
  formError,
  cancelTo,
  cancelLabel,
}: Props): ReactNode {
  const t = useT()
  return (
    <>
      {formError && <Alert tone="error">{formError}</Alert>}

      <div className="listings-form__actions">
        {cancelTo && (
          <ButtonLink to={cancelTo} variant="secondary">
            {cancelLabel ?? t('listingForm.cancel')}
          </ButtonLink>
        )}
        {actions.map((action, index) => (
          <Button
            key={action.intent}
            variant={index === actions.length - 1 ? 'primary' : 'secondary'}
            loading={submitting === action.intent}
            disabled={submitting !== null}
            onClick={() => onAction(action)}
          >
            {submitting === action.intent ? t(action.submittingLabel) : t(action.label)}
          </Button>
        ))}
      </div>
    </>
  )
}
