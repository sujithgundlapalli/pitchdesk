import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router-dom'
import { api, ApiError } from '../api/client'
import { formatDate } from '../api/datetime'
import type { EmailAccount, Position, Profile, SendPreflight, SendResult, Template } from '../api/types'
import { RichTextEditor } from '../components/RichTextEditor'
import { useToast } from '../components/Toast'

export function Compose() {
  const toast = useToast()
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const followUpId = searchParams.get('position')

  const [accounts, setAccounts] = useState<EmailAccount[]>([])
  const [profiles, setProfiles] = useState<Profile[]>([])
  const [templates, setTemplates] = useState<Template[]>([])
  const [loading, setLoading] = useState(true)

  const [accountId, setAccountId] = useState('')
  const [profileId, setProfileId] = useState('')
  const [templateId, setTemplateId] = useState('')

  const [to, setTo] = useState('')
  const [cc, setCc] = useState('')
  const [bcc, setBcc] = useState('')
  const [subject, setSubject] = useState('')
  const [body, setBody] = useState('<p></p>')
  const [attachResume, setAttachResume] = useState(true)

  const [preflight, setPreflight] = useState<SendPreflight | null>(null)
  const [sending, setSending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [result, setResult] = useState<SendResult | null>(null)

  // Set when the user has been shown the duplicate warning and pressed send anyway.
  const [duplicatesAcknowledged, setDuplicatesAcknowledged] = useState(false)

  // Position tracking. followUp is set when arriving from the Positions tab; the id travels
  // in the URL rather than router state so a refresh does not lose it.
  const [openPositions, setOpenPositions] = useState<Position[]>([])
  const [followUp, setFollowUp] = useState<Position | null>(null)
  const [needsFollowUp, setNeedsFollowUp] = useState(false)
  const [positionName, setPositionName] = useState('')

  useEffect(() => {
    void (async () => {
      try {
        const [loadedAccounts, loadedProfiles, loadedTemplates, loadedPositions] = await Promise.all([
          api<EmailAccount[]>('/api/email-accounts'),
          api<Profile[]>('/api/profiles'),
          api<Template[]>('/api/templates'),
          api<Position[]>('/api/positions?status=Open'),
        ])

        setAccounts(loadedAccounts)
        setProfiles(loadedProfiles)
        setTemplates(loadedTemplates)
        setOpenPositions(loadedPositions)

        setAccountId(loadedAccounts.find((a) => a.isDefault)?.id ?? loadedAccounts[0]?.id ?? '')

        const tracked = followUpId ? loadedPositions.find((p) => p.id === followUpId) ?? null : null

        if (followUpId && !tracked) {
          toast.error('That position is closed or no longer exists.')
          navigate('/app/compose', { replace: true })
        }

        setFollowUp(tracked)

        if (tracked) {
          setTo(tracked.recruiterEmail)
          setProfileId(tracked.profileId ?? loadedProfiles.find((p) => p.isDefault)?.id ?? loadedProfiles[0]?.id ?? '')
        } else {
          setProfileId(loadedProfiles.find((p) => p.isDefault)?.id ?? loadedProfiles[0]?.id ?? '')
        }
      } catch (problem) {
        toast.error(problem instanceof Error ? problem.message : 'Could not load the compose screen.')
      } finally {
        setLoading(false)
      }
    })()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  const profile = useMemo(() => profiles.find((p) => p.id === profileId), [profiles, profileId])

  // Free-text position names fragment fast ("BA Contract" vs "Business Analyst Contract"),
  // and the tracker then quietly lies about your cadence. Offer what already exists.
  const nameSuggestions = useMemo(() => {
    const recipient = to.trim().toLowerCase()
    if (!recipient) return []
    return openPositions
      .filter((p) => p.recruiterEmail.toLowerCase() === recipient)
      .map((p) => p.name)
  }, [openPositions, to])

  const profileTemplates = useMemo(
    () => templates.filter((t) => t.profileId === profileId),
    [templates, profileId],
  )

  // Switching profile picks that profile's default template and loads it.
  useEffect(() => {
    const preferred = profileTemplates.find((t) => t.isDefault) ?? profileTemplates[0]
    setTemplateId(preferred?.id ?? '')
  }, [profileTemplates])

  useEffect(() => {
    const template = templates.find((t) => t.id === templateId)
    if (template) {
      setSubject(template.subject)
      setBody(template.bodyHtml)
    }
  }, [templateId, templates])

  useEffect(() => {
    setAttachResume(Boolean(profile?.hasResume))
  }, [profile])

  // Preflight runs as the recipient boxes settle, not on every keystroke.
  const preflightTimer = useRef<number | null>(null)

  const runPreflight = useCallback(() => {
    if (!accountId || (!to.trim() && !cc.trim() && !bcc.trim())) {
      setPreflight(null)
      return
    }

    void (async () => {
      try {
        setPreflight(await api<SendPreflight>('/api/send/preflight', {
          method: 'POST',
          body: { emailAccountId: accountId, to, cc: cc || null, bcc: bcc || null },
        }))
      } catch {
        setPreflight(null)
      }
    })()
  }, [accountId, to, cc, bcc])

  useEffect(() => {
    if (preflightTimer.current) window.clearTimeout(preflightTimer.current)
    preflightTimer.current = window.setTimeout(runPreflight, 450)
    return () => {
      if (preflightTimer.current) window.clearTimeout(preflightTimer.current)
    }
  }, [runPreflight])

  useEffect(() => {
    setDuplicatesAcknowledged(false)
  }, [to, cc, bcc])

  // A follow-up is deliberately a repeat contact, so the duplicate gate must not fire -
  // otherwise every single follow-up would need two clicks for no reason.
  const hasUnacknowledgedDuplicates =
    !followUp && (preflight?.duplicates.length ?? 0) > 0 && !duplicatesAcknowledged

  const canSend =
    Boolean(accountId) &&
    Boolean(profileId) &&
    Boolean(subject.trim()) &&
    (!needsFollowUp || Boolean(positionName.trim())) &&
    (preflight?.validAddresses.length ?? 0) > 0 &&
    (preflight?.invalidAddresses.length ?? 0) === 0 &&
    !preflight?.overCap &&
    !sending

  async function send() {
    if (hasUnacknowledgedDuplicates) {
      setDuplicatesAcknowledged(true)
      toast.show('Some of these people have heard from you recently. Press send again to go ahead.')
      return
    }

    setSending(true)
    setError(null)
    setResult(null)

    try {
      const response = await api<SendResult>('/api/send', {
        method: 'POST',
        body: {
          emailAccountId: accountId,
          profileId,
          templateId: templateId || null,
          to,
          cc: cc || null,
          bcc: bcc || null,
          subject,
          bodyHtml: body,
          attachResume,
          confirmedDuplicates: duplicatesAcknowledged || (preflight?.duplicates.length ?? 0) === 0,
          positionId: followUp?.id ?? null,
          needsFollowUp,
          positionName: needsFollowUp ? positionName.trim() : null,
        },
      })

      setResult(response)

      if (response.failed === 0) {
        toast.success(`Sent ${response.sent} email${response.sent === 1 ? '' : 's'}.`)

        if (!followUp) {
          setTo('')
          setCc('')
          setBcc('')
          setPreflight(null)
          setNeedsFollowUp(false)
          setPositionName('')
        }
      } else {
        toast.error(`${response.sent} sent, ${response.failed} failed. Details below.`)
      }
    } catch (problem) {
      setError(problem instanceof ApiError ? problem.message : 'The email could not be sent.')
    } finally {
      setSending(false)
    }
  }

  if (loading) {
    return <div className="row"><div className="spinner" /> <span className="muted">Loading…</span></div>
  }

  if (accounts.length === 0 || profiles.length === 0) {
    return (
      <>
        <div className="page-head"><h1>EmailAssist</h1></div>
        <div className="empty">
          <h3>Two things first</h3>
          <p>
            You need {accounts.length === 0 && 'a sender email address'}
            {accounts.length === 0 && profiles.length === 0 && ' and '}
            {profiles.length === 0 && 'a profile'} before you can send anything.
          </p>
          <div className="row" style={{ justifyContent: 'center' }}>
            {accounts.length === 0 && <Link className="btn btn-primary" to="/app/senders">Add a sender email</Link>}
            {profiles.length === 0 && <Link className="btn" to="/app/profiles">Create a profile</Link>}
          </div>
        </div>
      </>
    )
  }

  return (
    <>
      <div className="page-head">
        <h1>{followUp ? 'Follow up' : 'EmailAssist'}</h1>
        <p>
          {followUp
            ? 'Everything is editable except the recipient and the position — this send is recorded against that conversation.'
            : 'Pick who it comes from, which role you are pitching, and who it goes to.'}
        </p>
      </div>

      {followUp && (
        <div className="notice notice-info row-between" style={{ marginBottom: '1rem' }}>
          <span>
            Following up on <strong>{followUp.name}</strong> with{' '}
            <span className="mono">{followUp.recruiterEmail}</span> ·{' '}
            {followUp.emailCount} email{followUp.emailCount === 1 ? '' : 's'} so far. It will thread
            into the existing conversation.
          </span>
          <button className="btn btn-sm btn-ghost" onClick={() => navigate('/app/compose')}>
            Cancel follow-up
          </button>
        </div>
      )}

      <div className="card card-pad stack">
        <div className="compose-bar">
          <div className="row small" style={{ flexWrap: 'wrap', gap: '0.4rem' }}>
            {preflight ? (
              <>
                <span className="pill pill-accent">
                  {preflight.recipientCount} recipient{preflight.recipientCount === 1 ? '' : 's'}
                </span>
                <span className="pill">{preflight.sentInLast24Hours} of {preflight.dailyCap} in 24h</span>
                {preflight.invalidAddresses.length > 0 && (
                  <span className="pill pill-danger">{preflight.invalidAddresses.length} invalid</span>
                )}
                {preflight.duplicates.length > 0 && !followUp && (
                  <span className="pill pill-warn">{preflight.duplicates.length} already contacted</span>
                )}
                {(followUp || needsFollowUp) && <span className="pill pill-accent">Tracked</span>}
              </>
            ) : (
              <span className="muted">Add recipients below to begin.</span>
            )}
          </div>

          <button className="btn btn-primary" onClick={() => void send()} disabled={!canSend}>
            {sending ? 'Sending…' : hasUnacknowledgedDuplicates ? 'Send anyway' : 'Send'}
          </button>
        </div>

        <div className="field-row">
          <div>
            <label htmlFor="from">From</label>
            <select id="from" value={accountId} onChange={(e) => setAccountId(e.target.value)}>
              {accounts.map((account) => (
                <option key={account.id} value={account.id}>
                  {account.displayName} &lt;{account.emailAddress}&gt;
                </option>
              ))}
            </select>
          </div>

          <div>
            <label htmlFor="profile">Profile</label>
            <select id="profile" value={profileId} onChange={(e) => setProfileId(e.target.value)}>
              {profiles.map((item) => (
                <option key={item.id} value={item.id}>{item.name}</option>
              ))}
            </select>
          </div>

          <div>
            <label htmlFor="template">Template</label>
            <select id="template" value={templateId} onChange={(e) => setTemplateId(e.target.value)}>
              {profileTemplates.length === 0 && <option value="">No templates for this profile</option>}
              {profileTemplates.map((template) => (
                <option key={template.id} value={template.id}>
                  {template.name}{template.isDefault ? ' (default)' : ''}
                </option>
              ))}
            </select>
          </div>
        </div>

        <div className="field-row">
          <div>
            <label htmlFor="to">To</label>
            <textarea
              id="to"
              value={to}
              onChange={(e) => setTo(e.target.value)}
              readOnly={Boolean(followUp)}
              placeholder="recruiter@company.com, hiring@other.com"
              style={{ minHeight: 66, opacity: followUp ? 0.7 : 1 }}
            />
          </div>
          <div>
            <label htmlFor="cc">Cc</label>
            <textarea id="cc" value={cc} onChange={(e) => setCc(e.target.value)} style={{ minHeight: 66 }} />
          </div>
          <div>
            <label htmlFor="bcc">Bcc</label>
            <textarea id="bcc" value={bcc} onChange={(e) => setBcc(e.target.value)} style={{ minHeight: 66 }} />
          </div>
        </div>
        <div className="hint" style={{ marginTop: '-0.5rem' }}>
          Commas, semicolons or one per line — all of them work. <strong>Each address in To gets its
          own separate email</strong>, so nobody sees who else you contacted. Cc and Bcc ride on the
          first one only.
        </div>

        {preflight && (
          <div className="stack" style={{ gap: '0.5rem' }}>
            <div className="row small" style={{ flexWrap: 'wrap' }}>
              <span className="pill pill-accent">{preflight.recipientCount} recipient{preflight.recipientCount === 1 ? '' : 's'}</span>
              <span className="pill">{preflight.sentInLast24Hours} of {preflight.dailyCap} sent in 24h</span>
            </div>

            {preflight.invalidAddresses.length > 0 && (
              <div className="notice notice-error">
                <strong>Not valid addresses:</strong> {preflight.invalidAddresses.join(', ')}
              </div>
            )}

            {preflight.overCap && (
              <div className="notice notice-error">
                This would push past the {preflight.dailyCap}-recipient daily cap for this address.
                Send fewer now, or use a different sender.
              </div>
            )}

            {preflight.duplicates.length > 0 && !followUp && (
              <div className="notice notice-warn">
                <strong>Already contacted:</strong>{' '}
                {preflight.duplicates.map((duplicate) => (
                  <span key={duplicate.address}>
                    {duplicate.address} ({formatDate(duplicate.lastSentUtc)}, {duplicate.profileName}){' '}
                  </span>
                ))}
                {duplicatesAcknowledged && <em> — acknowledged, sending anyway.</em>}
              </div>
            )}
          </div>
        )}

        <div>
          <label htmlFor="subject">Subject</label>
          <input id="subject" type="text" maxLength={300} value={subject} onChange={(e) => setSubject(e.target.value)} />
        </div>

        <div>
          <label>Body</label>
          <RichTextEditor value={body} onChange={setBody} placeholder="Your pitch" />
          <div className="hint">Edits here apply to this send only. The saved template stays as it is.</div>
        </div>

        {!followUp && (
          <div className="stack" style={{ gap: '0.5rem' }}>
            <label className="check">
              <input
                type="checkbox"
                checked={needsFollowUp}
                onChange={(e) => setNeedsFollowUp(e.target.checked)}
              />
              Track this position, so I can follow up later
            </label>

            {needsFollowUp && (
              <div>
                <label htmlFor="position-name">Position name</label>
                <input
                  id="position-name"
                  type="text"
                  maxLength={200}
                  list="position-suggestions"
                  value={positionName}
                  onChange={(e) => setPositionName(e.target.value)}
                  placeholder="Business Analyst — contract"
                />
                <datalist id="position-suggestions">
                  {nameSuggestions.map((name) => (
                    <option key={name} value={name} />
                  ))}
                </datalist>
                <div className="hint">
                  {nameSuggestions.length > 0
                    ? 'You already track positions with this recruiter — pick one to add to it, or type a new name.'
                    : 'Tracking needs exactly one recipient in To: a position is one recruiter offering one role.'}
                </div>
              </div>
            )}
          </div>
        )}

        <label className="check">
          <input
            type="checkbox"
            checked={attachResume}
            disabled={!profile?.hasResume}
            onChange={(e) => setAttachResume(e.target.checked)}
          />
          {profile?.hasResume
            ? <>Attach <strong>{profile.resumeFileName}</strong></>
            : <>No resume on this profile — <Link to="/app/profiles">upload one</Link></>}
        </label>

        {error && <div className="notice notice-error">{error}</div>}

        {result && (
          <div className={result.failed === 0 ? 'notice notice-success' : 'notice notice-warn'}>
            <strong>
              {result.sent} email{result.sent === 1 ? '' : 's'} sent
              {result.failed > 0 && `, ${result.failed} failed`}
            </strong>
            {result.hadResume && result.sent > 0 && ' — each with the resume attached'}. See your{' '}
            {followUp || needsFollowUp
              ? <Link to="/app/positions">positions</Link>
              : <Link to="/app/history">history</Link>}{' '}
            and your mailbox's Sent folder.

            {result.failures.length > 0 && (
              <ul style={{ margin: '0.5rem 0 0', paddingLeft: '1.2rem' }}>
                {result.failures.map((failure) => (
                  <li key={failure.address}>
                    <span className="mono">{failure.address}</span> — {failure.error}
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}

        <div className="small muted">
          {hasUnacknowledgedDuplicates
            ? 'Press send once to confirm the duplicates, again to go ahead.'
            : (preflight?.validAddresses.length ?? 0) > 3
              ? 'Sent one at a time with a short pause between each, so this takes a minute or two. Leave the page open.'
              : 'Send a copy to yourself first by putting your own address in To.'}
        </div>
      </div>
    </>
  )
}
