export function LogoMark({ size = 34 }: { size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 48 48" role="img" aria-label="PitchDesk">
      <defs>
        <linearGradient id="pd-mark" x1="0" y1="1" x2="1" y2="0">
          <stop offset="0" stopColor="#4F46E5" />
          <stop offset="1" stopColor="#06B6D4" />
        </linearGradient>
      </defs>
      <rect width="48" height="48" rx="12" fill="url(#pd-mark)" />
      <path
        d="M11 33 L20 24 L26 30 L36 18"
        fill="none"
        stroke="#fff"
        strokeWidth="3.4"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
      <path
        d="M29.5 17.5 H37 V25"
        fill="none"
        stroke="#fff"
        strokeWidth="3.4"
        strokeLinecap="round"
        strokeLinejoin="round"
      />
    </svg>
  )
}

export function Logo({ size = 34 }: { size?: number }) {
  return (
    <div className="row" style={{ gap: '0.6rem' }}>
      <LogoMark size={size} />
      <span style={{ fontWeight: 700, fontSize: '1.12rem', letterSpacing: '-0.02em' }}>PitchDesk</span>
    </div>
  )
}
