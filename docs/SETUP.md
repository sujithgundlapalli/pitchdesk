# PitchDesk — Setup Runbook

Do these in order. Everything here lands inside a free allowance; nothing in this document costs money.

Two vocabularies get confused constantly, so pin them down first:

- **Tenant admin** — you, signing in to `entra.microsoft.com` with your existing Azure account. Manages the directory.
- **App admin** — `myassistadmin@gmail.com`, a normal user account inside PitchDesk that the app grants extra screens to. Cannot administer Azure.

---

## 1 · Gmail App Passwords

Needed twice: once for `myassistadmin@gmail.com` (so PitchDesk can email you access requests), and once per sending address any user adds.

1. Sign in to the Google account → https://myaccount.google.com/security
2. Turn on **2-Step Verification**. App Passwords do not exist without it — there is no way around this.
3. Go to https://myaccount.google.com/apppasswords
4. Name it `PitchDesk` → **Create**
5. Copy the **16-character password**. It is shown exactly once. Spaces in the display are cosmetic; they can be included or stripped.

The admin one goes into configuration as `AdminMail__AppPassword` (§8). User ones get pasted into the app's *Email Accounts* screen and are AES-encrypted immediately.

Worth knowing: mail sent through SMTP still lands in that mailbox's **Sent** folder automatically, and free Gmail caps at roughly 500 recipients per day.

**Optional Gmail filter** so access requests are easy to spot — Gmail → Settings → Filters → Create:
`from:myassistadmin@gmail.com subject:"PitchDesk access request"` → apply label **PitchDesk**, never send to spam.

---

## 2 · Entra External ID tenant

1. https://entra.microsoft.com → sign in with your Azure account
2. **Identity → Overview → Manage tenants → Create**
3. Choose tenant type **External** → Continue
4. Organization name `PitchDesk`, initial domain `pitchdesk` (gives `pitchdesk.onmicrosoft.com`), pick your country — **this is permanent**, it sets the data residency
5. On the next step link your **pay-as-you-go subscription** and a resource group (create `rg-pitchdesk`). External ID requires a linked subscription for billing even while you are inside the free 50,000 MAU tier
6. **Review + create**. Provisioning takes a few minutes

Afterwards, switch directories with the **Settings (gear) icon → Directories + subscriptions** whenever you need to work in this tenant rather than your main one.

Record two values — you will need them repeatedly:
- **Tenant ID** (a GUID, on the tenant Overview blade)
- **Authority**: `https://pitchdesk.ciamlogin.com/<tenant-id>/v2.0`

---

## 3 · App registrations

Two registrations: one for the browser app, one for the API it calls.

### 3a · The API
1. In the external tenant → **Entra ID → App registrations → New registration**
2. Name `PitchDesk API`, accounts in this organizational directory only → Register
3. **Expose an API → Add** next to Application ID URI → accept the default `api://<client-id>` → Save
4. **Add a scope**: name `access_as_user`, admin consent display name "Access PitchDesk as the signed-in user", state Enabled → Add scope
5. Copy the **Application (client) ID** → this is `Entra__Audience`

### 3b · The SPA
1. **New registration**, name `PitchDesk Web`
2. Platform **Single-page application**, redirect URI — put a placeholder for now, e.g. `http://localhost:5173`. You will add the real Container Apps URL in §6 once it exists
3. Register, then **API permissions → Add a permission → My APIs → PitchDesk API → Delegated → access_as_user → Add**
4. **Grant admin consent** for the tenant (button on the same blade) so no user ever sees a consent prompt
5. Copy this **Application (client) ID** → this is the SPA's `VITE_ENTRA_CLIENT_ID`

Under **Authentication**, confirm *Access tokens* and *ID tokens* are enabled for the SPA platform, and add `http://localhost:5173` as a second redirect URI so local development works.

### 3c · Sign-in user flow
1. **Entra ID → External Identities → User flows → New user flow**
2. Name `PitchDeskSignIn`, identity provider **Email with password**
3. Create it, open it, then **Applications → Add application → PitchDesk Web**

---

## 4 · Lock the door: the approval gate

By default an External ID user flow lets anyone create an account. Microsoft only exposes the
off switch through a Graph call, and that call is **blocked for a personal Microsoft account acting
as tenant admin** — external tenants restrict Microsoft's own admin tooling apps, so both Graph
PowerShell and Graph Explorer fail with error 530035.

So PitchDesk does not depend on that setting. **The app enforces its own allowlist:** a valid Entra
token is not enough — the address must also be an *Approved* access request, or listed in
`Admin__Emails`. Anyone else gets a "not approved" page and no account.

