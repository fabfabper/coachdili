// Second step of a custom-domain binding: attach the managed certificate once it exists.
param siteName string
param hostName string
param thumbprint string

resource binding 'Microsoft.Web/sites/hostNameBindings@2024-04-01' = {
  name: '${siteName}/${hostName}'
  properties: {
    siteName: siteName
    hostNameType: 'Verified'
    sslState: 'SniEnabled'
    thumbprint: thumbprint
  }
}
