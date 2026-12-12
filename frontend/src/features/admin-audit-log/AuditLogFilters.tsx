import type { ReactNode } from 'react'
import { TextField } from '../../app/ui'
import { useT } from '../../i18n/LanguageContext'
import { ACTION_LABELS, AUDIT_ACTION_GROUPS, AUDIT_TARGET_TYPES, TARGET_TYPE_LABELS } from './types'
import type { Filters } from './auditLogQuery'

type Props = {
  filters: Filters
  rangeInvalid: boolean
  onChange: (patch: Partial<Filters>) => void
}

// Four filter controls across the top of the page: action, target type, from-date and to-date.
// The to-date shows the "InvalidRange" error when from > to; the parent's effect skips the fetch
// until the range is valid.
export function AuditLogFilters({ filters, rangeInvalid, onChange }: Props) {
  const t = useT()
  return (
    <div className="audit-log__filters">
      <SelectField label={t('auditLog.filter.action')} value={filters.action} onChange={(action) => onChange({ action })}>
        <option value="">{t('auditLog.filter.allActions')}</option>
        {AUDIT_ACTION_GROUPS.map((group) => (
          <optgroup key={group.label} label={t(group.label)}>
            {group.actions.map((action) => (
              <option key={action} value={action}>
                {t(ACTION_LABELS[action])}
              </option>
            ))}
          </optgroup>
        ))}
      </SelectField>
      <SelectField
        label={t('auditLog.filter.targetType')}
        value={filters.targetType}
        onChange={(targetType) => onChange({ targetType })}
      >
        <option value="">{t('auditLog.filter.allTargets')}</option>
        {AUDIT_TARGET_TYPES.map((type) => (
          <option key={type} value={type}>
            {t(TARGET_TYPE_LABELS[type])}
          </option>
        ))}
      </SelectField>
      <TextField
        label={t('auditLog.filter.from')}
        type="date"
        value={filters.from}
        max={filters.to || undefined}
        onChange={(e) => onChange({ from: e.target.value })}
      />
      <TextField
        label={t('auditLog.filter.to')}
        type="date"
        value={filters.to}
        min={filters.from || undefined}
        onChange={(e) => onChange({ to: e.target.value })}
        error={rangeInvalid ? t('auditLog.error.InvalidRange') : null}
      />
    </div>
  )
}

function SelectField({
  label,
  value,
  onChange,
  children,
}: {
  label: string
  value: string
  onChange: (value: string) => void
  children: ReactNode
}) {
  return (
    <label className="field">
      <span className="field__label">{label}</span>
      <select className="field__input audit-log__select" value={value} onChange={(e) => onChange(e.target.value)}>
        {children}
      </select>
    </label>
  )
}
