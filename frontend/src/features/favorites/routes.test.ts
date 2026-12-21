import { describe, expect, it } from 'vitest'
import { favoritesRoutes } from './routes'

describe('favoritesRoutes', () => {
  it('when read then contains the my/favorites route', () => {
    const paths = favoritesRoutes.map((r) => r.path)

    expect(paths).toContain('my/favorites')
  })
})
