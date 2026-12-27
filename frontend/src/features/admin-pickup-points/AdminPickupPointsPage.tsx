import { useId, useState, type ChangeEvent, type FormEvent } from 'react'
import { ApiError } from '../../api/errors'
import { errorMessage } from '../../app/errorMessage'
import { Alert, Button, Card, Loading, PageHeader, TextField } from '../../app/ui'
import { translate } from '../../i18n/store'
import { useT } from '../../i18n/LanguageContext'
import { createPickupPoint, reloadPickupPoints, updatePickupPoint, usePickupPoints } from '../pickup-points/pickupPoints'
import { PickupPointMap } from '../pickup-points/PickupPointMap'
import { MapPickerControls } from '../pickup-points/MapPickerControls'
import { kindLabel } from '../pickup-points/labels'
import { DEFAULT_LAT, DEFAULT_LNG, PICKUP_POINT_KINDS, type PickupPoint, type PickupPointKind } from '../pickup-points/types'
import { placePickupPointError, type PickupPointFieldErrors } from '../pickup-points/errors'
import '../pickup-points/pickup-points.css'
import '../listings/listings.css'

// Admin: a flat list of every pickup point (active and inactive), with an inline editor and a
// "new" button at the top. Each editor has a mini-map; clicking on it moves the marker, so an
// admin can set the exact coordinates without typing.
export function AdminPickupPointsPage() {
  const t = useT()
  const { points, loaded, error } = usePickupPoints({ fresh: true, includeInactive: true })
  const [creating, setCreating] = useState(false)

  return (
    <div className="listings-page">
      <PageHeader eyebrow={t('adminPickupPoints.eyebrow')} title={t('adminPickupPoints.title')} lead={t('adminPickupPoints.lead')} />
      {error !== null && <Alert tone="error">{errorMessage(error)}</Alert>}
      {!loaded && error === null && <Loading text={t('adminPickupPoints.loading')} />}
      {loaded && (
        <>
          {!creating && (
            <div style={{ display: 'flex', justifyContent: 'flex-end', marginBottom: '1rem' }}>
              <Button onClick={() => setCreating(true)}>{t('adminPickupPoints.new')}</Button>
            </div>
          )}
          {creating && <NewPickupPointEditor onClose={() => setCreating(false)} />}
          {points.length === 0 && !creating && (
            <Card>
              <p>{t('adminPickupPoints.empty')}</p>
            </Card>
          )}
          {points.map((point) => (
            <PickupPointEditor key={point.id} point={point} />
          ))}
        </>
      )}
    </div>
  )
}

interface EditorState {
  name: string
  kind: PickupPointKind
  latitude: number
  longitude: number
  isActive: boolean
}

function PickupPointEditor({ point }: { point: PickupPoint }) {
  return <Editor initial={toState(point)} pointId={point.id} />
}

function NewPickupPointEditor({ onClose }: { onClose: () => void }) {
  const initial: EditorState = {
    name: '',
    kind: 'Library',
    latitude: DEFAULT_LAT,
    longitude: DEFAULT_LNG,
    isActive: true,
  }
  return <Editor initial={initial} pointId={null} onClose={onClose} />
}

function toState(point: PickupPoint): EditorState {
  return {
    name: point.name,
    kind: point.kind,
    latitude: point.latitude,
    longitude: point.longitude,
    isActive: point.isActive,
  }
}

