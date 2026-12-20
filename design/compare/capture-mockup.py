import asyncio, pathlib, sys
from playwright.async_api import async_playwright

MOCKUP = sys.argv[1]
OUT = pathlib.Path(sys.argv[2])
HOUR = float(sys.argv[3]) if len(sys.argv) > 3 and sys.argv[3] else None
VIEWS = sys.argv[4].split(",") if len(sys.argv) > 4 else ["today", "board", "nomi"]
SIZES = {"1600x900": "wide", "1280x800": "medium", "1128x752": "compact"}

async def main():
    OUT.mkdir(parents=True, exist_ok=True)
    async with async_playwright() as p:
        browser = await p.chromium.connect_over_cdp("http://localhost:29229")
        page = await browser.contexts[0].new_page()
        for size, tier in SIZES.items():
            w, h = map(int, size.split("x"))
            await page.set_viewport_size({"width": w + 160, "height": h + 320})
            await page.goto(pathlib.Path(MOCKUP).resolve().as_uri() + "#shot")
            await page.evaluate("document.body.classList.add('reduced')")
            await page.add_style_tag(content=".view{scrollbar-width:none}")
            if HOUR is not None:
                await page.evaluate(f"(() => {{ const hour = document.getElementById('hour'); hour.value = {min(max(HOUR, 7), 20)}; hour.dispatchEvent(new Event('input')); }})()")
            await page.evaluate(f"document.querySelector('[data-grp=\"size\"] [data-v=\"{tier}\"]').click()")
            await page.evaluate(f"(() => {{ const win = document.querySelector('.win'); Object.assign(win.style, {{ width: '{w}px', height: '{h}px', maxWidth: 'none', maxHeight: 'none', flex: 'none' }}); }})()")
            for theme in ["light", "dark"]:
                await page.evaluate(f"document.querySelector('[data-grp=\"theme\"] [data-v=\"{theme}\"]').click()")
                for view in VIEWS:
                    base, _, state = view.partition("-")
                    await page.evaluate(f"document.querySelector('[data-grp=\"view\"] [data-v=\"{base}\"]').click()")
                    if state == "call":
                        await page.evaluate("document.getElementById('callMain').click()")
                        await page.wait_for_timeout(6000)
                    if state == "need":
                        await page.evaluate("(() => { const toggle = document.getElementById('toggleModel'); if (toggle.getAttribute('aria-pressed') !== 'true') toggle.click(); })()")
                    await page.wait_for_timeout(3600 if view == "nomi" else 1200)
                    await page.evaluate("document.querySelector('[data-grp=\"nomi\"] [data-v=\"repos\"]').click()")
                    await page.wait_for_timeout(400)
                    await page.mouse.move(0, 0)
                    await page.wait_for_timeout(300)
                    for _ in range(10):
                        box = await page.locator(".win").bounding_box()
                        if box and round(box["width"]) == w and round(box["height"]) == h:
                            break
                        await page.set_viewport_size({"width": w + 160, "height": h + 320})
                        await page.wait_for_timeout(300)
                    else:
                        raise SystemExit(f"{size}-{theme}-{view}: window is {box}")
                    await page.locator(".win").screenshot(path=str(OUT / f"{size}-{theme}-{view}.png"))
                    if state == "call":
                        await page.evaluate("endCall(); document.querySelectorAll('.toast').forEach(toast => toast.remove())")
        await page.close()

asyncio.run(main())
