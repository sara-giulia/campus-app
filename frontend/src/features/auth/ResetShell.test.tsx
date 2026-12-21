import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { ResetShell } from './ResetShell'

describe('ResetShell', () => {
  it('given a title and subtitle when rendered then shows them and the children', () => {
    renderPage(
      <ResetShell title="Titlu" subtitle="Subtitlu">
        <p>content</p>
      </ResetShell>,
    )

    expect(screen.getByRole('heading', { name: 'Titlu' })).toBeVisible()
    expect(screen.getByText('Subtitlu')).toBeVisible()
    expect(screen.getByText('content')).toBeVisible()
    expect(screen.getByText(t('auth.reset.shellQuote'))).toBeVisible()
  })

  it('given no subtitle when rendered then still shows the title and children', () => {
    renderPage(
      <ResetShell title="Titlu">
        <p>content</p>
      </ResetShell>,
    )

    expect(screen.getByRole('heading', { name: 'Titlu' })).toBeVisible()
    expect(screen.getByText('content')).toBeVisible()
  })
})
