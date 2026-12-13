import { useRef, useState, type ChangeEvent, type DragEvent } from 'react'
import { Button } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import type { SearchByPhotoState } from './searchByPhotoTypes'

type Props = {
  state: SearchByPhotoState
  onUpload: (file: File) => void
  onReset: () => void
}

// The drop target: shows the picker + camera buttons when idle, or the preview thumbnail + a
// "change" button once a file was uploaded. Click, Enter or Space all open the file picker. A
// dynamic camera-capture input is created when the user wants to take a picture instead.
export function SearchByPhotoDropzone({ state, onUpload, onReset }: Props) {
  const t = useT()
  const inputRef = useRef<HTMLInputElement | null>(null)
  const [dragging, setDragging] = useState(false)

  function pick() {
    inputRef.current?.click()
  }

  function onFile(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0] ?? null
    if (file) onUpload(file)
    // Allow picking the same file twice in a row.
    event.target.value = ''
  }

  function onDrop(event: DragEvent<HTMLDivElement>) {
    event.preventDefault()
    setDragging(false)
    const file = event.dataTransfer.files?.[0] ?? null
    if (file) onUpload(file)
  }

  function onDragOver(event: DragEvent<HTMLDivElement>) {
    event.preventDefault()
    setDragging(true)
  }

  function openCamera() {
    const cameraInput = document.createElement('input')
    cameraInput.type = 'file'
    cameraInput.accept = 'image/*'
    cameraInput.setAttribute('capture', 'environment')
    cameraInput.onchange = () => {
      const file = cameraInput.files?.[0] ?? null
      if (file) onUpload(file)
    }
    cameraInput.click()
  }

  return (
    <div
      className={`search-photo__dropzone${dragging ? ' search-photo__dropzone--active' : ''}`}
      onDrop={onDrop}
      onDragOver={onDragOver}
      onDragLeave={() => setDragging(false)}
      role="button"
      tabIndex={0}
      onClick={pick}
      onKeyDown={(e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault()
          pick()
        }
      }}
      aria-label={t('searchByPhoto.pickLabel')}
    >
      {state.status === 'idle' ? (
        <div className="search-photo__dropzone-empty">
          <svg
            viewBox="0 0 24 24"
            width="48"
            height="48"
            fill="none"
            stroke="currentColor"
            strokeWidth="1.5"
            strokeLinecap="round"
            strokeLinejoin="round"
            aria-hidden="true"
          >
            <rect x="3" y="5" width="18" height="14" rx="2" />
            <circle cx="12" cy="12" r="3" />
            <path d="M3 8l3-3h3l2-2h4l2 2h3l3 3" />
          </svg>
          <p className="search-photo__dropzone-title">{t('searchByPhoto.dropTitle')}</p>
          <p className="search-photo__dropzone-hint">{t('searchByPhoto.dropHint')}</p>
          <div className="search-photo__dropzone-actions">
            <Button
              type="button"
              onClick={(e) => {
                e.stopPropagation()
                pick()
              }}
            >
              {t('searchByPhoto.pickButton')}
            </Button>
            <Button
              type="button"
              variant="ghost"
              onClick={(e) => {
                e.stopPropagation()
                openCamera()
              }}
            >
              {t('searchByPhoto.cameraButton')}
            </Button>
          </div>
        </div>
      ) : (
        <div className="search-photo__preview">
          {state.previewUrl ? <img src={state.previewUrl} alt={t('searchByPhoto.previewAlt')} className="search-photo__preview-img" /> : null}
          <div className="search-photo__preview-actions">
            <Button
              type="button"
              variant="ghost"
              onClick={(e) => {
                e.stopPropagation()
                onReset()
              }}
            >
              {t('searchByPhoto.changeButton')}
            </Button>
          </div>
        </div>
      )}

      <input
        ref={inputRef}
        type="file"
        accept="image/jpeg,image/png,image/webp"
        className="search-photo__file"
        onChange={onFile}
        aria-hidden="true"
        tabIndex={-1}
      />
    </div>
  )
}
