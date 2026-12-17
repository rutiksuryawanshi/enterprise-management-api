#!/usr/bin/env bash
# Run SQL integration tests against an isolated, disposable SQL Server.
set -euo pipefail
cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."

command -v docker >/dev/null || { echo 'Docker is required for the disposable SQL Server test.' >&2; exit 1; }
command -v python3 >/dev/null || { echo 'Python 3 is required.' >&2; exit 1; }
docker info >/dev/null
export MSSQL_SA_PASSWORD
MSSQL_SA_PASSWORD=$(python3 -c 'import secrets; print("Aa1!" + secrets.token_hex(24))')
container=''
cleanup() {
  if [[ -n "$container" ]]; then docker rm -f "$container" >/dev/null 2>&1 || true; fi
}
trap cleanup EXIT
container=$(docker run -d --pull missing \
  -e ACCEPT_EULA=Y -e MSSQL_PID=Developer -e MSSQL_SA_PASSWORD \
  -p 127.0.0.1::1433 mcr.microsoft.com/mssql/server:2022-latest)

if [[ "${GITHUB_ACTIONS:-}" == true ]]; then printf '::add-mask::%s\n' "$MSSQL_SA_PASSWORD"; fi
bound_port=$(docker port "$container" 1433/tcp)
ready=false
for ((attempt=1; attempt<=60; attempt++)); do
  if docker exec "$container" sh -ec '
    export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"
    cmd=/opt/mssql-tools18/bin/sqlcmd
    [ -x "$cmd" ] || cmd=/opt/mssql-tools/bin/sqlcmd
    exec "$cmd" -S localhost -U sa -C -b -l 2 -Q "SET NOCOUNT ON; SELECT 1;"
  ' >/dev/null 2>&1; then ready=true; break; fi
  if [[ "$(docker inspect -f '{{.State.Running}}' "$container")" != true ]]; then break; fi
  sleep 2
done
if [[ "$ready" != true ]]; then
  echo 'Disposable SQL Server did not become ready.' >&2
  exit 1
fi

# TrustServerCertificate is scoped to the disposable server on localhost.
export WORKITEMS_TEST_SQL_CONNECTION_STRING="Server=127.0.0.1,${bound_port##*:};Database=WorkItemsIntegration_CI;User ID=sa;Password=$MSSQL_SA_PASSWORD;Encrypt=True;TrustServerCertificate=True;Connect Timeout=5"
bash scripts/verify-sql.sh
