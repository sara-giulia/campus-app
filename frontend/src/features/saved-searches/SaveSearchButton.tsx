import { useState } from 'react'
import { Link } from 'react-router'
import { api } from '../../api/client'
import { useAuth } from '../../app/auth/AuthContext'
import { errorMessage } from '../../app/errorMessage'
import { Alert, Button } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { criteriaFromParams } from './types'
import './saved-searches.css'

// "Salvează căutarea" on /listings: saves the search in the address (the applied filters, not the ones
// still being edited in the form), so the member is told when a new listing matches it.
// Only for a logged-in member.
export function SaveSearchButton({ params }: { params: URLSearchParams }) {
  const t = useT()
  const { user } = useAuth()
  const [busy, setBusy] = useState(false)
  // The answer is kept with the search it belongs to, so it disappears when the filters change.
  const [result, setResult] = useState<{ key: string; ok: boolean; text: string } | null>(null)

  if (!user) return null

  const criteria = criteriaFromParams(params)
  const key = JSON.stringify(criteria)

  async function save() {
    /* c8 ignore next */
    if (!criteria) return
    setBusy(true)
    try {
      await api.post('/members/me/saved-searches', criteria)
      setResult({ key, ok: true, text: t('savedSearches.saved') })
    } catch (err) {
      setResult({ key, ok: false, text: errorMessage(err) })
    } finally {
      setBusy(false)
    }
  }

  const shown = result?.key === key ? result : null

  return (
    <div className="saved-search-save">
      <div className="saved-search-save__row">
        <Button variant="secondary" size="sm" loading={busy} disabled={!criteria || shown?.ok === true} onClick={() => void save()}>
          {t('savedSearches.save')}
        </Button>
        {!criteria && <span className="saved-search-save__hint">{t('savedSearches.saveHint')}</span>}
      </div>
      {shown && (
        <Alert tone={shown.ok ? 'success' : 'error'}>
          {shown.text}
          {shown.ok && (
            <>
              {' '}
              <Link to="/profile">{t('savedSearches.manage')}</Link>
            </>
          )}
        </Alert>
      )}
    </div>
  )
}
