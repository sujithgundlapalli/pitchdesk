# PitchDesk — Build & Rebuild Runbook

Everything needed to stand this up from nothing, plus how to operate it once it is up. Written after
a successful deployment, not before one — every step below has been executed at least once, and §14
lists the traps that actually cost time.

For *why it is built this way*, see [DESIGN.md](DESIGN.md). This document is *how to build and run
it*.

Two vocabularies get confused constantly, so pin them down first:

- **Tenant admin** — you, signing in to `entra.microsoft.com` with your Azure account. Manages the
  directory.
- **App admin** — `myassistadmin@gmail.com`, an ordinary user account inside PitchDesk that the app
  grants extra screens to. Cannot administer Azure.

---

## 0 · Facts of record

Identifiers from the live deployment. Client and tenant IDs are not secrets — they appear in every
sign-in URL — so they are safe in this repo. **The subscription ID is deliberately not written
here**; see §15.

| Thing | Value |
|---|---|
| Entra external tenant ID | `9845e955-d33c-413c-af9c-bfb148285c41` |
| Tenant primary domain | `pitchdesk.onmicrosoft.com` |
| Authority | `https://pitchdesk.ciamlogin.com/9845e955-d33c-413c-af9c-bfb148285c41/v2.0` |
| API app registration (audience) | `13e95e9e-c7e5-40e1-9677-00cfcb028a60` |
| SPA app registration | `301be421-96c0-4cba-8fe0-d48f6db86956` |
| Sign-in user flow | `PitchDeskSignIn` |
| Resource group | `rg-pitchdesk` (Central US) |
| Container Apps environment | `pitchdeskenvironment` (Consumption) |
| Container app | `pitchdesk` |
| Live URL | `https://pitchdesk.nicehill-74420f39.centralus.azurecontainerapps.io` |
| SQL server / database | `sql-pitchdesk-5753107` / `pitchdesk` |
| SQL admin login | `myassistadmin@gmail.com` |
| Container image | `ghcr.io/sujithgundlapalli/pitchdesk` (public) |
| Source | `github.com/sujithgundlapalli/pitchdesk`, branch `main` |
| Pipelines | `dev.azure.com/GenCodes`, variable group `pitchdesk-prod` |

A rebuild produces a **new FQDN** (the `nicehill-74420f39` part is generated per environment). That
new URL must go back into the SPA app registration — see §8f.

---

## 1 · Gmail App Password

Needed once for `myassistadmin@gmail.com`, and once per sending address any user adds.

1. Sign in to the Google account → https://myaccount.google.com/security
2. Turn on **2-Step Verification**. App Passwords do not exist without it and the menu will not
   appear. There is no way around this.
3. https://myaccount.google.com/apppasswords → name it `PitchDesk` → **Create**
4. Copy the **16-character password**. Shown once. Spaces are cosmetic.

The admin one becomes `AdminMail__AppPassword` (§8). User ones are pasted into the app's *Sender
emails* screen and encrypted immediately.

Mail sent over SMTP still lands in that mailbox's **Sent** folder. Free Gmail caps around 500
recipients per day.

Optional Gmail filter so requests stand out — `from:myassistadmin@gmail.com subject:"PitchDesk
access request"` → label **PitchDesk**, never send to spam.

---

## 2 · Entra External ID tenant

1. https://entra.microsoft.com → **Identity → Overview → Manage tenants → + Create**
2. Tenant type **External**. Not Workforce — Workforce cannot use a Gmail address as a sign-in name
   and would force everyone onto `@…onmicrosoft.com` usernames.
3. Name `PitchDesk`, domain `pitchdesk`, and a country.
   **The domain prefix and country are permanent.** The country fixes data residency for good.
4. Link the pay-as-you-go subscription and resource group `rg-pitchdesk`. Required for billing even
   inside the free 50,000 MAU tier.
5. **Review + create.** A few minutes.

Move between directories with the **gear icon → Directories + subscriptions**. You will do this
constantly; work in the PitchDesk directory for §3–§5.

---

## 3 · App registrations

No client secrets anywhere. The SPA is a public client using PKCE, and the API only validates
tokens. See §4 for why nothing needs Graph access either.

