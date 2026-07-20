# Security Policy

## Supported versions

Infivoice is currently a development preview. Security fixes are applied to the latest commit on `main`; no released version is yet covered by a long-term support commitment.

## Reporting a vulnerability

Please do not open a public issue. Use GitHub's **Report a vulnerability** option in the repository Security tab to create a private report. Include the affected commit or version, Windows version, impact, reproducible steps, and a minimal proof of concept.

Do not include real voice recordings, private transcripts, credentials, or unrelated personal data. You can expect an initial acknowledgement within seven days. The maintainer will coordinate validation, a fix, and disclosure timing through the private report.

Security-sensitive areas include global keyboard hooks, Unicode input injection, update or packaging scripts, model download and integrity verification, local history/configuration handling, and privilege-boundary behavior.
