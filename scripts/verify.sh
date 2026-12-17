#!/usr/bin/env bash
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."
source scripts/local-jwt-env.sh Testing
project=src/Api/Api.csproj
log_file=$(mktemp)
pid=''
cleanup() {
  if [ -n "$pid" ]; then
    kill "$pid" 2>/dev/null || true
    wait "$pid" 2>/dev/null || true
  fi
  rm -f -- "$log_file"
}
trap cleanup EXIT
dotnet restore "$project" --disable-parallel -m:1 -nr:false -p:NuGetAudit=true -p:NuGetAuditMode=all
DOTNET_CLI_USE_MSBUILD_SERVER=0 dotnet build "$project" -c Release --no-restore -m:1 -nr:false -p:UseSharedCompilation=false
# This check must never use any developer or production database.
export WorkItems__Provider=InMemory
unset ConnectionStrings__WorkItems
# Failed startup cases are deliberate. Do not persist process dumps.
ulimit -c 0
python3 scripts/auth_startup_tests.py src/Api/bin/Release/net10.0/Api.dll
export ENTERPRISE_API_URL="http://127.0.0.1:${PORT:-5087}"
ASPNETCORE_URLS="$ENTERPRISE_API_URL" dotnet src/Api/bin/Release/net10.0/Api.dll >"$log_file" 2>&1 &
pid=$!
python3 scripts/http_tests.py || { cat "$log_file" >&2; exit 1; }
