import { Fragment, useCallback, useEffect, useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api } from '../api/client'
import { daysSince, formatDateTime } from '../api/datetime'
import type { BlockedDomain, Position, PositionEmail } from '../api/types'
import { Modal } from '../components/Modal'
import { useToast } from '../components/Toast'

/** A position with its derived staleness, so every column sorts off the same shape. */
interface Row extends Position {
  daysAgo: number | null
  /** The blocked-list entry covering this recruiter, if any. */
  blockedBy: string | null
}

/**
 * Matches the server's rule in DomainBlocklist: equal, or a subdomain on a label
 * boundary. A plain endsWith would make "acme.com" block "notacme.com" as well.
 */
function blockedDomainFor(address: string, domains: string[]): string | null {
  const at = address.lastIndexOf('@')
  if (at < 0) return null

  const host = address.slice(at + 1).trim().replace(/\.+$/, '').toLowerCase()
  return domains.find((d) => host === d || host.endsWith('.' + d)) ?? null
}

type SortKey = keyof Pick<
  Row,
  'name' | 'recruiterEmail' | 'profileName' | 'emailCount' | 'lastContactedUtc' | 'daysAgo' | 'status'
>

const COLUMNS: { key: SortKey; label: string; numeric?: boolean }[] = [
  { key: 'name', label: 'Position' },
  { key: 'recruiterEmail', label: 'Recruiter' },
  { key: 'profileName', label: 'Profile' },
  { key: 'emailCount', label: 'Emails', numeric: true },
  { key: 'lastContactedUtc', label: 'Last contacted' },
  { key: 'daysAgo', label: 'Days ago', numeric: true },
  { key: 'status', label: 'Status' },
]

function ageTone(days: number | null): string {
  if (days === null) return 'pill-danger'
  if (days <= 6) return 'pill-success'
  if (days <= 13) return ''
  return 'pill-warn'
}

function ageText(days: number | null): string {
  if (days === null) return 'never sent'
  if (days === 0) return 'today'
  if (days === 1) return '1 day'
  return `${days} days`
}

/**
 * Nulls are not "missing" here, they mean never contacted — which is the most urgent
 * state, not the least. Sorting them to the stale end keeps the default view honest.
 */
function sortValue(row: Row, key: SortKey): string | number {
  switch (key) {
    case 'emailCount':
      return row.emailCount
    case 'daysAgo':
      return row.daysAgo ?? Number.POSITIVE_INFINITY
    case 'lastContactedUtc':
      return row.lastContactedUtc ? new Date(row.lastContactedUtc).getTime() : 0
    default:
      return (row[key] ?? '').toString().toLowerCase()
  }
}