### 3a · API
1. **Entra ID → App registrations → New registration**, name `PitchDesk API`, this directory only
2. **Expose an API → Add** next to Application ID URI → accept `api://<client-id>` → Save
3. **Add a scope**: `access_as_user`, admins and users, display name "Access PitchDesk as the
   signed-in user", **Enabled** → Add scope

Copy the **Application (client) ID** → `Entra__Audience`.

### 3b · SPA
1. **New registration**, name `PitchDesk Web`
2. **Authentication → Add a platform → Single-page application** → `http://localhost:5173`
3. **API permissions → Add a permission → My APIs → PitchDesk API → Delegated → access_as_user**
   → Add → then **Grant admin consent**, so no user ever sees a consent prompt

Copy the **Application (client) ID** → `Entra__SpaClientId`.

### 3c · User flow
**External Identities → User flows → New user flow**, name `PitchDeskSignIn`, identity provider
**Email with password** → Create → open it → **Applications → Add application → PitchDesk Web**.

---

## 4 · The approval gate

An External ID user flow lets anyone self-register by default. Microsoft only exposes the off switch
through a Graph `PATCH` on `identity/authenticationEventsFlows`, and **that call is blocked for a
personal Microsoft account acting as tenant admin** — external tenants restrict Microsoft's own
admin tooling, so Graph PowerShell and Graph Explorer both fail with **error 530035**.

So PitchDesk does not depend on that setting. **The app enforces its own allowlist**
(`CurrentUserAccessor`): a valid Entra token is not enough — the address must also be an *Approved*
access request, or listed in `Admin__Emails`. Anyone else gets a refusal and no account row.

This is the better arrangement regardless. Entra authenticates; PitchDesk authorises.

Nothing to configure. Two consequences:

- **Approve before they sign in.** Approving after a refused attempt works — they just retry.
- Self-registered strangers can still accumulate as unused directory accounts. Harmless. If you ever
  get a work account with tenant-admin rights, the Graph call above closes that too.

---

## 5 · The admin user

Also the procedure for every future user.

### Portal route
1. PitchDesk directory → **Entra ID → Users → New user → Create new external user**
2. **Sign-in method** Email, **Value** `myassistadmin@gmail.com`, **Display name** `Admin`
3. Copy the generated temporary password → **Review + create**

The account **must change its password at first sign-in**. That is Entra behaviour on
portal-created accounts, not a setting.

### Graph route — only if you need a password that works as-is
Requires `User.ReadWrite.All` and an account that can actually reach Graph in this tenant (see §4):

```http
POST https://graph.microsoft.com/v1.0/users
{
  "accountEnabled": true,
  "displayName": "Admin",
  "mailNickname": "admin",
  "userPrincipalName": "admin@pitchdesk.onmicrosoft.com",
  "identities": [
    { "signInType": "emailAddress", "issuer": "pitchdesk.onmicrosoft.com",
      "issuerAssignedId": "myassistadmin@gmail.com" }
  ],
  "passwordProfile": { "password": "<strong>", "forceChangePasswordNextSignIn": false }
}
```

Make sure the address is in `Admin__Emails` (§8) — that alone reveals the Admin tab.

---

## 6 · Azure SQL (free offer)

1. Portal → **SQL databases → Create**, resource group `rg-pitchdesk`, database `pitchdesk`
2. New server `sql-pitchdesk-<unique>`. Enable **SQL authentication** as well as Entra — the
   pipeline needs a plain connection string
3. **Compute + storage → Configure database → Apply offer** → confirm *General Purpose, Serverless,
   100,000 vCore seconds free per month*
4. Leave the exhausted-limit behaviour on **auto-pause**. Switching to continue-and-bill is
   **irreversible**
5. **Networking → Allow Azure services and resources to access this server = Yes**

Guardrails, worth the two minutes:

- Database → **Metrics** → `Free amount consumed` → **New alert rule** at 80% → email the admin
- Subscription → **Cost Management → Budgets** → $1/month with an alert, as a backstop

