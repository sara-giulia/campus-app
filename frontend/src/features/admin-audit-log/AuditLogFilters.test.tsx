import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { renderPage, t } from '../../test/render'
import { AuditLogFilters } from './AuditLogFilters'
import { NO_FILTERS } from './auditLogQuery'

describe('AuditLogFilters', () => {
  it('when rendered then shows the four filter controls', () => {
    renderPage(<AuditLogFilters filters={NO_FILTERS} rangeInvalid={false} onChange={vi.fn()} />)

    expect(screen.getByLabelText(t('auditLog.filter.action'))).toBeVisible()
    expect(screen.getByLabelText(t('auditLog.filter.targetType'))).toBeVisible()
    expect(screen.getByLabelText(t('auditLog.filter.from'))).toBeVisible()
    expect(screen.getByLabelText(t('auditLog.filter.to'))).toBeVisible()
  })

  it('when the user picks an action then onChange is called', async () => {
    const onChange = vi.fn()
    const { user } = renderPage(<AuditLogFilters filters={NO_FILTERS} rangeInvalid={false} onChange={onChange} />)

    await user.selectOptions(screen.getByLabelText(t('auditLog.filter.action')), 'ListingHidden')

    expect(onChange).toHaveBeenCalledWith({ action: 'ListingHidden' })
  })

  it('when the user picks a target type then onChange is called', async () => {
    const onChange = vi.fn()
    const { user } = renderPage(<AuditLogFilters filters={NO_FILTERS} rangeInvalid={false} onChange={onChange} />)

    await user.selectOptions(screen.getByLabelText(t('auditLog.filter.targetType')), 'Member')

    expect(onChange).toHaveBeenCalledWith({ targetType: 'Member' })
  })

  it('when the user types in the from date then onChange is called', async () => {
    const onChange = vi.fn()
    const { user } = renderPage(<AuditLogFilters filters={NO_FILTERS} rangeInvalid={false} onChange={onChange} />)

    await user.type(screen.getByLabelText(t('auditLog.filter.from')), '2026-06-15')

    expect(onChange).toHaveBeenCalled()
  })

  it('given rangeInvalid when rendered then shows the range error on the to field', () => {
    renderPage(<AuditLogFilters filters={{ ...NO_FILTERS, from: '2026-12-01', to: '2026-11-01' }} rangeInvalid={true} onChange={vi.fn()} />)

    expect(screen.getByText(t('auditLog.error.InvalidRange'))).toBeVisible()
  })

  it('when the user types in the to date then onChange is called', async () => {
    const onChange = vi.fn()
    const { user } = renderPage(<AuditLogFilters filters={NO_FILTERS} rangeInvalid={false} onChange={onChange} />)

    await user.type(screen.getByLabelText(t('auditLog.filter.to')), '2026-06-20')

    expect(onChange).toHaveBeenCalled()
  })
})
