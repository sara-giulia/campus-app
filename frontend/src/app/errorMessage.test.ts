import { describe, expect, it } from 'vitest'
import { ApiError } from '../api/errors'
import { errorMessage, isAbort } from './errorMessage'
import { t } from '../test/render'

describe('errorMessage', () => {
  it('given an ApiError with a known code when read then returns the translated text', () => {
    const err = new ApiError(0, 'Network.Unreachable', 'raw message')

    expect(errorMessage(err)).toBe(t('error.Network.Unreachable'))
  })

  it('given an ApiError with an unknown code when read then returns its own message', () => {
    const err = new ApiError(400, 'Not.Mapped', 'raw message')

    expect(errorMessage(err)).toBe('raw message')
  })

  it('given a plain error when read then returns the unexpected-error text', () => {
    expect(errorMessage(new Error('x'))).toBe(t('common.unexpectedError'))
  })

  it('given null when read then returns the unexpected-error text', () => {
    expect(errorMessage(null)).toBe(t('common.unexpectedError'))
  })
})

describe('isAbort', () => {
  it('given a DOMException with name AbortError when checked then returns true', () => {
    const err = new DOMException('aborted', 'AbortError')

    expect(isAbort(err)).toBe(true)
  })

  it('given another DOMException when checked then returns false', () => {
    expect(isAbort(new DOMException('other', 'Other'))).toBe(false)
  })

  it('given a plain error when checked then returns false', () => {
    expect(isAbort(new Error('x'))).toBe(false)
  })
})
