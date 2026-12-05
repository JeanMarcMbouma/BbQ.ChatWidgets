"""Browser acceptance test for the three live sample views. Requires Python Playwright and a running live sample."""
import asyncio
import os
import re

from playwright.async_api import async_playwright, expect

origin = os.getenv("REPORTING_SAMPLE_URL", "http://127.0.0.1:5107")
headers = {"X-Demo-Account": "demo"}


async def run():
    async with async_playwright() as playwright:
        browser = await playwright.chromium.launch(executable_path=os.getenv("CHROMIUM"), args=["--disable-gpu"])
        context = await browser.new_context()
        api = context.request

        async def ship():
            assert (await api.post(origin + "/demo/orders", headers=headers)).ok
            response = await api.post(origin + "/demo/ship", headers=headers)
            assert response.ok
            return str(await response.json())

        query = {"dataset": "orders", "metric": "count", "groupBy": "status", "from": "2026-11-01", "to": "2026-11-30"}
        async def shipped():
            response = await api.post(origin + "/api/reporting/run", headers=headers, data=query)
            return next((row["value"] for row in await response.json() if row["label"] == "Shipped"), 0)

        for _ in range(max(0, 30 - await shipped())):
            await ship()
        before = await shipped()
        pages = [await context.new_page() for _ in range(3)]
        paths = ["/?activity", "/activity/react/", "/activity/blazor"]

        async def prepare(page, path):
            await page.goto(origin + path)
            await expect(page.get_by_role("region", name="Order activity").get_by_text("Live", exact=True)).to_be_visible()
            await page.locator("select").filter(has=page.locator("option", has_text="Shipped")).select_option(label="Shipped")
            await expect(page.locator('[data-report-command="point"][aria-label="Shipped: %s"]' % before)).to_be_visible()
            sort = page.get_by_role("button", name="Order number", exact=True)
            await sort.click()
            await expect(page.locator('th[aria-sort="ascending"]')).to_contain_text("Order number")
            await sort.click()
            await expect(page.locator('th[aria-sort="descending"]')).to_contain_text("Order number")
            await page.get_by_role("button", name=re.compile("Next")).click()
            await expect(page.get_by_text(re.compile(r"Page 2 of"))).to_be_visible()

        await asyncio.gather(*(prepare(page, path) for page, path in zip(pages, paths)))
        key = await ship()
        async def check(page):
            event = page.locator(f'li[data-record-id="{key}"]').filter(has_text="Shipped")
            await expect(event).to_have_count(1, timeout=10000)
            await expect(page.locator('[data-report-command="point"][aria-label="Shipped: %s"]' % (before + 1))).to_be_visible()
            await expect(page.get_by_text(re.compile(r"Page 2 of"))).to_be_visible()
            await expect(page.locator("footer, .row-range").filter(has_text=re.compile(r"26\s*[–-]\s*\d+\s*of\s*" + str(before + 1))).first).to_be_visible()
            await expect(page.locator('th[aria-sort="descending"]')).to_contain_text("Order number")
            row = page.locator('section[aria-label="Order register"] tbody tr').first
            order_id = (await row.locator("td").nth(2).inner_text()).strip()
            assert order_id.isdigit()
            await row.get_by_role("button", name=re.compile("View")).click()
            if "/?activity" in page.url:
                dialog = page.get_by_role("dialog")
                await expect(dialog.locator("dt").filter(has_text="order Key").locator("+ dd")).to_have_text(order_id)
                await dialog.get_by_role("button", name="Close").click()
            else:
                await expect(page.get_by_label("Selected result")).to_have_text("Order " + order_id)
            point = page.locator('[data-report-command="point"][aria-label="Shipped: %s"]' % (before + 1))
            await point.click()
            if "/?activity" in page.url:
                await expect(dialog).to_contain_text("Shipped")
                await dialog.get_by_role("button", name="Close").click()
            else:
                await expect(page.get_by_label("Selected result")).to_have_text("Status Shipped")
            await page.get_by_role("button", name="Edit dashboard").click()
            title = page.get_by_label("Title", exact=True)
            await title.fill("Unsaved local edit")

        await asyncio.gather(*(check(page) for page in pages))
        draft_key = await ship()
        for page in pages:
            await expect(page.locator(f'li[data-record-id="{draft_key}"]').filter(has_text="Shipped")).to_have_count(1, timeout=10000)
            await expect(page.get_by_label("Title", exact=True)).to_have_value("Unsaved local edit")
            await page.get_by_role("checkbox", name="Live order activity").uncheck()
            await expect(page.get_by_role("region", name="Order activity")).to_have_count(0)
        print(f"All three browsers: timeline once for order {key}, Shipped chart/grid {before} -> {before+1}, descending page 2, preserved draft, opt-out.")
        await browser.close()

asyncio.run(run())
