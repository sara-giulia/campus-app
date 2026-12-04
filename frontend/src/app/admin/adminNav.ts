import type { TKey } from '../../i18n/ro'

// The side navigation of the admin area, in groups. The pages are the existing admin routes
// (features/admin-*, features/moderation); to add one, add a line to its group.
export interface AdminNavItem {
  to: string
  label: TKey
  // true: active only on exactly this path (/admin, not /admin/metrics).
  end?: boolean
}

export interface AdminNavGroup {
  label: TKey
  items: AdminNavItem[]
}

export const adminNav: AdminNavGroup[] = [
  {
    label: 'admin.group.moderation',
    items: [
      { to: '/admin/moderation', label: 'admin.nav.reportedListings' },
      { to: '/admin/members', label: 'menu.reportedMembers' },
      { to: '/admin/audit-log', label: 'menu.auditLog' },
    ],
  },
  {
    label: 'admin.group.content',
    items: [
      { to: '/admin/categories', label: 'menu.categories' },
      { to: '/admin/pickup-points', label: 'menu.pickupPoints' },
    ],
  },
  {
    label: 'admin.group.ml',
    items: [
      { to: '/admin/models', label: 'menu.models' },
      { to: '/admin/price-accuracy', label: 'menu.priceAccuracy' },
    ],
  },
  {
    label: 'admin.group.system',
    items: [
      { to: '/admin', label: 'menu.dashboard', end: true },
      { to: '/admin/metrics', label: 'menu.metrics' },
    ],
  },
]
