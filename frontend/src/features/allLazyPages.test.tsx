import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../test/render'
import { AuditLogPageRoute } from './admin-audit-log/lazyPages'
import { AdminCategoriesPageRoute } from './admin-categories/lazyPages'
import { AdminDashboardPageRoute } from './admin-dashboard/lazyPages'
import { AdminMembersPageRoute } from './admin-members/lazyPages'
import { MetricsPageRoute, ModelVersionsPageRoute, PriceAccuracyPageRoute } from './admin-ml/lazyPages'

// A lazy page route component renders the Suspense fallback ("Se încarcă…") until the real page
// chunk resolves. Rendering each one through renderPage covers the file's top-level code plus the
// route component itself.
describe('lazyPages route components', () => {
  it.each([
    ['AuditLogPageRoute', <AuditLogPageRoute />],
    ['AdminCategoriesPageRoute', <AdminCategoriesPageRoute />],
    ['AdminDashboardPageRoute', <AdminDashboardPageRoute />],
    ['AdminMembersPageRoute', <AdminMembersPageRoute />],
    ['MetricsPageRoute', <MetricsPageRoute />],
    ['ModelVersionsPageRoute', <ModelVersionsPageRoute />],
    ['PriceAccuracyPageRoute', <PriceAccuracyPageRoute />],
  ])('given %s when rendered then shows the loading fallback', (_, element) => {
    renderPage(element as React.ReactElement)

    expect(screen.getByText(t('common.loading'))).toBeVisible()
  })
})
