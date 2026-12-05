import { expect, test } from "@playwright/test";

test("invoice form lays out the field action and aligns values without submitting", async ({ page }, info) => {
  await page.goto("/");
  await page.getByRole("button", { name: /Look up an invoice/ }).click();
  const card = page.locator(".preview-widgets");
  await expect(card.getByRole("heading", { name: "Invoice lookup" })).toBeVisible();
  await expect(card.getByText("Your walkthrough", { exact: true })).toHaveCount(0);
  const number = card.getByRole("textbox", { name: "Invoice number" });
  const lookup = card.getByRole("button", { name: "Look up", exact: true });
  const reference = card.getByRole("textbox", { name: "Reference" });
  const submit = card.getByRole("button", { name: "Submit", exact: true });
  const rows = card.locator(".bbq-form-key-values");
  await expect(rows.locator("dt")).toHaveText(["Name", "Invoice No"]);
  await expect(rows.locator("dd")).toHaveText(["Jean Marc", "01"]);

  const fieldBounds = (await number.boundingBox())!;
  const lookupBounds = (await lookup.boundingBox())!;
  const keyBounds = (await rows.locator("dt").first().boundingBox())!;
  const valueBounds = (await rows.locator("dd").first().boundingBox())!;
  const otherValueBounds = (await rows.locator("dd").last().boundingBox())!;
  if (info.project.name === "mobile") {
    expect(lookupBounds.y).toBeGreaterThanOrEqual(fieldBounds.y + fieldBounds.height);
    expect(valueBounds.y).toBeGreaterThanOrEqual(keyBounds.y + keyBounds.height);
  } else {
    expect(lookupBounds.x).toBeGreaterThanOrEqual(fieldBounds.x + fieldBounds.width - 1);
    expect(Math.abs(lookupBounds.y + lookupBounds.height / 2 -
      (fieldBounds.y + fieldBounds.height / 2))).toBeLessThan(2);
    expect(Math.abs(valueBounds.x - otherValueBounds.x)).toBeLessThan(1);
    expect(Math.abs(valueBounds.y - keyBounds.y)).toBeLessThan(2);
    // Logical order is unchanged when the host uses a right-to-left layout.
    await card.evaluate(el => el.setAttribute("dir", "rtl"));
    const rtlField = (await number.boundingBox())!;
    const rtlLookup = (await lookup.boundingBox())!;
    expect(rtlLookup.x + rtlLookup.width).toBeLessThanOrEqual(rtlField.x + 1);
    await card.evaluate(el => el.removeAttribute("dir"));
  }

  await number.fill("01");
  await lookup.click();
  await expect(page.getByText("Sample invoice 01 found. Nothing was submitted.")).toBeVisible();
  await expect(reference).toBeEnabled();
  await expect(reference).toHaveValue("");
  await reference.fill("Demo reference");
  await submit.click();
  await expect(page.getByText("Sample reference submitted. No invoice was changed.")).toBeVisible();
});
