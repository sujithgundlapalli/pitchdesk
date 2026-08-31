import { useEffect, useState } from 'react'
import { api } from '../api/client'
import { formatDate } from '../api/datetime'
import type { AccessRequest, AdminUser } from '../api/types'
import { useToast } from '../components/Toast'

export function Admin() {
  const toast = useToast()
  const [requests, setRequests] = useState<AccessRequest[] | null>(null)
  const [users, setUsers] = useState<AdminUser[] | null>(null)

  async function load() {
    try {
      const [loadedRequests, loadedUsers] = await Promise.all([
        api<AccessRequest[]>('/api/admin/access-requests'),
        api<AdminUser[]>('/api/admin/users'),
      ])
      setRequests(loadedRequests)
      setUsers(loadedUsers)
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not load the admin screen.')
    }
  }

  useEffect(() => {
    void load()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  async function preApprove() {
    const email = window.prompt('Email address to pre-approve for PitchDesk')
    if (!email?.trim()) return

    try {
      await api('/api/admin/access-requests', {
        method: 'POST',
        body: { email: email.trim(), note: null, website: null },
      })
      toast.success(`${email.trim()} can now sign in.`)
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not approve that address.')
    }
  }

  async function decide(request: AccessRequest, status: 'Approved' | 'Rejected' | 'Pending') {
    try {
      await api(`/api/admin/access-requests/${request.id}`, { method: 'POST', body: { status } })
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not update the request.')
    }
  }

  async function setActive(user: AdminUser, isActive: boolean) {
    if (!isActive && !window.confirm(
      `Disable ${user.email} in PitchDesk?\n\nThis stops them using the app but does NOT revoke their Entra account — ` +
      'disable that separately if you want to block sign-in entirely.')) return

    try {
      await api(`/api/admin/users/${user.id}`, { method: 'POST', body: { isActive } })
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not update the user.')
    }
  }

  const pending = requests?.filter((r) => r.status === 'Pending') ?? []

  return (
    <>
      <div className="page-head">
        <h1>Admin</h1>
        <p>Access requests and the people who already have accounts.</p>
      </div>

      <section style={{ marginBottom: '2.4rem' }}>
        <div className="row-between" style={{ marginBottom: '0.7rem' }}>
          <div className="row" style={{ gap: '0.5rem' }}>
            <h2>Access requests</h2>
            {pending.length > 0 && <span className="pill pill-accent">{pending.length} pending</span>}
          </div>
          <button className="btn btn-sm" onClick={() => void preApprove()}>Pre-approve an email</button>
        </div>

        {requests === null ? (
          <div className="row"><div className="spinner" /></div>
        ) : requests.length === 0 ? (
          <div className="card card-pad muted small">Nobody has asked for access yet.</div>
        ) : (
          <div className="card table-wrap">
            <table className="table">
              <thead>
                <tr><th>Email</th><th>Note</th><th>Requested</th><th>Status</th><th /></tr>
              </thead>
              <tbody>
                {requests.map((request) => (
                  <tr key={request.id}>
                    <td className="mono">{request.email}</td>
                    <td className="small muted" style={{ maxWidth: 320 }}>{request.note ?? '—'}</td>
                    <td className="small muted nowrap">{formatDate(request.requestedUtc)}</td>
                    <td>
                      {request.status === 'Pending' && <span className="pill pill-warn">Pending</span>}
                      {request.status === 'Approved' && <span className="pill pill-success">Approved</span>}
                      {request.status === 'Rejected' && <span className="pill">Rejected</span>}
                      {request.handledBy && <div className="small muted">by {request.handledBy}</div>}
                    </td>
                    <td>
                      <div className="row">
                        {request.status !== 'Approved' && (
                          <button className="btn btn-sm" onClick={() => void decide(request, 'Approved')}>Mark approved</button>
                        )}
                        {request.status === 'Pending' && (
                          <button className="btn btn-sm btn-ghost" onClick={() => void decide(request, 'Rejected')}>Reject</button>
                        )}
                        {request.status !== 'Pending' && (
                          <button className="btn btn-sm btn-ghost" onClick={() => void decide(request, 'Pending')}>Reopen</button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        <div className="notice notice-info" style={{ marginTop: '0.9rem' }}>
          <strong>Approving here is what grants access.</strong> An Entra account on its own is not
          enough — PitchDesk refuses anyone whose address is not approved on this screen. Order:
          mark the address approved, create the account in the Entra External ID tenant
          (Entra admin center → Users → New user → Create new external user, sign-in method Email),
          then hand them the password out of band. They appear under Users after their first sign-in.
        </div>
      </section>

      <section>
        <h2 style={{ marginBottom: '0.7rem' }}>Users</h2>

        {users === null ? (
          <div className="row"><div className="spinner" /></div>
        ) : users.length === 0 ? (
          <div className="card card-pad muted small">No one has signed in yet.</div>
        ) : (
          <div className="card table-wrap">
            <table className="table">
              <thead>
                <tr><th>User</th><th>Profiles</th><th>Sends</th><th>Last signed in</th><th>Status</th><th /></tr>
              </thead>
              <tbody>
                {users.map((user) => (
                  <tr key={user.id}>
                    <td>
                      <strong>{user.displayName}</strong>
                      <div className="small muted mono">{user.email}</div>
                    </td>
                    <td>{user.profileCount}</td>
                    <td>{user.sentCount}</td>
                    <td className="small muted nowrap">{formatDate(user.createdUtc)}</td>
                    <td className="small muted nowrap">
                      {user.lastLoginUtc ? formatDate(user.lastLoginUtc) : 'never'}
                    </td>
                    <td>
                      {user.isActive ? <span className="pill pill-success">Active</span> : <span className="pill pill-danger">Disabled</span>}
                      {user.isAdmin && <span className="pill pill-accent" style={{ marginLeft: '0.3rem' }}>Admin</span>}
                    </td>
                    <td>
                      <button className="btn btn-sm btn-ghost" onClick={() => void setActive(user, !user.isActive)}>
                        {user.isActive ? 'Disable' : 'Enable'}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </>
  )
}
