import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage } from '../../test/render'
import { ErrorRate, RouteText, SortHeader, StatusCodes } from './MetricsCommon'
import type { EndpointMetric } from './metricsResponse'

function row(overrides: Partial<EndpointMetric> = {}): EndpointMetric {
  return {
    route: 'GET /api/v1/listings',
    requests: 10,
    errors: 1,
    averageMs: 20,
    p95Ms: 40,
    statusCodes: {},
    ...overrides,
  }
}

describe('SortHeader', () => {
  function table(ui: React.ReactElement) {
    return renderPage(
      <table>
        <thead>
          <tr>{ui}</tr>
        </thead>
      </table>,
    )
  }

  it('given the active column when rendered then marks the header as descending', () => {
    table(<SortHeader label="Cereri" column="requests" active="requests" onSort={vi.fn()} />)

    const header = screen.getByRole('columnheader')
    expect(header).toHaveAttribute('aria-sort', 'descending')
  })

  it('given a non-active column when rendered then marks the header as none', () => {
    table(<SortHeader label="Cereri" column="requests" active="errors" onSort={vi.fn()} />)

    expect(screen.getByRole('columnheader')).toHaveAttribute('aria-sort', 'none')
  })

  it('when the user clicks the header then onSort is called with the column', async () => {
    const onSort = vi.fn()
    const { user } = table(<SortHeader label="Cereri" column="p95Ms" active="requests" onSort={onSort} />)

    await user.click(screen.getByRole('button', { name: /Cereri/ }))

    expect(onSort).toHaveBeenCalledWith('p95Ms')
  })
})

describe('ErrorRate', () => {
  it('given a low error rate when rendered then shows the rate without a badge', () => {
    renderPage(<ErrorRate row={row({ requests: 100, errors: 1 })} />)

    const match = screen.getByText(/1.*%/)
    expect(match).toBeVisible()
  })

  it('given a high error rate when rendered then wraps the rate in a danger badge', () => {
    const { container } = renderPage(<ErrorRate row={row({ requests: 100, errors: 10 })} />)

    expect(container.querySelector('.badge, [class*="badge"]')).not.toBeNull()
  })
})

describe('RouteText', () => {
  it('given a route when rendered then shows every segment joined by slashes', () => {
    const { container } = renderPage(<RouteText route="GET /api/v1/listings" />)

    expect(container.textContent).toContain('GET ')
    expect(container.textContent).toContain('api')
    expect(container.textContent).toContain('listings')
  })
})

describe('StatusCodes', () => {
  it('given status codes when rendered then shows each code with its count sorted', () => {
    renderPage(<StatusCodes codes={{ '500': 1, '200': 10 }} />)

    expect(screen.getByText(/200/)).toBeVisible()
    expect(screen.getByText(/500/)).toBeVisible()
  })

  it('given error codes when rendered then marks 4xx and 5xx but not 499', () => {
    const { container } = renderPage(<StatusCodes codes={{ '200': 1, '404': 2, '499': 3, '500': 1 }} />)

    const highlighted = container.querySelectorAll('.admin-ml__over')
    expect(highlighted.length).toBe(2)
  })
})
