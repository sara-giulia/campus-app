import { Component, Suspense, type ReactNode } from 'react'
import { Button, Loading } from './ui'
import { useT } from '../i18n/LanguageContext'
import { ChunkLoadError, reloadPage } from './lazyWithReload'

// Suspense boundary for lazy-loaded pages. A page whose code could not be loaded even after the automatic
// reload (see lazyWithReload) shows a short message with "Reîncarcă"; any other error goes up to the
// ErrorBoundary of the layout.
export function LazyPage({ children }: { children: ReactNode }) {
  const t = useT()
  return (
    <ChunkErrorBoundary>
      <Suspense fallback={<Loading text={t('common.loading')} />}>{children}</Suspense>
    </ChunkErrorBoundary>
  )
}

// Class on purpose: error boundaries have no hook API in React.
class ChunkErrorBoundary extends Component<{ children: ReactNode }, { error: unknown }> {
  constructor(props: { children: ReactNode }) {
    super(props)
    this.state = { error: null }
  }

  static getDerivedStateFromError(error: unknown) {
    return { error }
  }

  render() {
    const { error } = this.state
    if (error === null) return this.props.children
    // Not ours: let the layout's ErrorBoundary show the error page.
    if (!(error instanceof ChunkLoadError)) throw error
    return <ChunkFailed />
  }
}

function ChunkFailed() {
  const t = useT()
  return (
    <div className="chunk-failed" role="alert">
      <p>{t('common.chunkFailed')}</p>
      <Button onClick={reloadPage}>{t('common.reload')}</Button>
    </div>
  )
}
