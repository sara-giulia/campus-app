import { useEffect, useRef, useState, type ChangeEvent } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { errorMessage } from '../../app/errorMessage'
import { Alert, Avatar, Button, Card } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import type { TKey } from '../../i18n/ro'
import { setMyAvatar } from './myAvatar'

const TYPES = ['image/jpeg', 'image/png', 'image/webp']
const MAX_BYTES = 10 * 1024 * 1024
// The crop window on screen and the side of the square that is uploaded, in pixels.
const VIEW = 240
const OUTPUT = 800

const ERROR_KEYS: Record<string, TKey> = {
  'Photo.InvalidFormat': 'profile.avatar.error.format',
  'Photo.TooLarge': 'profile.avatar.error.size',
  'Photo.TooManyPixels': 'profile.avatar.error.pixels',
}

interface CropSliderProps {
  readonly label: TKey
  readonly value: number
  readonly onChange: (value: number) => void
  readonly min: number
  readonly max: number
  readonly step: number
  readonly disabled?: boolean
}

// One range input of the crop controls; disabled (and dimmed) while it has nothing to move.
function CropSlider({ label, value, onChange, min, max, step, disabled = false }: CropSliderProps) {
  const t = useT()
  return (
    <label className={`avatar-crop__slider${disabled ? ' avatar-crop__slider--disabled' : ''}`}>
      <span>{t(label)}</span>
      <input type="range" min={min} max={max} step={step} value={value} disabled={disabled} onChange={(e) => onChange(Number(e.target.value))} />
    </label>
  )
}

interface Picked {
  src: string
  image: HTMLImageElement
}

// Upload, replace or remove the profile picture. The chosen file is cropped to a square in the browser:
// zoom, then move it left/right and up/down.
export function AvatarCard({
  userId,
  name,
  avatarUrl,
  onChange,
}: {
  userId: string
  name: string
  avatarUrl: string | null
  onChange: (url: string | null) => void
}) {
  const t = useT()
  const input = useRef<HTMLInputElement>(null)
  const [picked, setPicked] = useState<Picked | null>(null)
  const [zoom, setZoom] = useState(1)
  // 0 = left/top edge, 100 = right/bottom edge.
  const [focusX, setFocusX] = useState(50)
  const [focusY, setFocusY] = useState(50)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    if (!picked) return
    return () => URL.revokeObjectURL(picked.src)
  }, [picked])

  // The square of the original picture that is kept.
  const side = picked ? Math.min(picked.image.naturalWidth, picked.image.naturalHeight) / zoom : 0
  const left = picked ? (picked.image.naturalWidth - side) * (focusX / 100) : 0
  const top = picked ? (picked.image.naturalHeight - side) * (focusY / 100) : 0
  const scale = picked ? VIEW / side : 1

  function pick(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0]
    event.target.value = ''
    if (!file) return
    setError(null)
    if (!TYPES.includes(file.type)) return setError(t('profile.avatar.error.format'))
    if (file.size > MAX_BYTES) return setError(t('profile.avatar.error.size'))

    const src = URL.createObjectURL(file)
    const image = new Image()
    image.onload = () => {
      setZoom(1)
      setFocusX(50)
      setFocusY(50)
      setPicked({ src, image })
    }
    image.onerror = () => {
      URL.revokeObjectURL(src)
      setError(t('profile.avatar.error.format'))
    }
    image.src = src
  }

  // At 1x the position sliders are off, so going back to 1x also centres the picture again.
  function changeZoom(value: number) {
    setZoom(value)
    if (value === 1) {
      setFocusX(50)
      setFocusY(50)
    }
  }

  function failure(err: unknown) {
    const key = err instanceof ApiError ? ERROR_KEYS[err.code] : undefined
    setError(key ? t(key) : errorMessage(err))
  }

  async function save() {
    /* c8 ignore next */
    if (!picked) return
    setSaving(true)
    setError(null)
    try {
      const canvas = document.createElement('canvas')
      const output = Math.max(1, Math.round(Math.min(OUTPUT, side)))
      canvas.width = output
      canvas.height = output
      const ctx = canvas.getContext('2d')
      if (!ctx) return setError(t('common.unexpectedError'))
      ctx.drawImage(picked.image, left, top, side, side, 0, 0, output, output)
      // A browser that cannot write WebP gives a PNG, which the API accepts too.
      const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/webp', 0.9))
      if (!blob) return setError(t('common.unexpectedError'))

      const form = new FormData()
      form.append('file', blob, 'avatar')
      const result = await api.put<{ avatarUrl: string }>('/members/me/avatar', form)
      setPicked(null)
      setMyAvatar(userId, result.avatarUrl)
      onChange(result.avatarUrl)
    } catch (err) {
      failure(err)
    } finally {
      setSaving(false)
    }
  }

  async function remove() {
    setSaving(true)
    setError(null)
    try {
      await api.delete<void>('/members/me/avatar')
      setMyAvatar(userId, null)
      onChange(null)
    } catch (err) {
      failure(err)
    } finally {
      setSaving(false)
    }
  }

  return (
    <Card className="profile__card">
      <h2 className="profile__card-title">{t('profile.avatar.title')}</h2>
      <div className="profile__form">
        {picked ? (
          <div className="avatar-crop">
            <div className="avatar-crop__view" style={{ width: VIEW, height: VIEW }}>
              <img
                src={picked.src}
                alt={t('profile.avatar.preview')}
                style={{
                  width: picked.image.naturalWidth * scale,
                  height: picked.image.naturalHeight * scale,
                  transform: `translate(${-left * scale}px, ${-top * scale}px)`,
                }}
              />
            </div>
            <CropSlider label="profile.avatar.zoom" value={zoom} onChange={changeZoom} min={1} max={3} step={0.05} />
            <CropSlider label="profile.avatar.horizontal" value={focusX} onChange={setFocusX} min={0} max={100} step={1} disabled={zoom === 1} />
            <CropSlider label="profile.avatar.vertical" value={focusY} onChange={setFocusY} min={0} max={100} step={1} disabled={zoom === 1} />
            {zoom === 1 && <p className="profile__two-factor-hint">{t('profile.avatar.zoomToMove')}</p>}
          </div>
        ) : (
          <Avatar url={avatarUrl} initials={name.slice(0, 1).toUpperCase()} className="profile__avatar" />
        )}
        <p className="profile__two-factor-hint">{t('profile.avatar.hint')}</p>
        {error && <Alert tone="error">{error}</Alert>}
        <input ref={input} type="file" accept={TYPES.join(',')} onChange={pick} hidden />
        <div className="profile__form-actions">
          {picked ? (
            <>
              <Button loading={saving} onClick={() => void save()}>
                {saving ? t('profile.saving') : t('profile.avatar.save')}
              </Button>
              <Button variant="secondary" disabled={saving} onClick={() => setPicked(null)}>
                {t('profile.avatar.cancel')}
              </Button>
            </>
          ) : (
            <>
              <Button onClick={() => input.current?.click()}>{avatarUrl ? t('profile.avatar.replace') : t('profile.avatar.upload')}</Button>
              {avatarUrl && (
                <Button variant="secondary" loading={saving} onClick={() => void remove()}>
                  {t('profile.avatar.remove')}
                </Button>
              )}
            </>
          )}
        </div>
      </div>
    </Card>
  )
}
