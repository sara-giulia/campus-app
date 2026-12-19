import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage } from '../../test/render'
import { TableCard } from './TableCard'

describe('TableCard', () => {
  it('given a title and table children when rendered then shows them inside a card', () => {
    renderPage(
      <TableCard title="Rulări recente">
        <thead>
          <tr>
            <th>Col</th>
          </tr>
        </thead>
        <tbody>
          <tr>
            <td>Row</td>
          </tr>
        </tbody>
      </TableCard>,
    )

    expect(screen.getByRole('heading', { name: 'Rulări recente' })).toBeVisible()
    expect(screen.getByRole('columnheader', { name: 'Col' })).toBeVisible()
    expect(screen.getByRole('cell', { name: 'Row' })).toBeVisible()
  })
})
