// Production infrastructure for CoachDili (ADR-0011, docs/deployment.md).
// Deploy with infra/deploy.sh. It passes the secure parameters and keeps the running image.
targetScope = 'resourceGroup'

@description('Azure region. ADR-0011: data stays in Switzerland.')
param location string = 'switzerlandnorth'

@description('Base name used in all resource names.')
param appName string = 'coachdili'

@description('Public URL of the app (App:BaseUrl). Used for email links and Stripe return URLs.')
param appBaseUrl string

@description('Custom host names to bind with a free managed certificate. Leave empty until the DNS records exist (docs/deployment.md §3).')
param customHostNames array = []

@description('Running container image (registry/repository:tag). Empty on the first deployment: a public placeholder is used until the deploy workflow pushes the real image.')
param containerImage string = ''

@description('Sender address of all emails (Email:FromAddress).')
param emailFromAddress string

@description('SMTP server (Smtp:*). The password is the Key Vault secret "smtp-password".')
param smtpHost string
param smtpPort int = 587
param smtpUserName string

@description('Email of the trainer account seeded on startup (Seed:TrainerEmail). The password is the Key Vault secret "seed-trainer-password".')
param trainerEmail string

@description('Optional Key Vault secrets that already exist and should be referenced from the app settings (deploy.sh checks this). Unresolved Key Vault references would otherwise reach the app as literal strings.')
param configuredSecrets array = []

@description('PostgreSQL administrator login.')
param postgresAdminLogin string = 'coachdili_admin'

@secure()
@description('PostgreSQL administrator password. deploy.sh generates it once and then reads it from Key Vault.')
param postgresAdminPassword string

@description('Object ID of the person running the deployment. Gets "Key Vault Secrets Officer" to manage the secrets.')
param adminPrincipalId string

@description('GitHub repository allowed to deploy through OIDC from its "production" environment, in the immutable subject format "owner@ownerId/name@repoId".')
param githubRepository string

@description('Daily ingestion cap of the Log Analytics workspace in GB. 0.15 GB/day stays within the free 5 GB per month.')
param logDailyQuotaGb string = '0.15'

@description('Monthly cost budget of the resource group, in the billing currency.')
param budgetAmount int = 50

@description('Receives the budget alerts.')
param budgetAlertEmail string

@description('First day of the first budget month (yyyy-MM-01). Keep it fixed: the start date of an existing budget cannot be changed.')
param budgetStartDate string = '2026-12-01'

var suffix = take(uniqueString(resourceGroup().id), 6)
var databaseName = appName
var placeholderImage = 'mcr.microsoft.com/dotnet/samples:aspnetapp'

var roles = {
  acrPull: '7f951dda-4ed3-4680-a7ca-43fe172d538d'
  acrPush: '8311e382-0749-4cb8-b61a-304f252e45ec'
  contributor: 'b24988ac-6180-42a0-ab88-20f7382dd24c'
  keyVaultSecretsOfficer: 'b86a8fe4-44ce-4948-aee5-eccb2c155cd7'
  keyVaultSecretsUser: '4633458b-17de-408a-b874-0445c86b69e6'
  websiteContributor: 'de139f84-1756-47ae-9be6-808fbbe84772'
}

// Key Vault secret name -> app setting. Only secrets listed in configuredSecrets are referenced.
var optionalSecretSettings = {
  'stripe-secret-key': 'Stripe__SecretKey'
  'stripe-webhook-secret': 'Stripe__WebhookSecret'
  'seed-trainer-password': 'Seed__TrainerPassword'
}

func keyVaultReference(vaultName string, secretName string) string =>
  '@Microsoft.KeyVault(VaultName=${vaultName};SecretName=${secretName})'

// ---------------------------------------------------------------- Monitoring

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-${appName}-${suffix}'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
    workspaceCapping: { dailyQuotaGb: json(logDailyQuotaGb) }
  }
}

// ---------------------------------------------------------------- Identities

@description('Identity of the web app: pulls images and reads Key Vault secrets.')
resource appIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-${appName}-app'
  location: location
}

@description('Identity of the GitHub deploy workflow (OIDC, no stored credentials).')
resource deployIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: 'id-${appName}-github-deploy'
  location: location
}

resource deployFederation 'Microsoft.ManagedIdentity/userAssignedIdentities/federatedIdentityCredentials@2023-01-31' = {
  parent: deployIdentity
  name: 'github-production'
  properties: {
    issuer: 'https://token.actions.githubusercontent.com'
    subject: 'repo:${githubRepository}:environment:production'
    audiences: ['api://AzureADTokenExchange']
  }
}

