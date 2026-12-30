# ServiceApp.Web

React + TypeScript + Vite frontend for the ServiceApp service-station API. The legacy WPF client and `ServiceApp.Api` source remain separate and are not modified by this project.

## Prerequisites

- Node.js and npm
- The ASP.NET Core API running on `http://localhost:5234`
- The API must be configured with `Jwt__SigningKey` when manager authentication is needed

A new API database has no manager account by default. A manager must be provisioned through the deployment/bootstrap process before using the manager login, users, or reports screens. The public request dashboard works without an account.

## Run locally

From `ServiceApp.Web`:

```bash
npm install
npm run dev
```

Open the Vite URL shown in the terminal, normally `http://localhost:5173`.

During local development, Vite proxies every `/api` request to `http://localhost:5234`, avoiding CORS changes in the backend. The proxy is configured in `vite.config.ts`.

## API URL configuration

By default the frontend uses relative `/api` paths, which is correct for the Vite proxy. For a deployed frontend, set `VITE_API_URL` to the API origin:

```bash
VITE_API_URL=https://api.example.com npm run build
```

An optional `.env.example` can be copied to `.env.local`; environment files are ignored by git.

## Build and test

```bash
npm run test
npm run build
npm run preview
```

The app stores only the JWT access token, expiry, and safe user projection in `localStorage`; passwords are never stored. A 401 from a protected manager endpoint clears the session and returns the user to the public request desk.