> **An `@` in the SQL admin login works but is a footgun.** Azure SQL has a legacy
> `User ID=user@servername` convention, so an email-shaped login can confuse connection-string
> parsing. `myassistadmin@gmail.com` was tested and connects fine. If you rebuild and want to avoid
> the question entirely, use `pitchdeskadmin` — **the login cannot be renamed after creation**, only
> the server recreated. Verify immediately via the portal's **Query editor** with `SELECT 1`.

---

## 7 · GitHub and the container registry

1. Repo `pitchdesk` under `github.com/sujithgundlapalli`, **public** (keeps ghcr and Actions free)
2. Push:

```bash
git init && git add . && git commit -m "PitchDesk initial commit"
git branch -M main
git remote add origin https://github.com/sujithgundlapalli/pitchdesk.git
git push -u origin main
```

3. **Personal access token (classic)** at https://github.com/settings/tokens →
   **Generate new token (classic)** → scope **`write:packages`** (which auto-ticks `read:packages`).

> **It must be a classic token.** GitHub's Container registry does not accept fine-grained tokens.
> A fine-grained token *logs in successfully* and then fails the push with
> `denied: permission_denied: The token provided does not match expected scopes.` Classic tokens
> start `ghp_`; fine-grained start `github_pat_`.

4. **After the first image is pushed**, GitHub → **Packages → pitchdesk → Package settings →
   Change visibility → Public.**

> Container Apps pulls anonymously. A private image gives you a green pipeline and a dead site —
> the deploy step succeeds and the revision then fails to start. Chicken-and-egg: you cannot set
> visibility until the package exists, so expect to make it public between the first and second
> deploy.

---

## 8 · Azure Container App

### 8a · Encryption key

```powershell
$bytes = [byte[]]::new(32)
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[Convert]::ToBase64String($bytes)
```

`Create().GetBytes()` rather than `Fill()` — Windows PowerShell 5.1 runs on .NET Framework, which
has no `Fill`. Never `Get-Random`; it is not a cryptographic RNG.

**Back this up next to the App Password.** It never changes — see §12.

### 8b · Create
Portal → **Container Apps → Create**, resource group `rg-pitchdesk`, name `pitchdesk`, region
matching SQL. New **Consumption** environment — do *not* add a dedicated workload profile, it has a
base charge. Quickstart image for now. Ingress **Enabled**, external, **target port 8080**.

### 8c · Secrets
**Settings → Secrets → Add**: `sql-connection`, `encryption-key`, `admin-mail-password`.

### 8d · Environment variables
**Containers → Edit and deploy →** the container → **Environment variables**.

Referencing secrets: `ConnectionStrings__Sql`, `Security__EncryptionKey`, `AdminMail__AppPassword`.

Plain values:

| Name | Value |
|---|---|
| `Entra__Authority` | `https://pitchdesk.ciamlogin.com/9845e955-d33c-413c-af9c-bfb148285c41/v2.0` |
| `Entra__Audience` | `13e95e9e-c7e5-40e1-9677-00cfcb028a60` |
| `Entra__SpaClientId` | `301be421-96c0-4cba-8fe0-d48f6db86956` |
| `Admin__Emails` | `myassistadmin@gmail.com` |
| `AdminMail__Host` / `AdminMail__Port` | `smtp.gmail.com` / `587` |
| `AdminMail__Address` | `myassistadmin@gmail.com` |
| `Send__DailyRecipientCap` | `400` |

**Double** underscores. Single ones silently do nothing.

### 8e · Ports and probes — the step that cost the most time

The quickstart template listens on port **80** and ships three TCP health probes hardcoded to **80**.
PitchDesk listens on **8080**. Changing the *ingress* target port does **not** touch the probes.

Symptom: every revision reaches `ActivationFailed`, traffic stays on the quickstart revision, and
the site serves *"Your container app is running with a Hello World image"* while `/healthz` and
`/api/config` both return 404. It reads like a broken deployment; it is a probe on the wrong port.

**Containers → Edit and deploy →** the container → **Health probes** → set all three to **8080**, or
delete them. Better still, point liveness and readiness at `GET /healthz` over HTTP on 8080 —
that endpoint deliberately does not touch the database, so probes never wake the paused SQL
instance and burn the free allowance.

