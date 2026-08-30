# PitchDesk

An outreach workspace for job seekers. Keep a pitch and a resume for every role you chase, and
send them from your own email address.

- **[docs/DESIGN.md](docs/DESIGN.md)** — why it is built this way: decisions, data model, auth, security
- **[docs/SETUP.md](docs/SETUP.md)** — how to build and run it: Entra, Azure SQL, Container Apps, Gmail,
  Azure DevOps, plus rebuild-from-nothing and every trap we hit
- **[docs/USER-GUIDE.md](docs/USER-GUIDE.md)** — hand this to a new user. Sign-in, connecting a Gmail
  account, profiles, templates, sending

```
PitchDesk.sln
Dockerfile                  multi-stage: SPA -> API -> runtime, one container
azure-pipelines.yml         build, migrate, deploy
src/PitchDesk.Api/          ASP.NET Core 10, minimal APIs, EF Core
src/PitchDesk.Web/          React 19 + TypeScript + Vite, served from wwwroot
docs/
```

---

## First-time setup

### 1. Create the initial EF migration

The repository ships without a `Migrations/` folder — generating it needs a NuGet restore, so it is
the first thing you run rather than something committed blind. **One command, once:**

```bash
dotnet tool install --global dotnet-ef
dotnet ef migrations add Initial --project src/PitchDesk.Api/PitchDesk.Api.csproj
```

Commit the generated `src/PitchDesk.Api/Migrations/` folder. From then on the pipeline applies
migrations automatically, and new schema changes follow the same pattern:

```bash
dotnet ef migrations add AddedSomething --project src/PitchDesk.Api/PitchDesk.Api.csproj
```

### 2. Configure local secrets

Never put these in `appsettings.json` — that file is committed.

```bash
cd src/PitchDesk.Api

dotnet user-secrets set "ConnectionStrings:Sql" "<your Azure SQL connection string>"
dotnet user-secrets set "Entra:Authority"      "https://pitchdesk.ciamlogin.com/<tenant-id>/v2.0"
dotnet user-secrets set "Entra:Audience"       "<API app registration client id>"
dotnet user-secrets set "Entra:SpaClientId"    "<SPA app registration client id>"
dotnet user-secrets set "Security:EncryptionKey" "$(openssl rand -base64 32)"
dotnet user-secrets set "AdminMail:AppPassword"  "<16-character Gmail App Password>"
```

On Windows PowerShell, generate the key with:

```powershell
$bytes = [byte[]]::new(32)
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[Convert]::ToBase64String($bytes)
```

Use that, not `Get-Random` — `Get-Random` is not a cryptographic RNG and must never seed a key.
`Create().GetBytes()` rather than `Fill()`, because Windows PowerShell 5.1 runs on .NET Framework,
which has no `Fill`.

### 3. Create the database

```bash
dotnet ef database update --project src/PitchDesk.Api/PitchDesk.Api.csproj
```

---

## Running locally

Two terminals:

```bash
# API on http://localhost:5080
dotnet run --project src/PitchDesk.Api

# SPA on http://localhost:5173, proxying /api to the API
cd src/PitchDesk.Web && npm install && npm run dev
```

Add `http://localhost:5173` as a redirect URI on the SPA app registration or sign-in will fail.

Build the whole thing the way the pipeline does:

```bash
docker build -t pitchdesk:local .
docker run --rm -p 8080:8080 \
  -e "ConnectionStrings__Sql=..." \
  -e "Entra__Authority=..." -e "Entra__Audience=..." -e "Entra__SpaClientId=..." \
  -e "Security__EncryptionKey=..." \
  pitchdesk:local
```

---

## How the pieces fit

**Auth.** Entra External ID hosts the sign-in page; the SPA gets a token through MSAL and sends it
as a bearer token. The API validates it and creates the local user row on first sign-in. Admin
rights come from the `Admin__Emails` configuration value, never from the database — so they cannot
be granted by editing data.

**Sending.** Each sender address stores its own SMTP credentials, AES-256-GCM encrypted with a key
that lives only in configuration. The plaintext is decrypted in memory at send time and never
returned by any endpoint or written to a log.

**Free-tier shape.** The container scales to zero and the database auto-pauses, so a first request
after a long idle can take up to about a minute. That is the price of running at $0; see
DESIGN.md §6.

---

## Things worth knowing before you change something

- `Security__EncryptionKey` must never change casually. If it does, every stored App Password
  becomes unreadable and each user has to re-enter theirs. Rotation procedure: SETUP.md §12.
- Migrations are applied by the pipeline, never on startup. Startup migration on a scale-to-zero
  host with more than one replica is a good way to corrupt a schema.
- `/healthz` deliberately does not touch the database. If it did, the container probe would keep
  waking the paused SQL instance and quietly burn the monthly free allowance.
- `SentEmail` stores no message body on purpose. If you add one, revisit the storage estimate in
  DESIGN.md §2.
