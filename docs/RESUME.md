# PitchDesk — session state / resume point

Written 2026-08-24. If the session was interrupted, this file plus the repo is everything
needed to carry on. Nothing else is held in memory.

---

## Where things stand

**Requirements analysis: COMPLETE.** All questions asked and answered, decisions locked in
`docs/DESIGN.md`.

**Code: WRITTEN, NOT YET COMPILED.** See "The one open risk" below.

| Piece | State |
|---|---|
| `docs/DESIGN.md` | Done — locked decisions, data model, API surface, runtime shape |
| `docs/SETUP.md` | Done — Entra, Azure SQL, Container Apps, ghcr, Azure DevOps, Gmail runbooks |
| `src/PitchDesk.Api` | All source written. **Never compiled** (NuGet blocked in the build sandbox) |
| `src/PitchDesk.Web` | All source written. **`tsc -b` and `vite build` both pass cleanly** |
| `Dockerfile` | Done — 3-stage: node build → dotnet publish → aspnet:10.0-alpine, non-root |
| `azure-pipelines.yml` | Done — build → push to ghcr → EF migrate → `az containerapp update` |
| `Migrations/` | **Not generated.** Deliberate — one command, see README step 1 |

---

## Verification status

**The backend compiles for real.** `dotnet build` succeeded on the Windows machine with a full NuGet
restore — so the three signatures that were previously shim-verified only (`EnableRetryOnFailure`'s
third parameter, `TokenValidationParameters.ValidAudiences`, `AttachmentCollection.Add`) are all
confirmed good. No caveats remain on the C#.

One package reference was wrong and has been corrected: the NuGet package ID is **`HtmlSanitizer`**
(8.0.601) — `Ganss.Xss` is only the namespace. `PitchDesk.Api.csproj` now says `HtmlSanitizer`.

The React side builds normally: `tsc -b` and `vite build` both pass.

Belt and braces, every `.cs` file is also compiled with Roslyn against the real .NET 10 /
ASP.NET Core 10.0.11 reference assemblies on each change: currently **0 errors, 0 warnings**.

### Issues found by review and already fixed

1. **Rate limiter was a single global bucket.** Behind the Container Apps ingress,
   `RemoteIpAddress` is the proxy's address for every visitor, so `/api/public/access-requests`
   throttled all visitors together at 5 per 15 minutes. Fixed with `UseForwardedHeaders` as the
   first middleware and an empty known-proxy list.
2. **Duplicate detection substring-matched.** `a@x.com` falsely matched a stored `ba@x.com`. Now an
   exact match against the split list.
3. **`ConfirmedDuplicates` was accepted and never read** — the server enforced nothing. The check is
   now server-side, with the client sending its real state.
4. **`Skip((page - 1) * pageSize)` could overflow `int`.** Page is clamped.
5. **`dotnet ef migrations script` had no `--connection`** in the pipeline. It builds the app host,
   which rejects an empty connection string. Added.
6. **Anyone with an Entra account could auto-provision themselves.** `CurrentUserAccessor` now
   refuses first sign-in unless the address is an *Approved* `AccessRequest` or is in
   `Admin__Emails`. See the note under "Things easy to get wrong" about the Entra sign-up toggle.

## Decisions of record (short form)

| Topic | Decision |
|---|---|
| Name | PitchDesk |
| Backend | ASP.NET Core 10, minimal APIs, C# |
| Frontend | React 19 + TypeScript + Vite, served from the API's wwwroot |
| Database | Azure SQL free offer (100k vCore-sec + 32 GB/month, perpetual) |
| Schema | EF Core code-first migrations, applied by the pipeline — never on startup |
| Identity | Entra External ID (CIAM external tenant), free ≤50k MAU, admin-provisioned local accounts |
| Hosting | Azure Container Apps, Consumption, scale 0→2, free `*.azurecontainerapps.io` URL |
| Registry | ghcr.io public image (ACR Basic costs ~$5/mo, so not that) |
| CI/CD | Azure DevOps `dev.azure.com/GenCodes` pulling from GitHub |
| Email | Per-address SMTP credentials (Gmail App Password), AES-256-GCM encrypted |
| Admin rights | `Admin__Emails` config allowlist — never stored in the database |
| User provisioning | Manual in the Entra portal; the app only tracks the request |
| Merge fields | Not in v1 |
| Custom domain | Deferred — free Azure URL for now |

Resolved product questions: Profile is a real record owning exactly one resume and one-or-more
templates (one default); sender email addresses belong to the **user**, not the profile; one email
goes out with all TO/CC/BCC together; subject and body are editable per-send without changing the
saved template (logged as `WasEdited`); send history stores metadata only, no body.

---

## What is left to do

Done: Gmail App Password (§1), Entra External ID tenant (§2), both app registrations (§3), the
approval gate (§4, now in-app), the admin user (§5). `dotnet build` passes. The GitHub repo exists
and has been pushed to.

Remaining:

1. **You:** `dotnet ef migrations add Initial` (README step 1), commit the `Migrations/` folder.
2. **You:** Azure SQL free-tier database (SETUP.md §6).
3. **You:** GitHub PAT with `write:packages` for ghcr (§7).
4. **You:** Container App + its configuration values (§8).
5. **You:** Azure DevOps billing, service connections, variable group, pipeline (§9).

Nothing has been deployed yet. No Azure resources exist beyond the Entra tenant.

Tenant `9845e955-d33c-413c-af9c-bfb148285c41` · domain `pitchdesk.onmicrosoft.com` ·
API client `13e95e9e-c7e5-40e1-9677-00cfcb028a60` · SPA client `301be421-96c0-4cba-8fe0-d48f6db86956`

---

## Things easy to get wrong later

- `Security__EncryptionKey` must never change casually — every stored App Password becomes
  unreadable. Rotation procedure is SETUP.md §11.
- `Assist@240596` appeared in plaintext in the project brief and the chat. Treat it as public and
  pick a different admin password.
- The Graph call that disables Entra self-service sign-up is **blocked** for a personal Microsoft
  account acting as tenant admin (error 530035 — external tenants restrict Microsoft's own admin
  tooling apps). PitchDesk therefore does not rely on it: the app enforces its own approval
  allowlist. Consequence: **approve an address before telling that person to sign in.**
- Azure DevOps free parallel jobs require the organization to be linked to an Azure subscription
  first, or every pipeline run fails with "no hosted parallelism".
- Scale-to-zero is mandatory, not a preference: always-on would exceed the Container Apps free
  grant by roughly 3.6×.
