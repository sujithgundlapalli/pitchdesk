import { useCallback, useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api } from '../api/client'
import type { Position, PositionEmail } from '../api/types'
import { Modal } from '../components/Modal'
import { useToast } from '../components/Toast'

const DAY_MS = 86_400_000

function daysSince(iso: string | null): number | null {
  if (!iso) return null
  return Math.floor((Date.now() - new Date(iso).getTime()) / DAY_MS)
}

/** Stored in UTC, always shown in the viewer's own timezone. */
function localDateTime(iso: string | null): string {
  if (!iso) return '—'
  return new Date(iso).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' })
}

function ageLabel(iso: string | null): { text: string; tone: string } {
  const days = daysSince(iso)
  if (days === null) return { text: 'never sent', tone: 'pill-danger' }
  if (days === 0) return { text: 'today', tone: 'pill-success' }
  if (days === 1) return { text: 'yesterday', tone: 'pill-success' }
  if (days <= 6) return { text: `${days} days ago`, tone: 'pill-success' }
  if (days <= 13) return { text: `${days} days ago`, tone: '' }
  return { text: `${days} days ago`, tone: 'pill-warn' }
}

export function Positions() {
  const toast = useToast()
  const navigate = useNavigate()

  const [status, setStatus] = useState('Open')
  const [positions, setPositions] = useState<Position[] | null>(null)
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

  async function toggle(position: Position) {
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

  // Warn when closing early: the first email is the clock that matters, not the last.
  const daysSinceFirst = closing ? daysSince(closing.firstContactedUtc) : null
  const closingEarly = daysSinceFirst !== null && daysSinceFirst < 30

  return (
    <>
      <div className="page-head row-between">
        <div>
          <h1>Positions</h1>
          <p>Roles you are tracking, stalest first. Times are stored in UTC and shown in your timezone.</p>
        </div>
        <select value={status} onChange={(e) => setStatus(e.target.value)} style={{ maxWidth: 160 }}>
          <option value="Open">Open</option>
          <option value="Closed">Closed</option>
          <option value="All">All</option>
        </select>
      </div>

      {positions === null ? (
        <div className="row"><div className="spinner" /> <span className="muted">Loading…</span></div>
      ) : positions.length === 0 ? (
        <div className="empty">
          <h3>Nothing tracked yet</h3>
          <p>
            Tick <strong>Track this position</strong> on the EmailAssist screen when you send, and the
            conversation shows up here.
          </p>
        </div>
      ) : (
        <div className="stack">
          {positions.map((position) => {
            const age = ageLabel(position.lastContactedUtc)
            const isOpen = expanded === position.id
            const list = emails[position.id]

            return (
              <div key={position.id} className="card card-pad">
                <div className="row-between">
                  <div>
                    <div className="row" style={{ gap: '0.5rem' }}>
                      <h3>{position.name}</h3>
                      {position.status === 'Closed'
                        ? <span className="pill">Closed</span>
                        : <span className={`pill ${age.tone}`}>{age.text}</span>}
                    </div>
                    <div className="small muted" style={{ marginTop: '0.3rem' }}>
                      <span className="mono">{position.recruiterEmail}</span>
                      {position.profileName && <> · {position.profileName}</>}
                      {' · '}
                      {position.emailCount} email{position.emailCount === 1 ? '' : 's'}
                      {' · last '}
                      {localDateTime(position.lastContactedUtc)}
                    </div>
                    {position.closingNote && (
                      <div className="small muted" style={{ marginTop: '0.3rem' }}>
                        Closed: {position.closingNote}
                      </div>
                    )}
                  </div>

                  <div className="row">
                    <button className="btn btn-sm btn-ghost" onClick={() => void toggle(position)}>
                      {isOpen ? 'Hide emails' : 'Emails'}
                    </button>
                    {position.status === 'Open' && (
                      <>
                        <button
                          className="btn btn-sm btn-primary"
                          onClick={() => navigate(`/app/compose?position=${position.id}`)}
                        >
                          Follow up
                        </button>
                        <button
                          className="btn btn-sm btn-ghost"
                          onClick={() => { setRenaming(position); setNewName(position.name) }}
                        >
                          Rename
                        </button>
                        <button
                          className="btn btn-sm btn-danger"
                          onClick={() => { setClosing(position); setClosingNote('') }}
                        >
                          Close
                        </button>
                      </>
                    )}
                  </div>
                </div>

                {isOpen && (
                  <div style={{ marginTop: '0.9rem' }}>
                    {!list ? (
                      <div className="row"><div className="spinner" /></div>
                    ) : list.length === 0 ? (
                      <div className="muted small">No emails recorded.</div>
                    ) : (
                      <div className="table-wrap">
                        <table className="table">
                          <thead>
                            <tr><th>Sent</th><th>Subject</th><th>Template</th><th>Status</th></tr>
                          </thead>
                          <tbody>
                            {list.map((email) => (
                              <tr key={email.id}>
                                <td className="small muted nowrap">{localDateTime(email.sentUtc)}</td>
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
                      </div>
                    )}
                  </div>
                )}
              </div>
            )
          })}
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
              <strong>It has only been {daysSinceFirst} day{daysSinceFirst === 1 ? '' : 's'} since your
              first email.</strong> Recruiters often take weeks. Consider following up before closing —
              most replies come after the second or third contact.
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
            <div className="hint">Kept with the position so you can see later how it ended.</div>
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
              The recruiter address stays as it is — changing it would orphan the emails already recorded here.
            </div>
          </div>
        </Modal>
      )}
    </>
  )
}
