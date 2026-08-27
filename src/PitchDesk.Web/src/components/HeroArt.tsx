/**
 * The aspiration mark: three pitches stacked on a rising trajectory, with the
 * top one already in flight.
 */
export function HeroArt() {
  return (
    <svg className="hero-art" viewBox="0 0 460 380" role="img" aria-label="Applications rising toward an offer" style={{ width: '100%', height: 'auto' }}>
      <defs>
        <linearGradient id="hero-grad" x1="0" y1="1" x2="1" y2="0">
          <stop offset="0" stopColor="#4F46E5" />
          <stop offset="1" stopColor="#06B6D4" />
        </linearGradient>
        <linearGradient id="hero-fade" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0" stopColor="#4F46E5" stopOpacity="0.05" />
          <stop offset="1" stopColor="#06B6D4" stopOpacity="0.22" />
        </linearGradient>
      </defs>

      {/* trajectory */}
      <path d="M30 330 C 150 320, 240 250, 300 150 S 400 55, 430 40" fill="none"
            stroke="url(#hero-grad)" strokeWidth="2.5" strokeDasharray="7 8" opacity="0.55" strokeLinecap="round" />

      {/* stacked pitch cards */}
      <g>
        <rect x="34" y="248" width="168" height="94" rx="14" fill="url(#hero-fade)" stroke="currentColor" strokeOpacity="0.14" />
        <rect x="52" y="268" width="86" height="8" rx="4" fill="currentColor" opacity="0.28" />
        <rect x="52" y="288" width="128" height="7" rx="3.5" fill="currentColor" opacity="0.16" />
        <rect x="52" y="304" width="110" height="7" rx="3.5" fill="currentColor" opacity="0.16" />
        <rect x="52" y="320" width="64" height="7" rx="3.5" fill="currentColor" opacity="0.16" />
      </g>

      <g>
        <rect x="118" y="150" width="182" height="102" rx="14" fill="var(--surface)" stroke="currentColor" strokeOpacity="0.16" />
        <circle cx="142" cy="175" r="10" fill="url(#hero-grad)" opacity="0.9" />
        <rect x="160" y="170" width="74" height="8" rx="4" fill="currentColor" opacity="0.3" />
        <rect x="138" y="198" width="140" height="7" rx="3.5" fill="currentColor" opacity="0.16" />
        <rect x="138" y="214" width="118" height="7" rx="3.5" fill="currentColor" opacity="0.16" />
        <rect x="138" y="230" width="86" height="7" rx="3.5" fill="currentColor" opacity="0.16" />
      </g>

      {/* the one in flight */}
      <g transform="translate(276 44)">
        <rect x="0" y="0" width="150" height="92" rx="14" fill="var(--surface)" stroke="url(#hero-grad)" strokeWidth="2" />
        <path d="M22 44 L74 26 L56 74 L46 56 Z" fill="url(#hero-grad)" />
        <path d="M74 26 L46 56" stroke="var(--surface)" strokeWidth="2" strokeLinecap="round" />
        <rect x="88" y="38" width="44" height="7" rx="3.5" fill="currentColor" opacity="0.2" />
        <rect x="88" y="54" width="30" height="7" rx="3.5" fill="currentColor" opacity="0.14" />
      </g>

      {/* spark */}
      <g opacity="0.85">
        <path d="M414 158 l4 11 11 4 -11 4 -4 11 -4 -11 -11 -4 11 -4 z" fill="url(#hero-grad)" />
        <path d="M356 296 l3 8 8 3 -8 3 -3 8 -3 -8 -8 -3 8 -3 z" fill="url(#hero-grad)" opacity="0.6" />
      </g>
    </svg>
  )
}
