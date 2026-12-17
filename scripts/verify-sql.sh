#!/usr/bin/env bash
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."
source scripts/local-jwt-env.sh Testing
: "${WORKITEMS_TEST_SQL_CONNECTION_STRING:?Set a connection string to a disposable WorkItemsIntegration_* SQL Server database.}"
export WorkItems__Provider=SqlServer
export ConnectionStrings__WorkItems="$WORKITEMS_TEST_SQL_CONNECTION_STRING"
export ENTERPRISE_API_URL="http://127.0.0.1:${PORT:-5089}"
export ASPNETCORE_URLS="$ENTERPRISE_API_URL"
project=src/Api/Api.csproj
app=src/Api/bin/Release/net10.0/Api.dll
temp=$(mktemp -d)
pid=''
stop() {
  if [ -n "$pid" ]; then
    kill "$pid" 2>/dev/null || true
    wait "$pid" 2>/dev/null || true
    pid=''
  fi
}
cleanup() {
  stop
  rm -rf -- "$temp"
}
trap cleanup EXIT
dotnet restore "$project" --disable-parallel -m:1 -nr:false -p:NuGetAudit=true -p:NuGetAuditMode=all
DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build "$project" -c Release --no-restore -m:1 -nr:false -p:UseSharedCompilation=false
# Verify the migration and its repeat. The app refuses test mode unless the
# parsed database name starts with WorkItemsIntegration_.
dotnet "$app" --migrate --require-test-db
dotnet "$app" --migrate --require-test-db
dotnet "$app" --require-test-db >"$temp/api.log" 2>&1 &
pid=$!
python3 scripts/http_tests.py || { cat "$temp/api.log" >&2; exit 1; }
python3 scripts/sql_lifecycle.py save "$temp/state.json" || { cat "$temp/api.log" >&2; exit 1; }
stop
dotnet "$app" --require-test-db >"$temp/restarted.log" 2>&1 &
pid=$!
python3 scripts/sql_lifecycle.py verify "$temp/state.json" || { cat "$temp/restarted.log" >&2; exit 1; }
