# ExamSphere Security Review and Deployment Checklist

## Implemented controls in this MVP

- JWT bearer authentication validates issuer, audience, signing key and lifetime.
- Each authenticated API request checks that the account is active and its current role, email and name still match the JWT claims. Deactivation, role changes and profile edits therefore invalidate existing tokens on the next request.
- Passwords are hashed with PBKDF2-SHA256, a random per-password salt, 310,000 iterations and constant-time comparison. Unknown or inactive accounts also perform a dummy password-hash verification to reduce login timing-based email enumeration. New user creation requires at least 12 characters.
- Login is rate-limited to 20 requests per source IP per minute.
- All controllers except login are authenticated or protected by explicit role policies; health is intentionally public.
- Student attempts are scoped to the authenticated student. Answer writes verify attempt ownership, question membership and option/question membership. Correct-answer flags are not sent to student clients.
- Results remain hidden from students until published by an Administrator or the owning Examiner.
- Examiners are scoped to examinations they created for management, results and monitoring.
- User management prevents self-deactivation/self-role-change and protects the last active administrator.
- Event types are allow-listed, details are length-limited, and an attempt can store at most 300 activity events.
- Request bodies are capped at 1 MiB. Browser security response headers are set. Swagger is available only in Development.
- Database access uses EF Core parameterized queries. Unique indexes protect email, exam assignments, attempts, answers and result generation.
- Demo users are seeded only in Development on an empty database and require a unique password configured in local User Secrets.

## Required before public/production deployment

1. Configure HTTPS/TLS at the host or reverse proxy; never expose the API over plain HTTP to the public internet.
2. Set unique deployment-managed database and JWT secrets. Do not reuse development secrets or demo credentials.
3. Set `ASPNETCORE_ENVIRONMENT=Production`; verify Swagger and demo seeding are unavailable.
4. Restrict PostgreSQL to the application host/network, use a least-privilege database account, and enable backups.
5. Configure `AllowedHosts` to the exact API hostname and `Frontend:Origin` to the exact production frontend origin; do not use wildcard host filtering or CORS.
6. Keep dependencies patched and run dependency, static-analysis, authorization, negative-path and load tests.
7. Add operational monitoring, structured audit retention and a process for secret rotation and incident response.

## Known limitations

- The frontend stores the bearer token in localStorage. A successful same-origin XSS could steal it; avoid untrusted HTML and use a backend-for-frontend with HttpOnly, Secure, SameSite cookies for a production-grade deployment.
- The current login limiter is per source IP and in-memory; it resets on restart and is not distributed across multiple API instances. Add a shared limiter and account-level controls for a scaled deployment.
- No email verification, password reset, refresh-token rotation, MFA or account lockout workflow is implemented.
- Browser activity monitoring is best-effort and must not be treated as proof of cheating.
- This is a hackathon MVP security pass, not a formal penetration test or production certification.
