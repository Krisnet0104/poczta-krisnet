# Security policy

## Reporting a vulnerability

Please report security problems privately through GitHub Security Advisories
for this repository (Security → Report a vulnerability), if enabled, or by
opening an issue that describes the problem **without** including passwords,
tokens, private e-mail content, or other secrets.

Please do not publish working exploits against other people's mailboxes.

## Supported versions

Only the latest release is supported with security fixes.

## Notes

- Mailbox passwords are encrypted at rest with Windows DPAPI (current user).
- Server auto-detection never sends the mailbox password.
- HTML mail is rendered as text; scripts from messages are not executed.
