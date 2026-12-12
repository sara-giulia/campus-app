import { CustomPickupEditor } from './CustomPickupEditor'
import { OfficialPickupPicker } from './OfficialPickupPicker'
import { PickupLocationModeToggle } from './PickupLocationModeToggle'
import { usePickupLocation } from './usePickupLocation'
import type { CustomPickup } from '../listings/types'

interface PickupLocationSectionProps {
  pickupPointId: string | null
  customPickup: CustomPickup | null
  onChange: (next: { pickupPointId: string | null; customPickup: CustomPickup | null }) => void
}

// The seller's handoff-location chooser: a radio group with three choices (no location, an
// admin-managed pickup point, or a free-form address) and the UI the chosen mode needs.
export function PickupLocationSection({ pickupPointId, customPickup, onChange }: PickupLocationSectionProps) {
  const { mode, labelDraft, latitude, longitude, focus, switchMode, pickOnMap, changeLabel } =
    usePickupLocation({ pickupPointId, customPickup, onChange })

  return (
    <div className="pickup-picker">
      <PickupLocationModeToggle mode={mode} onChange={switchMode} />

      {mode === 'official' && (
        <OfficialPickupPicker
          pickupPointId={pickupPointId}
          onPick={(id) => onChange({ pickupPointId: id, customPickup: null })}
        />
      )}

      {mode === 'custom' && (
        <CustomPickupEditor
          latitude={latitude}
          longitude={longitude}
          labelDraft={labelDraft}
          focus={focus}
          onPick={(coords, recenter) => void pickOnMap(coords, recenter)}
          onLabelChange={changeLabel}
        />
      )}
    </div>
  )
}
