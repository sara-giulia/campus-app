import { describe, expect, it } from 'vitest'
import { ACTION_LABELS, AUDIT_ACTIONS, AUDIT_ACTION_GROUPS, AUDIT_TARGET_TYPES, ROLE_LABELS, TARGET_TYPE_LABELS } from './types'

describe('AUDIT_ACTIONS', () => {
  it('when read then contains every action used in the API enum', () => {
    expect(AUDIT_ACTIONS.length).toBeGreaterThan(20)
    expect(AUDIT_ACTIONS).toContain('ListingHidden')
    expect(AUDIT_ACTIONS).toContain('ModelVersionActivated')
  })
})

describe('AUDIT_TARGET_TYPES', () => {
  it('when read then contains every target type the API can emit', () => {
    expect(AUDIT_TARGET_TYPES).toEqual(['Listing', 'Member', 'Category', 'PickupPoint', 'Payment', 'ModelVersion', 'RetrainingRun'])
  })
})

describe('AUDIT_ACTION_GROUPS', () => {
  it('when read then groups every action in exactly one group', () => {
    const actionsInGroups = AUDIT_ACTION_GROUPS.flatMap((group) => group.actions).sort()
    const allActions = [...AUDIT_ACTIONS].sort()

    expect(actionsInGroups).toEqual(allActions)
  })

  it('when read then every group has a label and at least one action', () => {
    for (const group of AUDIT_ACTION_GROUPS) {
      expect(group.label).toMatch(/^auditLog\.group\./)
      expect(group.actions.length).toBeGreaterThan(0)
    }
  })
})

describe('ACTION_LABELS', () => {
  it('when read then has a label key for every action', () => {
    for (const action of AUDIT_ACTIONS) {
      expect(ACTION_LABELS[action]).toMatch(/^auditLog\.action\./)
    }
  })
})

describe('TARGET_TYPE_LABELS', () => {
  it('when read then has a label key for every target type', () => {
    for (const type of AUDIT_TARGET_TYPES) {
      expect(TARGET_TYPE_LABELS[type]).toMatch(/^auditLog\.target\./)
    }
  })
})

describe('ROLE_LABELS', () => {
  it('when read then has a label key for each role', () => {
    expect(ROLE_LABELS).toEqual({
      Member: 'auditLog.role.Member',
      Admin: 'auditLog.role.Admin',
      System: 'auditLog.role.System',
    })
  })
})
