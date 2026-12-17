"""Issue short-lived synthetic JWTs offline for this project's local demo/tests only."""

import argparse
import base64
import hashlib
import hmac
import json
import os
import time


def _b64(data):
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode("ascii")


def mint(role=None, *, overrides=None, omit=(), key=None, token_type="JWT"):
    if (
        os.environ.get("Authentication__Mode") != "LocalDemo"
        or os.environ.get("DOTNET_ENVIRONMENT", os.environ.get("ASPNETCORE_ENVIRONMENT"))
        not in {"Development", "Testing"}
    ):
        raise RuntimeError("This helper is only for explicitly enabled LocalDemo JWTs.")

    current = int(time.time())
    claims = {
        "iss": os.environ["Authentication__Issuer"],
        "aud": os.environ["Authentication__Audience"],
        "sub": "synthetic-local-subject",
        "iat": current,
        "exp": current + 300,
        "nbf": current - 1,
    }
    if role is not None:
        claims["roles"] = [role]
    claims.update(overrides or {})
    for name in omit:
        del claims[name]

    signing_key = key if key is not None else base64.b64decode(
        os.environ["Authentication__SigningKey"], validate=True
    )
    if len(signing_key) < 32:
        raise RuntimeError("The local signing key must decode to at least 32 bytes.")

    head = _b64(json.dumps({"alg": "HS256", "typ": token_type}).encode("utf-8"))
    payload = _b64(json.dumps(claims, separators=(",", ":")).encode("utf-8"))
    signed = f"{head}.{payload}"
    signature = hmac.new(signing_key, signed.encode("ascii"), hashlib.sha256).digest()
    return f"{signed}.{_b64(signature)}"


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("role", choices=["Reader", "Operator"])
    print(mint(parser.parse_args().role))
