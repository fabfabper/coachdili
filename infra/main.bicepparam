// Production parameters. Secrets and per-run values come from environment variables set by deploy.sh.
using 'main.bicep'

param appBaseUrl = 'https://coachdili.ch'
param emailFromAddress = 'info@coachdili.ch'
param smtpHost = 'mail.infomaniak.com'
param smtpPort = 587
param smtpUserName = 'info@coachdili.ch'
param trainerEmail = readEnvironmentVariable('TRAINER_EMAIL', 'info@coachdili.ch')
param githubRepository = 'fabfabper/coachdili'
param budgetAlertEmail = 'info@coachdili.ch'

param customHostNames = empty(readEnvironmentVariable('CUSTOM_HOST_NAMES', ''))
  ? []
  : split(readEnvironmentVariable('CUSTOM_HOST_NAMES', ''), ',')
param containerImage = readEnvironmentVariable('CONTAINER_IMAGE', '')
param configuredSecrets = empty(readEnvironmentVariable('CONFIGURED_SECRETS', ''))
  ? []
  : split(readEnvironmentVariable('CONFIGURED_SECRETS', ''), ',')
param postgresAdminPassword = readEnvironmentVariable('POSTGRES_ADMIN_PASSWORD')
param adminPrincipalId = readEnvironmentVariable('ADMIN_PRINCIPAL_ID')
