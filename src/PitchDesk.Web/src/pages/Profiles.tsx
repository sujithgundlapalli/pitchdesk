import { useEffect, useRef, useState } from 'react'
import { api, ApiError, downloadFile, uploadFile } from '../api/client'
import { formatDate } from '../api/datetime'
import type { Profile } from '../api/types'
import { Modal } from '../components/Modal'
import { useToast } from '../components/Toast'

function formatSize(bytes: number | null): string {
  if (!bytes) return ''
  return bytes < 1024 * 1024 ? `${Math.round(bytes / 1024)} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`
}

export function Profiles() {
  const toast = useToast()
  const [profiles, setProfiles] = useState<Profile[] | null>(null)
  const [editing, setEditing] = useState<Profile | 'new' | null>(null)
  const [name, setName] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [uploadingFor, setUploadingFor] = useState<string | null>(null)
  const fileInput = useRef<HTMLInputElement>(null)

  async function load() {
    try {
      setProfiles(await api<Profile[]>('/api/profiles'))
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not load profiles.')
    }
  }

  useEffect(() => {
    void load()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  function open(profile: Profile | 'new') {
    setEditing(profile)
    setName(profile === 'new' ? '' : profile.name)
    setError(null)
  }

  async function save() {
    setBusy(true)
    setError(null)

    try {
      if (editing === 'new') {
        await api('/api/profiles', { method: 'POST', body: { name } })
        toast.success(`Profile "${name}" created.`)
      } else if (editing) {
        await api(`/api/profiles/${editing.id}`, { method: 'PUT', body: { name } })
        toast.success('Profile renamed.')
      }
      setEditing(null)
      await load()
    } catch (problem) {
      setError(problem instanceof ApiError ? problem.message : 'Could not save the profile.')
    } finally {
      setBusy(false)
    }
  }

  async function remove(profile: Profile) {
    const warning = profile.templateCount > 0
      ? `Delete "${profile.name}"? Its ${profile.templateCount} template(s) and resume go with it.`
      : `Delete "${profile.name}"?`

    if (!window.confirm(warning)) return

    try {
      await api(`/api/profiles/${profile.id}`, { method: 'DELETE' })
      toast.success('Profile deleted.')
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not delete the profile.')
    }
  }

  function pickResume(profileId: string) {
    setUploadingFor(profileId)
    fileInput.current?.click()
  }

  async function onFileChosen() {
    const file = fileInput.current?.files?.[0]
    if (!file || !uploadingFor) return

    try {
      await uploadFile(`/api/profiles/${uploadingFor}/resume`, file)
      toast.success('Resume uploaded.')
      await load()
    } catch (problem) {
      toast.error(problem instanceof ApiError ? problem.message : 'Could not upload the resume.')
    } finally {
      if (fileInput.current) fileInput.current.value = ''
      setUploadingFor(null)
    }
  }

  async function makeDefault(profile: Profile) {
    try {
      await api(`/api/profiles/${profile.id}/default`, { method: 'POST' })
      toast.success(`"${profile.name}" is now your default profile.`)
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not set the default.')
    }
  }

  async function removeResume(profile: Profile) {
    if (!window.confirm(`Remove the resume from "${profile.name}"?`)) return

    try {
      await api(`/api/profiles/${profile.id}/resume`, { method: 'DELETE' })
      toast.success('Resume removed.')
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not remove the resume.')
    }
  }

  return (
    <>
      <div className="page-head row-between">
        <div>
          <h1>Profiles</h1>
          <p>A profile is a role you are applying for. It holds one resume and the templates you pitch it with.</p>
        </div>
        <button className="btn btn-primary" onClick={() => open('new')}>New profile</button>
      </div>

      <input ref={fileInput} type="file" accept=".pdf,.doc,.docx" style={{ display: 'none' }} onChange={() => void onFileChosen()} />

      {profiles === null ? (
        <div className="row"><div className="spinner" /> <span className="muted">Loading…</span></div>
      ) : profiles.length === 0 ? (
        <div className="empty">
          <h3>No profiles yet</h3>
          <p>Create one for the role you are chasing — "Senior .NET Engineer", say.</p>
          <button className="btn btn-primary" onClick={() => open('new')}>Create your first profile</button>
        </div>
      ) : (
        <div className="stack">
          {profiles.map((profile) => (
            <div key={profile.id} className="card card-pad row-between">
              <div>
                <div className="row" style={{ gap: '0.5rem' }}>
                  <h3>{profile.name}</h3>
                  {profile.isDefault && <span className="pill pill-accent">Default</span>}
                  <span className="pill">{profile.templateCount} template{profile.templateCount === 1 ? '' : 's'}</span>
                  {profile.hasResume
                    ? <span className="pill pill-success">Resume attached</span>
                    : <span className="pill pill-warn">No resume</span>}
                </div>
                {profile.hasResume && (
                  <div className="small muted" style={{ marginTop: '0.35rem' }}>
                    {profile.resumeFileName} · {formatSize(profile.resumeSizeBytes)} · updated{' '}
                    {formatDate(profile.resumeUpdatedUtc)}
                  </div>
                )}
              </div>

              <div className="row">
                {profile.hasResume && (
                  <button
                    className="btn btn-sm"
                    onClick={() => void downloadFile(`/api/profiles/${profile.id}/resume`, profile.resumeFileName ?? 'resume.pdf')}
                  >
                    Download
                  </button>
                )}
                <button className="btn btn-sm" onClick={() => pickResume(profile.id)}>
                  {profile.hasResume ? 'Replace resume' : 'Upload resume'}
                </button>
                {profile.hasResume && (
                  <button className="btn btn-sm btn-ghost" onClick={() => void removeResume(profile)}>Remove</button>
                )}
                {!profile.isDefault && (
                  <button className="btn btn-sm btn-ghost" onClick={() => void makeDefault(profile)}>
                    Make default
                  </button>
                )}
                <button className="btn btn-sm btn-ghost" onClick={() => open(profile)}>Rename</button>
                <button className="btn btn-sm btn-danger" onClick={() => void remove(profile)}>Delete</button>
              </div>
            </div>
          ))}
        </div>
      )}

      {editing && (
        <Modal
          title={editing === 'new' ? 'New profile' : 'Rename profile'}
          onClose={() => setEditing(null)}
          footer={
            <>
              <button className="btn btn-ghost" onClick={() => setEditing(null)}>Cancel</button>
              <button className="btn btn-primary" onClick={() => void save()} disabled={busy || !name.trim()}>
                {busy ? 'Saving…' : 'Save'}
              </button>
            </>
          }
        >
          <div className="field">
            <label htmlFor="profile-name">Role name</label>
            <input
              id="profile-name"
              type="text"
              value={name}
              maxLength={120}
              onChange={(e) => setName(e.target.value)}
              placeholder="Senior .NET Engineer"
              autoFocus
            />
            <div className="hint">This is what you pick on the EmailAssist screen, so name it the way you think of the role.</div>
          </div>
          {error && <div className="notice notice-error">{error}</div>}
        </Modal>
      )}
    </>
  )
}
