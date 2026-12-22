import { useEffect, useState } from 'react'
import { api } from '../../api/client'
import { useAuth } from '../../app/auth/AuthContext'
import { errorMessage, isAbort } from '../../app/errorMessage'
import { Alert, Button, ConfirmDialog } from '../../app/ui'
import type { GetMyBlockedResponse } from './types'
import { useT } from '../../i18n/LanguageContext'

// "Blochează" / "Deblochează" for another member, on their public profile and in a conversation with them.
// It asks the blocked list once to know the state, then POST / DELETE /members/{id}/block (both idempotent).
// Nothing is shown to a visitor who is not logged in, on the member's own page, or to an administrator
// (an administrator suspends accounts instead; the API also refuses to block an administrator: Block.Admin).
export function BlockButton({ memberId, name }: { memberId: string; name: string }) {
  const { user } = useAuth()
  const t = useT()
  const [blocked, setBlocked] = useState<boolean | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  // Blocking asks first (in-app dialog); unblocking does not.
  const [asking, setAsking] = useState(false)

  const userId = user?.role === 'Admin' ? undefined : user?.id
  useEffect(() => {
    if (!userId || userId === memberId) return
    const controller = new AbortController()
    api
      .get<GetMyBlockedResponse>('/members/me/blocked', { signal: controller.signal })
      .then((r) => setBlocked(r.items.some((b) => b.memberId === memberId)))
      .catch((err: unknown) => {
        if (!isAbort(err)) setError(errorMessage(err))
      })
    return () => controller.abort()
  }, [userId, memberId])

  if (!userId || userId === memberId) return null

  async function toggle() {
    /* v8 ignore next */
    if (blocked === null) return
    setBusy(true)
    setError(null)
    try {
      if (blocked) await api.delete(`/members/${memberId}/block`)
      else await api.post(`/members/${memberId}/block`)
      setBlocked(!blocked)
      setAsking(false)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <Button
        variant={blocked ? 'secondary' : 'danger'}
        size="sm"
        loading={busy && !asking}
        disabled={blocked === null}
        onClick={() => {
          setError(null)
          if (blocked) void toggle()
          else setAsking(true)
        }}
      >
        {blocked ? t('blocks.unblock') : t('blocks.block')}
      </Button>
      {!asking && error && <Alert tone="error">{error}</Alert>}
      {asking && (
        <ConfirmDialog
          message={t('blocks.confirm', { name })}
          confirmText={t('blocks.confirmYes')}
          cancelText={t('confirmDialog.cancel')}
          tone="danger"
          busy={busy}
          error={error && <Alert tone="error">{error}</Alert>}
          onConfirm={() => void toggle()}
          onCancel={() => {
            setAsking(false)
            setError(null)
          }}
        />
      )}
    </>
  )
}
