import { useEffect, useRef } from 'react'
import { NavLink, Outlet, useLocation } from 'react-router'
import { RequireAuth } from '../auth/RequireAuth'
import { useT } from '../../i18n/LanguageContext'
import { adminNav } from './adminNav'
import './admin.css'

// The frame of every admin page ("Administrare" in the account menu): the grouped side navigation with the
// current page highlighted, and the page itself. On a phone the navigation is a tab bar at the top that
// scrolls sideways. Each page keeps its own RequireAuth; this one only avoids showing the frame to others.
export function AdminLayout() {
  const t = useT()
  const { pathname } = useLocation()
  const navRef = useRef<HTMLElement>(null)

  // On a phone the navigation is a tab bar that scrolls sideways: bring the current page's tab to the
  // middle of it on load and after every navigation. Only the bar scrolls, never the page itself.
  useEffect(() => {
    const nav = navRef.current
    const current = nav?.querySelector<HTMLElement>('.admin__link.active')
    if (!nav || !current || nav.scrollWidth <= nav.clientWidth) return
    const navBox = nav.getBoundingClientRect()
    const tabBox = current.getBoundingClientRect()
    nav.scrollLeft += tabBox.left - navBox.left - (navBox.width - tabBox.width) / 2
  }, [pathname])

  return (
    <RequireAuth role="Admin">
      <div className="admin">
        <nav ref={navRef} className="admin__nav" aria-label={t('admin.navLabel')}>
          <p className="admin__title">{t('menu.admin')}</p>
          {adminNav.map((group) => (
            <div key={group.label} className="admin__group">
              <p className="admin__group-label">{t(group.label)}</p>
              {group.items.map((item) => (
                <NavLink key={item.to} to={item.to} end={item.end} className="admin__link">
                  {t(item.label)}
                </NavLink>
              ))}
            </div>
          ))}
        </nav>
        <div className="admin__content">
          <Outlet />
        </div>
      </div>
    </RequireAuth>
  )
}
