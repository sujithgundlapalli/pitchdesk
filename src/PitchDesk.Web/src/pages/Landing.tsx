import { Link } from 'react-router-dom'
import { HeroArt } from '../components/HeroArt'
import { Logo } from '../components/Logo'
import { IconLock, IconPaperclip, IconSend, IconTemplates } from '../components/Icons'
import { signIn } from '../auth/msal'

export function Landing() {
  return (
    <div className="landing">
      <header className="landing-nav">
        <Logo />
        <div className="row">
          <Link className="btn btn-ghost" to="/request-access">Request access</Link>
          <button className="btn btn-primary" onClick={() => void signIn()}>Sign in</button>
        </div>
      </header>

      <section className="hero">
        <div>
          <h1>
            Stop rewriting the same email.<br />
            <span className="gradient-text">Start sending better ones.</span>
          </h1>
          <p className="lede">
            PitchDesk keeps a pitch and a resume for every role you chase. Pick the role,
            paste the addresses, send — from your own inbox, in your own name.
          </p>
          <div className="hero-actions">
            <button className="btn btn-primary btn-lg" onClick={() => void signIn()}>Sign in</button>
            <Link className="btn btn-lg" to="/request-access">Request access</Link>
          </div>
          <p className="small muted" style={{ marginTop: '1.1rem' }}>
            Invite only. Ask for access and the admin sets you up.
          </p>
        </div>
        <HeroArt />
      </section>

      <section className="features">
        <div className="card card-pad feature">
          <div className="icon"><IconTemplates /></div>
          <h3>One profile per role</h3>
          <p>
            "Senior .NET Engineer" and "Data Engineer" are different pitches. Keep them apart,
            each with its own templates.
          </p>
        </div>
        <div className="card card-pad feature">
          <div className="icon"><IconPaperclip /></div>
          <h3>The right resume, always</h3>
          <p>
            Attach a resume to a profile once. Every email sent from that profile carries it —
            no more hunting through Downloads.
          </p>
        </div>
        <div className="card card-pad feature">
          <div className="icon"><IconSend /></div>
          <h3>Sent from your address</h3>
          <p>
            Mail goes out through your own mailbox, so replies land where you expect and it shows
            up in your Sent folder.
          </p>
        </div>
        <div className="card card-pad feature">
          <div className="icon"><IconLock /></div>
          <h3>Nothing sent twice</h3>
          <p>
            PitchDesk remembers who you contacted and warns you before you email the same
            recruiter a second time.
          </p>
        </div>
      </section>

      <section className="steps">
        <h2>How it works</h2>
        <div className="step-list">
          <div>
            <div className="step-num">1</div>
            <h3>Connect your email</h3>
            <p className="muted small">
              Add a Gmail App Password once. PitchDesk encrypts it and never shows it again.
            </p>
          </div>
          <div>
            <div className="step-num">2</div>
            <h3>Build a profile</h3>
            <p className="muted small">
              Name the role, upload the resume, write the pitch in a proper editor with links
              and formatting.
            </p>
          </div>
          <div>
            <div className="step-num">3</div>
            <h3>Send</h3>
            <p className="muted small">
              Paste addresses however you have them — commas, semicolons, one per line. Tweak
              the wording if you want. Send.
            </p>
          </div>
          <div>
            <div className="step-num">4</div>
            <h3>Keep track</h3>
            <p className="muted small">
              Every send is logged, so you always know who heard from you and when.
            </p>
          </div>
        </div>
      </section>

      <footer className="muted small" style={{ marginTop: '4.5rem', textAlign: 'center' }}>
        PitchDesk — built for people in the middle of a job search.
      </footer>
    </div>
  )
}