// ---------------------------------------------------------------- Container registry

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: '${appName}${suffix}'
  location: location
  sku: { name: 'Basic' }
  properties: {
    adminUserEnabled: false
  }
}

resource registryPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, appIdentity.id, roles.acrPull)
  scope: registry
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.acrPull)
    principalId: appIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource registryPush 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(registry.id, deployIdentity.id, roles.acrPush)
  scope: registry
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.acrPush)
    principalId: deployIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// ---------------------------------------------------------------- Key Vault

resource vault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: 'kv-${appName}-${suffix}'
  location: location
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 90
    enablePurgeProtection: true
    publicNetworkAccess: 'Enabled'
  }
}

resource vaultAdmin 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(vault.id, adminPrincipalId, roles.keyVaultSecretsOfficer)
  scope: vault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.keyVaultSecretsOfficer)
    principalId: adminPrincipalId
  }
}

resource vaultAppReader 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(vault.id, appIdentity.id, roles.keyVaultSecretsUser)
  scope: vault
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.keyVaultSecretsUser)
    principalId: appIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource postgresPasswordSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: vault
  name: 'postgres-admin-password'
  properties: { value: postgresAdminPassword }
}

resource connectionStringSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: vault
  name: 'database-connection-string'
  properties: {
    value: 'Host=${postgres.properties.fullyQualifiedDomainName};Port=5432;Database=${database.name};Username=${postgresAdminLogin};Password=${postgresAdminPassword};SSL Mode=Require'
  }
}

// The deploy workflow reads only the connection string (to run the migration bundle).
resource connectionStringDeployReader 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(connectionStringSecret.id, deployIdentity.id, roles.keyVaultSecretsUser)
  scope: connectionStringSecret
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.keyVaultSecretsUser)
    principalId: deployIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// ---------------------------------------------------------------- PostgreSQL

resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: 'psql-${appName}-${suffix}'
  location: location
  sku: { name: 'Standard_B1ms', tier: 'Burstable' }
  properties: {
    version: '17'
    administratorLogin: postgresAdminLogin
    administratorLoginPassword: postgresAdminPassword
    authConfig: { passwordAuth: 'Enabled', activeDirectoryAuth: 'Disabled' }
    storage: { storageSizeGB: 32, autoGrow: 'Enabled' }
    backup: { backupRetentionDays: 14, geoRedundantBackup: 'Disabled' }
    highAvailability: { mode: 'Disabled' }
    // Public endpoint restricted by firewall rules (no "allow all Azure services"); TLS is enforced by default.
    network: { publicNetworkAccess: 'Enabled' }
  }
}

resource database 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = {
  parent: postgres
  name: databaseName
  properties: { charset: 'UTF8', collation: 'en_US.utf8' }
}

resource postgresDeployer 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(postgres.id, deployIdentity.id, roles.contributor)
  scope: postgres
  properties: {
    // Lets the workflow open and close a temporary firewall rule for the migration step.
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.contributor)
    principalId: deployIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

// Firewall rules for the App Service outbound IPs are managed by deploy.sh: it only adds missing rules. As Bicep
// resources, every run re-applied all ~30 rules one after another (about a minute each).

// ---------------------------------------------------------------- App Service

resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'asp-${appName}-${suffix}'
  location: location
  kind: 'linux'
  sku: { name: 'B1', tier: 'Basic' }
  properties: { reserved: true }
}

resource app 'Microsoft.Web/sites@2024-04-01' = {
  name: 'app-${appName}-${suffix}'
  location: location
  kind: 'app,linux,container'
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: { '${appIdentity.id}': {} }
  }
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    clientAffinityEnabled: false
    keyVaultReferenceIdentity: appIdentity.id
    siteConfig: {
      linuxFxVersion: 'DOCKER|${empty(containerImage) ? placeholderImage : containerImage}'
      acrUseManagedIdentityCreds: true
      acrUserManagedIdentityID: appIdentity.properties.clientId
      // Background services (outbox, Stripe inbox, hold expiry) must keep running.
      alwaysOn: true
      healthCheckPath: '/health'
      http20Enabled: true
      minTlsVersion: '1.2'
      ftpsState: 'Disabled'
      // One instance only: the settings cache is in-memory (ADR-0011).
      numberOfWorkers: 1
    }
  }
}

