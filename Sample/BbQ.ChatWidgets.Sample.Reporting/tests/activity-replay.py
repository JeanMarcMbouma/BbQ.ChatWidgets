"""Run against a Release build using an isolated SQLite DB, then recreate it with the same server keys."""
import contextlib
import json
import os
from pathlib import Path
import socket
import sqlite3
import subprocess
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request

sample = Path(__file__).resolve().parents[1]
dll = sample / "bin/Release/net8.0/BbQ.ChatWidgets.Sample.Reporting.dll"
opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))


@contextlib.contextmanager
def host(root):
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", 0))
        origin = f"http://127.0.0.1:{probe.getsockname()[1]}"
    process = subprocess.Popen([os.getenv("DOTNET", "dotnet"), str(dll), "--urls", origin, "--LiveReporting=true"],
                               cwd=root, env=dict(os.environ, ASPNETCORE_ENVIRONMENT="Development"), stdout=subprocess.DEVNULL)
    try:
        def call(path, account="demo", method="GET", expected=200):
            headers = {"X-Demo-Account": account} if account else {}
            req = urllib.request.Request(origin + path, headers=headers, method=method)
            try:
                with opener.open(req, timeout=5) as response:
                    assert response.status == expected
                    return json.load(response)
            except urllib.error.HTTPError as error:
                assert error.code == expected, (error.code, path)
        for _ in range(100):
            try:
                call("/api/reporting/catalog")
                break
            except urllib.error.URLError:
                if process.poll() is not None:
                    raise RuntimeError("Sample exited before binding")
                time.sleep(.1)
        yield call
    finally:
        process.terminate()
        process.wait(timeout=15)


def feed(call, cursor=None, account="demo", expected=200):
    suffix = "?" + urllib.parse.urlencode({"cursor": cursor}) if cursor else ""
    return call("/api/reporting/activity" + suffix, account, expected=expected)


with tempfile.TemporaryDirectory() as directory:
    root = Path(directory)
    with host(root) as call:
        feed(call, account=None, expected=401)
        initial = feed(call)
        assert initial["events"] == []
        for account in ("colleague", "other"):
            feed(call, initial["cursor"], account, 400)
        first = call("/demo/ship", method="POST")
        call("/demo/ship", account="other", method="POST")
        second = call("/demo/ship", method="POST")
        replay = feed(call, initial["cursor"])
        assert not replay["reset"]
        assert [e["recordId"] for e in replay["events"]] == list(map(str, (first, second)))
        ids = [int(e["id"]) for e in replay["events"]]
        assert ids[1] > ids[0] + 1
        assert feed(call, replay["cursor"])["events"] == []
        assert not feed(call, account="colleague")["events"]
        assert len(feed(call, account="other")["events"]) == 1
        dbfile = root / "bin/live-orders.sqlite"
        with contextlib.closing(sqlite3.connect(dbfile)) as db:
            db.execute("DELETE FROM activity")
            db.commit()
        call("/demo/ship", method="POST")
        latest = feed(call, replay["cursor"])
        assert not latest["reset"] and len(latest["events"]) == 1
        assert int(latest["events"][0]["id"]) > ids[1]
        assert feed(call, latest["cursor"])["events"] == []
        expired = feed(call, initial["cursor"])
        assert expired["reset"] and expired["events"] == latest["events"]
        prior_epoch = latest["cursor"]
    dbfile.unlink()
    with host(root) as call:
        recreated = feed(call, prior_epoch)
        assert recreated["reset"] and recreated["events"] == []
print("Passed scoped replay, sequence gaps, prune-at-maximum continuity, retention reset and recreated database epoch.")
