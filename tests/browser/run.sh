#!/usr/bin/env bash
set -euo pipefail

case "${1:-}" in
  12) framework=net8.0; project=DavidHome.Optimizely.VirtualText.TestWebsite.CMS12 ;;
  13) framework=net10.0; project=DavidHome.Optimizely.VirtualText.TestWebsite ;;
  *) echo "Usage: bash tests/browser/run.sh {12|13}" >&2; exit 2 ;;
esac
cms=$1
root=$(cd "$(dirname "$0")/../.." && pwd)
cd "$root"
build_dotnet=${VIRTUALTEXT_BUILD_DOTNET:-dotnet}
runtime_dotnet=${VIRTUALTEXT_RUNTIME_DOTNET:-dotnet}
work=$(mktemp -d)
sql=''
storage=''
host_pid=''
cleanup() {
  local status=$?
  if [[ $status != 0 && -e "$work/host.log" ]]; then cat "$work/host.log" >&2; fi
  if [[ -n "$host_pid" ]]; then kill "$host_pid" 2>/dev/null || true; wait "$host_pid" 2>/dev/null || true; fi
  if [[ -n "$storage" ]]; then docker rm -fv "$storage" >/dev/null || status=1; fi
  if [[ -n "$sql" ]]; then docker rm -fv "$sql" >/dev/null || status=1; fi
  rm -rf -- "$work"
  exit "$status"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

major=${framework#net}
major=${major%%.*}
if ! "$runtime_dotnet" --list-runtimes | grep -q "^Microsoft.AspNetCore.App $major\."; then
  echo "Install the ASP.NET Core runtime for $framework." >&2
  exit 1
fi

for module in DavidHome.Optimizely.VirtualText DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt; do
  npm ci --prefix "src/$module/Frontend" --no-audit --no-fund
  npm run --prefix "src/$module/Frontend" build
done
npm ci --prefix tests/browser --no-audit --no-fund
if [[ -z "${VIRTUALTEXT_CHROME_PATH:-}" ]]; then tests/browser/node_modules/.bin/playwright install chromium; fi
host_project="tests/$project/$project.csproj"
"$build_dotnet" restore "$host_project" --locked-mode
"$build_dotnet" publish "$host_project" -c Release -f "$framework" --no-restore -o "$work/site" -m:1

# Separate databases, generated credentials and ephemeral loopback ports for every invocation.
export MSSQL_SA_PASSWORD="Alloy!$(openssl rand -hex 20)"
export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"
storage_key=$(openssl rand -base64 32)
export AZURITE_ACCOUNTS="alloy:$storage_key"
sql=$(docker run -d --label "ao.session=${AO_SESSION_ID:-virtualtext-browser}" \
  -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e MSSQL_SA_PASSWORD -p 127.0.0.1::1433 \
  mcr.microsoft.com/mssql/server@sha256:05644dad1266ca3d445d1e8f6d2ebb9a6a03df9a39376e0f7b48917356dca9d9)
storage=$(docker run -d --label "ao.session=${AO_SESSION_ID:-virtualtext-browser}" \
  -e AZURITE_ACCOUNTS -p 127.0.0.1::10000 -p 127.0.0.1::10002 \
  mcr.microsoft.com/azure-storage/azurite@sha256:c26024d62bf4a5b88a40968afd217234c00e1fc9a4790dc6105d1ca7979f6eec)

sqlcmd=(docker exec -e SQLCMDPASSWORD "$sql" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -b)
for attempt in {1..90}; do
  if "${sqlcmd[@]}" -l 1 -Q 'SELECT 1' >/dev/null 2>&1; then break; fi
  if [[ $attempt == 90 ]]; then docker logs "$sql" >&2; exit 1; fi
  sleep 1
done
"${sqlcmd[@]}" -Q 'CREATE DATABASE Alloy'
port() { docker port "$1" "$2/tcp" | cut -d: -f2; }
sql_port=$(port "$sql" 1433)
blob_port=$(port "$storage" 10000)
table_port=$(port "$storage" 10002)
export ConnectionStrings__EPiServerDB="Server=127.0.0.1,$sql_port;Database=Alloy;User ID=sa;Password=$MSSQL_SA_PASSWORD;TrustServerCertificate=True"
export ConnectionStrings__EPiServerAzureBlobs="DefaultEndpointsProtocol=http;AccountName=alloy;AccountKey=$storage_key;BlobEndpoint=http://127.0.0.1:$blob_port/alloy;TableEndpoint=http://127.0.0.1:$table_port/alloy"
export BrowserTests__Password="Alloy!$(openssl rand -hex 16)"
export ASPNETCORE_ENVIRONMENT=BrowserTests DOTNET_ENVIRONMENT=BrowserTests
(cd "$work/site" && exec "$runtime_dotnet" --roll-forward LatestPatch "$project.dll" --urls http://127.0.0.1:0) >"$work/host.log" 2>&1 &
host_pid=$!
for attempt in {1..180}; do
  if grep -q '^Alloy browser fixture ready at ' "$work/host.log"; then break; fi
  if ! kill -0 "$host_pid" 2>/dev/null || [[ $attempt == 180 ]]; then exit 1; fi
  sleep 1
done
ready=$(grep '^Alloy browser fixture ready at ' "$work/host.log")
echo "$ready"
if [[ $ready != *"(.NET $major."* || $ready != *", CMS $cms."* ]]; then
  echo "Unexpected CMS or runtime version for the $framework host." >&2
  exit 1
fi
VIRTUALTEXT_BASE_URL=$(cut -d' ' -f6 <<<"$ready")
export VIRTUALTEXT_BASE_URL
export VIRTUALTEXT_CMS="$cms"
export VIRTUALTEXT_RESULTS_DIR=${VIRTUALTEXT_RESULTS_DIR:-"$work/results"}
tests/browser/node_modules/.bin/playwright test --config tests/browser/playwright.config.mjs
kill "$host_pid"
wait "$host_pid"
host_pid=''
if grep -Eq '^(fail|crit):' "$work/host.log"; then
  echo "The Alloy host logged an application error during the browser tests." >&2
  exit 1
fi
