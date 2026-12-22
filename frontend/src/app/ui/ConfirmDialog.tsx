import { useEffect, useId, useRef, type ReactNode } from 'react'
import { Button } from './Button'

interface ConfirmDialogProps {
  // The question, e.g. "Confirmi că „X” a fost vândut?".
  message: ReactNode
  confirmText: string
  cancelText: string
  tone?: 'primary' | 'danger'
  busy?: boolean
  // An error of the action, shown under the question (the dialog stays open).
  error?: ReactNode
  onConfirm: () => void
  onCancel: () => void
}

// An in-app confirmation instead of window.confirm(): a modal <dialog>, full width on a phone.
// Rendered only while asking; Esc counts as cancel (except while the action runs).
export function ConfirmDialog({ message, confirmText, cancelText, tone = 'primary', busy = false, error, onConfirm, onCancel }: ConfirmDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const messageId = useId()

  useEffect(() => {
    // The dialog is only rendered while asking: ref is set before the effect runs, and the
    // element is freshly mounted, so it is never already open.
    const dialog = dialogRef.current!
    dialog.showModal()
    return () => dialog.close()
  }, [])

  return (
    <dialog
      ref={dialogRef}
      className="confirm-dialog"
      aria-describedby={messageId}
      onCancel={(e) => {
        e.preventDefault()
        if (!busy) onCancel()
      }}
      // A click inside the dialog must not reach a clickable row behind it (React bubbles through the tree).
      onClick={(e) => e.stopPropagation()}
    >
      <p id={messageId} className="confirm-dialog__message">
        {message}
      </p>
      {error}
      <div className="confirm-dialog__actions">
        <Button variant="secondary" disabled={busy} onClick={onCancel}>
          {cancelText}
        </Button>
        <Button variant={tone} loading={busy} onClick={onConfirm}>
          {confirmText}
        </Button>
      </div>
    </dialog>
  )
}
