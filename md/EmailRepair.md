# Email Repair (hidden admin page)

Use this when sign-in emails fail because the **stored SMTP password is wrong**
(for example, `535 Invalid Username or Password` in `logs/email-errors.log`),
and nobody can sign in to fix it in Global Admin.

The page is at **`/email-repair`** on any site (e.g.
`https://centralportal.delfraisse.com/email-repair`). Nothing links to it, and
it asks search engines not to index it.

## How it works

1. Enter the **sending email account** (the SMTP username) and that account's
   **current password**.
2. The site checks the account against `PortalConfig.SmtpUsername`, then logs
   in to the configured mail server with that password. Nothing is sent.
3. If the mail server accepts it, the password is saved encrypted with this
   server's own keys and the attempt counter resets to 0. Sign-in codes work
   again.

The page never shows the server, port, or configured account. The only thing
it can change is the stored password, and only to one the mail server has just
accepted.

## Attempt limit

- Every attempt counts, whether the account or the password was wrong, and the
  page doesn't say which.
- After **5** failed attempts the page **locks**. There is no automatic unlock:
  someone with SQL access has to reset it.
- Every attempt is written to `logs/email-errors.log` in the site folder. Passwords
  are never logged.

## SQL

Replace `dbo` with the site's schema (stage uses `delfrais_1608`).

Check the settings and the counter:

```sql
SELECT SmtpHost, SmtpPort, UseSsl, SmtpUsername, SmtpFromAddress,
       EmailRepairFailedAttempts, EmailRepairMaxAttempts
FROM dbo.PortalConfig;
```

Unlock after too many attempts:

```sql
UPDATE dbo.PortalConfig SET EmailRepairFailedAttempts = 0 WHERE Id = 1;
```

Allow more attempts than 5:

```sql
UPDATE dbo.PortalConfig SET EmailRepairMaxAttempts = 10 WHERE Id = 1;
```

Switch to a different sending account (e.g. to test with another mailbox), then
use `/email-repair` with that account's password:

```sql
UPDATE dbo.PortalConfig
SET SmtpUsername = 'bob@example.com',
    SmtpFromAddress = 'bob@example.com'
WHERE Id = 1;
```

Change the mail server or encryption, if needed:

```sql
UPDATE dbo.PortalConfig
SET SmtpHost = 'mail.example.com', SmtpPort = 587, UseSsl = 1
WHERE Id = 1;
```

**Never put a plain-text password in `SmtpPassword` with SQL.** The site expects
it encrypted and sending will fail. Always save passwords through
`/email-repair` or Global Admin → System → Email Server.
