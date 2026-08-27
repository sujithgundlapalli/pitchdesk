import { useCallback, useEffect, useState } from 'react'
import { api } from '../api/client'
import type { HistoryPage, Profile } from '../api/types'
import { useToast } from '../components/Toast'

export function History() {
  const toast = useToast()
  const [page, setPage] = useState(1)
  const [profileId, setProfileId] = useState('')
  const [search, setSearch] = useState('')
  const [data, setData] = useState<HistoryPage | null>(null)
  const [profiles, setProfiles] = useState<Profile[]>([])

  useEffect(() => {
    void (async () => {
      try {
        setProfiles(await api<Profile[]>('/api/profiles'))
      } catch {
        // The filter is a convenience; the list below still works without it.
      }
    })()
  }, [])

  const load = useCallback(async () => {
    const params = new URLSearchParams({ pageParam: String(page), pageSizeParam: '25' })
    if (profileId) params.set('profileId', profileId)
    if (search.trim()) params.set('search', search.trim())

    try {
      setData(await api<HistoryPage>(`/api/history?${params.toString()}`))
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not load your history.')
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [page, profileId, search])

  useEffect(() => {
    const timer = window.setTimeout(() => void load(), 300)
    return () => window.clearTimeout(timer)
  }, [load])

  useEffect(() => {
    setPage(1)
  }, [profileId, search])

  const totalPages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1

  return (
    <>
      <div className="page-head">
        <h1>History</h1>
        <p>Every send, successful or not. Search by address to check whether someone already heard from you.</p>
      </div>

      <div className="row" style={{ marginBottom: '1rem', flexWrap: 'wrap' }}>
        <input
          type="search"
          placeholder="Search an address or subject…"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          style={{ maxWidth: 320 }}
        />
        <select value={profileId} onChange={(e) => setProfileId(e.target.value)} style={{ maxWidth: 240 }}>
          <option value="">All profiles</option>
          {profiles.map((profile) => (
            <option key={profile.id} value={profile.id}>{profile.name}</option>
          ))}
        </select>
      </div>

      {data === null ? (
        <div className="row"><div className="spinner" /> <span className="muted">Loading…</span></div>
      ) : data.items.length === 0 ? (
        <div className="empty">
          <h3>Nothing here yet</h3>
          <p>{search || profileId ? 'No sends match that filter.' : 'Your sends will show up here.'}</p>
        </div>
      ) : (
        <>
          <div className="card table-wrap">
            <table className="table">
              <thead>
                <tr>
                  <th>Sent</th>
                  <th>To</th>
                  <th>Subject</th>
                  <th>Profile / template</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {data.items.map((item) => (
                  <tr key={item.id}>
                    <td className="nowrap small muted">
                      {new Date(item.sentUtc).toLocaleString(undefined, {
                        dateStyle: 'medium',
                        timeStyle: 'short',
                      })}
                      <div className="small">from {item.fromAddress}</div>
                    </td>
                    <td className="small">
                      <div className="mono truncate" title={item.toAddresses}>{item.toAddresses}</div>
                      {item.ccAddresses && <div className="mono truncate muted" title={item.ccAddresses}>Cc: {item.ccAddresses}</div>}
                      {item.bccAddresses && <div className="mono truncate muted" title={item.bccAddresses}>Bcc: {item.bccAddresses}</div>}
                      <span className="pill" style={{ marginTop: '0.25rem' }}>{item.recipientCount} total</span>
                    </td>
                    <td>
                      {item.subject}
                      <div className="row small" style={{ gap: '0.3rem', marginTop: '0.3rem' }}>
                        {item.wasEdited && <span className="pill pill-warn">Edited</span>}
                        {item.hadResume && <span className="pill">Resume</span>}
                      </div>
                    </td>
                    <td className="small muted">
                      {item.profileName}
                      <div>{item.templateName}</div>
                    </td>
                    <td>
                      {item.status === 'Sent'
                        ? <span className="pill pill-success">Sent</span>
                        : <span className="pill pill-danger" title={item.errorMessage ?? undefined}>Failed</span>}
                      {item.errorMessage && <div className="small muted" style={{ maxWidth: 240 }}>{item.errorMessage}</div>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="row-between" style={{ marginTop: '0.9rem' }}>
            <span className="small muted">{data.total} send{data.total === 1 ? '' : 's'}</span>
            <div className="row">
              <button className="btn btn-sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>Previous</button>
              <span className="small muted">Page {page} of {totalPages}</span>
              <button className="btn btn-sm" disabled={page >= totalPages} onClick={() => setPage(page + 1)}>Next</button>
            </div>
          </div>
        </>
      )}
    </>
  )
}
