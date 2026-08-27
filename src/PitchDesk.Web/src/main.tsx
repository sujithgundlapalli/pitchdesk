import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { App } from './App'
import { loadRuntimeConfig } from './auth/config'
import { createMsal } from './auth/msal'
import './styles.css'

const root = createRoot(document.getElementById('root')!)

/**
 * Entra settings come from the server at startup rather than being baked into the
 * bundle, so one container image works in any environment.
 */
async function bootstrap() {
  try {
    const config = await loadRuntimeConfig()

    if (!config.spaClientId || !config.authority) {
      root.render(<ConfigProblem />)
      return
    }

    await createMsal(config)
    root.render(
      <StrictMode>
        <App />
      </StrictMode>,
    )
  } catch (error) {
    console.error('PitchDesk failed to start', error)
    root.render(<ConfigProblem />)
  }
}

function ConfigProblem() {
  return (
    <div className="center-screen">
      <div className="card card-pad" style={{ maxWidth: 520 }}>
        <h2>PitchDesk is not configured yet</h2>
        <p className="muted">
          The server did not return valid Entra settings. Check that{' '}
          <span className="mono">Entra__Authority</span>, <span className="mono">Entra__Audience</span> and{' '}
          <span className="mono">Entra__SpaClientId</span> are set on the container app, then reload.
        </p>
      </div>
    </div>
  )
}

void bootstrap()
