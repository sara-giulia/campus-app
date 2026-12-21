import { describe, expect, it } from 'vitest'
import { adminNav } from './adminNav'

describe('adminNav', () => {
  it('when read then has multiple groups with items', () => {
    expect(adminNav.length).toBeGreaterThan(0)
    for (const group of adminNav) {
      expect(group.label).toMatch(/^admin\.group\./)
      expect(group.items.length).toBeGreaterThan(0)
    }
  })

  it('when read then every item has a path and a label', () => {
    for (const group of adminNav) {
      for (const item of group.items) {
        expect(item.to.startsWith('/admin')).toBe(true)
        expect(typeof item.label).toBe('string')
      }
    }
  })

  it('when read then the dashboard entry is marked end so only an exact match activates it', () => {
    const dashboard = adminNav.flatMap((g) => g.items).find((i) => i.to === '/admin')

    expect(dashboard?.end).toBe(true)
  })

  it('when read then the paths are unique', () => {
    const paths = adminNav.flatMap((g) => g.items).map((i) => i.to)

    expect(new Set(paths).size).toBe(paths.length)
  })
})
