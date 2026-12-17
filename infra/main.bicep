// Digital Banking - Azure resources for one environment (architecture section 8).
// Deployed by .github/workflows/deploy.yml into an existing resource group.

@description('Short prefix for resource names.')
param namePrefix string = 'bank'

param location string = resourceGroup().location

@description('Static Web Apps is offered in fewer regions than other services.')
param staticWebAppLocation string = 'westeurope'

param sqlAdminLogin string = 'bankadmin'

@secure()
param sqlAdminPassword string

@description('Entra External ID issuer authority, e.g. https://<subdomain>.ciamlogin.com/<tenant-id>/v2.0')
param entraApiAuthority string

@description('Client id of the "bank-api" app registration (the token audience).')
param entraApiClientId string

var suffix = uniqueString(resourceGroup().id)
var keyVaultSecretsUserRoleId = '4633458b-17de-408a-b874-0445c86b69e6'

// ---- Monitoring ----------------------------------------------------------------------
resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${namePrefix}-logs-${suffix}'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${namePrefix}-ai-${suffix}'
  location: location
  kind: 'web'
  properties: {
    Application_Type: 'web'
    WorkspaceResourceId: logs.id
  }
}

// ---- Database ------------------------------------------------------------------------
resource sql 'Microsoft.Sql/servers@2023-08-01-preview' = {
  name: '${namePrefix}-sql-${suffix}'
  location: location
  properties: {
    administratorLogin: sqlAdminLogin
    administratorLoginPassword: sqlAdminPassword
    minimalTlsVersion: '1.2'
    publicNetworkAccess: 'Enabled'
  }
}

// Lets the App Service reach SQL. Private networking is a production follow-up.
resource sqlAllowAzure 'Microsoft.Sql/servers/firewallRules@2023-08-01-preview' = {
  parent: sql
  name: 'AllowAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

resource db 'Microsoft.Sql/servers/databases@2023-08-01-preview' = {
  parent: sql
  name: 'Bank'
  location: location
  sku: {
    name: 'Basic'
    tier: 'Basic'
  }
}

// ---- Secrets -------------------------------------------------------------------------
resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: '${namePrefix}kv${suffix}'
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: {
      family: 'A'
      name: 'standard'
    }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 7
  }
}

resource connectionSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: vault
  name: 'BankConnectionString'
  properties: {
    value: 'Server=tcp:${sql.properties.fullyQualifiedDomainName},1433;Database=${db.name};User ID=${sqlAdminLogin};Password=${sqlAdminPassword};Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;'
  }
}

// ---- Frontend ------------------------------------------------------------------------
resource web 'Microsoft.Web/staticSites@2023-12-01' = {
  name: '${namePrefix}-web-${suffix}'
  location: staticWebAppLocation
  sku: {
    name: 'Free'
    tier: 'Free'
  }
  properties: {}
}

// ---- API -----------------------------------------------------------------------------
resource plan 'Microsoft.Web/serverfarms@2023-12-01' = {
  name: '${namePrefix}-plan-${suffix}'
  location: location
  kind: 'linux'
  sku: { name: 'B1' }
  properties: { reserved: true }
}

resource api 'Microsoft.Web/sites@2023-12-01' = {
  name: '${namePrefix}-api-${suffix}'
  location: location
  kind: 'app,linux'
  identity: { type: 'SystemAssigned' }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: true
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      healthCheckPath: '/health'
      appSettings: [
        { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
        // Secret read from Key Vault by the app's managed identity: never stored in app settings.
        { name: 'ConnectionStrings__Bank', value: '@Microsoft.KeyVault(SecretUri=${connectionSecret.properties.secretUri})' }
        { name: 'Database__MigrateOnStartup', value: 'true' }
        { name: 'Auth__Authority', value: entraApiAuthority }
        { name: 'Auth__Audience', value: entraApiClientId }
        { name: 'Auth__Scope', value: 'access_as_user' }
        { name: 'Cors__AllowedOrigins__0', value: 'https://${web.properties.defaultHostname}' }
        { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
        { name: 'ApplicationInsightsAgent_EXTENSION_VERSION', value: '~3' }
      ]
    }
  }
}

// The API's managed identity may read secrets from the vault (and nothing else).
resource apiReadsSecrets 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  scope: vault
  name: guid(vault.id, api.id, keyVaultSecretsUserRoleId)
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', keyVaultSecretsUserRoleId)
    principalId: api.identity.principalId
    principalType: 'ServicePrincipal'
  }
}

output apiName string = api.name
output apiUrl string = 'https://${api.properties.defaultHostName}'
output webName string = web.name
output webUrl string = 'https://${web.properties.defaultHostname}'