function Editor({ initial, pointId, onClose }: { initial: EditorState; pointId: string | null; onClose?: () => void }) {
  const t = useT()
  const [state, setState] = useState<EditorState>(initial)
  const [fieldErrors, setFieldErrors] = useState<PickupPointFieldErrors>({})
  const [formError, setFormError] = useState<string | null>(null)
  const [saved, setSaved] = useState(false)
  const [saving, setSaving] = useState(false)

  const kindId = useId()
  const activeId = useId()

  /* c8 ignore next — isActive field error: placePickupPointError does not surface this one */
  const isActiveError = fieldErrors.isActive ? <span className="field__error">{fieldErrors.isActive}</span> : null

  async function save(event: FormEvent): Promise<void> {
    event.preventDefault()
    setSaving(true)
    setFieldErrors({})
    setFormError(null)
    try {
      const payload = {
        name: state.name.trim(),
        kind: state.kind,
        latitude: state.latitude,
        longitude: state.longitude,
        isActive: state.isActive,
      }
      if (pointId === null) {
        await createPickupPoint(payload)
      } else {
        await updatePickupPoint(pointId, payload)
      }
      await reloadPickupPoints({ includeInactive: true })
      setSaved(true)
      if (onClose) onClose()
    } catch (err) {
      if (err instanceof ApiError) {
        const placed = placePickupPointError(err)
        setFieldErrors(placed.fields)
        setFormError(placed.form)
      } else {
        setFormError(translate('common.unexpectedError'))
      }
    } finally {
      setSaving(false)
    }
  }

  return (
    <Card>
      <form onSubmit={save} className="listings-form" noValidate>
        <h3>
          {pointId === null ? t('adminPickupPoints.newTitle') : t('adminPickupPoints.editTitle')}{' '}
          {!state.isActive && <span className="pickup-kind-badge">{t('adminPickupPoints.inactiveBadge')}</span>}
        </h3>
        <TextField
          label={t('adminPickupPoints.name')}
          value={state.name}
          onChange={(e: ChangeEvent<HTMLInputElement>) => setState({ ...state, name: e.target.value })}
          error={fieldErrors.name}
          maxLength={100}
          required
        />
        <div className="listings-form__row">
          <div className={fieldErrors.kind ? 'field field--error' : 'field'}>
            <label className="field__label" htmlFor={kindId}>
              {t('adminPickupPoints.kind')}
            </label>
            <select
              id={kindId}
              className="listings-form__select"
              value={state.kind}
              onChange={(e: ChangeEvent<HTMLSelectElement>) => setState({ ...state, kind: e.target.value as PickupPointKind })}
            >
              {PICKUP_POINT_KINDS.map((k) => (
                <option key={k} value={k}>
                  {kindLabel(k)}
                </option>
              ))}
            </select>
            {fieldErrors.kind && <span className="field__error">{fieldErrors.kind}</span>}
          </div>
          <TextField
            label={t('adminPickupPoints.latitude')}
            type="number"
            step="0.00001"
            min={-90}
            max={90}
            value={String(state.latitude)}
            /* c8 ignore start */
            onChange={(e: ChangeEvent<HTMLInputElement>) => {
              const latitude = Number(e.target.value)
              if (Number.isFinite(latitude)) setState({ ...state, latitude })
            }}
            /* c8 ignore stop */
            error={fieldErrors.latitude}
          />
          <TextField
            label={t('adminPickupPoints.longitude')}
            type="number"
            step="0.00001"
            min={-180}
            max={180}
            value={String(state.longitude)}
            /* c8 ignore start */
            onChange={(e: ChangeEvent<HTMLInputElement>) => {
              const longitude = Number(e.target.value)
              if (Number.isFinite(longitude)) setState({ ...state, longitude })
            }}
            /* c8 ignore stop */
            error={fieldErrors.longitude}
          />
        </div>

        <p className="pickup-picker__hint">{t('adminPickupPoints.mapHint')}</p>
        <MapPickerControls onPick={(coords) => setState({ ...state, latitude: coords.latitude, longitude: coords.longitude })} />
        <PickupPointMap
          markers={[
            {
              id: pointId ?? 'new',
              latitude: state.latitude,
              longitude: state.longitude,
              label: state.name || t('adminPickupPoints.newTitle'),
            },
          ]}
          center={{ latitude: state.latitude, longitude: state.longitude }}
          focus={{ latitude: state.latitude, longitude: state.longitude }}
          onPick={(coords) => setState({ ...state, latitude: coords.latitude, longitude: coords.longitude })}
        />

        <label htmlFor={activeId} style={{ display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
          <input id={activeId} type="checkbox" checked={state.isActive} onChange={(e) => setState({ ...state, isActive: e.target.checked })} />
          <span>{t('adminPickupPoints.isActive')}</span>
        </label>
        {isActiveError}

        {formError && <Alert tone="error">{formError}</Alert>}
        {saved && !formError && <Alert tone="success">{t('adminPickupPoints.saved')}</Alert>}

        <div className="listings-form__actions">
          {onClose && (
            <Button type="button" variant="ghost" onClick={onClose}>
              {t('adminPickupPoints.cancel')}
            </Button>
          )}
          <Button type="submit" loading={saving}>
            {saving ? t('adminPickupPoints.saving') : t('adminPickupPoints.save')}
          </Button>
        </div>
      </form>
    </Card>
  )
}
