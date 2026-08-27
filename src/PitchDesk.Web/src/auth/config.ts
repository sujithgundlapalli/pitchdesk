export interface RuntimeConfig {
  authority: string
  audience: string
  spaClientId: string
  scope: string
}

let cached: RuntimeConfig | null = null

/** The server hands the SPA its Entra settings, so one image works in any environment. */
export async function loadRuntimeConfig(): Promise<RuntimeConfig> {
  if (cached) return cached

  const response = await fetch('/api/config')
  if (!response.ok) throw new Error('Could not load application configuration.')

  cached = (await response.json()) as RuntimeConfig
  return cached
}