Verify:

```bash
az containerapp show -n pitchdesk -g rg-pitchdesk \
  --query "properties.template.containers[0].probes" -o json
```

Every port must read `8080`. While you are there, **Scale**: CPU `0.25`, memory `0.5Gi`,
**min replicas 0**, max 2. Min 0 is required, not a preference — always-on exceeds the free grant
roughly 3.6×.

### 8f · Register the live URL
Copy the **Application URL**, then PitchDesk directory → **App registrations → PitchDesk Web →
Authentication** → SPA platform → **Add URI** → paste it. Keep `http://localhost:5173` too.

Sign-in fails silently without this.

---

## 9 · Azure DevOps

### 9a · Billing
`dev.azure.com/GenCodes` → **Organization settings → Billing → Set up billing** → select the
subscription → Save. Leave *Paid parallel jobs* at **0**.

Grants 1 free hosted job and 1,800 min/month. Without it every run fails with *"no hosted
parallelism has been purchased or granted."*

If the subscription is missing from the dropdown, the DevOps organization and the subscription are
in different Entra directories. Either change the organization's directory, or switch CI to GitHub
Actions (free and unlimited on public repos).

### 9b · Service connections
Project settings → **Service connections → New**. Names must match the YAML exactly:

| Type | Name |
|---|---|
| GitHub | `github-sujithgundlapalli` |
| Azure Resource Manager (workload identity federation, scoped to `rg-pitchdesk`) | `azure-pitchdesk` |

### 9c · Variable group
**Pipelines → Library → + Variable group**, named `pitchdesk-prod`:

| Variable | Value | Secret |
|---|---|---|
| `containerAppName` | `pitchdesk` | |
| `resourceGroup` | `rg-pitchdesk` | |
| `sqlServerName` | `sql-pitchdesk-5753107` (bare name, no FQDN) | |
| `ghcrImage` | `ghcr.io/sujithgundlapalli/pitchdesk` | |
| `ghcrUser` | `sujithgundlapalli` | |
| `sqlConnectionString` | ADO.NET string | 🔒 |
| `ghcrToken` | classic PAT from §7 | 🔒 |

### 9d · Pipeline
**Pipelines → New pipeline → GitHub →** the repo **→ Existing Azure Pipelines YAML file →**
`/azure-pipelines.yml` → Run. Approve the resource permission prompts on the first run.

The deploy stage targets an environment named `pitchdesk-prod`, created automatically. Add an
approval gate to it later if you want one.

---

## 10 · Verify

In order — each one isolates a different layer:

1. `<url>/healthz` → `{"status":"ok"}`. Proves the container is serving. First hit after idle can
   take a minute: container wake plus SQL resume.
2. `<url>/api/config` → JSON with **non-empty** `authority`, `audience`, `spaClientId`, `scope`.
   An empty `spaClientId` produces an unhelpful MSAL error at sign-in rather than anything that
   points at config.
3. `<url>/` → the PitchDesk landing page. *"Your container app is running with a Hello World image"*
   means the quickstart revision is still serving — go back to §8e.
4. Sign in as admin → the **Admin** tab appears. No tab means `Admin__Emails` did not match.
5. **Sender emails → Add → Test.** Proves SMTP before a real send depends on it.
6. Profile + resume + template, then send to yourself. A delivered email with the attachment
   exercises Entra, SQL, AES, SMTP and attachments in one shot.

---

## 11 · Onboarding a user

Roughly two minutes. **Approve first, create second** — approval is the actual gate, and an Entra
account without it produces a confusing refusal.

**1. Approve them in PitchDesk.** **Admin → Access requests** → find the row → **Mark approved**.
For someone who never used the public form, **Pre-approve an email** instead.

**2. Create the Entra account.** entra.microsoft.com → **gear icon → Directories + subscriptions →
PitchDesk**, then §5. Check the directory name in the top bar first; creating the user in your
personal directory instead is the easiest mistake here and fails silently until they try to sign in.

The address must match what you approved. Case does not matter; a typo or an alias does.

