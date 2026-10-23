# PitchDesk — Design

**One-line:** An outreach workspace for job seekers — keep role-specific pitches and resumes in one place, and send them from your own email address in two clicks.

This is the design of record: **as built and deployed**, not as proposed. Every decision here was
confirmed by the product owner and is live. Changes go through a new revision, not a silent edit.

For *how to build it*, see [SETUP.md](SETUP.md). This document is *why it is the way it is*.

---

## 1. Decisions of record

| # | Decision | Choice |
|---|---|---|
| 1 | Product name | **PitchDesk** |
| 2 | Repo | Single public GitHub repo, monorepo, one deployable container |
| 3 | Backend | ASP.NET Core (.NET 10 LTS), C# |
| 4 | Frontend | React 19 + TypeScript + Vite, served from the API's `wwwroot` |
| 5 | Database | Azure SQL Database — **free offer** (100k vCore-sec + 32 GB / month, perpetual) |
| 6 | Schema versioning | **EF Core code-first migrations**, applied in the release pipeline as a generated **idempotent SQL script** (never migrate-on-startup) |
| 7 | Identity | **Microsoft Entra External ID** (CIAM external tenant), free ≤50k MAU. Local email + password accounts, admin-provisioned |
| 8 | Hosting | **Azure Container Apps**, Consumption profile, scale 0→2 |
| 9 | Public URL | Azure-provided `*.azurecontainerapps.io` (free managed TLS). Custom domain deferred |
| 10 | Container registry | **GitHub Container Registry (ghcr.io)**, public image — free. Not ACR (Basic is ~$5/mo) |
| 11 | CI/CD | Azure DevOps (`dev.azure.com/GenCodes`) pulling from GitHub |
| 12 | Email sending | **Per-address SMTP credentials** (Gmail App Password etc.), AES-256-GCM encrypted at rest |
| 13 | Secret storage | AES-GCM with a key held in Container Apps secrets. No Key Vault (keeps cost at exactly $0) |
| 14 | User provisioning | **Manual** — admin creates the Entra user in the portal; the app tracks the request. No high-privilege Graph secret in the app |
| 15 | Merge fields | **Not in v1.** Bodies are generic |

### The only non-zero cost
Nothing. Every component above sits inside a perpetual free allowance. A custom domain would be the first paid item (~$1–12/year) whenever you want one.

---

## 2. Domain model

```
AppUser  1───*  EmailAccount        (sender identities — belong to the USER)
AppUser  1───*  Profile             (a role you apply for: ".NET Developer")
Profile  1───1  Resume              (stored inline on Profile; exactly one)
Profile  1───*  Template            (one flagged IsDefault at any time)
AppUser  1───*  SentEmail           (send log, metadata only)
AppUser  1───*  Position            (one recruiter × one role)
Position 1───*  SentEmail           (nullable: most sends are untracked)
AppUser  1───*  BlockedDomain       (account-wide do-not-contact list)
                AccessRequest       (standalone; public signup queue)
```

### AppUser
| Column | Type | Notes |
|---|---|---|
| Id | uniqueidentifier PK | |
| EntraObjectId | nvarchar(64) UNIQUE | `oid` claim from Entra |
| Email | nvarchar(256) UNIQUE | |
| DisplayName | nvarchar(200) | |
| IsActive | bit | admin can disable without deleting |
| CreatedUtc / LastLoginUtc | datetimeoffset | |

Rows are created **lazily on first successful sign-in** (upsert from token claims). Admin status is not stored here — see §4.

### EmailAccount — sender identities
| Column | Type | Notes |
|---|---|---|
| Id | uniqueidentifier PK | |
| UserId | FK → AppUser | cascade delete |
| EmailAddress | nvarchar(256) | unique per user |
| DisplayName | nvarchar(200) | the "From" name recipients see |
| SmtpHost / SmtpPort / UseStartTls | | defaults `smtp.gmail.com` / 587 / true |
| SmtpUsername | nvarchar(256) | usually same as EmailAddress |
| PasswordCipher | varbinary(max) | AES-256-GCM: nonce ‖ tag ‖ ciphertext |
| IsDefault | bit | at most one true per user, enforced in a transaction |
| LastVerifiedUtc | datetimeoffset | set by "Test connection" |
| CreatedUtc | datetimeoffset | audit only, not exposed by the API |

