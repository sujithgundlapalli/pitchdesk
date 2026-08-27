import { useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, ApiError } from '../api/client'
import type { Profile, Template } from '../api/types'
import { Modal } from '../components/Modal'
import { RichTextEditor } from '../components/RichTextEditor'
import { useToast } from '../components/Toast'

interface Draft {
  id: string | null
  profileId: string
  name: string
  subject: string
  bodyHtml: string
  isDefault: boolean
}

const emptyDraft = (profileId: string): Draft => ({
  id: null,
  profileId,
  name: '',
  subject: '',
  bodyHtml: '<p></p>',
  isDefault: false,
})

export function Templates() {
  const toast = useToast()
  const [profiles, setProfiles] = useState<Profile[]>([])
  const [templates, setTemplates] = useState<Template[] | null>(null)
  const [draft, setDraft] = useState<Draft | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)

  async function load() {
    try {
      const [loadedProfiles, loadedTemplates] = await Promise.all([
        api<Profile[]>('/api/profiles'),
        api<Template[]>('/api/templates'),
      ])
      setProfiles(loadedProfiles)
      setTemplates(loadedTemplates)
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not load templates.')
    }
  }

  useEffect(() => {
    void load()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  const grouped = useMemo(() => {
    const map = new Map<string, Template[]>()
    for (const template of templates ?? []) {
      const list = map.get(template.profileId) ?? []
      list.push(template)
      map.set(template.profileId, list)
    }
    return map
  }, [templates])

  async function save() {
    if (!draft) return
    setBusy(true)
    setError(null)

    const payload = {
      name: draft.name,
      subject: draft.subject,
      bodyHtml: draft.bodyHtml,
      isDefault: draft.isDefault,
    }

    try {
      if (draft.id) {
        await api(`/api/templates/${draft.id}`, { method: 'PUT', body: payload })
        toast.success('Template saved.')
      } else {
        await api(`/api/profiles/${draft.profileId}/templates`, { method: 'POST', body: payload })
        toast.success('Template created.')
      }
      setDraft(null)
      await load()
    } catch (problem) {
      setError(problem instanceof ApiError ? problem.message : 'Could not save the template.')
    } finally {
      setBusy(false)
    }
  }

  async function makeDefault(template: Template) {
    try {
      await api(`/api/templates/${template.id}/default`, { method: 'POST' })
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not set the default.')
    }
  }

  async function remove(template: Template) {
    if (!window.confirm(`Delete the template "${template.name}"?`)) return

    try {
      await api(`/api/templates/${template.id}`, { method: 'DELETE' })
      toast.success('Template deleted.')
      await load()
    } catch (problem) {
      toast.error(problem instanceof Error ? problem.message : 'Could not delete the template.')
    }
  }

  if (templates === null) {
    return <div className="row"><div className="spinner" /> <span className="muted">Loading…</span></div>
  }

  if (profiles.length === 0) {
    return (
      <>
        <div className="page-head"><h1>Templates</h1></div>
        <div className="empty">
          <h3>Create a profile first</h3>
          <p>Templates live under a profile, so there needs to be a role to attach them to.</p>
          <Link className="btn btn-primary" to="/app/profiles">Go to Profiles</Link>
        </div>
      </>
    )
  }

  return (
    <>
      <div className="page-head">
        <h1>Templates</h1>
        <p>The pitch you send for a role. One per profile is marked default and loads automatically on the EmailAssist screen.</p>
      </div>

      <div className="stack" style={{ gap: '1.6rem' }}>
        {profiles.map((profile) => {
          const list = grouped.get(profile.id) ?? []

          return (
            <section key={profile.id}>
              <div className="row-between" style={{ marginBottom: '0.6rem' }}>
                <div className="row" style={{ gap: '0.5rem' }}>
                  <h2>{profile.name}</h2>
                  {!profile.hasResume && <span className="pill pill-warn">No resume</span>}
                </div>
                <button className="btn btn-sm" onClick={() => setDraft(emptyDraft(profile.id))}>Add template</button>
              </div>

              {list.length === 0 ? (
                <div className="card card-pad muted small">
                  Nothing here yet. Add the email you would send when applying for this role.
                </div>
              ) : (
                <div className="stack">
                  {list.map((template) => (
                    <div key={template.id} className="card card-pad">
                      <div className="row-between">
                        <div className="row" style={{ gap: '0.5rem' }}>
                          <h3>{template.name}</h3>
                          {template.isDefault && <span className="pill pill-accent">Default</span>}
                        </div>
                        <div className="row">
                          {!template.isDefault && (
                            <button className="btn btn-sm btn-ghost" onClick={() => void makeDefault(template)}>
                              Make default
                            </button>
                          )}
                          <button
                            className="btn btn-sm"
                            onClick={() => setDraft({
                              id: template.id,
                              profileId: template.profileId,
                              name: template.name,
                              subject: template.subject,
                              bodyHtml: template.bodyHtml,
                              isDefault: template.isDefault,
                            })}
                          >
                            Edit
                          </button>
                          <button className="btn btn-sm btn-danger" onClick={() => void remove(template)}>Delete</button>
                        </div>
                      </div>

                      <div className="small muted" style={{ margin: '0.5rem 0 0.6rem' }}>
                        Subject: <strong style={{ color: 'var(--text)' }}>{template.subject}</strong>
                      </div>
                      <div className="preview" dangerouslySetInnerHTML={{ __html: template.bodyHtml }} />
                    </div>
                  ))}
                </div>
              )}
            </section>
          )
        })}
      </div>

      {draft && (
        <Modal
          title={draft.id ? 'Edit template' : 'New template'}
          onClose={() => setDraft(null)}
          footer={
            <>
              <button className="btn btn-ghost" onClick={() => setDraft(null)}>Cancel</button>
              <button
                className="btn btn-primary"
                onClick={() => void save()}
                disabled={busy || !draft.name.trim() || !draft.subject.trim()}
              >
                {busy ? 'Saving…' : 'Save template'}
              </button>
            </>
          }
        >
          <div className="field">
            <label htmlFor="template-name">Template name</label>
            <input
              id="template-name"
              type="text"
              maxLength={120}
              value={draft.name}
              onChange={(e) => setDraft({ ...draft, name: e.target.value })}
              placeholder="Initial outreach"
              autoFocus
            />
          </div>

          <div className="field">
            <label htmlFor="template-subject">Subject</label>
            <input
              id="template-subject"
              type="text"
              maxLength={300}
              value={draft.subject}
              onChange={(e) => setDraft({ ...draft, subject: e.target.value })}
              placeholder="Senior .NET Engineer — 8 years building payment systems"
            />
          </div>

          <div className="field">
            <label>Body</label>
            <RichTextEditor
              value={draft.bodyHtml}
              onChange={(html) => setDraft({ ...draft, bodyHtml: html })}
              placeholder="Write the pitch you would send for this role."
            />
            <div className="hint">
              You can tweak the wording for a single send later without changing what is saved here.
            </div>
          </div>

          <label className="check">
            <input
              type="checkbox"
              checked={draft.isDefault}
              onChange={(e) => setDraft({ ...draft, isDefault: e.target.checked })}
            />
            Use this as the default template for the profile
          </label>

          {error && <div className="notice notice-error" style={{ marginTop: '0.9rem' }}>{error}</div>}
        </Modal>
      )}
    </>
  )
}
