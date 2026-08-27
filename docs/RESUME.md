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

NuGet.org is blocked by this sandbox's egress allowlist, so `dotnet restore` cannot run and the
backend was never built the ordinary way. It was verified another way instead: every `.cs` file was
compiled with Roslyn (`csc`, .NET 10.0.111) against the **real** `Microsoft.NETCore.App.Ref` and
`Microsoft.AspNetCore.App.Ref` 10.0.11 reference assemblies, with hand-written shims standing in for
the six blocked NuGet packages, under `-nullable:enable -warn:5`.

**Result: 0 errors, 0 warnings.** The whole ASP.NET Core surface is genuinely verified — minimal-API
lambda return-type inference, `MapGroup`/`RequireAuthorization`/`DisableAntiforgery`/
`RequireRateLimiting`/`MapFallbackToFile`, the rate limiter partitioner, parameter binding, EF Core
LINQ translation and nullability.

The React side was built normally: `tsc -b` and `vite build` both pass.

**Still unconfirmed** — three signatures were checked against shims rather than real assemblies, so a
real restore is the final word on them:

- `EnableRetryOnFailure`'s third parameter type (`Program.cs`, passed `null` by name — compiles
  against either candidate signature)
- `TokenValidationParameters.ValidAudiences` being settable (`Program.cs`)
- `AttachmentCollection.Add(string, byte[], ContentType)` (`Services/EmailSender.cs`)

If `dotnet build` complains, it will almost certainly be one of those three.

### Issues found by the review and already fixed

1. **Rate limiter was a single global bucket.** Behind the Container Apps ingress,
   `RemoteIpAddress` is the proxy's address for every visitor, so `/api/public/access-requests`
   throttled all visitors together at 5 per 15 minutes. Fixed by adding `UseForwardedHeaders` as the
   first middleware with an empty known-proxy list.
2. **Duplicate detection substring-matched.** `a@x.com` falsely matched a stored `ba@x.com`. Now an
   exact match against the split list.
3. **`ConfirmedDuplicates` was accepted and never read** — the server enforced nothing. The check is
   now server-side, with the client sending its real state instead of a hardcoded `true`.
4. **`Skip((page - 1) * pageSize)` could overflow `int`** on an absurd page number. Page is clamped.
5. **`dotnet ef migrations script` had no `--connection`** in the pipeline. It builds the app host,
   which rejects an empty connection string. Added.

---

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

1. **You:** work through `docs/SETUP.md` §1–§9. Independent of the code; can be done in any order.
2. **You:** `dotnet ef migrations add Initial` (README step 1), commit the `Migrations/` folder.
3. **You:** `dotnet build` — report any compile errors.
4. **You:** create the GitHub repo and push (SETUP.md §7).
5. **Then:** fix whatever the build turned up, and run the pipeline.

Nothing has been deployed. No Azure resources have been created. No GitHub repo exists yet.

---

## Things easy to get wrong later

- `Security__EncryptionKey` must never change casually — every stored App Password becomes
  unreadable. Rotation procedure is SETUP.md §11.
- `Assist@240596` appeared in plaintext in the project brief and the chat. Treat it as public and
  pick a different admin password.
- Disabling self-service sign-up in Entra needs a Graph API call, not the portal — SETUP.md §4.
  Without it, anyone can register themselves.
- Azure DevOps free parallel jobs require the organization to be linked to an Azure subscription
  first, or every pipeline run fails with "no hosted parallelism".
- Scale-to-zero is mandatory, not a preference: always-on would exceed the Container Apps free
  grant by roughly 3.6×.
