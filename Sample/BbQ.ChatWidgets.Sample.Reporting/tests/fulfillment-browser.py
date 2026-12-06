"""Exercise each embedded UI against one isolated Development host and persistent SQLite database."""
import os
from pathlib import Path
import re
import socket
import sqlite3
import subprocess
import tempfile
import time

from playwright.sync_api import expect, sync_playwright

sample = Path(__file__).resolve().parents[1]
dll = sample / "bin/Release/net8.0/BbQ.ChatWidgets.Sample.Reporting.dll"
routes = ["/?fulfillment", "/activity/react/?fulfillment", "/activity/blazor?fulfillment=1"]
headers = {"X-Demo-Account": "demo"}


def verify(page, origin, path, db, log):
    page.goto(origin + path)
    metric = page.locator(".bbq-report-metric").filter(has=page.get_by_role("heading", name="Shipped orders")).locator("strong")
    grid = page.get_by_role("region", name="Order register", exact=True)
    timeline = page.locator('section[aria-label="Order activity"]')
    expect(metric).to_be_visible()
    expect(timeline).to_have_count(0)
    expect(page.get_by_text(re.compile("Recent events:"))).to_have_count(0)
    expect(page.get_by_text("Live", exact=True)).to_be_visible()
    by_status = page.locator("select").filter(has=page.locator("option", has_text="Shipped"))
    by_status.select_option(label="Shipped")
    before = db.execute("SELECT count(*) FROM orders WHERE status='Shipped' AND tenant='north' AND owner='demo'").fetchone()[0]
    expect(metric).to_have_text(f"{before:,}")
    grid.get_by_role("button", name="Order number", exact=True).click()
    grid.get_by_role("button", name=re.compile("Next")).click()
    expect(grid.get_by_text(re.compile("Page 2 of"))).to_be_visible()
    page.wait_for_timeout(2300)
    # A failed feed read simulates an application-side outage, including the Blazor Server client.
    db.execute("ALTER TABLE activity RENAME TO unavailable_activity")
    db.commit()
    try:
        expect(page.get_by_text("Disconnected", exact=True)).to_be_visible(timeout=12000)
        expect(metric).to_have_text(f"{before:,}")
    finally:
        db.execute("ALTER TABLE unavailable_activity RENAME TO activity")
        db.commit()
    page.evaluate("""() => {
      const measure = () => {
        const metric = document.querySelector('.bbq-report-metric strong');
        const row = document.querySelector('section[aria-label="Order register"] tbody tr');
        return metric?.textContent.trim() && row ? row.getBoundingClientRect().top : null;
      };
      window.framesSeen = [];
      function observe() {
        window.framesSeen.push(measure());
        window.observeId = requestAnimationFrame(observe);
      }
      observe();
    }""")
    start = log.stat().st_size
    keys = []
    for _ in range(100):
        response = page.request.post(origin + "/demo/ship", headers=headers)
        assert response.ok
        keys.append(str(response.json()))
    expect(metric).to_have_text(f"{before + 100:,}", timeout=25000)
    expect(grid.get_by_text(re.compile("Page 2 of"))).to_be_visible()
    expect(grid.locator('th[aria-sort="ascending"]')).to_contain_text("Order number")
    expect(grid.get_by_text(re.compile("of " + f"{before+100:,}")).first).to_be_visible()
    frames = page.evaluate("() => { cancelAnimationFrame(window.observeId); return window.framesSeen; }")
    assert len(frames) >= 2 and None not in frames
    drift = max(frames) - min(frames)
    assert drift <= 1, ("register moved during background refresh", drift)
    text = log.read_bytes()[start:].decode()
    reads = {kind: len(re.findall(r"Request starting HTTP/1.1 POST .*?/api/reporting/" + kind + r" ", text)) for kind in ["run","page"]}
    assert 5 <= reads["run"] <= 10 and 1 <= reads["page"] <= 2, reads
    page.get_by_text("Display settings", exact=True).click()
    page.get_by_label("Show activity").check()
    expect(timeline.locator("li[data-record-id]")).to_have_count(100)
    assert set(timeline.locator("li[data-record-id]").evaluate_all("(items) => items.map(x=>x.dataset.recordId)")) == set(keys)
    page.get_by_label("Live refresh").uncheck()
    response = page.request.post(origin + "/demo/ship", headers=headers)
    assert response.ok
    expect(timeline.locator(f'li[data-record-id="{response.json()}"]')).to_have_count(1, timeout=10000)
    expect(metric).to_have_text(f"{before+100:,}")
    page.get_by_label("Live refresh").check()
    expect(metric).to_have_text(f"{before+101:,}", timeout=10000)
    page.get_by_label("Show diagnostics").check()
    expect(page.get_by_text("Recent events: 100")).to_be_visible()
    page.get_by_label("Show diagnostics").uncheck()
    page.get_by_label("Show activity").uncheck()
    page.get_by_text("Display settings", exact=True).click()
    warehouse = page.locator("select").filter(has=page.locator("option", has_text="Bristol"))
    # Hold the report reads server-side so both filter choices overlap on each renderer.
    db.execute("BEGIN EXCLUSIVE")
    try:
        warehouse.select_option(label="Bristol")
        page.wait_for_timeout(150)
        warehouse.select_option(label="Leeds", timeout=3500)
    finally:
        db.rollback()
    expected = db.execute("SELECT count(*) FROM orders WHERE tenant='north' AND owner='demo' AND status='Shipped' AND (id / 3) % 3=1").fetchone()[0]
    expect(metric).to_have_text(f"{expected:,}", timeout=12000)
    expect(grid.locator("tbody tr").first).to_contain_text("Leeds")
    page.get_by_role("button", name="Edit dashboard").click()
    title = page.get_by_label("Title", exact=True)
    title.fill("Unsaved dispatch view")
    assert page.request.post(origin + "/demo/ship", headers=headers).ok
    page.wait_for_timeout(2600)
    expect(title).to_have_value("Unsaved dispatch view")
    page.set_viewport_size({"width": 1920, "height": 1080})
    page.goto(origin + path + "&display=wallboard")
    expect(metric).to_be_visible()
    expect(page.get_by_role("button", name="Edit dashboard")).to_have_count(0)
    expect(grid.get_by_role("button", name="Next")).to_have_count(0)
    expect(timeline).to_have_count(0)
    fifth = grid.locator("tbody tr").nth(4)
    expect(fifth).to_be_visible()
    assert fifth.bounding_box()["y"] + fifth.bounding_box()["height"] <= 1080
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
    print(path, before, "->", before + 100, reads, "layout drift", drift, flush=True)


with tempfile.TemporaryDirectory() as directory, sync_playwright() as pw:
    root = Path(directory)
    (root / "wwwroot").symlink_to(sample / "wwwroot", target_is_directory=True)
    with socket.socket() as probe:
        probe.bind(("127.0.0.1", 0))
        origin = f"http://127.0.0.1:{probe.getsockname()[1]}"
    log = root / "server.log"
    with log.open("w") as output, subprocess.Popen(
        [os.getenv("DOTNET", "dotnet"), str(dll), "--urls", origin, "--LiveReporting=true", "--Fulfillment=true"],
        cwd=root, env=dict(os.environ, ASPNETCORE_ENVIRONMENT="Development"), stdout=output, stderr=output
    ) as host:
        try:
            browser = pw.chromium.launch(executable_path=os.getenv("CHROMIUM"), args=["--disable-gpu", "--no-zygote"])
            for _ in range(100):
                if "Now listening" in log.read_text(): break
                time.sleep(.1)
            with sqlite3.connect(root / "bin/fulfillment.sqlite") as db:
                for path in routes:
                    page = browser.new_page(viewport={"width": 1440, "height": 1000})
                    verify(page, origin, path, db, log)
                    page.close()
            browser.close()
        finally:
            host.terminate()
