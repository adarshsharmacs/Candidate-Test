// Azure infrastructure for CandidateAI Recruiter Application
// Deploys to Azure App Service (Free Tier)
// Resources: App Service Plan, App Service, Application Insights, Log Analytics

targetScope = 'resourceGroup'

// Parameters
param projectName string = 'candidateai'
param environmentName string = 'prod'
param location string = resourceGroup().location

// Naming convention
var resourceToken = uniqueString(resourceGroup().id)
var appServiceName = '${projectName}-${environmentName}-${substring(resourceToken, 0, 4)}'
var appServicePlanName = '${projectName}-plan-${environmentName}'
var logAnalyticsName = '${projectName}-log-${environmentName}'
var appInsightsName = '${projectName}-insights-${environmentName}'

// App Service Plan - Free Tier (F1)
// This is completely free: no cost, automatic sleep after 60 min idle
resource appServicePlan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: appServicePlanName
  location: location
  sku: {
    name: 'F1'
    capacity: 1
  }
  properties: {
    reserved: false
  }
}

// Log Analytics Workspace for monitoring
resource logAnalyticsWorkspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsName
  location: location
  properties: {
    sku: {
      name: 'PerGB2018'
    }
    retentionInDays: 30
  }
}

// Application Insights for monitoring
resource appInsights 'Microsoft.Insights/components@2020-02-02' = {
  name: appInsightsName
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logAnalyticsWorkspace.id
    publicNetworkAccessForIngestion: 'Enabled'
    publicNetworkAccessForQuery: 'Enabled'
  }
}

// App Service - The Blazor application
resource appService 'Microsoft.Web/sites@2023-12-01' = {
  name: appServiceName
  location: location
  tags: {
    'azd-service-name': 'web'
  }
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    serverFarmId: appServicePlan.id
    siteConfig: {
      appSettings: [
        {
          name: 'ASPNETCORE_URLS'
          value: 'http://+:8080'
        }
        {
          name: 'ASPNETCORE_ENVIRONMENT'
          value: 'Production'
        }
        {
          name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
          value: appInsights.properties.ConnectionString
        }
        {
          name: 'ApplicationInsightsAgent_EXTENSION_VERSION'
          value: '~3'
        }
        {
          name: 'XDT_MicrosoftApplicationInsights_Mode'
          value: 'recommended'
        }
      ]
      netFrameworkVersion: 'v8.0'
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      alwaysOn: false
    }
    httpsOnly: true
  }

  resource webConfig 'config' = {
    name: 'web'
    properties: {
      numberOfWorkers: 1
    }
  }
}

// Outputs
output appServiceUrl string = 'https://${appService.properties.defaultHostName}'
output appServiceName string = appService.name
output appServiceId string = appService.id
output appInsightsInstrumentationKey string = appInsights.properties.InstrumentationKey
