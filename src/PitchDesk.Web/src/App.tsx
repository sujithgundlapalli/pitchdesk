import { useEffect, useState } from 'react'
import { Navigate, Route, BrowserRouter as Router, Routes } from 'react-router-dom'
import { api, ApiError } from './api/client'
import type { Me } from './api/types'
import { getMsal, signIn, signOut } from './auth/msal'
import { Layout } from './components/Layout'
import { Logo } from './components/Logo'
import { ToastProvider } from './components/Toast'
import { Admin } from './pages/Admin'
import { BlockedDomains } from './pages/BlockedDomains'
import { Compose } from './pages/Compose'
import { History } from './pages/History'
import { Landing } from './pages/Landing'
import { Positions } from './pages/Positions'
import { Profiles } from './pages/Profiles'
import { RequestAccess } from './pages/RequestAccess'
import { Senders } from './pages/Senders'
import { Templates } from './pages/Templates'

type State =
  | { kind: 'loading' }
  | { kind: 'anonymous' }
  | { kind: 'signed-in'; me: Me }
  | { kind: 'blocked'; message: string }

export function App() {
  const [state, setState] = useState<State>({ kind: 'loading' })

  useEffect(() => {
    void (async () => {
      const accounts = getMsal().getAllAccounts()

      if (accounts.length === 0) {
        setState({ kind: 'anonymous' })
        return
      }

      try {
        setState({ kind: 'signed-in', me: await api<Me>('/api/me') })
      } catch (problem) {
        if (problem instanceof ApiError && problem.status === 403) {
          setState({ kind: 'blocked', message: problem.message })
        } else {
          setState({ kind: 'blocked', message: problem instanceof Error ? problem.message : 'Sign-in failed.' })
        }
      }
    })()
  }, [])

  if (state.kind === 'loading') {
    return (
      <div className="center-screen">
        <div className="stack" style={{ alignItems: 'center' }}>
          <Logo />
          <div className="spinner" />
        </div>
      </div>
    )
  }

  if (state.kind === 'blocked') {
    return (
      <div className="center-screen">
        <div className="card card-pad stack" style={{ maxWidth: 460 }}>
          <Logo />
          <h2>You are signed in, but not able to use PitchDesk</h2>
          <p className="muted">{state.message}</p>
          <button className="btn" onClick={() => void signOut()}>Sign out</button>
        </div>
      </div>
    )
  }

  return (
    <ToastProvider>
      <Router>
        <Routes>
          {state.kind === 'anonymous' ? (
            <>
              <Route path="/" element={<Landing />} />
              <Route path="/request-access" element={<RequestAccess />} />
              <Route path="/app/*" element={<SignInPrompt />} />
              <Route path="*" element={<Navigate to="/" replace />} />
            </>
          ) : (
            <>
              <Route path="/" element={<Navigate to="/app/compose" replace />} />
              <Route path="/request-access" element={<Navigate to="/app/compose" replace />} />
              <Route path="/app" element={<Layout me={state.me} />}>
                <Route index element={<Navigate to="/app/compose" replace />} />
                <Route path="compose" element={<Compose />} />
                <Route path="templates" element={<Templates />} />
                <Route path="profiles" element={<Profiles />} />
                <Route path="positions" element={<Positions />} />
                <Route path="history" element={<History />} />
                <Route path="senders" element={<Senders />} />
                <Route path="blocked-domains" element={<BlockedDomains />} />
                <Route
                  path="admin"
                  element={state.me.isAdmin ? <Admin /> : <Navigate to="/app/compose" replace />}
                />
              </Route>
              <Route path="*" element={<Navigate to="/app/compose" replace />} />
            </>
          )}
        </Routes>
      </Router>
    </ToastProvider>
  )
}

function SignInPrompt() {
  return (
    <div className="center-screen">
      <div className="card card-pad stack" style={{ maxWidth: 400, alignItems: 'center' }}>
        <Logo />
        <p className="muted">Sign in to reach your workspace.</p>
        <button className="btn btn-primary" onClick={() => void signIn()}>Sign in</button>
      </div>
    </div>
  )
}