**The plaintext app password is never returned by any API.** Once saved it is write-only; the UI shows `••••••••` and offers Replace.

### Profile
| Column | Type | Notes |
|---|---|---|
| Id | uniqueidentifier PK | |
| UserId | FK → AppUser | |
| Name | nvarchar(120) | unique per user, e.g. "Senior .NET Engineer" |
| ResumeFileName / ResumeContentType | nvarchar | |
| ResumeContent | varbinary(max) | ≤ 10 MB, pdf/doc/docx only |
| ResumeSizeBytes | int | |
| ResumeUpdatedUtc | datetimeoffset | |
| CreatedUtc | datetimeoffset | audit only, not exposed by the API |

One resume per profile, downloadable for review and replaceable by re-upload. A profile with no resume is legal — sends from it simply carry no attachment, and the compose screen warns you.

### Template
| Column | Type | Notes |
|---|---|---|
| Id | uniqueidentifier PK | |
| ProfileId | FK → Profile | cascade delete |
| Name | nvarchar(120) | unique per profile |
| Subject | nvarchar(300) | |
| BodyHtml | nvarchar(max) | sanitised on write |
| IsDefault | bit | at most one true per profile |
| CreatedUtc / UpdatedUtc | datetimeoffset | CreatedUtc is audit only, not exposed by the API |

### SentEmail — deliberately lean
Per decision #13: recipients, subject, identifiers, and a flag — **no body copy**.

**One row per message sent**, not per compose action — a send to five addresses produces five rows.
That keeps duplicate detection exact and lets History show precisely which recipient failed.

| Column | Type | Notes |
|---|---|---|
| Id | uniqueidentifier PK | |
| UserId / EmailAccountId / ProfileId / TemplateId | FK | TemplateId is audit only, not exposed by the API — it traces a send to the exact template row, which the `TemplateName` snapshot cannot do after a rename |
| ToAddresses / CcAddresses / BccAddresses | nvarchar(max) | normalised, semicolon-joined |
| RecipientCount | int | for the daily-cap guard |
| Subject | nvarchar(300) | as actually sent |
| WasEdited | bit | true if subject or body differed from the saved template |
| HadResume | bit | |
| Status | tinyint | Sent / Failed |
| ErrorMessage | nvarchar(1000) | null on success |
| SentUtc | datetimeoffset | indexed with UserId |

Storage cost is roughly 1 KB per send — thousands of sends stay far inside the 32 GB free allowance.

### Position — one recruiter, one role

| Column | Type | Notes |
|---|---|---|
| Id | uniqueidentifier PK | |
| UserId | FK → AppUser | |
| RecruiterEmail | nvarchar(256) | the TO address |
| Name | nvarchar(200) | friendly role name |
| ProfileId | FK → Profile, nullable | provenance: what it was first pitched from. Never updated |
| Status | tinyint | Open / Closed |
| ClosedUtc / ClosingNote | datetimeoffset / nvarchar(500) | |
| CreatedUtc | datetimeoffset | |

**Both foreign keys out of `Position` are NO ACTION at the database level, not SET NULL.**
`AppUsers` already cascades to `Positions` and to `Profiles`, so a `Profiles → Positions` cascade
would give SQL Server two routes from `AppUsers` to `Positions` and it rejects the constraint
outright (error 1785). EF's `ClientSetNull` keeps the intent — a position outlives the profile it
was pitched from — and `ProfileEndpoints` detaches positions explicitly before deleting a profile.
The same applies to `SentEmails.PositionId`. Consequence: deleting an `AppUser` row directly in SQL
may hit a constraint error; the app disables users rather than deleting them, so this is only
reachable by hand.

**Deliberately not unique** on `(UserId, RecruiterEmail, Name)`. "At most one *open* position per
triple" is enforced in code instead, so hearing about the same role again after closing produces a
second, separate conversation rather than resurrecting the first — closing then means something.

**Email counts and dates are derived, never stored.** A denormalised counter drifts the moment
anything writes outside the happy path, and the correlated subqueries cost nothing at this volume.
Only *successful* sends count: a failed send is visible in the position's email list but does not
inflate the count or reset the staleness clock, because you did not actually reach anyone.

### BlockedDomain — the do-not-contact list

