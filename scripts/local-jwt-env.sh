# Source only in a demo/test shell. This overwrites authentication settings for
# that shell, so open a fresh subshell when trying the demo.
export ASPNETCORE_ENVIRONMENT="${1:-Development}"
export DOTNET_ENVIRONMENT="$ASPNETCORE_ENVIRONMENT"
export Authentication__Mode=LocalDemo
export Authentication__Issuer=https://enterprise-management.local.example
export Authentication__Audience=enterprise-management-api-local
export Authentication__SigningKey
Authentication__SigningKey=$(python3 -c 'import base64, secrets; print(base64.b64encode(secrets.token_bytes(32)).decode())')
