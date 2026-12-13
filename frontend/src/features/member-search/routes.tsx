import type { RouteObject } from 'react-router'
import { RequireAuth } from '../../app/auth/RequireAuth'
import { MemberSearchPage } from './MemberSearchPage'

// Logged-in members only (the API needs a token); a member's page stays public at members/:id.
export const memberSearchRoutes: RouteObject[] = [
  {
    path: 'members',
    element: (
      <RequireAuth>
        <MemberSearchPage />
      </RequireAuth>
    ),
  },
]
