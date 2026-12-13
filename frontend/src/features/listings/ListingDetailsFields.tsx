import { useId, type ChangeEvent, type ReactNode } from 'react'
import { TextField } from '../../app/ui'
import type { FieldErrors } from './errors'
import { useT } from '../../i18n/LanguageContext'

interface Props {
  title: string
  onTitleChange: (value: string) => void
  description: string
  onDescriptionChange: (value: string) => void
  fieldErrors: FieldErrors
}

export function ListingDetailsFields({ title, onTitleChange, description, onDescriptionChange, fieldErrors }: Props): ReactNode {
  const t = useT()
  const descriptionId = useId()
  const descriptionError = fieldErrors.description
  return (
    <>
      <TextField
        label={t('listingForm.title')}
        value={title}
        onChange={(e: ChangeEvent<HTMLInputElement>) => onTitleChange(e.target.value)}
        error={fieldErrors.title}
        maxLength={100}
        required
        autoFocus
      />

      <div className={descriptionError ? 'field field--error' : 'field'}>
        <label className="field__label" htmlFor={descriptionId}>
          {t('listingForm.description')}
        </label>
        <textarea
          id={descriptionId}
          className="listings-form__textarea"
          value={description}
          onChange={(e: ChangeEvent<HTMLTextAreaElement>) => onDescriptionChange(e.target.value)}
          maxLength={1000}
          aria-invalid={descriptionError ? true : undefined}
          aria-describedby={descriptionError ? `${descriptionId}-error` : undefined}
        />
        {descriptionError ? (
          <span id={`${descriptionId}-error`} className="field__error">
            {descriptionError}
          </span>
        ) : (
          <span className="field__hint">{t('listingForm.descriptionHint')}</span>
        )}
      </div>
    </>
  )
}
