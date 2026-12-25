# Country Document Submission — Angular Frontend

Standalone Angular (v22) web UI for consuming the **Country Document Submission API**.

## Running Locally

1. Start the backend API from Visual Studio (**F5**) or via CLI (`dotnet run --project ../backend/CountryDocumentSubmission.Api`).
2. Install dependencies and start the Angular dev server:

```powershell
npm install
npm start
```

3. Open **`http://localhost:4200`**.

All `/api/*` requests are proxied to `https://localhost:7215` via `proxy.conf.json`.

## Scripts

- `npm start` — Run dev server on `http://localhost:4200` with API proxy
- `npm run build` — Production build
- `npm test -- --watch=false` — Run Vitest unit tests