| Column | Type | Notes |
|---|---|---|
| Id | uniqueidentifier PK | |
| UserId | FK → AppUser | cascade delete |
| Domain | nvarchar(253) | lowercase, no leading `@` or `.`; unique per user. 253 is the longest an FQDN can be |
| Note | nvarchar(300), nullable | why it was blocked; nothing reads it but the person who wrote it |
| CreatedUtc | datetimeoffset | |

**Per user, and account-wide within that user.** It outranks every profile, template,
position and sender address. A do-not-contact list scoped to one profile would be worse
than none, because you would believe you were covered.

Only one route from `AppUsers` reaches this table, so an ordinary cascade is safe here —
unlike `Positions`, which needed `ClientSetNull` to avoid error 1785.

### AccessRequest — public signup queue
`Id, Email, Note, Status (Pending/Approved/Rejected), RequestedUtc, HandledUtc, HandledBy`

---

## 3. Screens

**Public**
- `/` — landing page: what PitchDesk does, the aspiration mark (inline SVG), Sign in, Request access
- `/request-access` — email + optional note. Honeypot field + IP rate limit. Emails the admin and queues the row

**Signed in** (left nav)
- **Profiles** — list, create, rename, delete. Resume upload / download / replace. Template count per profile
- **Templates** — grouped by profile. TipTap rich-text editor with links, bold/italic, lists, headings. Name, subject, body. Set default
- **EmailAssist** — the compose screen (§5)
- **Positions** — tracked roles, stalest first, with never-sent at the very top. Expandable to the full email list, with follow-up, rename and close-with-note
- **History** — sent log, filterable by profile and date, with an "already contacted" lookup by address
- **Blocked domains** — the do-not-contact list. Paste domains in, remove them, see when and why each was added
- **Admin** (admins only) — pending access requests, provisioning checklist, user list with enable/disable

Adding Profiles, History and Admin to the original two-tab menu was confirmed in requirements review.

---

## 4. Authentication & authorization

Entra External ID hosts the sign-in page; PitchDesk never sees a password.

```
React (MSAL) ──redirect──► External ID hosted page
             ◄──id+access token──
React ──Bearer access token──► API  (JwtBearer validates issuer, audience, signature)
API  ──upsert AppUser from oid/email claims──► Azure SQL
```

- **SPA app registration** in the external tenant — redirect URI = the Container Apps URL, SPA platform, PKCE.
- **API app registration** exposing scope `access_as_user`. The SPA requests that scope.
- **Admin** is decided by configuration, not by data: `Admin__Emails` holds a semicolon-separated allowlist (starting with `myassistadmin@gmail.com`). An `IsAdmin` claim is computed per request. This avoids setting up Entra app roles for a handful of users and means admin rights cannot be escalated by editing the database.
- **Entra authenticates; PitchDesk authorises.** A valid token is not sufficient: on first sign-in
  the address must match an *Approved* `AccessRequest` or appear in `Admin__Emails`, or the request
  is refused with 403 and no `AppUser` row is created. This holds regardless of the tenant's
  sign-up setting — which matters, because the Graph call that disables sign-up is blocked for a
  personal Microsoft account acting as tenant admin (error 530035).

---

## 5. The send pipeline

Compose screen inputs: sender email account · profile · template · TO / CC / BCC · subject · body.

1. Choosing a profile loads its templates; choosing a template fills subject and body. Both remain **editable for this send only** — edits never write back to the template, and set `WasEdited = true` in the log.
2. TO/CC/BCC accept comma **or** semicolon separated lists, plus newlines. Addresses are trimmed, de-duplicated case-insensitively, and validated; invalid entries are shown inline before send is allowed.
3. **Each address in TO receives its own separate message.** A single message addressed to a crowd of strangers is structurally a mailshot — filters read it that way, and so does every recipient, who can see they are one of many. CC and BCC ride on the first message only, so copying yourself does not mean one copy per recipient.
4. The profile's resume is attached automatically when present.
5. Sending: MailKit → the account's SMTP host, STARTTLS, credentials decrypted in memory only, never logged. The whole batch travels over **one** SMTP session — reconnecting per message is slow and looks worse to the provider — with a **randomised pause of 1.5–4 seconds between messages** so a batch does not leave as one burst.
6. A failure on one address never aborts the batch. Each message produces its own `SentEmail` row, success or failure, and the response reports what succeeded and what did not.
7. **Tracking and threading.** Ticking "track this position" on a first send requires exactly one TO
   recipient — a position is one recruiter offering one role, so a single name across five
   recruiters would be meaningless — and upserts a `Position`, stamping its id onto the
   `SentEmail` row. A follow-up carries the `PositionId` explicitly in the request, so attribution
   is never inferred from address or subject. Follow-ups set `In-Reply-To` and a full `References`
   chain from the position's prior Message-IDs and prefix `Re:`, landing inside the recruiter's
   existing thread. The duplicate-contact guard is skipped for follow-ups, which are repeat contact
   by definition.
