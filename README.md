# DoIt

DoIt is a fast, calm personal task manager that works on phone and laptop. You capture a task in seconds by typing it in plain language (`Call mom tomorrow 6pm #Family @phone p2`), and the app turns it into a structured task with a date, project, label, and priority. Opening the app shows what matters today, with overdue items first, and nothing else competes for attention.

It is a full-stack web app (installable PWA) with its own backend (**.NET 8** Clean Architecture), database (**PostgreSQL 16**), and authentication, deployed on free-tier cloud services. It is built for one user first (you), but designed so that accounts, sharing, and reminders can be added later without rewriting the core.

## Repository Structure

```text
DoIt/
├── Server/                  # .NET 8 Backend (Domain, Application, Infrastructure, Api, Tests)
├── Client/                  # React + Vite PWA + Cloudflare Pages Functions (/api/* proxy)
├── shared/                  # Cross-language parser fixtures verified by xUnit and Vitest
└── .github/workflows/ci.yml # Automated build, tests, and Docker verification
```

## Local Development

1. Start PostgreSQL 16:
   ```bash
   docker compose up -d
   ```
2. Run the .NET 8 API from Visual Studio (uses `launchSettings.json` on `http://localhost:5280` / `https://localhost:7280`) or via CLI:
   ```bash
   cd Server
   dotnet run --project src/DoIt.Api
   ```
3. Run the React PWA (`http://localhost:5173`, proxying `/api/*` to `VITE_API_ORIGIN` or `http://localhost:5280` by default):
   ```bash
   cd Client
   npm install
   npm run dev
   ```

## Running Tests

- **Backend (Unit + PostgreSQL Testcontainers Integration):**
  ```bash
  cd Server
  dotnet test DoIt.sln
  ```
- **Frontend (Typecheck + Vitest):**
  ```bash
  cd Client
  npm run lint && npm test && npm run build
  ```

## Free-Tier Deployment (No GitHub App Required)

1. **Database (Neon):** Create a free PostgreSQL 16 database and copy the `postgresql://...` connection string (the backend normalizes Neon URIs automatically).
2. **Backend (Render):** Create a Docker Web Service using the public Git URL (or a prebuilt GHCR/Docker image) with Dockerfile Path `Server/Dockerfile`, Root Directory blank, Health Check `/api/v1/health/live`, and set `ConnectionStrings__Default` + `Jwt__SigningKey` as secrets.
3. **Frontend + Same-Origin Proxy (Cloudflare Pages):** Build `Client/` (`npm run build` -> outputs `dist/` including `_worker.js`), upload `dist/` via Dashboard drag-and-drop or CI (`wrangler-action`), and set `API_ORIGIN` to your Render URL in Cloudflare Pages **Settings -> Variables and Secrets** so `/api/*` proxies on the same origin.