resource appSettings 'Microsoft.Web/sites/config@2024-04-01' = {
  parent: app
  name: 'appsettings'
  properties: union(
    {
      WEBSITES_PORT: '8080'
      WEBSITES_ENABLE_APP_SERVICE_STORAGE: 'false'
      ASPNETCORE_ENVIRONMENT: 'Production'
      // App Service terminates TLS: honour X-Forwarded-Proto/-For (scheme, client IP for rate limiting).
      ASPNETCORE_FORWARDEDHEADERS_ENABLED: 'true'
      ConnectionStrings__Database: keyVaultReference(vault.name, connectionStringSecret.name)
      App__BaseUrl: appBaseUrl
      Email__FromAddress: emailFromAddress
      Smtp__Host: smtpHost
      Smtp__Port: string(smtpPort)
      Smtp__UseSsl: 'true'
      Smtp__UserName: smtpUserName
      Smtp__Password: keyVaultReference(vault.name, 'smtp-password')
      Seed__TrainerEmail: trainerEmail
    },
    toObject(
      filter(items(optionalSecretSettings), secret => contains(configuredSecrets, secret.key)),
      secret => secret.value,
      secret => keyVaultReference(vault.name, secret.key)
    )
  )
  dependsOn: [vaultAppReader, registryPull]
}

resource appDeployer 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(app.id, deployIdentity.id, roles.websiteContributor)
  scope: app
  properties: {
    roleDefinitionId: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', roles.websiteContributor)
    principalId: deployIdentity.properties.principalId
    principalType: 'ServicePrincipal'
  }
}

resource appLogs 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: 'logs'
  scope: app
  properties: {
    workspaceId: logs.id
    logs: [
      // No AppServiceHTTPLogs: one row per request is most of the volume and not needed for troubleshooting.
      { category: 'AppServiceConsoleLogs', enabled: true }
      { category: 'AppServicePlatformLogs', enabled: true }
    ]
  }
}

resource postgresLogs 'Microsoft.Insights/diagnosticSettings@2021-05-01-preview' = {
  name: 'logs'
  scope: postgres
  properties: {
    workspaceId: logs.id
    logs: [{ category: 'PostgreSQLLogs', enabled: true }]
  }
}

// Custom domains: bind (needs the DNS records), issue a free managed certificate, then enable SNI.
// App Service rejects concurrent changes to a site ("another operation is in progress"), so every
// site write runs one at a time: after the app settings, and the bindings one after another.
@batchSize(1)
resource hostNameBindings 'Microsoft.Web/sites/hostNameBindings@2024-04-01' = [
  for hostName in customHostNames: {
    parent: app
    name: hostName
    properties: {
      siteName: app.name
      hostNameType: 'Verified'
      sslState: 'Disabled'
    }
    dependsOn: [appSettings]
  }
]

resource certificates 'Microsoft.Web/certificates@2024-04-01' = [
  for (hostName, i) in customHostNames: {
    name: '${hostName}-${app.name}'
    location: location
    properties: {
      serverFarmId: plan.id
      canonicalName: hostName
    }
    dependsOn: [hostNameBindings[i]]
  }
]

@batchSize(1)
module sniBindings 'modules/sni-binding.bicep' = [
  for (hostName, i) in customHostNames: {
    name: 'sni-${replace(hostName, '.', '-')}'
    params: {
      siteName: app.name
      hostName: hostName
      thumbprint: certificates[i].properties.thumbprint
    }
    dependsOn: [hostNameBindings]
  }
]

// ---------------------------------------------------------------- Cost guard

resource budget 'Microsoft.Consumption/budgets@2023-11-01' = {
  name: 'budget-${appName}'
  properties: {
    category: 'Cost'
    amount: budgetAmount
    timeGrain: 'Monthly'
    timePeriod: { startDate: budgetStartDate }
    notifications: {
      actual80: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 80
        thresholdType: 'Actual'
        contactEmails: [budgetAlertEmail]
      }
      forecast100: {
        enabled: true
        operator: 'GreaterThanOrEqualTo'
        threshold: 100
        thresholdType: 'Forecasted'
        contactEmails: [budgetAlertEmail]
      }
    }
  }
}

// ---------------------------------------------------------------- Outputs (deploy.sh → GitHub environment variables)

output webAppName string = app.name
output webAppDefaultHostName string = app.properties.defaultHostName
output customDomainVerificationId string = app.properties.customDomainVerificationId
output registryName string = registry.name
output keyVaultName string = vault.name
output postgresServerName string = postgres.name
output deployClientId string = deployIdentity.properties.clientId
