import { useEffect, useRef, useState } from 'react'
import { api } from '../../api/client'
import { ApiError } from '../../api/errors'
import { isAbort } from '../../app/errorMessage'
import { modelsError } from './errors'
import { isOpenRun, type RetrainingRunItem } from './modelTypes'

// How often a Queued or Running run is asked again.
export const POLL_MS = 3000

// The run the card shows. started: the page has just started it, so it counts as open until the first answer
// (a run that fails before the first poll still reports that it finished).
export interface WatchedRun {
  id: string
  started: boolean
}

// GET /api/v1/admin/ml/retraining/runs/{id}, asked again every POLL_MS only while the run is Queued or Running.
// onSettled is called once when a run seen open is no longer open (Succeeded, Failed or Interrupted), so the page
// can reload the versions and the run list. Each request has its own AbortController; changing the run or leaving
// the page aborts the request and clears the timer.
export function useRetrainingRun(watched: WatchedRun | null, onSettled: (run: RetrainingRunItem) => void) {
  const [run, setRun] = useState<RetrainingRunItem | null>(null)
  const [failure, setFailure] = useState<{ id: string; message: string } | null>(null)
  const [tick, setTick] = useState(0)
  const last = useRef<RetrainingRunItem | null>(null)
  const onSettledRef = useRef(onSettled)

  useEffect(() => {
    onSettledRef.current = onSettled
  }, [onSettled])

  const id = watched?.id ?? null
  const started = watched?.started ?? false

  useEffect(() => {
    if (id === null) return
    const controller = new AbortController()
    let timer: number | undefined
    const pollAgain = () => {
      timer = window.setTimeout(() => setTick((n) => n + 1), POLL_MS)
    }

    api
      .get<RetrainingRunItem>(`/admin/ml/retraining/runs/${id}`, { signal: controller.signal })
      .then((result) => {
        const previous = last.current
        const wasOpen = previous?.id === result.id ? isOpenRun(previous) : started
        last.current = result
        setRun(result)
        setFailure(null)
        if (isOpenRun(result)) pollAgain()
        else if (wasOpen) onSettledRef.current(result)
      })
      .catch((err: unknown) => {
        if (isAbort(err)) return
        setFailure({ id, message: modelsError(err) })
        // A network or server hiccup while the run is still going: keep asking. 4xx (session, rights) stops.
        const clientError = err instanceof ApiError && err.status >= 400 && err.status < 500
        if (!clientError && last.current?.id === id && isOpenRun(last.current)) pollAgain()
      })

    return () => {
      controller.abort()
      window.clearTimeout(timer)
    }
  }, [id, started, tick])

  return {
    run: run !== null && run.id === id ? run : null,
    error: failure !== null && failure.id === id ? failure.message : null,
  }
}
