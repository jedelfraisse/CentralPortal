# Email Repair (hidden admin page)

Use this when sign-in emails fail because the **saved email password is wrong**
(for example, `535 Invalid Username or Password` in `logs/email-errors.log`, or
the login page says sign-in emails are paused), and nobody can sign in to fix it
in Global Admin.

The page is at **`/email-repair`** on any site (e.g.
`https://centralportal.delfraisse.com/email-repair`). Nothing links to it, and
it asks search engines not to index it.

The form, and everything about how the mail account is kept, is the shared
mail package's (SharedCode's `Delfraisse.Mail`, the same on every Delfraisse
site). Central Portal keeps its values in the **`MailSettings`** table.

## How it works

1. Enter the **sending email account** (the username that logs in) and that
   account's **current password**.
2. The site checks the account against the saved one, then logs in to the mail
   server with that password. Nothing is sent.
3. If the mail server accepts it, the password is saved encrypted with this
   server's own keys and the attempt counter resets to 0. If sending was paused
   because the login was refused, the pause ends. Sign-in codes work again.

The page never shows the server, port, or saved account. The only thing it can
change is the saved password, and only to one the mail server has just accepted.

## Attempt limit

- Every attempt counts, whether the account or the password was wrong, and the
  page doesn't say which.
- After **5** failed attempts the page **locks**. There is no automatic unlock:
  someone with SQL access has to reset it.

## Paused sending

When the mail server refuses the login, or says the sender is blocked (straight
away, or in a bounce the background check finds), all sending pauses for an
hour (Global Admin → System → Email Server → Limits) instead of retrying. The
login page says so. Global Admin → Email Server shows why and has **Resume**.

## SQL

Replace `dbo` with the site's schema (stage uses `delfrais_1608`).

See everything saved (the password is encrypted):

```sql
SELECT [Key], [Value], UpdatedUtc FROM dbo.MailSettings;
```

Unlock after too many attempts:

```sql
UPDATE dbo.MailSettings SET [Value] = '0' WHERE [Key] = 'Mail.RepairFailedAttempts';
```

Allow more attempts than 5:

```sql
UPDATE dbo.MailSettings SET [Value] = '10' WHERE [Key] = 'Mail.RepairMaxAttempts';
```

End a pause without signing in:

```sql
DELETE FROM dbo.MailSettings WHERE [Key] = 'Mail.Pause';
```

Switch to a different sending account, or another server: edit the JSON in
`Mail.Account` (fields `host`, `port`, `useSsl`, `username`, `fromAddress`,
`fromName`, `replyTo`, `imapPort`), then use `/email-repair` with that account's
password:

```sql
UPDATE dbo.MailSettings
SET [Value] = JSON_MODIFY(JSON_MODIFY([Value], '$.username', 'bob@example.com'), '$.fromAddress', 'bob@example.com')
WHERE [Key] = 'Mail.Account';
```

**Never put a plain-text password in `Mail.Password` with SQL.** The site
expects it encrypted and sending will fail. Always save passwords through
`/email-repair` or Global Admin → System → Email Server.

The old `PortalConfig` columns (`SmtpHost` … `SmtpPassword`,
`EmailRepairFailedAttempts`) were copied into `MailSettings` once, at the first
startup with the shared package, and are no longer read.
