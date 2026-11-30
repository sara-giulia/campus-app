import { Suspense, type ReactNode } from 'react'
import { Loading } from './ui'
import { useT } from '../i18n/LanguageContext'

// Suspense boundary for lazy-loaded pages.
export function LazyPage({ children }: { children: ReactNode }) {
  const t = useT()
  return <Suspense fallback={<Loading text={t('common.loading')} />}>{children}</Suspense>
}