export function Positions() {
  const toast = useToast()
  const navigate = useNavigate()

  const [status, setStatus] = useState('Open')
  const [search, setSearch] = useState('')
  const [sortKey, setSortKey] = useState<SortKey>('daysAgo')
  const [sortDesc, setSortDesc] = useState(true)

  const [positions, setPositions] = useState<Position[] | null>(null)
  const [blockedDomains, setBlockedDomains] = useState<string[]>([])
  const [expanded, setExpanded] = useState<string | null>(null)
  const [emails, setEmails] = useState<Record<string, PositionEmail[]>>({})

  const [closing, setClosing] = useState<Position | null>(null)
  const [closingNote, setClosingNote] = useState('')
  const [renaming, setRenaming] = useState<Position | null>(null)
  const [newName, setNewName] = useState('')
  const [busy, setBusy] = useState(false)

  const load = useCallback(async () => {
    try {
      const query = status === 'All' ? '' : `?status=${status}`
      setPositions(await api<Position[]>(`/api/positions${query}`))
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not load positions.')
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [status])

  useEffect(() => {
    void load()
  }, [load])

  // Loaded so the table can say up front that a follow-up will be refused, rather than
  // letting the user write one and meet the error on send.
  useEffect(() => {
    void (async () => {
      try {
        setBlockedDomains((await api<BlockedDomain[]>('/api/blocked-domains')).map((d) => d.domain))
      } catch {
        // A badge is a courtesy; the server is what actually enforces this.
      }
    })()
  }, [])

  const rows = useMemo<Row[]>(() => {
    const withAge: Row[] = (positions ?? []).map((p) => ({
      ...p,
      daysAgo: daysSince(p.lastContactedUtc),
      blockedBy: blockedDomainFor(p.recruiterEmail, blockedDomains),
    }))

    const term = search.trim().toLowerCase()
    const filtered = term
      ? withAge.filter((row) =>
          [row.name, row.recruiterEmail, row.profileName, row.status, row.closingNote,
           ageText(row.daysAgo), row.blockedBy ? 'blocked' : null]
            .some((field) => (field ?? '').toString().toLowerCase().includes(term)),
        )
      : withAge

    return [...filtered].sort((a, b) => {
      const left = sortValue(a, sortKey)
      const right = sortValue(b, sortKey)
      if (left === right) return a.name.localeCompare(b.name)
      const result = left < right ? -1 : 1
      return sortDesc ? -result : result
    })
  }, [positions, blockedDomains, search, sortKey, sortDesc])

  function toggleSort(key: SortKey) {
    if (key === sortKey) {
      setSortDesc(!sortDesc)
      return
    }
    setSortKey(key)
    // Numbers and dates are most useful biggest-first; names read better A-Z.
    setSortDesc(key === 'daysAgo' || key === 'emailCount' || key === 'lastContactedUtc')
  }

  async function toggleEmails(position: Position) {
    if (expanded === position.id) {
      setExpanded(null)
      return
    }

    setExpanded(position.id)

    if (!emails[position.id]) {
      try {
        const list = await api<PositionEmail[]>(`/api/positions/${position.id}/emails`)
        setEmails((current) => ({ ...current, [position.id]: list }))
      } catch (problem) {
        toast.error(problem instanceof Error ? problem.message : 'Could not load the emails.')
      }
    }
  }

  async function close() {
    if (!closing) return
    setBusy(true)

    try {
      await api(`/api/positions/${closing.id}/close`, {
        method: 'POST',
        body: { note: closingNote || null },
      })
      toast.success(`"${closing.name}" closed.`)
      setClosing(null)
      setClosingNote('')
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not close the position.')
    } finally {
      setBusy(false)
    }
  }

  async function rename() {
    if (!renaming) return
    setBusy(true)

    try {
      await api(`/api/positions/${renaming.id}`, { method: 'PUT', body: { name: newName } })
      toast.success('Renamed.')
      setRenaming(null)
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not rename the position.')
    } finally {
      setBusy(false)
    }
  }

  // The first email is the clock that matters when closing, not the last.
  const daysSinceFirst = closing ? daysSince(closing.firstContactedUtc) : null
  const closingEarly = daysSinceFirst !== null && daysSinceFirst < 30

  return (
    <>
      <div className="page-head">
        <h1>Positions</h1>
        <p>
          Roles you are tracking. Click any column to sort — times are stored in UTC and shown in
          your timezone.
        </p>
      </div>

      <div className="row" style={{ marginBottom: '1rem', flexWrap: 'wrap' }}>
        <input
          type="search"
          placeholder="Search position, recruiter, profile…"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          style={{ maxWidth: 340 }}
        />
        <select value={status} onChange={(e) => setStatus(e.target.value)} style={{ maxWidth: 150 }}>
          <option value="Open">Open</option>
          <option value="Closed">Closed</option>
          <option value="All">All</option>
        </select>
        {positions && (
          <span className="small muted">
            {rows.length} of {positions.length}
          </span>
        )}
      </div>

      {positions === null ? (
        <div className="row"><div className="spinner" /> <span className="muted">Loading…</span></div>
      ) : rows.length === 0 ? (
        <div className="empty">
          <h3>{positions.length === 0 ? 'Nothing tracked yet' : 'No matches'}</h3>
          <p>
            {positions.length === 0
              ? 'Tick "Track this position" on the EmailAssist screen when you send, and the conversation shows up here.'
              : 'No position matches that search.'}
          </p>
        </div>
      ) : (
        <div className="card table-wrap">
          <table className="table">
            <thead>
              <tr>
                {COLUMNS.map((column) => (
                  <th
                    key={column.key}
                    className="sortable"
                    style={column.numeric ? { textAlign: 'right' } : undefined}
                    onClick={() => toggleSort(column.key)}
                    title={`Sort by ${column.label}`}
                  >
                    {column.label}
                    <span className="sort-arrow">
                      {sortKey === column.key ? (sortDesc ? '▼' : '▲') : ''}
                    </span>
                  </th>
                ))}
                <th />
              </tr>
            </thead>

            <tbody>
              {rows.map((row) => (
                <Fragment key={row.id}>
                  <tr>
                    <td><strong>{row.name}</strong></td>
                    <td className="mono small">
                      {row.recruiterEmail}
                      {row.blockedBy && (
                        <div style={{ marginTop: '0.2rem' }}>
                          <span className="pill pill-danger" title={`${row.blockedBy} is on your blocked list`}>
                            Blocked
                          </span>
                        </div>
                      )}
                    </td>
                    <td className="small muted">{row.profileName ?? '—'}</td>
                    <td style={{ textAlign: 'right' }}>{row.emailCount}</td>
                    <td className="small muted nowrap">{formatDateTime(row.lastContactedUtc)}</td>
                    <td style={{ textAlign: 'right' }} className="nowrap">
                      <span className={`pill ${ageTone(row.daysAgo)}`}>{ageText(row.daysAgo)}</span>
                    </td>
                    <td>
                      {row.status === 'Closed'
                        ? <span className="pill" title={row.closingNote ?? undefined}>Closed</span>
                        : <span className="pill pill-accent">Open</span>}
                    </td>
                    <td>
                      <div className="row" style={{ gap: '0.3rem', justifyContent: 'flex-end' }}>
                        <button className="btn btn-sm btn-ghost" onClick={() => void toggleEmails(row)}>
                          {expanded === row.id ? 'Hide' : 'Emails'}
                        </button>
                        {row.status === 'Open' && (
                          <>
                            <button
                              className="btn btn-sm btn-primary"
                              disabled={Boolean(row.blockedBy)}
                              title={row.blockedBy ? `${row.blockedBy} is on your blocked list` : undefined}
                              onClick={() => navigate(`/app/compose?position=${row.id}`)}
                            >
                              Follow up
                            </button>
                            <button
                              className="btn btn-sm btn-ghost"
                              onClick={() => { setRenaming(row); setNewName(row.name) }}
                            >
                              Rename
                            </button>
                            <button
                              className="btn btn-sm btn-danger"
                              onClick={() => { setClosing(row); setClosingNote('') }}
                            >
                              Close
                            </button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>

                  {expanded === row.id && (
                    <tr>
                      <td colSpan={COLUMNS.length + 1} style={{ background: 'var(--surface-2)' }}>
                        {!emails[row.id] ? (
                          <div className="row"><div className="spinner" /></div>
                        ) : emails[row.id].length === 0 ? (
                          <div className="muted small">No emails recorded.</div>
                        ) : (
                          <table className="table" style={{ margin: 0 }}>
                            <thead>
                              <tr><th>Sent</th><th>Subject</th><th>Template</th><th>Status</th></tr>
                            </thead>
                            <tbody>
                              {emails[row.id].map((email) => (
                                <tr key={email.id}>
                                  <td className="small muted nowrap">{formatDateTime(email.sentUtc)}</td>
                                  <td>
                                    {email.subject}
                                    <div className="row small" style={{ gap: '0.3rem', marginTop: '0.25rem' }}>
                                      {email.wasEdited && <span className="pill pill-warn">Edited</span>}
                                      {email.hadResume && <span className="pill">Resume</span>}
                                    </div>
                                  </td>
                                  <td className="small muted">{email.templateName}</td>
                                  <td>
                                    {email.status === 'Sent'
                                      ? <span className="pill pill-success">Sent</span>
                                      : <span className="pill pill-danger" title={email.errorMessage ?? undefined}>Failed</span>}
                                  </td>
                                </tr>
                              ))}
                            </tbody>
                          </table>
                        )}
                      </td>
                    </tr>
                  )}
                </Fragment>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {closing && (
        <Modal
          title={`Close "${closing.name}"?`}
          onClose={() => setClosing(null)}
          footer={
            <>
              <button className="btn btn-ghost" onClick={() => setClosing(null)}>Cancel</button>
              <button className="btn btn-danger" onClick={() => void close()} disabled={busy}>
                {busy ? 'Closing…' : 'Close position'}
              </button>
            </>
          }
        >
          {closingEarly && (
            <div className="notice notice-warn" style={{ marginBottom: '0.9rem' }}>
              <strong>
                It has only been {daysSinceFirst} day{daysSinceFirst === 1 ? '' : 's'} since your
                first email.
              </strong>{' '}
              Recruiters often take weeks. Consider following up before closing — most replies come
              after the second or third contact.
            </div>
          )}

          <div className="field">
            <label htmlFor="closing-note">Why are you closing it? (optional)</label>
            <input
              id="closing-note"
              type="text"
              maxLength={500}
              value={closingNote}
              onChange={(e) => setClosingNote(e.target.value)}
              placeholder="Filled, no response, not a fit…"
              autoFocus
            />
            <div className="hint">Kept with the position, and searchable, so you can see later how it ended.</div>
          </div>
        </Modal>
      )}

      {renaming && (
        <Modal
          title="Rename position"
          onClose={() => setRenaming(null)}
          footer={
            <>
              <button className="btn btn-ghost" onClick={() => setRenaming(null)}>Cancel</button>
              <button className="btn btn-primary" onClick={() => void rename()} disabled={busy || !newName.trim()}>
                {busy ? 'Saving…' : 'Save'}
              </button>
            </>
          }
        >
          <div className="field">
            <label htmlFor="position-name">Position name</label>
            <input
              id="position-name"
              type="text"
              maxLength={200}
              value={newName}
              onChange={(e) => setNewName(e.target.value)}
              autoFocus
            />
            <div className="hint">
              The recruiter address stays as it is — changing it would orphan the emails already
              recorded here.
            </div>
          </div>
        </Modal>
      )}
    </>
  )
}
