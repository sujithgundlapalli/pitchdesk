import { useEffect, useState } from 'react'
import { api } from '../api/client'
import { formatDate } from '../api/datetime'
import type { BlockedDomain, BlockedDomainAddResult } from '../api/types'
import { useToast } from '../components/Toast'

export function BlockedDomains() {
  const toast = useToast()
  const [rows, setRows] = useState<BlockedDomain[] | null>(null)
  const [draft, setDraft] = useState('')
  const [note, setNote] = useState('')
  const [busy, setBusy] = useState(false)
  const [rejected, setRejected] = useState<string[]>([])

  async function load() {
    try {
      setRows(await api<BlockedDomain[]>('/api/blocked-domains'))
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not load your blocked domains.')
    }
  }

  useEffect(() => {
    void load()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  async function add() {
    if (!draft.trim()) return
    setBusy(true)
    setRejected([])

    try {
      const result = await api<BlockedDomainAddResult>('/api/blocked-domains', {
        method: 'POST',
        body: { domains: draft, note: note.trim() || null },
      })

      setRejected(result.rejected)

      if (result.added.length > 0) {
        toast.success(
          result.added.length === 1
            ? `Blocked ${result.added[0].domain}.`
            : `Blocked ${result.added.length} domains.`,
        )
        setDraft('')
        setNote('')
      } else if (result.rejected.length === 0) {
        toast.show('Already on the list.')
      }

      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not save that.')
    } finally {
      setBusy(false)
    }
  }

  async function remove(row: BlockedDomain) {
    try {
      await api(`/api/blocked-domains/${row.id}`, { method: 'DELETE' })
      toast.success(`${row.domain} unblocked.`)
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not remove that.')
    }
  }

  return (
    <>
      <div className="page-head">
        <h1>Blocked domains</h1>
        <p>
          Addresses at these domains are never sent to — from any profile, any template, any
          position, any sender address. The send button stays disabled while a blocked recipient is
          in the list.
        </p>
      </div>

      <div className="card card-pad stack" style={{ marginBottom: '1.2rem' }}>
        <div className="field">
          <label htmlFor="domains">Add domains</label>
          <textarea
            id="domains"
            placeholder={'acme.com\nrecruiters.example.org'}
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
            style={{ minHeight: 76 }}
          />
          <div className="hint">
            One per line, or separated by commas. A whole address or a careers URL works too — the
            domain is taken out of it. Blocking a domain also blocks its subdomains.
          </div>
        </div>

        <div className="field">
          <label htmlFor="note">Note (optional)</label>
          <input
            id="note"
            placeholder="Why — so this still makes sense in six months"
            value={note}
            onChange={(e) => setNote(e.target.value)}
            maxLength={300}
          />
        </div>

        {rejected.length > 0 && (
          <div className="notice notice-warn">
            <strong>Not recognised as domains:</strong> {rejected.join(', ')}
          </div>
        )}

        <div>
          <button className="btn btn-primary" disabled={busy || !draft.trim()} onClick={() => void add()}>
            {busy ? 'Saving…' : 'Block'}
          </button>
        </div>
      </div>

      {rows === null ? (
        <div className="row"><div className="spinner" /> <span className="muted">Loading…</span></div>
      ) : rows.length === 0 ? (
        <div className="empty">
          <h3>Nothing blocked</h3>
          <p>Add a domain above and it will apply everywhere you send from.</p>
        </div>
      ) : (
        <div className="card table-wrap">
          <table className="table">
            <thead>
              <tr>
                <th>Domain</th>
                <th>Note</th>
                <th>Blocked on</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr key={row.id}>
                  <td className="mono">{row.domain}</td>
                  <td className="small muted">{row.note || '—'}</td>
                  <td className="nowrap small muted">{formatDate(row.createdUtc)}</td>
                  <td style={{ textAlign: 'right' }}>
                    <button className="btn btn-sm btn-ghost" onClick={() => void remove(row)}>Unblock</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  )
}
