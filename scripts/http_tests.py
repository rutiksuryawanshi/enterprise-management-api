"""Black-box API contract checks, using only Python's standard library."""
import concurrent.futures
import json
import os
import time
import urllib.error
import urllib.request
import uuid

BASE = os.environ.get("ENTERPRISE_API_URL", "http://127.0.0.1:5087")
UNKNOWN = f"/api/work-items/{uuid.uuid4()}"


def request(method, path, body=None):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(BASE + path, data, {"Content-Type": "application/json"}, method=method)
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

for invalid in ({}, {"title": "   "}, {"title": "x" * 121}):
    status, body, _ = request("POST", "/api/work-items", invalid)
    assert status == 400 and "title" in body["errors"], (status, body)
print("PASS: missing, blank and overlong titles return 400")

status, item, headers = request("POST", "/api/work-items", {"title": "  Check warehouse lighting  "})
assert status == 201 and item["title"] == "Check warehouse lighting" and item["status"] == "open"
path = headers["Location"]
assert path == f"/api/work-items/{item['id']}"
assert request("GET", path)[:2] == (200, item)
print("PASS: create and retrieve an open work item")

with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
    for status, body, _ in pool.map(lambda _: request("PUT", path + "/completion"), range(8)):
        assert status == 200 and body == {**item, "status": "completed"}
assert request("GET", path)[:2] == (200, {**item, "status": "completed"})
print("PASS: completion remains idempotent across concurrent requests")

assert request("GET", UNKNOWN)[0] == 404
assert request("PUT", UNKNOWN + "/completion")[0] == 404
print("PASS: unknown work items return 404")
