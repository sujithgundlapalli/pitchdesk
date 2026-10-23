import { NavLink, Outlet } from 'react-router-dom'
import { signOut } from '../auth/msal'
import { Logo } from './Logo'
import { IconBlocked, IconHistory, IconMail, IconPositions, IconProfiles, IconSend, IconShield, IconTemplates } from './Icons'
import type { Me } from '../api/types'

export function Layout({ me }: { me: Me }) {
  const initials = (me.displayName || me.email)
    .split(/[\s@.]+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join('')

  return (
    <div className="shell">
      <aside className="sidebar">
        <div style={{ padding: '0 0.55rem' }}>
          <Logo size={30} />
        </div>

        <nav className="nav" style={{ flex: 1 }}>
          <div className="nav-label">Workspace</div>
          <NavLink to="/app/compose"><IconSend /> EmailAssist</NavLink>
          <NavLink to="/app/templates"><IconTemplates /> Templates</NavLink>
          <NavLink to="/app/profiles"><IconProfiles /> Profiles</NavLink>
          <NavLink to="/app/positions"><IconPositions /> Positions</NavLink>
          <NavLink to="/app/history"><IconHistory /> History</NavLink>

          <div className="nav-label" style={{ marginTop: '0.9rem' }}>Settings</div>
          <NavLink to="/app/senders"><IconMail /> Sender emails</NavLink>
          <NavLink to="/app/blocked-domains"><IconBlocked /> Blocked domains</NavLink>
          {me.isAdmin && <NavLink to="/app/admin"><IconShield /> Admin</NavLink>}
        </nav>

        <div>
          <div className="user-chip">
            <div className="avatar" aria-hidden="true">{initials}</div>
            <span className="truncate" style={{ maxWidth: 120 }}>
              <strong style={{ display: 'block', fontSize: '0.84rem' }}>{me.displayName}</strong>
              <span className="muted" style={{ fontSize: '0.76rem' }}>{me.email}</span>
            </span>
          </div>
          <button className="btn btn-ghost btn-sm" style={{ width: '100%', marginTop: '0.4rem' }} onClick={() => void signOut()}>
            Sign out
          </button>
        </div>
      </aside>

      <main className="main">
        <Outlet />
      </main>
    </div>
  )
}
