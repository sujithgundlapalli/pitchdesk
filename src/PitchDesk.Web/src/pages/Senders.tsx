import { useEffect, useState } from 'react'
import { api, ApiError } from '../api/client'
import { formatDateTime } from '../api/datetime'
import type { EmailAccount } from '../api/types'
import { Modal } from '../components/Modal'
import { useToast } from '../components/Toast'

interface Draft {
  id: string | null
  emailAddress: string
  displayName: string
  smtpHost: string
  smtpPort: number
  useStartTls: boolean
  smtpUsername: string
  appPassword: string
  isDefault: boolean
}

const blank: Draft = {
  id: null,
  emailAddress: '',
  displayName: '',
  smtpHost: 'smtp.gmail.com',
  smtpPort: 587,
  useStartTls: true,
  smtpUsername: '',
  appPassword: '',
  isDefault: false,
}

export function Senders() {
  const toast = useToast()
  const [accounts, setAccounts] = useState<EmailAccount[] | null>(null)
  const [draft, setDraft] = useState<Draft | null>(null)
  const [advanced, setAdvanced] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [verifying, setVerifying] = useState<string | null>(null)

  async function load() {
    try {
      setAccounts(await api<EmailAccount[]>('/api/email-accounts'))
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not load your sender addresses.')
    }
  }

  useEffect(() => {
    void load()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  async function save() {
    if (!draft) return
    setBusy(true)
    setError(null)

    const payload = {
      emailAddress: draft.emailAddress,
      displayName: draft.displayName,
      smtpHost: draft.smtpHost,
      smtpPort: draft.smtpPort,
      useStartTls: draft.useStartTls,
      smtpUsername: draft.smtpUsername || draft.emailAddress,
      appPassword: draft.appPassword || null,
      isDefault: draft.isDefault,
    }

    try {
      if (draft.id) {
        await api(`/api/email-accounts/${draft.id}`, { method: 'PUT', body: payload })
      } else {
        await api('/api/email-accounts', { method: 'POST', body: payload })
      }
      toast.success('Saved. Use "Test" to prove the credentials work.')
      setDraft(null)
      await load()
    } catch (problem) {
      setError(problem instanceof ApiError ? problem.message : 'Could not save the address.')
    } finally {
      setBusy(false)
    }
  }

  async function verify(account: EmailAccount) {
    setVerifying(account.id)
    try {
      const outcome = await api<{ ok: boolean; error?: string }>(
        `/api/email-accounts/${account.id}/verify`, { method: 'POST' })

      if (outcome.ok) {
        toast.success(`${account.emailAddress} connected successfully.`)
        await load()
      } else {
        toast.error(outcome.error ?? 'The mail server rejected the connection.')
      }
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not reach the mail server.')
    } finally {
      setVerifying(null)
    }
  }

  async function remove(account: EmailAccount) {
    if (!window.confirm(`Remove ${account.emailAddress}? Your sent history is kept.`)) return

    try {
      await api(`/api/email-accounts/${account.id}`, { method: 'DELETE' })
      toast.success('Address removed.')
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not remove the address.')
    }
  }

  async function makeDefault(account: EmailAccount) {
    try {
      await api(`/api/email-accounts/${account.id}/default`, { method: 'POST' })
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not set the default.')
    }
  }

  return (
    <>
      <div className="page-head row-between">
        <div>
          <h1>Sender emails</h1>
          <p>The addresses PitchDesk can send from. Each one needs its own App Password.</p>
        </div>
        <button className="btn btn-primary" onClick={() => { setDraft({ ...blank }); setAdvanced(false); setError(null) }}>
          Add address
        </button>
      </div>

      <div className="notice notice-info" style={{ marginBottom: '1.2rem' }}>
        <strong>Gmail needs an App Password, not your normal one.</strong> Turn on 2-Step Verification, then
        create one at <span className="mono">myaccount.google.com/apppasswords</span>. It is 16 characters and
        shown only once. PitchDesk encrypts it and never displays it again.
      </div>

      {accounts === null ? (
        <div className="row"><div className="spinner" /> <span className="muted">Loading…</span></div>
      ) : accounts.length === 0 ? (
        <div className="empty">
          <h3>No sender addresses yet</h3>
          <p>Add the mailbox you want your applications to come from.</p>
          <button className="btn btn-primary" onClick={() => setDraft({ ...blank })}>Add your first address</button>
        </div>
      ) : (
        <div className="stack">
          {accounts.map((account) => (
            <div key={account.id} className="card card-pad row-between">
              <div>
                <div className="row" style={{ gap: '0.5rem' }}>
                  <h3>{account.emailAddress}</h3>
                  {account.isDefault && <span className="pill pill-accent">Default</span>}
                  {account.lastVerifiedUtc
                    ? <span className="pill pill-success">Verified</span>
                    : <span className="pill pill-warn">Not tested</span>}
                </div>
                <div className="small muted" style={{ marginTop: '0.3rem' }}>
                  Shows as "{account.displayName}" · {account.smtpHost}:{account.smtpPort}
                  {account.lastVerifiedUtc && ` · last worked ${formatDateTime(account.lastVerifiedUtc)}`}
                </div>
              </div>

              <div className="row">
                <button className="btn btn-sm" disabled={verifying === account.id} onClick={() => void verify(account)}>
                  {verifying === account.id ? 'Testing…' : 'Test'}
                </button>
                {!account.isDefault && (
                  <button className="btn btn-sm btn-ghost" onClick={() => void makeDefault(account)}>Make default</button>
                )}
                <button
                  className="btn btn-sm btn-ghost"
                  onClick={() => {
                    setDraft({
                      id: account.id,
                      emailAddress: account.emailAddress,
                      displayName: account.displayName,
                      smtpHost: account.smtpHost,
                      smtpPort: account.smtpPort,
                      useStartTls: account.useStartTls,
                      smtpUsername: account.smtpUsername,
                      appPassword: '',
                      isDefault: account.isDefault,
                    })
                    setAdvanced(false)
                    setError(null)
                  }}
                >
                  Edit
                </button>
                <button className="btn btn-sm btn-danger" onClick={() => void remove(account)}>Remove</button>
              </div>
            </div>
          ))}
        </div>
      )}

      {draft && (
        <Modal
          title={draft.id ? 'Edit sender address' : 'Add sender address'}
          onClose={() => setDraft(null)}
          footer={
            <>
              <button className="btn btn-ghost" onClick={() => setDraft(null)}>Cancel</button>
              <button
                className="btn btn-primary"
                onClick={() => void save()}
                disabled={busy || !draft.emailAddress.trim() || !draft.displayName.trim() || (!draft.id && !draft.appPassword)}
              >
                {busy ? 'Saving…' : 'Save'}
              </button>
            </>
          }
        >
          <div className="field">
            <label htmlFor="address">Email address</label>
            <input
              id="address"
              type="email"
              value={draft.emailAddress}
              onChange={(e) => setDraft({ ...draft, emailAddress: e.target.value })}
              placeholder="you@gmail.com"
              autoFocus
            />
          </div>

          <div className="field">
            <label htmlFor="display">Display name</label>
            <input
              id="display"
              type="text"
              maxLength={200}
              value={draft.displayName}
              onChange={(e) => setDraft({ ...draft, displayName: e.target.value })}
              placeholder="Sujith Gundlapalli"
            />
            <div className="hint">What recipients see next to your address.</div>
          </div>

          <div className="field">
            <label htmlFor="password">App Password</label>
            <input
              id="password"
              type="password"
              autoComplete="new-password"
              value={draft.appPassword}
              onChange={(e) => setDraft({ ...draft, appPassword: e.target.value })}
              placeholder={draft.id ? 'Leave empty to keep the stored one' : 'abcd efgh ijkl mnop'}
            />
            <div className="hint">Spaces are fine — they get stripped.</div>
          </div>

          <button type="button" className="btn btn-ghost btn-sm" onClick={() => setAdvanced(!advanced)}>
            {advanced ? 'Hide' : 'Show'} SMTP settings
          </button>

          {advanced && (
            <div className="field-row" style={{ marginTop: '0.8rem' }}>
              <div>
                <label htmlFor="host">SMTP host</label>
                <input id="host" type="text" value={draft.smtpHost} onChange={(e) => setDraft({ ...draft, smtpHost: e.target.value })} />
              </div>
              <div>
                <label htmlFor="port">Port</label>
                <input
                  id="port"
                  type="number"
                  value={draft.smtpPort}
                  onChange={(e) => setDraft({ ...draft, smtpPort: Number(e.target.value) })}
                />
              </div>
              <div>
                <label htmlFor="username">Username</label>
                <input
                  id="username"
                  type="text"
                  value={draft.smtpUsername}
                  onChange={(e) => setDraft({ ...draft, smtpUsername: e.target.value })}
                  placeholder="Same as the address"
                />
              </div>
            </div>
          )}

          <label className="check" style={{ marginTop: '0.9rem' }}>
            <input type="checkbox" checked={draft.useStartTls} onChange={(e) => setDraft({ ...draft, useStartTls: e.target.checked })} />
            Use STARTTLS (correct for Gmail on port 587)
          </label>

          <label className="check" style={{ marginTop: '0.5rem' }}>
            <input type="checkbox" checked={draft.isDefault} onChange={(e) => setDraft({ ...draft, isDefault: e.target.checked })} />
            Make this my default sender
          </label>

          {error && <div className="notice notice-error" style={{ marginTop: '0.9rem' }}>{error}</div>}
        </Modal>
      )}
    </>
  )
}
