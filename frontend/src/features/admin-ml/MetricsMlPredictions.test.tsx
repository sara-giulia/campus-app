import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { renderPage, t } from '../../test/render'
import { MetricsMlPredictions } from './MetricsMlPredictions'

describe('MetricsMlPredictions', () => {
  it('given predictions when rendered then shows a card with one row per model', () => {
    renderPage(
      <MetricsMlPredictions
        predictions={[
          { model: 'Category', count: 100, averageMs: 5.2 },
          { model: 'Spam', count: 50, averageMs: null },
        ]}
      />,
    )

    expect(screen.getByRole('heading', { name: t('metrics.ml') })).toBeVisible()
    expect(screen.getByText('Category')).toBeVisible()
    expect(screen.getByText('Spam')).toBeVisible()
    expect(screen.getAllByText('—').length).toBeGreaterThan(0)
  })
})
