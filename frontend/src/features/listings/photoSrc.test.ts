import { describe, expect, it } from 'vitest'
import { photoSrc } from './photoSrc'
import { API_URL } from '../../api/config'

describe('photoSrc', () => {
  it('given a relative url when prefixed then returns the API url + the path', () => {
    expect(photoSrc('/api/v1/photos/p1')).toBe(`${API_URL}/api/v1/photos/p1`)
  })

  it('given an empty url when prefixed then just returns the API url', () => {
    expect(photoSrc('')).toBe(API_URL)
  })
})
