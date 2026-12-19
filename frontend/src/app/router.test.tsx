import { describe, expect, it, vi } from 'vitest'

// The router imports each feature's routes and uses createBrowserRouter; just importing the module
// executes the config and fills in coverage. Also assert the top-level shape so a missing feature or
// typo surfaces here.
vi.mock('../features/live/LiveEventsProvider', () => ({ LiveEventsProvider: ({ children }: { children: React.ReactNode }) => <>{children}</> }))
vi.mock('./Layout', () => ({ Layout: () => null }))
vi.mock('./admin/AdminLayout', () => ({ AdminLayout: () => null }))

describe('router', () => {
  it('builds a single root route whose children contain the feature and admin routes', async () => {
    const { router } = await import('./router')

    const root = router.routes[0]!
    expect(root.path).toBe('/')
    expect(root.children).toBeDefined()
    expect(root.children!.length).toBeGreaterThan(5)
  })

  it('has an index home route', async () => {
    const { router } = await import('./router')

    const root = router.routes[0]!
    const index = root.children!.find((r) => 'index' in r && r.index === true)
    expect(index).toBeDefined()
  })

  it('has a wildcard route for 404s', async () => {
    const { router } = await import('./router')

    const root = router.routes[0]!
    const star = root.children!.find((r) => 'path' in r && r.path === '*')
    expect(star).toBeDefined()
  })
})
