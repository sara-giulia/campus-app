import { describe, expect, it } from 'vitest'
import { readUser } from './jwt'

// Encodes the three-part JWT (header.payload.signature). The signature is never checked here.
function makeJwt(payload: object): string {
  const encode = (obj: object) => btoa(JSON.stringify(obj)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')
  return `${encode({ alg: 'none' })}.${encode(payload)}.sig`
}

describe('readUser', () => {
  it('given a well-formed token when parsed then returns id, email and role', () => {
    const token = makeJwt({ sub: 'm-1', email: 'a@b.c', role: 'Student' })

    const user = readUser(token)

    expect(user).toEqual({ id: 'm-1', email: 'a@b.c', role: 'Student' })
  })

  it('given a token with role Admin when parsed then returns Admin', () => {
    const token = makeJwt({ sub: 'm-2', email: 'admin@b.c', role: 'Admin' })

    expect(readUser(token)?.role).toBe('Admin')
  })

  it('given a token with an unknown role when parsed then defaults to Student', () => {
    const token = makeJwt({ sub: 'm-3', email: 'x@y.z', role: 'Whatever' })

    expect(readUser(token)?.role).toBe('Student')
  })

  it('given a token without role when parsed then defaults to Student', () => {
    const token = makeJwt({ sub: 'm-4', email: 'x@y.z' })

    expect(readUser(token)?.role).toBe('Student')
  })

  it('given a token missing sub when parsed then returns null', () => {
    const token = makeJwt({ email: 'x@y.z', role: 'Student' })

    expect(readUser(token)).toBeNull()
  })

  it('given a token missing email when parsed then returns null', () => {
    const token = makeJwt({ sub: 'm-5', role: 'Student' })

    expect(readUser(token)).toBeNull()
  })

  it('given a token without a payload segment when parsed then returns null', () => {
    expect(readUser('only-one-part')).toBeNull()
  })

  it('given a token with unreadable base64 payload when parsed then returns null', () => {
    expect(readUser('header.$$$notbase64$$$.sig')).toBeNull()
  })

  it('given a token whose payload is not json when parsed then returns null', () => {
    const notJson = btoa('not-json-here').replace(/=+$/, '')

    expect(readUser(`header.${notJson}.sig`)).toBeNull()
  })

  it('given a url-safe base64 payload when parsed then still decodes it', () => {
    // Build a payload containing bytes that would map to '-' and '_' in url-safe base64.
    const token = makeJwt({ sub: '>>>>>>?', email: '?>>>>>>' })

    const user = readUser(token)

    expect(user).toMatchObject({ id: '>>>>>>?', email: '?>>>>>>' })
  })
})
