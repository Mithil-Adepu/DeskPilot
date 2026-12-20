"""Optional DOM sanity check. Does not run Windows or DeskPilot."""
from pathlib import Path
from shutil import which
from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parent
with sync_playwright() as driver:
    browser = driver.chromium.launch(executable_path=which("chromium"))
    page = browser.new_page(offline=True)
    page.set_default_timeout(3500)
    print("Local fixture only, Chromium", browser.version)
    for trial in range(3):
        page.set_content((root.parent / "Practice.html").read_text(encoding="utf-8"))
        page.get_by_label("First name").fill("Mithil")
        page.get_by_label("City").fill("Bangalore")
        page.get_by_role("button", name="Preview").click()
        assert page.get_by_role("status").inner_text() == "Preview for Mithil in Bangalore"
    page.set_content((root / "Fixtures/lab.html").read_text(encoding="utf-8"))
    old = page.get_by_label("First name").element_handle()
    page.get_by_text("Replace first").click()
    assert not old.evaluate("element => element.isConnected")
    assert page.get_by_label("Code").count() == 2
    page.set_content((root / "Fixtures/job.html").read_text(encoding="utf-8"))
    page.get_by_text("Next",exact=True).click()
    assert "Check name" in page.get_by_role("status").inner_text()
    for key, value in [("first","Alex"), ("email","alex@example.invalid"), ("phone","0000000000"),
                       ("skill","JavaScript"), ("why","I build useful software.")]:
        page.locator("#"+key).fill(value)
    page.locator("#loc").select_option(label="Bangalore")
    page.get_by_label("Remote").check()
    page.get_by_label("Experience").check()
    page.get_by_label("Employer").fill("Example")
    page.get_by_text("Next",exact=True).click()
    assert page.get_by_label("City").count() == 2
    page.get_by_label("School").fill("Example")
    page.get_by_text("Next",exact=True).click()
    assert "Review only" in page.get_by_role("status").inner_text()
    print("Practice x3, replacement, duplicate labels, validation, conditional employer and review fixture passed")
    browser.close()
