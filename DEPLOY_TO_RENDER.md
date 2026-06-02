# Deploy CandidateAI to Render (Free Plan)

This repo is already prepared for Render with:
- `Dockerfile`
- `render.yaml`

## 1. Push this folder to a Git provider
Render deploys from GitHub/GitLab/Bitbucket.

## 2. Create service from Blueprint
1. Log in to Render.
2. Click **New** -> **Blueprint**.
3. Select this repository.
4. Render will detect `render.yaml` and create a web service.
5. Keep **Plan** as **Free**.

## 3. Set required environment variables
In Render service settings, add values for these keys:
- `PDL__ApiKey`
- `AzureOpenAI__Endpoint`
- `AzureOpenAI__ApiKey`
- `AzureOpenAI__DeploymentName`
- `Azure__TenantId`
- `Azure__ClientId`
- `Azure__ClientSecret`

`ASPNETCORE_ENVIRONMENT=Production` is already set by `render.yaml`.

## 4. Deploy
Trigger deploy. The app listens on Render's dynamic `PORT` automatically via `Dockerfile` command.

## 5. Verify
- Open the Render URL.
- Check `/` loads.
- Exercise core pages/features.

## Notes
- Free plan sleeps after inactivity (cold starts on next request).
- Local SQLite data is not durable across container restarts on free hosting. If you need persistence, switch to a managed DB.
- Rotate secrets if they were ever committed to source files.
