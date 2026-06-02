# 🚀 Azure Free Deployment Guide

Deploy CandidateAI Recruiter to Azure **for free** using Azure App Service F1 (Free Tier).

## ✅ What You Get

- **Completely Free** - No charges
- **24/7 Service** - App runs continuously
- **Monitoring** - Application Insights included
- **SSL/TLS** - Built-in HTTPS
- **Custom Domain** - Optional paid upgrade
- **Auto-scale** - Upgrade anytime if needed

> **Note:** Free tier will automatically pause after 60 minutes of idle time. When accessed again, it wakes up in seconds.

## 📦 Prerequisites

1. **Azure CLI** installed - [Download](https://learn.microsoft.com/cli/azure/install-azure-cli)
2. **Azure Account** - [Create Free](https://azure.microsoft.com/free/)
3. **Git** (optional, for CI/CD)

## 🎯 Deployment Steps

### Step 1: Install Azure Developer CLI

```bash
# macOS (using Homebrew)
brew install azd

# Or download from: https://aka.ms/azd/download
```

### Step 2: Login to Azure

```bash
az login
azd auth login
```

This opens a browser to authenticate. Complete the login flow.

### Step 3: Deploy the Application

From the project root directory:

```bash
cd /Users/adarshsharma/Public/vsdbg/CandidateAILinkedIn

# Initialize azd environment (first time only)
azd init

# Preview what will be created
azd provision --preview

# Deploy everything (provisions infrastructure + deploys app)
azd up
```

### Step 4: Configure Azure AD Credentials

After deployment, you need to set your Azure AD credentials in App Service:

```bash
# Get your App Service name from the deployment output
APP_SERVICE_NAME="<name-from-deployment-output>"
RESOURCE_GROUP="rg-<project>-<env>"

# Set environment variables for your Azure AD app
az webapp config appsettings set \
  --name $APP_SERVICE_NAME \
  --resource-group $RESOURCE_GROUP \
  --settings \
    Azure__TenantId="YOUR_TENANT_ID" \
    Azure__ClientId="YOUR_CLIENT_ID" \
    Azure__ClientSecret="YOUR_CLIENT_SECRET"
```

Or use Azure Portal:
1. Go to App Service → Configuration → Application Settings
2. Add these variables:
   - `Azure__TenantId`
   - `Azure__ClientId`
   - `Azure__ClientSecret`

### Step 5: Access Your Application

After deployment completes, you'll see output like:

```
Deployment successful!
Your application is running at: https://candidateai-prod-xxxx.azurewebsites.net
```

Open that URL in your browser! 🎉

## 📊 Monitor Your App

### View Logs
```bash
azd monitor
```

Or in Azure Portal:
1. Go to your App Service
2. Click "Log Stream" to see real-time logs
3. Check "Application Insights" tab for metrics

### Check Performance
- Go to Azure Portal → App Service → Metrics
- View CPU, Memory, Requests, Errors, Response Time

## 🔄 Update Deployment

When you make changes locally:

```bash
cd /Users/adarshsharma/Public/vsdbg/CandidateAILinkedIn

# Update code
git add .
git commit -m "Your changes"

# Redeploy
azd up
```

## 💾 Redeploy Only (No Infrastructure Changes)

```bash
azd deploy
```

## 🗑️ Clean Up

Delete all Azure resources (stops charges if upgraded):

```bash
azd down
```

## 🔐 Security Notes

⚠️ **IMPORTANT:** Never commit these to Git:
- `appsettings.json` with secrets
- Azure credentials
- Client secrets

These are already in `.gitignore`, but double-check before pushing!

### Best Practice: Use Azure Key Vault

For production, store secrets in Key Vault instead of App Settings:

```bicep
// The Bicep file already includes managed identity setup
// You can extend it to use Key Vault
resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  // ... configuration
}
```

## 📈 When You Need to Scale Up

If you exceed free tier limits:

```bash
# Change to Basic tier (B1)
az appservice plan update \
  --name candidateai-plan-prod \
  --resource-group rg-candidateai-prod \
  --sku B1
```

Costs: ~$10-15/month for Basic tier

## 🆘 Troubleshooting

### App not starting?
```bash
azd monitor
# or check logs in Azure Portal
```

### Can't connect to database?
- For SQLite: Included in app, works on free tier
- For Azure SQL: Would need separate database service

### Blue screen / 502 errors?
1. Check Azure Portal → Log Stream
2. Restart the app: `az webapp restart --name <name> --resource-group <group>`

### Slow startup after idle?
- Normal on free tier (first-request cold start)
- Upgrade to B1 tier for "Always On"

## 📝 File Structure

```
CandidateAILinkedIn/
├── azure.yaml                 # AZD configuration
├── infra/
│   ├── main.bicep            # Infrastructure definition
│   └── main.parameters.json   # Parameters
├── .azure/
│   ├── config.json           # AZD environment config
│   └── state.json            # (auto-generated)
├── CandidateAI.Web/          # Application code
└── .gitignore                # Prevent secrets in Git
```

## 📚 Learning Resources

- [Azure Developer CLI Docs](https://learn.microsoft.com/azure/developer/azure-developer-cli/)
- [Bicep Documentation](https://learn.microsoft.com/azure/azure-resource-manager/bicep/)
- [App Service Free Tier](https://learn.microsoft.com/azure/app-service/overview-free-plan)

## ✨ Next Steps

1. ✅ Deploy to Azure
2. Test email functionality with Gmail/Outlook
3. Monitor logs in Azure Portal
4. Set up GitHub Actions for auto-deploy on git push (optional)

---

**Questions?** Check Azure Portal logs or error messages from `azd up` for detailed diagnostics.
