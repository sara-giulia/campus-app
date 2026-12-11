import { describe, expect, it } from 'vitest'
import { t } from '../test/render'
import { ApiError, networkError, toApiError } from './errors'

function jsonResponse(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })
}

describe('errors', () => {
  it('given a handler error body when it is read then keeps its code and message', async () => {
    const response = jsonResponse(409, { code: 'Listing.Sold', message: 'The listing is sold.', type: 'Conflict' })

    const error = await toApiError(response)

    expect(error).toEqual(new ApiError(409, 'Listing.Sold', 'The listing is sold.'))
  })

  it('given a problem details body with a code when it is read then uses the detail as the message', async () => {
    const response = jsonResponse(429, { title: 'Too Many Requests', detail: 'Try again in a minute.', status: 429, code: 'RateLimit.Exceeded' })

    const error = await toApiError(response)

    expect(error).toEqual(new ApiError(429, 'RateLimit.Exceeded', 'Try again in a minute.'))
  })

  it('given a problem details body with only a title when it is read then uses the status as the code and the title as the message', async () => {
    const response = jsonResponse(404, { title: 'Not Found', status: 404 })

    const error = await toApiError(response)

    expect(error).toEqual(new ApiError(404, 'Http.404', 'Not Found'))
  })

  it('given an empty body when it is read then falls back to the status code and the request failed text', async () => {
    const response = new Response(null, { status: 401 })

    const error = await toApiError(response)

    expect(error).toEqual(new ApiError(401, 'Http.401', t('common.requestFailed', { status: 401 })))
  })

  it('given a body that is not json when it is read then falls back to the status code and the request failed text', async () => {
    const response = new Response('<html>Bad gateway</html>', { status: 502, headers: { 'Content-Type': 'text/html' } })

    const error = await toApiError(response)

    expect(error).toEqual(new ApiError(502, 'Http.502', t('common.requestFailed', { status: 502 })))
  })

  it('given a json body without known fields when it is read then falls back to the status code and the request failed text', async () => {
    const response = jsonResponse(500, {})

    const error = await toApiError(response)

    expect(error).toEqual(new ApiError(500, 'Http.500', t('common.requestFailed', { status: 500 })))
  })

  it('given the api cannot be reached when the error is built then has status 0 and the network code', () => {
    const error = networkError()

    expect(error).toBeInstanceOf(ApiError)
    expect(error).toMatchObject({ name: 'ApiError', status: 0, code: 'Network.Unreachable' })
  })
})
