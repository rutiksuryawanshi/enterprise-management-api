"""Black-box API contract checks, using only Python's standard library."""
import concurrent.futures
import json
import os
import secrets
import time
import urllib.error
import urllib.request
import uuid

from jwt_local import mint

BASE = os.environ.get("ENTERPRISE_API_URL", "http://127.0.0.1:5087")
UNKNOWN = f"/api/work-items/{uuid.uuid4()}"
OPERATOR = mint("Operator")
READER = mint("Reader")


def request(method, path, body=None, *, token=OPERATOR):
    data = json.dumps(body).encode() if body is not None else None
    headers = {"Content-Type": "application/json"}
    if token is not None:
        headers["Authorization"] = f"Bearer {token}"
    req = urllib.request.Request(BASE + path, data, headers, method=method)
    try:
        response = urllib.request.urlopen(req, timeout=3)
    except urllib.error.HTTPError as error:
        response = error
    with response:
        content = response.read()
        return response.status, json.loads(content) if content else None, response.headers


for attempt in range(50):
    try:
        status, _, _ = request("GET", UNKNOWN)
        assert status == 404, status
        break
    except (urllib.error.URLError, TimeoutError):
        if attempt == 49:
            raise
        time.sleep(0.2)

for method, path, body in [
    ("GET", UNKNOWN, None),
    ("POST", "/api/work-items", {"title": "Do not create"}),
    ("PUT", UNKNOWN + "/completion", None),
]:
    status, _, headers = request(method, path, body, token=None)
    assert status == 401 and headers["WWW-Authenticate"] == "Bearer", (method, status)
print("PASS: all work-item operations require a JWT")

now = int(time.time())
invalid_tokens = {
    "malformed": "not-a-token",
    "invalid signature": mint("Operator", key=secrets.token_bytes(32)),
    "wrong issuer": mint("Operator", overrides={"iss": "https://not-the-issuer.example"}),
    "wrong audience": mint("Operator", overrides={"aud": os.environ["Authentication__Audience"] + "/"}),
    "expired": mint("Operator", overrides={"exp": now - 60, "nbf": now - 120}),
    "not yet valid": mint("Operator", overrides={"nbf": now + 60}),
    "no expiry": mint("Operator", omit=("exp",)),
    "no subject": mint("Operator", omit=("sub",)),
    "wrong type": mint("Operator", token_type="unrecognized"),
}
for label, token in invalid_tokens.items():
    status, _, headers = request("GET", UNKNOWN, token=token)
    assert status == 401 and headers["WWW-Authenticate"] == "Bearer", (label, status)
print("PASS: malformed, invalid signature, wrong issuer/audience/type, expired, future, and incomplete JWTs are rejected")

for token in (mint(), mint("reader"), mint("Unrecognized")):
    assert request("GET", UNKNOWN, token=token)[0] == 403
assert request("POST", "/api/work-items", {"title": "Do not create"}, token=READER)[0] == 403
assert request("PUT", UNKNOWN + "/completion", token=READER)[0] == 403
print("PASS: exact recognized roles are required and Reader cannot write")

for invalid in ({}, {"title": "   "}, {"title": "x" * 121}):
    status, body, _ = request("POST", "/api/work-items", invalid)
    assert status == 400 and "title" in body["errors"], (status, body)
print("PASS: missing, blank and overlong titles return 400")

status, item, headers = request("POST", "/api/work-items", {"title": "  Check warehouse lighting  "})
assert status == 201 and item["title"] == "Check warehouse lighting" and item["status"] == "open"
path = headers["Location"]
assert path == f"/api/work-items/{item['id']}"
assert request("GET", path)[:2] == (200, item)
assert request("GET", path, token=READER)[:2] == (200, item)
assert request("PUT", path + "/completion", token=READER)[0] == 403
assert request("GET", path, token=READER)[:2] == (200, item)
print("PASS: Operator can create and both roles can read; forbidden completion leaves state unchanged")

with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
    for status, body, _ in pool.map(lambda _: request("PUT", path + "/completion"), range(8)):
        assert status == 200 and body == {**item, "status": "completed"}
assert request("GET", path)[:2] == (200, {**item, "status": "completed"})
print("PASS: completion remains idempotent across concurrent requests")

assert request("GET", UNKNOWN)[0] == 404
assert request("PUT", UNKNOWN + "/completion")[0] == 404
print("PASS: unknown work items return 404")
