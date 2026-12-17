"""Check insecure or incomplete auth configurations fail before Kestrel can start."""

import base64
import os
import re
import subprocess
import sys

APP = sys.argv[1]
AUTH = {
    "Authentication__Issuer": os.environ["Authentication__Issuer"],
    "Authentication__Audience": os.environ["Authentication__Audience"],
}
CASE_ENV = {
    key: value for key, value in os.environ.items()
    if not re.match(r"authentication(?:__|:)", key, re.IGNORECASE)
}
CASE_ENV.update({
    "WorkItems__Provider": "InMemory",
    "ASPNETCORE_URLS": "http://127.0.0.1:0",
    "ASPNETCORE_ENVIRONMENT": "Production",
    "DOTNET_ENVIRONMENT": "Production",
})


def rejects(settings, message):
    outcome = subprocess.run(
        ["dotnet", APP],
        env={**CASE_ENV, **settings},
        capture_output=True,
        text=True,
        timeout=10,
        check=False,
    )
    assert outcome.returncode != 0 and message in outcome.stderr, (
        outcome.returncode,
        outcome.stderr,
    )


rejects({}, "Authentication:Issuer is required.")
rejects(
    {**AUTH, "Authentication__Authority": "http://insecure.example"},
    "Authentication:Authority must be an HTTPS URL",
)
rejects(
    {
        **AUTH,
        "Authentication__Mode": "LocalDemo",
        "Authentication__SigningKey": os.environ["Authentication__SigningKey"],
    },
    "LocalDemo JWTs are only accepted in Development or Testing.",
)
rejects(
    {
        **AUTH,
        "DOTNET_ENVIRONMENT": "Testing",
        "ASPNETCORE_ENVIRONMENT": "Testing",
        "Authentication__Mode": "LocalDemo",
        "Authentication__SigningKey": base64.b64encode(bytes(31)).decode("ascii"),
    },
    "Authentication:SigningKey must decode to at least 32 bytes.",
)
print("PASS: missing auth config, plain-HTTP authority, production demo JWTs and weak local keys fail startup")
