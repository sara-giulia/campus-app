import { screen } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../test/render'
import { ErrorBoundary } from './ErrorBoundary'

function Boom(): never {
  throw new Error('boom')
}

function Fine() {
  return <p>OK</p>
}

describe('ErrorBoundary', () => {
  let errorSpy: ReturnType<typeof vi.spyOn>

  beforeEach(() => {
    errorSpy = vi.spyOn(console, 'error').mockImplementation(() => {})
  })

  afterEach(() => {
    errorSpy.mockRestore()
  })

  it('given a child that renders fine when rendered then shows the child', () => {
    renderPage(
      <ErrorBoundary>
        <Fine />
      </ErrorBoundary>,
    )

    expect(screen.getByText('OK')).toBeVisible()
  })

  it('given a child that throws when rendered then shows the error page', () => {
    renderPage(
      <ErrorBoundary>
        <Boom />
      </ErrorBoundary>,
    )

    expect(screen.getByRole('heading', { name: t('errorPage.title') })).toBeVisible()
  })
})