**3. Hand over the password** by text, call or a password-manager share — not by email. Their inbox
is what this password unlocks access to. Tell them they will be asked to change it on first sign-in,
and give them the app URL.

**4. Confirm.** After their first sign-in they appear under **Admin → Users** with a last-signed-in
date. Until then they will not be listed at all — that row is created on sign-in, not on approval.

Send them [USER-GUIDE.md](USER-GUIDE.md) for their half.

### If they report a problem

| They see | Cause |
|---|---|
| "This account has not been approved for PitchDesk" | Step 1 missed, or the addresses differ |
| Password rejected on the Microsoft page | Wrong directory in step 2, or a mistyped temporary password |
| Signs in and lands on an empty Profiles page | Working correctly — that is the user guide's job |

### Removing someone

Three places, and none alone is sufficient:

| Where | Effect |
|---|---|
| Entra — disable the account | Stops them authenticating at all. Do this first |
| **Admin → Users → Disable** | Stops the app accepting their token |
| `AccessRequests` row — delete or set Rejected | Stops re-provisioning if the user row is ever removed |

Order matters: deleting the `AppUser` row while an *Approved* access request survives lets them sign
in again and be re-provisioned with a clean slate.

Prefer **Disable** over deleting the `AppUser` row. Deletion cascades to their email accounts,
profiles, resumes, templates and entire send history; `IsActive = false` blocks them just as
effectively and keeps the audit trail.

---

## 12 · Rotating the encryption key

Only if it leaks. No automated path, by design.

Change `Security__EncryptionKey` and have everyone re-enter their App Password once. Nothing else in
the database is encrypted, so for a handful of users that is the whole procedure.

If a zero-downtime rotation ever matters: add the new key as `Security__EncryptionKeyNext`, have
users re-save their credentials under it, then promote it and drop the old one.

---

## 13 · If the infrastructure is lost

### What survives
- **The GitHub repo** — all code, migrations and these docs
- **Gmail App Passwords** — in your password manager, still valid
- **The Entra tenant**, unless it too was deleted — users, app registrations and the user flow all
  persist independently of the Azure resources

### What does not
- **The database.** Profiles, templates, resumes and send history are gone unless you exported them.
  The free tier includes 32 GB of backup storage; point-in-time restore works while the *server*
  exists, and not after it is deleted.
- **The AES encryption key**, unless you backed it up. Without it, every stored SMTP credential is
  undecryptable even if you restore the database — the rows survive, the passwords do not.
- **The FQDN.** A new environment generates a new one.

### Rebuild order

1. **§8a** — new encryption key, or the backed-up one if you have it
2. **§6** — SQL server and database. New server name means a new connection string
3. **§8b–8e** — container app. **Do not skip the probe check in §8e**
4. **§7** — the image is likely still in ghcr and still public; nothing to do unless it was deleted
5. **§9c** — update `sqlServerName`, `sqlConnectionString` and `containerAppName` if they changed
6. Run the pipeline. It applies migrations and deploys
7. **§8f** — register the new FQDN as an SPA redirect URI. Easy to forget; sign-in fails silently
8. **§10** — verify in order
9. Tell users to re-enter their App Passwords under **Sender emails** if the key changed

Skipping the Entra work entirely is the point of keeping the tenant separate — steps §2 through §5
do not need repeating unless the tenant itself was deleted.

### Reduce the blast radius now
- Back up the encryption key and the admin App Password somewhere durable
- Enable long-term retention on the SQL database, or periodically export a `.bacpac`
- Everything else is reproducible from this document plus the repo

---

## 14 · Traps we actually hit

Kept because each one wasted real time and none is obvious from the error message.

