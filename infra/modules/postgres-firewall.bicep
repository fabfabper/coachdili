// Allows the App Service outbound IPs to reach PostgreSQL. A module, because the IPs are only known at deployment time.
param serverName string
param ipAddresses array

resource server 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' existing = {
  name: serverName
}

@batchSize(1)
resource rules 'Microsoft.DBforPostgreSQL/flexibleServers/firewallRules@2024-08-01' = [
  for ip in ipAddresses: {
    parent: server
    name: 'app-service-${replace(ip, '.', '-')}'
    properties: {
      startIpAddress: ip
      endIpAddress: ip
    }
  }
]
