#!/usr/bin/env bash
# One-time setup of the hosting on Azure's free tiers. Nothing here costs money:
#   - Azure SQL Database, free offer, set to pause for the month if the allowance runs out
#   - App Service on the F1 (Free) plan for the API
#   - Static Web Apps on the Free plan for the web app
# There are no passwords. The SQL server accepts Microsoft Entra sign-ins only; the API
# signs in with its own managed identity, and you sign in as yourself to set things up.
#
# Needs: az (signed in), the .NET 10 SDK, sqlcmd (the Go one), curl.
#   SQL_SERVER=<globally unique name> API_APP=<globally unique name> deploy/setup-azure.sh
# Regions differ in what they accept for new free accounts; change the *_LOCATION values if
# a step is refused.
set -euo pipefail

RG="${RG:-printpal-history}"
SQL_SERVER="${SQL_SERVER:?a globally unique name for the SQL server}"
API_APP="${API_APP:?a globally unique name for the API app}"
WEB_APP="${WEB_APP:-printpal-history-web}"
LOCATION="${LOCATION:-westus3}"
WEB_LOCATION="${WEB_LOCATION:-westus2}"
DB=PrintHistory

cd "$(dirname "$0")/.."
me_id="$(az ad signed-in-user show --query id -o tsv)"
me_name="$(az ad signed-in-user show --query userPrincipalName -o tsv)"

az group create -n "$RG" -l "$LOCATION" -o none

# Database: Entra-only sign-in, free offer, AutoPause rather than ever billing.
az sql server create -g "$RG" -n "$SQL_SERVER" -l "$LOCATION" --enable-ad-only-auth \
  --external-admin-principal-type User --external-admin-name "$me_name" --external-admin-sid "$me_id" -o none
az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n AllowAzureServices \
  --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 -o none
az sql db create -g "$RG" -s "$SQL_SERVER" -n "$DB" --edition GeneralPurpose --family Gen5 --capacity 1 \
  --compute-model Serverless --use-free-limit true --free-limit-exhaustion-behavior AutoPause \
  --backup-storage-redundancy Local -o none

# API host with its own identity.
az appservice plan create -g "$RG" -n "$API_APP-plan" --is-linux --sku F1 -l "$LOCATION" -o none
az webapp create -g "$RG" -p "$API_APP-plan" -n "$API_APP" --runtime "DOTNETCORE:10.0" --https-only true -o none
az webapp identity assign -g "$RG" -n "$API_APP" -o none
az webapp config set -g "$RG" -n "$API_APP" --always-on false --ftps-state Disabled --min-tls-version 1.2 -o none

# Web host.
az staticwebapp create -g "$RG" -n "$WEB_APP" -l "$WEB_LOCATION" --sku Free -o none
web_host="$(az staticwebapp show -g "$RG" -n "$WEB_APP" --query defaultHostname -o tsv)"

# No Ingest__ApiKey is set, so nobody can write to a demo deployment.
az webapp config appsettings set -g "$RG" -n "$API_APP" -o none --settings \
  "ConnectionStrings__PrintHistory=Server=tcp:$SQL_SERVER.database.windows.net,1433;Database=$DB;Authentication=Active Directory Managed Identity;Encrypt=True;Connect Timeout=60" \
  ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
  "Cors__AllowedOrigins__0=https://$web_host" \
  Demo__RefreshWhenStale=true \
  RateLimit__PermitsPerMinute=1200

# Schema, demo data and the API's database user, done from this machine as you.
# The firewall is opened for this machine's address and closed again afterwards.
ip="$(curl -fsS https://api.ipify.org)"
az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n setup --start-ip-address "$ip" --end-ip-address "$ip" -o none
trap 'az sql server firewall-rule delete -g "$RG" -s "$SQL_SERVER" -n setup -o none' EXIT

export ConnectionStrings__PrintHistory="Server=tcp:$SQL_SERVER.database.windows.net,1433;Database=$DB;Authentication=Active Directory Default;Encrypt=True;Connect Timeout=60"
dotnet run --project src/PrintHistory.Api -c Release -- migrate
dotnet run --project src/PrintHistory.Api -c Release --no-build -- seed-demo
sqlcmd -S "$SQL_SERVER.database.windows.net" -d "$DB" --authentication-method ActiveDirectoryAzCli -Q "
  IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'$API_APP')
    CREATE USER [$API_APP] FROM EXTERNAL PROVIDER;
  ALTER ROLE db_datareader ADD MEMBER [$API_APP];
  ALTER ROLE db_datawriter ADD MEMBER [$API_APP];"

echo "API:  https://$(az webapp show -g "$RG" -n "$API_APP" --query defaultHostName -o tsv)"
echo "Web:  https://$web_host"
echo "Next: deploy/deploy-api.sh, then give the repository the web app's deployment token"
echo "      (secret AZURE_STATIC_WEB_APPS_API_TOKEN) and the variables API_BASE_URL and WEB_BASE_URL."