8. Messages are **multipart/alternative**: a genuine plain-text rendering first, HTML second. HTML-only mail collects SpamAssassin's `MIME_HTML_ONLY` penalty (+0.7) before a filter reads a word of the content.

**Guards**
- Soft daily cap of 400 recipients per email account per rolling 24 h (Gmail's real limit is ~500/day; hitting it gets the account temporarily locked out of SMTP).
- **25 TO recipients per send.** Each gets its own message with a pause between, so a batch is bounded to keep the request inside the ingress timeout — 25 takes roughly a minute.
- Duplicate warning: if any recipient was emailed by this user in the last 30 days, the UI says so and asks for confirmation — it does not block.
- HTML body sanitised server-side before send and before storage.
- **Blocked domains are a hard stop.** No acknowledgement, no "send anyway" — see below.

---

## 5a. Blocked domains

A per-user list of domains that must never be emailed again. It is the one rule in the
app with no override.

**Matching is on a label boundary.** Blocking `acme.com` blocks `acme.com` and
`careers.acme.com`, and deliberately does not block `notacme.com` — a plain suffix test
would catch the third one too, and a do-not-contact list that silently over-blocks is a
different bug from one that under-blocks but no less wrong.

**Input is forgiving, storage is strict.** `DomainBlocklist.Normalize` accepts what people
actually paste — a whole address out of a mail client, a careers URL out of the address
bar, a bare domain — and reduces each to the domain, lowercased, with scheme, path, port,
local-part and trailing dot removed. Anything that is not a plausible domain after that is
reported back as rejected rather than stored. Shape is checked; DNS is not, because people
block companies that are about to stop existing and a settings form should not make a
network call.

**Enforced on the server, not in the browser.** `POST /api/send` re-checks every recipient
and refuses the whole send. The compose screen disabling its button is a courtesy; this is
the control. Same reasoning as the duplicate confirmation in §11.

**It covers follow-ups.** Blocking a domain stops the conversations already under way, not
just new ones — otherwise the list would mean "no new recruiters at this company", which
is not what anyone means by blocking it. Positions whose recruiter is covered show a
Blocked badge and their Follow-up button is disabled, so the UI never offers an action the
API will refuse.

**One matching implementation, used twice.** `DomainBlocklist` is pure functions with no
database dependency, so the preflight check and the send guard run identical logic. Two
implementations would eventually disagree, and the one that mattered would be the lenient
one.

### Pruning the already-contacted list

The duplicate warning tells you who has heard from you recently; on a pasted list of forty
addresses, acting on that by hand is the slow part. Compose offers one-click removal of
everyone contacted within the last 2, 3, 4, 5 or 10 **working days**, each button showing
how many it would take out.

- **Working days, counting today as the first.** On a Monday, "2d" covers Monday and
  Friday, so the window spans the whole weekend. Saturdays and Sundays never count.
- **Resolved in the viewer's timezone**, like the History date filters — "the last two
  working days" is a claim about your calendar, not UTC's.
- **No holiday calendar.** That would need a country, and a wrong one is worse than none.
- **Removes from To only**, leaving Cc and Bcc alone, and the buttons are hidden on a
  follow-up, where the duplicate gate is suppressed by design anyway.
- Purely client-side: `preflight` already returns each duplicate's `lastSentUtc`, so no
  extra round trip and no new endpoint.

---

## 6. Runtime shape

One container, one process:

```
Dockerfile (multi-stage)
  stage 1  node:22-alpine   → npm ci && npm run build      → dist/
  stage 2  dotnet/sdk:10.0  → dotnet publish -c Release    → /app
  stage 3  dotnet/aspnet:10.0         ← /app + dist/ into wwwroot
```

The API serves `/api/*` and falls through to `index.html` for every other path (SPA routing). Health probe at `/healthz` — a shallow check that does **not** touch the database, so probes never wake the paused SQL instance.

Debian rather than Alpine at the runtime stage, and `InvariantGlobalization` left off:
`Microsoft.Data.SqlClient` needs ICU and throws `Globalization Invariant Mode is not supported`
on the first connection without it.

**Container Apps settings**
- Consumption profile, 0.25 vCPU / 0.5 GiB
- `minReplicas: 0`, `maxReplicas: 2`, HTTP scale rule at 30 concurrent requests
- Ingress external, target port 8080, HTTPS only

Scale-to-zero is required, not optional: at 0.25 vCPU the 180,000 vCPU-second monthly grant covers roughly 200 hours of running time. Always-on would exceed it about 3.6×.

**Expected cold path:** container wake ~5–15 s, plus Azure SQL serverless resume ~30–60 s if the database auto-paused. Worst case the first request after a long idle takes about a minute; everything after that is warm.

---

## 7. Configuration keys

Set as Container Apps environment variables; the four marked ● are **secrets**.

| Key | Example |
|---|---|
| `ConnectionStrings__Sql` ● | Azure SQL connection string |
| `Entra__Authority` | `https://<tenant>.ciamlogin.com/<tenantId>/v2.0` |
| `Entra__Audience` | API app registration client ID |
| `Entra__SpaClientId` | SPA app registration client ID |
| `Security__EncryptionKey` ● | base64 32-byte AES key |
| `Admin__Emails` | `myassistadmin@gmail.com` |
| `AdminMail__Host` / `Port` | `smtp.gmail.com` / `587` |
| `AdminMail__Address` | `myassistadmin@gmail.com` |
| `AdminMail__AppPassword` ● | 16-char Gmail App Password |
| `Send__DailyRecipientCap` | `400` |
| `Send__MaxRecipientsPerSend` | `25` |
| `Send__MinSendDelayMs` / `Send__MaxSendDelayMs` | `1500` / `4000` |

`Security__EncryptionKey` is generated once and must never change — rotating it makes every stored SMTP password unreadable. Rotation procedure is in SETUP.md.

---

## 8. CI/CD

`azure-pipelines.yml`, triggered on push to `main` of the GitHub repo:

1. `npm ci && npm run build` (fails the build on TypeScript errors)
2. `dotnet publish` and `dotnet ef migrations script --idempotent` → publish the `.sql` as an artifact
3. `docker build` → push `ghcr.io/sujithgundlapalli/pitchdesk:$(Build.BuildId)` and `:latest`
4. Release stage: apply the idempotent SQL against Azure SQL, then `az containerapp update --image`

Free grant: 1 Microsoft-hosted parallel job, 1,800 minutes/month, unlocked by linking the DevOps organization to the Azure subscription. Paid parallel jobs stay at 0.

Single environment (production). No staging — a second environment would roughly double the pressure on both free allowances.

---

## 9. Cost guardrails

- Azure SQL free offer left on its default: **auto-pause when the monthly limit is reached** rather than continue-and-bill. That choice is one-way — switching to billed cannot be undone.
- Budget alert at **80%** of the free vCore-second allowance, emailed to the admin address.
- Subscription-level budget of $1 with an alert, as a backstop against anything drifting out of a free tier.

---

## 10. Time

**Every timestamp is a `DateTimeOffset` mapped to SQL Server `datetimeoffset`, always UTC, and
rendered in the viewer's own timezone.** Property names keep the `Utc` suffix because that is what
the values are.

This is not stylistic. `datetime2` carries no offset, so EF returns `DateTimeKind.Unspecified`,
`System.Text.Json` emits `"2026-08-30T18:21:41"` with no designator, and JavaScript parses a
date-time string without one as **local time** — silently shifting every displayed timestamp by the
viewer's offset. `DateTimeOffset` serialises as `"2026-08-30T18:21:41+00:00"`, which is unambiguous.

The client formats through a single module, `src/api/datetime.ts`. Five screens each doing their own
`new Date(x).toLocaleString()` is how one of them ends up quietly different from the rest.

**Audit columns are retained even when nothing reads them.** `CreatedUtc` on every entity and
`SentEmail.TemplateId` are deliberately *not* part of the API surface — there is no reason to ship
bytes the client ignores — but they stay in the schema. "Not rendered in the UI" is not the same as
"not useful": these are what let you reconstruct what actually happened when something looks wrong
months later, and by then it is far too late to start recording them.

---

## 11. Security decisions

These were not part of the original brief. Each came out of review or a live failure, and each is
load-bearing — removing one reopens a real hole.

**PitchDesk authorises; Entra only authenticates.** A valid token is not sufficient. On first
sign-in the address must match an *Approved* `AccessRequest` or appear in `Admin__Emails`, or the
request is refused and no user row is created. Without this, anyone who obtained an account in the
directory would provision themselves into the app. It also removes a dependency on the Entra
self-service sign-up toggle, which is unreachable for a personal Microsoft account acting as tenant
admin (see SETUP.md §4).

**`UseForwardedHeaders` runs first in the pipeline.** Behind the Container Apps ingress,
`RemoteIpAddress` is the proxy's address and identical for every visitor. Without this the public
rate limiter partitions on a constant key, and the signup form throttles all visitors together at
five requests per fifteen minutes — the first five submissions of any window lock everyone else out.

**The blocked-domain check runs server-side and has no override.** The compose screen
disables Send and offers "Remove all blocked", but `POST /api/send` re-checks and refuses.
A client-side-only blocklist is a suggestion, and the one case where it would be bypassed
is the one where someone is in a hurry.

**Duplicate detection matches whole addresses.** Recipient lists are stored semicolon-joined; a
substring check made `a@x.com` collide with a stored `ba@x.com`.

**The duplicate confirmation is enforced server-side.** The client shows the warning, but the server
re-checks rather than trusting a flag in the request body.

**`InvariantGlobalization` must stay off, and the runtime image must carry ICU.**
`Microsoft.Data.SqlClient` throws `Globalization Invariant Mode is not supported` on its first
connection otherwise. This is why the final stage is Debian `aspnet:10.0` rather than Alpine.

**Dependency floors are security floors, not preferences:**

| Package | Minimum | Why |
|---|---|---|
| MailKit | 4.16.0 | STARTTLS response injection enabling SASL downgrade — and STARTTLS is exactly how we reach Gmail |
| MimeKit | 4.16.0 | CRLF injection in quoted local-parts → SMTP command injection. Directly reachable: users paste arbitrary addresses into To/Cc/Bcc |
| HtmlSanitizer | 9.2.1039 | Two XSS bypasses (foreign content, `<template>`). This is the component sanitising template bodies. Also clears the AngleSharp advisory |

Downgrading any of those three reintroduces a vulnerability that this application's own code paths
reach.

**Every message carries a real plain-text alternative.** `PlainTextConverter` renders the HTML body
to readable text — preserving list structure and showing link destinations — and MailKit ships both
parts as multipart/alternative. An empty or placeholder text part scores worse than none, so the
conversion has to be genuine.

**Stored SMTP credentials are write-only.** Once saved, no endpoint returns the plaintext; the UI
offers Replace, never Reveal. Decryption happens in memory at send time and is never logged.

---

## 12. Known limits, stated plainly

- Gmail free accounts cap around 500 recipients per day. PitchDesk warns before you get there but cannot raise the ceiling.
- Mail is sent by real SMTP from your own mailbox, so deliverability is your mailbox's reputation — which is the point, and is why a relay service was rejected.
- No merge fields in v1. Every recipient of one send receives an identical body — which is the main remaining deliverability lever, since filters increasingly score near-identical bodies sent in quick succession.
- A resume attached on first contact is a mild negative signal with spam filters. Kept anyway: for job applications the attachment is the point.
- The send is synchronous: no queue, no retry. A failure is reported immediately and logged, and you press send again.
- No custom domain. The Azure-provided URL is free and carries a managed certificate; a domain name is the only component of this system that would cost money.
- Cold start is real. Container wake plus a serverless database resume means the first request after a long idle can take up to about a minute. Keeping either warm would break the free grant, so this is a deliberate trade, not an oversight.
- One environment. A staging environment would roughly double the pressure on both free allowances.
