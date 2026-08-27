import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { api, ApiError } from '../api/client'
import { Logo } from '../components/Logo'

export function RequestAccess() {
  const [email, setEmail] = useState('')
  const [note, setNote] = useState('')
  const [website, setWebsite] = useState('') // honeypot
  const [busy, setBusy] = useState(false)
  const [done, setDone] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true)
    setError(null)

    try {
      await api('/api/public/access-requests', {
        method: 'POST',
        anonymous: true,
        body: { email, note: note || null, website: website || null },
      })
      setDone(true)
    } catch (problem) {
      if (problem instanceof ApiError && problem.status === 429) {
        setError('That is a lot of requests from one place. Try again in a little while.')
      } else {
        setError(problem instanceof Error ? problem.message : 'Something went wrong.')
      }
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="landing">
      <header className="landing-nav">
        <Link to="/" style={{ textDecoration: 'none', color: 'inherit' }}><Logo /></Link>
      </header>

      <div className="auth-panel card card-pad">
        {done ? (
          <>
            <h2>Request received</h2>
            <p className="muted" style={{ marginTop: '0.6rem' }}>
              The admin has been notified. You will get your username and password directly from
              them — PitchDesk will not email you a password.
            </p>
            <Link className="btn" to="/">Back to the home page</Link>
          </>
        ) : (
          <form onSubmit={submit}>
            <h2>Request access</h2>
            <p className="muted small" style={{ margin: '0.5rem 0 1.3rem' }}>
              PitchDesk is invite only. Leave your email and the admin will set up your account.
            </p>

            <div className="field">
              <label htmlFor="email">Your email address</label>
              <input
                id="email"
                type="email"
                required
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder="you@example.com"
                autoComplete="email"
              />
            </div>

            <div className="field">
              <label htmlFor="note">Anything the admin should know (optional)</label>
              <textarea
                id="note"
                value={note}
                onChange={(e) => setNote(e.target.value)}
                maxLength={1000}
                placeholder="Who you are, or who referred you."
              />
            </div>

            {/* Honeypot: hidden from people, irresistible to bots. */}
            <div style={{ position: 'absolute', left: '-9999px' }} aria-hidden="true">
              <label htmlFor="website">Website</label>
              <input id="website" type="text" tabIndex={-1} autoComplete="off" value={website} onChange={(e) => setWebsite(e.target.value)} />
            </div>

            {error && <div className="notice notice-error" style={{ marginBottom: '0.9rem' }}>{error}</div>}

            <button className="btn btn-primary" type="submit" disabled={busy || !email}>
              {busy ? 'Sending…' : 'Send request'}
            </button>
          </form>
        )}
      </div>
    </div>
  )
}
