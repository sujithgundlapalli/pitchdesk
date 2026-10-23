const base = {
  fill: 'none',
  stroke: 'currentColor',
  strokeWidth: 1.8,
  strokeLinecap: 'round' as const,
  strokeLinejoin: 'round' as const,
}

export const IconProfiles = () => (
  <svg viewBox="0 0 24 24" {...base}><path d="M4 6h16M4 12h16M4 18h10" /></svg>
)
export const IconTemplates = () => (
  <svg viewBox="0 0 24 24" {...base}><rect x="4" y="3" width="16" height="18" rx="2" /><path d="M8 8h8M8 12h8M8 16h4" /></svg>
)
export const IconSend = () => (
  <svg viewBox="0 0 24 24" {...base}><path d="M21 3 10.5 13.5M21 3l-6.5 18-4-8-8-4L21 3z" /></svg>
)
export const IconHistory = () => (
  <svg viewBox="0 0 24 24" {...base}><path d="M3 12a9 9 0 1 0 3-6.7L3 8" /><path d="M3 3v5h5" /><path d="M12 7v5l3 2" /></svg>
)
export const IconMail = () => (
  <svg viewBox="0 0 24 24" {...base}><rect x="3" y="5" width="18" height="14" rx="2" /><path d="m3 7 9 6 9-6" /></svg>
)
export const IconShield = () => (
  <svg viewBox="0 0 24 24" {...base}><path d="M12 3l7 3v6c0 4.5-3 8-7 9-4-1-7-4.5-7-9V6l7-3z" /><path d="m9 12 2 2 4-4" /></svg>
)
export const IconLock = () => (
  <svg viewBox="0 0 24 24" {...base}><rect x="4" y="10" width="16" height="11" rx="2" /><path d="M8 10V7a4 4 0 0 1 8 0v3" /></svg>
)
export const IconPaperclip = () => (
  <svg viewBox="0 0 24 24" {...base}><path d="M21 11.5 12.5 20a5.5 5.5 0 0 1-7.8-7.8l8.5-8.5a3.7 3.7 0 0 1 5.2 5.2l-8.5 8.5a1.8 1.8 0 0 1-2.6-2.6l7.9-7.9" /></svg>
)

export const IconPositions = () => (
  <svg viewBox="0 0 24 24" {...base}><path d="M4 7h16v13H4z" /><path d="M9 7V5a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2v2" /><path d="M4 12h16" /></svg>
)

export const IconBlocked = () => (
  <svg viewBox="0 0 24 24" {...base}><circle cx="12" cy="12" r="9" /><path d="m5.6 5.6 12.8 12.8" /></svg>
)
