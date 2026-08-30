# PitchDesk — Getting started

**https://pitchdesk.nicehill-74420f39.centralus.azurecontainerapps.io**

About ten minutes. Most of it is step 2.

---

## 1 · Sign in

Sign in with the address and temporary password the admin gave you. You'll set your own password
immediately.

The first load of the day can take a minute — the app sleeps when idle.

---

## 2 · Connect your email

PitchDesk sends from your real Gmail, which needs a **App Password** from Google. That requires
**2-Step Verification** to be on.

**A. Open a private/incognito window** (`Ctrl+Shift+N`, or `Ctrl+Shift+P` in Firefox) and sign in to
**https://myaccount.google.com** with the Gmail you want to send from.

> Use a private window. With several Google accounts signed in, the pages below silently use the
> wrong one, and it fails later with an error that doesn't say so.

**B. Turn on 2-Step Verification** → **https://myaccount.google.com/signinoptions/twosv**

Skip if it already says *is on*. Otherwise: confirm password → phone number → **Text message** →
enter the code → **Turn on**.

**C. Create the App Password** → **https://myaccount.google.com/apppasswords**

Type `PitchDesk` → **Create** → copy the 16 characters. **Shown once.** Spaces don't matter.

**D. Add it** → in PitchDesk, **Sender emails → Add address**

| Field | Value |
|---|---|
| Email address | the Gmail from step A |
| Display name | your name, as recruiters should see it |
| App Password | the 16 characters from step C |

Leave the SMTP settings alone. **Save.**

**E. Click Test.** Green means done.

---

## 3 · Create a profile

**Profiles → New profile** — one per role you're applying for, e.g. "Senior .NET Engineer".

Upload that role's resume. It attaches automatically to every email sent from this profile.

---

## 4 · Write your pitch

**Templates → Add template**, under that profile. Name, subject, body.

Write it generically — the same text goes to everyone in one send.

---

## 5 · Send

**EmailAssist** → pick sender, profile, template. Subject and body fill in.

**Send to yourself first** to check it looks right and the resume is attached.

Then paste recipients into To / Cc / Bcc — commas, semicolons or one per line all work.

**Each address in To gets its own separate email**, so nobody sees who else you contacted. Cc and Bcc
are copied on the first one only. Up to 25 per send; sending pauses a few seconds between each, so a
full batch takes a minute or two — leave the page open.

---

## 6 · Tracking a position

Tick **Track this position** before sending and give the role a name. It then appears under
**Positions**, showing how many emails you have sent, when the last one went, and how long ago.

Tracking needs exactly one address in To — a position is one recruiter offering one role.

On the Positions tab:

- **Follow up** opens EmailAssist with the recruiter and position locked and everything else
  prefilled. The follow-up threads into the original conversation rather than arriving as a fresh
  cold email.
- **Emails** expands the full list, so you can see how often you have actually followed up.
- **Close** ends the conversation, with an optional note. It warns if fewer than 30 days have passed
  since your first email — most replies come after the second or third contact.
- **Rename** fixes a typo. The recruiter address is fixed once set.

---

## Good to know

- Editing subject or body before sending affects that send only; the template is unchanged.
- You're warned if you emailed someone in the last 30 days. Press send again to proceed.
- Gmail's cap is ~500 recipients/day. Going past it locks your account out of sending temporarily.
- Mail lands in your own Gmail Sent folder; replies come to you. **History** shows every send.
- Nobody can see your App Password, including the admin. Revoke it any time at
  **https://myaccount.google.com/apppasswords**.

---

## If something fails

| Message | Fix |
|---|---|
| "This account has not been approved for PitchDesk" | Ask the admin to approve your address, then sign in again |
| Test: "mail server rejected those credentials" | Wrong Google account — redo steps A–C in a fresh private window |
| Same after a new App Password | Check 2-Step Verification is still on — turning it off revokes all App Passwords |
| Test: "could not reach the mail server" | SMTP host should be `smtp.gmail.com`, port `587` |
| Still stuck | Check **https://myaccount.google.com/notifications** for a security alert to approve |
