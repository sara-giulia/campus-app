// GET /api/v1/members?q=&page=&pageSize=&sort= (any logged-in member). email is only there for an Admin.
export interface MemberSearchItem {
  id: string
  name: string
  email?: string
  avatarUrl: string | null
  memberSince: string
}

export interface GetMembersResponse {
  items: MemberSearchItem[]
  count: number
  totalCount: number
  page: number
  pageSize: number
  totalPages: number
}

export const MEMBER_SORTS = ['name', 'name_desc', 'newest', 'oldest'] as const
export type MemberSort = (typeof MEMBER_SORTS)[number]

export function isMemberSort(value: string | null): value is MemberSort {
  return value !== null && (MEMBER_SORTS as readonly string[]).includes(value)
}