This is the stronger arrangement anyway. Entra authenticates; PitchDesk authorises. Someone who
registers themselves in the directory ends up with a directory account and nothing else.

Nothing to do in this step. Two consequences to remember:

- **Approve before they sign in.** The Admin screen's approval is what grants access, so flip it
  to Approved *before* telling someone to try. Approving after a refused attempt works fine — they
  just sign in again.
- Self-registered strangers can still accumulate as unused accounts in the directory. Harmless, but
  if you later get a work account with tenant-admin rights, the Graph `PATCH` on
  `identity/authenticationEventsFlows` with `isSignUpAllowed: false` closes that too.

## 5 · Create the admin user

This is also the exact procedure for every future user, so it is worth doing carefully once.

### Portal route (simple, but forces a password change)
1. External tenant → **Entra ID → Users → New user → Create new external user**
2. **Sign-in method** = Email, **Value** = `myassistadmin@gmail.com`
3. **Display name** = Admin
4. Copy the auto-generated temporary password
5. **Review + create**

Caveat: an account created this way **must reset its password at first sign-in**. That is Entra's behaviour, not a PitchDesk setting. It is a one-time prompt on the Microsoft-hosted page and the user picks their own password from then on.

### Graph route (set your own password, no forced reset)
If you specifically want to hand someone a password that just works, use Graph Explorer with the `User.ReadWrite.All` permission:

```http
POST https://graph.microsoft.com/v1.0/users

{
  "accountEnabled": true,
  "displayName": "Admin",
  "mailNickname": "admin",
  "userPrincipalName": "admin@pitchdesk.onmicrosoft.com",
  "identities": [
    { "signInType": "emailAddress", "issuer": "pitchdesk.onmicrosoft.com", "issuerAssignedId": "myassistadmin@gmail.com" }
  ],
  "passwordProfile": { "password": "<pick a strong one>", "forceChangePasswordNextSignIn": false }
}
```

> **Change the password.** `Assist@240596` was written in plaintext into the project brief and this chat, so treat it as public. Pick something new, and store it in a password manager rather than a document.

Finally, make sure `myassistadmin@gmail.com` appears in the `Admin__Emails` configuration value (§8) — that, and only that, is what reveals the Admin tab.

---

## 6 · Azure SQL (free offer)

1. Azure portal → **SQL databases → Create**
2. Subscription = your PAYG, resource group `rg-pitchdesk`
3. Database name `pitchdesk`. Create a new server `sql-pitchdesk-<something-unique>`, pick your region, and choose **Microsoft Entra authentication** with your account as admin (add SQL authentication too if you want a plain connection string for the pipeline)
4. On the Compute + storage step, click **Configure database** and turn on **Apply offer** for the free offer — you should see *General Purpose, Serverless, 100,000 vCore seconds free per month*
5. Leave the free-limit behaviour on **auto-pause the database** rather than continue-and-bill. This choice is one-way — switching to billed cannot be reverted
6. Networking → **Allow Azure services and resources to access this server** = Yes (this is how Container Apps reaches it)
7. Create

Then set the guardrails:
- Database → **Metrics** → chart `Free amount consumed` → **New alert rule** at 80%, action = email `myassistadmin@gmail.com`
- Subscription → **Cost Management → Budgets** → a $1 monthly budget with an alert, as a backstop against anything silently leaving a free tier

Copy the ADO.NET connection string → `ConnectionStrings__Sql`.

---

## 7 · GitHub repo and container registry

1. Create a **public** repo `pitchdesk` under https://github.com/sujithgundlapalli
2. Push the code (from `F:\WS\MyAssist\pitchdesk`):

```bash
git init
git add .
git commit -m "PitchDesk initial commit"
git branch -M main
git remote add origin https://github.com/sujithgundlapalli/pitchdesk.git
git push -u origin main
```

3. Create a classic **Personal Access Token** with the `write:packages` scope (GitHub → Settings → Developer settings → Tokens). The pipeline uses it to push images to `ghcr.io`
4. After the first image is pushed, open the package's settings on GitHub and set its visibility to **Public** — that is what lets Container Apps pull it without storing registry credentials

---

## 8 · Azure Container Apps

1. Azure portal → **Container Apps → Create**
2. Resource group `rg-pitchdesk`, name `pitchdesk`, region matching your SQL server
3. Create a new **Consumption** environment. Do **not** add a dedicated workload profile — that has a base charge
4. On the Container tab, start from the quickstart image; the pipeline replaces it on first deploy
5. Ingress: **Enabled**, accepting traffic from anywhere, target port **8080**
6. Create

