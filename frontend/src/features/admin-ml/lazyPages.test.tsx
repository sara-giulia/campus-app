import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, ADMIN } from '../../test/render'

vi.mock('./MetricsPage', () => ({ MetricsPage: () => <p>metrics-page</p> }))
vi.mock('./ModelVersionsPage', () => ({ ModelVersionsPage: () => <p>model-versions-page</p> }))
vi.mock('./PriceAccuracyPage', () => ({ PriceAccuracyPage: () => <p>price-accuracy-page</p> }))

import { MetricsPageRoute, ModelVersionsPageRoute, PriceAccuracyPageRoute } from './lazyPages'

describe('admin-ml lazyPages', () => {
  it('renders the MetricsPage lazy route', async () => {
    renderPage(<MetricsPageRoute />, { member: ADMIN })
    expect(await screen.findByText('metrics-page')).toBeInTheDocument()
  })

  it('renders the ModelVersionsPage lazy route', async () => {
    renderPage(<ModelVersionsPageRoute />, { member: ADMIN })
    expect(await screen.findByText('model-versions-page')).toBeInTheDocument()
  })

  it('renders the PriceAccuracyPage lazy route', async () => {
    renderPage(<PriceAccuracyPageRoute />, { member: ADMIN })
    expect(await screen.findByText('price-accuracy-page')).toBeInTheDocument()
  })
})
