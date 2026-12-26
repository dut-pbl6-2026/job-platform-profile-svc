# job-platform-profile-svc

Candidate and user profile service of the Vietnam Job Platform: .NET 10 API on port 5005 for profiles, CV sections and CV export (Typst templates in `templates/typst`, rendered by `src/Profile.Renderer`).

## Run

Prerequisites: `mise`, PostgreSQL, a running auth-svc, and `GITHUB_TOKEN` with `read:packages` (SharedKernel comes from GitHub Packages).

```bash
mise trust && mise install
# export the variables below first; the service does not read .env
mise exec -- dotnet run --project src/Profile.Api -- migrate
mise run run    # http://localhost:5005/health
```

## Test

Tests need PostgreSQL on `localhost:5432` (`postgres`/`postgres`, or set `TEST_POSTGRES`) and Typst (installed by `mise`).

```bash
mise run test
mise run format
```

## Configuration

| Variable | Purpose |
|----------|---------|
| `DATABASE_URL_PROFILE` | Npgsql connection string. |
| `Jwt__MetadataAddress` | auth-svc discovery URL, for example `http://localhost:5001/.well-known/openid-configuration`. |
| `PROFILE_ENCRYPTION_KEY` | Base64 of 32 random bytes (`openssl rand -base64 32`). Encrypts phone, address and date of birth. |
| `CV_RENDERER_URL` | Renderer service; required outside Development. |
| `TYPST_PATH`, `TYPST_TEMPLATE_ROOT`, `TYPST_WORK_ROOT` | Optional: render CVs locally in Development instead. |

Key rotation and optional variables: [AGENTS.md](AGENTS.md).

## More

- [Full stack](https://github.com/dut-pbl6-2026/job-platform-infra#readme)
- [Requirements](https://github.com/dut-pbl6-2026/job-platform-docs/blob/main/docs/srs/en/3-must-have-fr.md)