Then tune it (Application → Containers → Edit and deploy → Scale):
- CPU **0.25**, memory **0.5 Gi**
- **Min replicas 0**, max replicas 2
- HTTP scale rule, 30 concurrent requests

Add configuration under **Containers → Edit and deploy → Environment variables**. Create these four as **secrets** first (Settings → Secrets), then reference them:

| Name | Secret? | Value |
|---|---|---|
| `ConnectionStrings__Sql` | ● | from §6 |
| `Security__EncryptionKey` | ● | run `openssl rand -base64 32` |
| `AdminMail__AppPassword` | ● | from §1 |
| `Entra__Authority` | | `https://pitchdesk.ciamlogin.com/<tenant-id>/v2.0` |
| `Entra__Audience` | | API client ID from §3a |
| `Entra__SpaClientId` | | SPA client ID from §3b |
| `Admin__Emails` | | `myassistadmin@gmail.com` |
| `AdminMail__Host` | | `smtp.gmail.com` |
| `AdminMail__Port` | | `587` |
| `AdminMail__Address` | | `myassistadmin@gmail.com` |
| `Send__DailyRecipientCap` | | `400` |

Copy the app's **Application URL** and go back to §3b to add `https://<that-url>` as an SPA redirect URI.

> `Security__EncryptionKey` is generated once and never changes. If it changes, every stored SMTP password becomes undecryptable and every user has to re-enter their app password. Back it up somewhere safe.

---

## 9 · Azure DevOps

### 9a · Unlock the free pipeline grant
1. https://dev.azure.com/GenCodes → **Organization settings** (bottom-left) → **Billing**
2. **Set up billing** → select your pay-as-you-go subscription → Save
3. Leave *Paid parallel jobs* at **0**

That grants 1 Microsoft-hosted parallel job and 1,800 minutes/month for private projects, at no charge.

If your subscription does not appear in the dropdown, the DevOps organization and the subscription are in different Entra directories. Two ways out: change the organization's directory in Organization settings, or switch CI to **GitHub Actions**, which is free and unlimited for public repos. Tell me which and I will supply the workflow file.

### 9b · Service connections
Project settings → **Service connections → New**:
- **GitHub** → authorize → name it `github-sujithgundlapalli`
- **Azure Resource Manager** → workload identity federation → scope to `rg-pitchdesk` → name it `azure-pitchdesk`

### 9c · Pipeline variables
Create a variable group `pitchdesk-prod` (Pipelines → Library), and mark the last two as secret:

| Variable | Value |
|---|---|
| `containerAppName` | `pitchdesk` |
| `resourceGroup` | `rg-pitchdesk` |
| `sqlServerName` | `sql-pitchdesk-<yours>` (server name only, no `.database.windows.net`) |
| `ghcrImage` | `ghcr.io/sujithgundlapalli/pitchdesk` |
| `ghcrUser` | `sujithgundlapalli` |
| `sqlConnectionString` | 🔒 from §6 |
| `ghcrToken` | 🔒 the PAT from §7 |

### 9d · Create the pipeline
Pipelines → New pipeline → **GitHub** → pick the repo → **Existing Azure Pipelines YAML file** → `/azure-pipelines.yml` → Run.

The deploy stage targets an environment called `pitchdesk-prod`. Azure DevOps creates it on the first run; you can add an approval gate to it later if you want one.

---

## 10 · Recurring: onboarding a new user

Roughly two minutes per person.

1. The request arrives by email and appears under **Admin → Access requests** in PitchDesk
2. Mark it **Approved** — this is what grants access, and it has to come first
3. Create the account — §5, either route
4. Hand them the password out of band (not by email)
5. They sign in; PitchDesk creates their row and they land on an empty Profiles page

For someone who never used the public form, use **Pre-approve an email** on the Admin screen to
create an approved entry directly.

To remove someone: disable the account in Entra (this stops sign-in immediately) and set them inactive in **Admin → Users**.

---

## 11 · Rotating the encryption key

Only if the key leaks. There is no automated path, by design.

1. Generate a new key: `openssl rand -base64 32`
2. Set it as `Security__EncryptionKeyNext` alongside the existing one and redeploy
3. Every user opens **Email Accounts** and re-enters their app password — it gets written under the new key
4. Remove the old key and rename `…KeyNext` to `Security__EncryptionKey`

Simplest alternative for a handful of users: change the key, and have everyone re-enter their app password once. Nothing else in the database is encrypted.
