import { useId } from 'react'
import { useT } from '../../i18n/LanguageContext'
import type { PickupLocationMode } from './usePickupLocation'

interface Props {
  mode: PickupLocationMode
  onChange: (next: PickupLocationMode) => void
}

// The three-way radio group for the handoff-location chooser: no location, an admin-managed
// pickup point, or a free-form address.
export function PickupLocationModeToggle({ mode, onChange }: Props) {
  const t = useT()
  const groupId = useId()

  return (
    <fieldset className="custom-pickup-toggle" role="radiogroup">
      <legend className="field__label">{t('pickupPoints.pickerLabel')}</legend>
      <label className="custom-pickup-toggle__option" htmlFor={`${groupId}-none`}>
        <input
          id={`${groupId}-none`}
          type="radio"
          name={groupId}
          checked={mode === 'none'}
          onChange={() => onChange('none')}
        />
        <span>{t('customPickup.toggleNone')}</span>
      </label>
      <label className="custom-pickup-toggle__option" htmlFor={`${groupId}-official`}>
        <input
          id={`${groupId}-official`}
          type="radio"
          name={groupId}
          checked={mode === 'official'}
          onChange={() => onChange('official')}
        />
        <span>{t('customPickup.toggleOfficial')}</span>
      </label>
      <label className="custom-pickup-toggle__option" htmlFor={`${groupId}-custom`}>
        <input
          id={`${groupId}-custom`}
          type="radio"
          name={groupId}
          checked={mode === 'custom'}
          onChange={() => onChange('custom')}
        />
        <span>{t('customPickup.toggleCustom')}</span>
      </label>
    </fieldset>
  )
}
