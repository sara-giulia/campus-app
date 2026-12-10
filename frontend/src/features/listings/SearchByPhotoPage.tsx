import { useRef, useState, type ChangeEvent, type DragEvent } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { Alert, Button, EmptyState, Loading } from '../../app/ui'
import { EMPTY_ILLUSTRATION } from '../../shared/illustrations'
import { useT, useLanguage } from '../../i18n/LanguageContext'
import { ListingGrid } from './ListingCard'
import type { Category, Condition } from './types'
import './browse.css'
import './searchByPhoto.css'

interface PhotoMatchItem {
  id: string
  title: string
  category: Category
  condition: Condition
  price: number
  similarity: number
  coverPhotoId: string | null
}

interface SearchByPhotoResponse {
  visualMatches: PhotoMatchItem[]
  titleMatches: PhotoMatchItem[]
}

type State =
  | { status: 'idle' }
  | { status: 'loading'; previewUrl: string }
  | { status: 'done'; previewUrl: string; visualMatches: PhotoMatchItem[]; titleMatches: PhotoMatchItem[] }
  | { status: 'error'; previewUrl: string | null; message: string; unavailable: boolean }

// Search by photo: upload any image and get the listings whose photos look most like it. The image is
// sent to POST /listings/search/photo (multipart, "file"), which runs CLIP on the server and ranks the
// stored photo vectors by cosine distance. No login needed; the file is only looked at, never saved.
export function SearchByPhotoPage() {
  const t = useT()
  const { language } = useLanguage()
  const [state, setState] = useState<State>({ status: 'idle' })
  const [dragging, setDragging] = useState(false)
  const inputRef = useRef<HTMLInputElement | null>(null)
  const controllerRef = useRef<AbortController | null>(null)

  function pick() {
    inputRef.current?.click()
  }

  function onFile(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0] ?? null
    if (file) upload(file)
    // Allow picking the same file twice in a row.
    event.target.value = ''
  }

  function onDrop(event: DragEvent<HTMLDivElement>) {
    event.preventDefault()
    setDragging(false)
    const file = event.dataTransfer.files?.[0] ?? null
    if (file) upload(file)
  }

  function onDragOver(event: DragEvent<HTMLDivElement>) {
    event.preventDefault()
    setDragging(true)
  }

  function onDragLeave() {
    setDragging(false)
  }

  function upload(file: File) {
    // Cancel an older upload so its answer does not land on top of the new one.
    controllerRef.current?.abort()
    const controller = new AbortController()
    controllerRef.current = controller

    const previewUrl = URL.createObjectURL(file)
    setState({ status: 'loading', previewUrl })

    const form = new FormData()
    form.append('file', file)
    const lang = language === 'en' ? '?lang=en' : ''
    api
      .post<SearchByPhotoResponse>(`/listings/search/photo${lang}`, form, { signal: controller.signal })
      .then((answer) => setState({
        status: 'done',
        previewUrl,
        visualMatches: answer.visualMatches,
        titleMatches: answer.titleMatches,
      }))
      .catch((err: unknown) => {
        if (isAbort(err)) return
        const unavailable = err instanceof ApiError && err.status === 503
        setState({ status: 'error', previewUrl, message: errorMessage(err), unavailable })
      })
  }

  function reset() {
    controllerRef.current?.abort()
    if (state.status !== 'idle' && state.previewUrl) URL.revokeObjectURL(state.previewUrl)
    setState({ status: 'idle' })
  }

  return (
    <div className="browse search-photo">
      <section className="browse__hero" aria-labelledby="search-photo-title">
        <div className="browse__hero-text">
          <p className="browse__hero-eyebrow">{t('searchByPhoto.eyebrow')}</p>
          <h1 id="search-photo-title" className="browse__hero-title">
            {t('searchByPhoto.title')}
          </h1>
          <p className="browse__hero-lead">{t('searchByPhoto.lead')}</p>
          <p className="browse__hero-lead search-photo__back">
            <Link to="/listings">{t('searchByPhoto.backToText')}</Link>
          </p>
        </div>
      </section>

      <div className="search-photo__layout">
        <div
          className={`search-photo__dropzone${dragging ? ' search-photo__dropzone--active' : ''}`}
          onDrop={onDrop}
          onDragOver={onDragOver}
          onDragLeave={onDragLeave}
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
              <svg viewBox="0 0 24 24" width="48" height="48" fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <rect x="3" y="5" width="18" height="14" rx="2" />
                <circle cx="12" cy="12" r="3" />
                <path d="M3 8l3-3h3l2-2h4l2 2h3l3 3" />
              </svg>
              <p className="search-photo__dropzone-title">{t('searchByPhoto.dropTitle')}</p>
              <p className="search-photo__dropzone-hint">{t('searchByPhoto.dropHint')}</p>
              <div className="search-photo__dropzone-actions">
                <Button type="button" onClick={(e) => { e.stopPropagation(); pick() }}>
                  {t('searchByPhoto.pickButton')}
                </Button>
                <Button
                  type="button"
                  variant="ghost"
                  onClick={(e) => {
                    e.stopPropagation()
                    const cameraInput = document.createElement('input')
                    cameraInput.type = 'file'
                    cameraInput.accept = 'image/*'
                    cameraInput.setAttribute('capture', 'environment')
                    cameraInput.onchange = () => {
                      const file = cameraInput.files?.[0] ?? null
                      if (file) upload(file)
                    }
                    cameraInput.click()
                  }}
                >
                  {t('searchByPhoto.cameraButton')}
                </Button>
              </div>
            </div>
          ) : (
            <div className="search-photo__preview">
              {state.previewUrl ? (
                <img src={state.previewUrl} alt={t('searchByPhoto.previewAlt')} className="search-photo__preview-img" />
              ) : null}
              <div className="search-photo__preview-actions">
                <Button type="button" variant="ghost" onClick={(e) => { e.stopPropagation(); reset() }}>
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

        <div className="search-photo__results">
          {state.status === 'loading' && <Loading text={t('searchByPhoto.loading')} />}
          {state.status === 'error' && (
            <Alert tone="error">
              {state.unavailable ? t('searchByPhoto.unavailable') : state.message}
            </Alert>
          )}
          {state.status === 'done' && state.visualMatches.length === 0 && state.titleMatches.length === 0 && (
            <EmptyState illustration={EMPTY_ILLUSTRATION} title={t('searchByPhoto.emptyTitle')}>
              {t('searchByPhoto.emptyText')}
            </EmptyState>
          )}
          {state.status === 'done' && state.visualMatches.length > 0 && (
            <section className="search-photo__section" aria-labelledby="search-photo-visual-heading">
              <h2 id="search-photo-visual-heading" className="search-photo__section-heading">
                {t('searchByPhoto.visualHeading')}
              </h2>
              <p className="search-photo__count">
                {t('searchByPhoto.visualCount', { count: state.visualMatches.length })}
              </p>
              <ListingGrid
                listings={state.visualMatches.map((item) => ({
                  id: item.id,
                  title: item.title,
                  category: item.category,
                  condition: item.condition,
                  price: item.price,
                }))}
              />
            </section>
          )}
          {state.status === 'done' && state.titleMatches.length > 0 && (
            <section className="search-photo__section" aria-labelledby="search-photo-title-heading">
              <h2 id="search-photo-title-heading" className="search-photo__section-heading">
                {t('searchByPhoto.titleHeading')}
              </h2>
              <p className="search-photo__count">
                {t('searchByPhoto.titleCount', { count: state.titleMatches.length })}
              </p>
              <ListingGrid
                listings={state.titleMatches.map((item) => ({
                  id: item.id,
                  title: item.title,
                  category: item.category,
                  condition: item.condition,
                  price: item.price,
                }))}
              />
            </section>
          )}
        </div>
      </div>
    </div>
  )
}
