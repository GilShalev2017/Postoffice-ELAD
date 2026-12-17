# Deploying to Azure

Three one-time parts, then every push to `main` deploys automatically.

## 1. Entra External ID (Azure portal, about 15 minutes)

1. **Create the external tenant.** Microsoft Entra admin center → *Entra ID* → *Overview* → *Manage tenants* → *Create* → **External**. Note the **subdomain** (`<sub>.ciamlogin.com`) and the **tenant id**. Switch to that tenant for the next steps.
2. **App registration `bank-api`.**
   - *Expose an API* → set Application ID URI to `api://<api-client-id>` → *Add a scope* `access_as_user` (admins and users can consent).
   - *Manifest*: set `"requestedAccessTokenVersion": 2` (v2 tokens).
   - Note its **client id**.
3. **App registration `bank-web`.**
   - *Authentication* → *Add a platform* → **Single-page application** → redirect URI `http://localhost:5173`.
   - *API permissions* → *Add* → *My APIs* → `bank-api` → `access_as_user` → *Grant admin consent*.
   - Note its **client id**.
4. **User flow.** *External Identities* → *User flows* → *New user flow* → **Email with password**, collect **Display Name** → *Applications* → add `bank-web`.

After the first deploy, add the Static Web App URL (shown in the workflow summary) as a second SPA redirect URI on `bank-web`.

## 2. Azure + GitHub (one script)

Needs `az` (logged in to your Azure subscription, not the external tenant) and `gh` (logged in to GitHub).

```powershell
gh repo create <you>/Postoffice-ELAD --private --source . --push   # if the repo does not exist yet

powershell -ExecutionPolicy Bypass -File scripts\azure-setup.ps1 `
  -GitHubRepo <you>/Postoffice-ELAD `
  -EntraTenantSubdomain <sub> -EntraTenantId <external-tenant-id> `
  -EntraSpaClientId <bank-web-client-id> -EntraApiClientId <bank-api-client-id>
```

It creates the resource group, a deployment identity that GitHub uses through **OIDC** (no stored Azure password), and the GitHub secrets and variables.

## 3. Deploy

Push to `main`, or run **Actions → deploy → Run workflow**. Pipeline:

`ci` (build, unit + integration tests, frontend tests) → `infra` (Bicep) → `api` (publish + `/health` smoke test) and `web` (build + Static Web App).

## Local frontend against the local API

Copy `web/.env.example` to `web/.env.local`, fill in the same Entra values, then run the API (`dotnet run --project src/Bank.Api`) and `npm run dev` in `web`.

## Shortcuts taken for the MVP (production follow-ups)

| Shortcut | Production version |
| --- | --- |
| SQL login with a generated password, stored in Key Vault | Entra-only SQL auth; the API's managed identity as a contained database user |
| Migrations applied by the API at startup (one instance) | EF migration bundle as a pipeline step before the app deploy |
| SQL firewall allows Azure services | Private endpoint + VNet integration |
| Single environment | `dev` / `prod` resource groups, deploy to prod with an approval gate |
