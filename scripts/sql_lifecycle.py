"""Create a synthetic record and verify it survives an API process restart."""
import json
import os
from pathlib import Path
import sys
import time
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen
import uuid

from jwt_local import mint

BASE = os.environ["ENTERPRISE_API_URL"]
TITLE = "Synthetic restart verification"
STATE = Path(sys.argv[2])
TOKEN = mint("Operator")


def request(method, path, payload=None):
    body = json.dumps(payload).encode() if payload is not None else None
    headers = {"Content-Type": "application/json", "Authorization": f"Bearer {TOKEN}"}
    message = Request(BASE + path, body, headers, method=method)
    try:
        response = urlopen(message, timeout=5)
    except HTTPError as error:
        response = error
    with response:
        return response.status, response.headers, json.load(response)


def wait_for_api():
    path = f"/api/work-items/{uuid.uuid4()}"
    for attempt in range(50):
        try:
            response, _, _ = request("GET", path)
            assert response == 404, response
            return
        except (URLError, TimeoutError):
            if attempt == 49:
                raise
            time.sleep(0.2)


wait_for_api()
match sys.argv[1]:
    case "save":
        status, headers, item = request("POST", "/api/work-items", {"title": TITLE})
        assert status == 201 and item["status"] == "open"
        path = headers["Location"]
        assert path == f"/api/work-items/{item['id']}"
        _, _, completed = request("PUT", path + "/completion")
        assert completed == {**item, "status": "completed"}
        STATE.write_text(json.dumps(completed), encoding="utf-8")
    case "verify":
        expected = json.loads(STATE.read_text(encoding="utf-8"))
        status, _, actual = request("GET", f"/api/work-items/{expected['id']}")
        assert status == 200 and actual == expected, (status, actual)
        print("PASS: committed SQL Server record survives a full API process restart")
    case _:
        raise SystemExit("Specify save or verify.")