| Symptom | Cause | Fix |
|---|---|---|
| Site serves *"Hello World image"*; `/healthz` and `/api/config` 404 | Health probes hardcoded to port 80 by the quickstart template; ingress port change does not touch them | §8e |
| Revisions stuck at `ActivationFailed`, traffic pinned to an old revision | Same as above | §8e |
| `az containerapp update --image` creates no new revision | Identical template = no-op. Container Apps only revisions on an actual change | Add `--revision-suffix <name>` |
| Image pull fails after a green pipeline | Package still private | §7, make it public |
| `denied: permission_denied: The token provided does not match expected scopes` | Fine-grained PAT; ghcr requires classic | §7 |
| `Unrecognized option '--connection'` | `dotnet ef migrations script` has no such option (only `database update` does) | Pass `ConnectionStrings__Sql` via `env:` instead |
| `NETSDK1004: Assets file … not found` in the deploy stage | Fresh agent, clean checkout, nothing restored | `dotnet restore` before `dotnet ef` |
| `Globalization Invariant Mode is not supported` | `Microsoft.Data.SqlClient` needs ICU; `InvariantGlobalization` was on and the runtime image was Alpine | `InvariantGlobalization=false` and the Debian `aspnet:10.0` image |
| `Connect-MgGraph`: *"A window handle must be configured"* | WAM broker on Windows PowerShell 5.1 | Add `-UseDeviceCode` |
| Graph sign-in: error **530035** | External tenants restrict Microsoft's admin tooling apps for a personal-account tenant admin | Do not depend on Graph; §4 |
| `RandomNumberGenerator::Fill` not found | PowerShell 5.1 is on .NET Framework | `Create().GetBytes()` |
| NuGet cannot find `Ganss.Xss` | That is the *namespace*. The package ID is `HtmlSanitizer` | Reference `HtmlSanitizer` |

---

## 15 · What must never go in this repo

**The repository is public.** Code and these identifiers are fine; the following are not, and none of
them appear here:

- The Azure **subscription ID** — get it with `az account show --query id -o tsv`
- `Security__EncryptionKey`
- Any SQL connection string or password
- Gmail App Passwords
- The ghcr PAT

Tenant and client IDs *are* safe: they appear in every sign-in URL by design and grant nothing on
their own.

If a secret is ever committed, rotating it is the fix — deleting the commit is not, because the
history is already public.

---

## 16 · Operating notes

Short list of things that are easy to get wrong months later, when the reasoning has faded.

**`Security__EncryptionKey` must never change casually.** Every stored Gmail App Password becomes
unreadable and each user has to re-enter theirs. It is not recoverable from a database backup —
the rows survive, the credentials do not. Back it up. §12 has the rotation procedure.

**Approve an address before telling that person to sign in.** The approval is the gate; the Entra
account alone grants nothing. Approving after a refused attempt is fine — they just retry.

**Migrations are applied by the pipeline, never on startup.** Migrating on startup with a
scale-to-zero host and more than one replica is a good way to corrupt a schema.

**Point health probes at `GET /healthz`, never at anything that queries.** That endpoint
deliberately does not touch the database. A probe that did would keep waking the paused SQL
instance every few seconds and quietly consume the monthly free allowance.

**Scale-to-zero is mandatory, not a preference.** At 0.25 vCPU the Container Apps free grant covers
roughly 200 hours of running time per month. Always-on exceeds it about 3.6×.

**`SentEmail` stores no message body on purpose.** Adding one invalidates the storage estimate in
DESIGN.md §2.

**Never reuse `Assist@240596`.** It appeared in plaintext in the original project brief. Treat it as
public.

**Dependency versions in `PitchDesk.Api.csproj` are security floors.** MailKit, MimeKit and
HtmlSanitizer are pinned at or above versions that fix vulnerabilities this application's own code
paths reach. DESIGN.md §10 explains each. Do not downgrade them to resolve a conflict.

---

## 17 · Still to do

Neither is blocking; both are worth an hour.

- **Health probes on `/healthz`.** They currently pass a TCP check on 8080, which proves the socket
  is open but not that the app is healthy. See §8e.
- **The 80%-of-free-tier SQL alert and the $1 subscription budget** from §6, if they were skipped.
- **Back up the encryption key and the admin App Password** somewhere durable. Everything else here
  is reproducible from this document plus the repo; those two are not.
- **Long-term retention or a periodic `.bacpac`** on the SQL database. Point-in-time restore only
  helps while the server still exists.
- **Deactivate the leftover quickstart revisions** so the revision list stays readable.
