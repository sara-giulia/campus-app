import { describe, expect, it } from 'vitest'
import { categoryIllustration, EMPTY_ILLUSTRATION } from './illustrations'

describe('categoryIllustration', () => {
  it.each(['Textbook', 'Notes', 'Electronics', 'LabEquipment', 'Other'])('given the known key %s when called then returns its slug path', (key) => {
    expect(categoryIllustration(key)).toBe(`/illustrations/categories/${key.toLowerCase()}.svg`)
  })

  it('given an unknown key when called then returns the fallback path', () => {
    expect(categoryIllustration('Alien')).toBe('/illustrations/categories/fallback.svg')
  })
})

describe('EMPTY_ILLUSTRATION', () => {
  it('when read then points to the empty illustration', () => {
    expect(EMPTY_ILLUSTRATION).toBe('/illustrations/empty.svg')
  })
})
