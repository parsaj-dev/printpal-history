#!/usr/bin/env bash
# Publishes the API and sends it to the Azure App Service created by setup-azure.sh.
# Needs: az (signed in), the .NET 10 SDK, zip.
#   API_APP=printpal-history-api deploy/deploy-api.sh
set -euo pipefail

RG="${RG:-printpal-history}"
API_APP="${API_APP:?name of the App Service}"
out="$(mktemp -d)"
trap 'rm -rf "$out"' EXIT

cd "$(dirname "$0")/.."
dotnet publish src/PrintHistory.Api -c Release -o "$out/app"
(cd "$out/app" && zip -qr ../api.zip .)
az webapp deploy -g "$RG" -n "$API_APP" --type zip --src-path "$out/api.zip" -o none

host="$(az webapp show -g "$RG" -n "$API_APP" --query defaultHostName -o tsv)"
curl -fsS --retry 6 --retry-delay 10 --retry-all-errors --max-time 120 "https://$host/health/ready"
echo
echo "Deployed: https://$host"
