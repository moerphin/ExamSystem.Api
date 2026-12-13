"""Böngésző- és felbontásteszt: minden szerepkör fő oldalait megnyitja több böngészőmotorral és képernyőmérettel,
és ellenőrzi, hogy
  - nincs-e JavaScript-hiba,
  - az oldal nem lóg-e ki vízszintesen (nincs vízszintes görgetősáv a teljes oldalon),
  - a fő tartalom (címsor) látható-e.

Használat:  python e2e/responsive_test.py <base_url> [kepernyokep_mappa]
A szerver demo adatokkal fusson (--Seed:DemoData=true). Böngészők: Edge és Chrome (ha telepítve van),
valamint a Playwright Firefox és WebKit motorja (egyszer: python -m playwright install firefox webkit).
"""
import os
import sys

from playwright.sync_api import sync_playwright

BASE = sys.argv[1].rstrip('/')
SHOTS = sys.argv[2] if len(sys.argv) > 2 else None
PW = 'passw0rd'

VIEWPORTS = [
    ('Full HD asztali', 1920, 1080, False),
    ('Laptop', 1366, 768, False),
    ('Tablet (álló)', 768, 1024, True),
    ('Telefon', 390, 844, True),
    ('Kis telefon', 360, 640, True),
]
PAGES = {
    'student@system.local': ['dashboard.html', 'student/exams.html'],
    'teacher@system.local': ['dashboard.html', 'teacher.html', 'teacher/questions.html?exam=1',
                             'teacher/attempts.html?exam=1'],
    'superadmin@system.local': ['dashboard.html', 'admin.html'],
}

OVERFLOW_JS = """() => {
    const doc = document.documentElement;
    const overflow = doc.scrollWidth - doc.clientWidth;
    // a vízszintesen kilógó elemek (a .table-responsive-on belüli görgethető táblák nem számítanak)
    const offenders = [];
    for (const el of document.querySelectorAll('body *')) {
        if (el.closest('.table-responsive') || el.closest('.modal')) continue;
        const r = el.getBoundingClientRect();
        if (r.width > 0 && r.right > doc.clientWidth + 1) {
            offenders.push((el.id ? '#' + el.id : el.tagName.toLowerCase() + (el.className ? '.' + String(el.className).split(' ')[0] : '')));
        }
    }
    return { overflow, offenders: [...new Set(offenders)].slice(0, 5), title: (document.querySelector('h1,h2,h3,.navbar-brand') || {}).textContent };
}"""


def browsers(p):
    for name, launch in [
        ('Edge', lambda: p.chromium.launch(channel='msedge')),
        ('Chrome', lambda: p.chromium.launch(channel='chrome')),
        ('Firefox (Gecko)', lambda: p.firefox.launch()),
        ('WebKit (Safari-motor)', lambda: p.webkit.launch()),
    ]:
        try:
            yield name, launch()
        except Exception as e:  # a böngésző nincs telepítve
            print(f'-- {name}: kihagyva ({str(e).splitlines()[0][:80]})')


results = []
with sync_playwright() as p:
    for bname, browser in browsers(p):
        for vname, w, h, mobile in VIEWPORTS:
            opts = {'viewport': {'width': w, 'height': h}, 'locale': 'hu-HU', 'has_touch': mobile}
            if mobile and bname != 'Firefox (Gecko)':  # a Firefox nem támogatja az is_mobile kapcsolót
                opts['is_mobile'] = True
            for email, pages in PAGES.items():
                ctx = browser.new_context(**opts)
                page = ctx.new_page()
                errs = []
                page.on('pageerror', lambda e, errs=errs: errs.append(str(e)))
                page.goto(f'{BASE}/index.html')
                page.fill('#loginEmail', email)
                page.fill('#loginPassword', PW)
                page.click('#loginForm button[type=submit]')
                page.wait_for_url('**/dashboard.html')
                for path in pages:
                    page.goto(f'{BASE}/{path}')
                    page.wait_for_load_state('networkidle')
                    page.wait_for_timeout(200)
                    m = page.evaluate(OVERFLOW_JS)
                    ok = m['overflow'] <= 1 and not errs and bool((m['title'] or '').strip())
                    results.append((bname, vname, f'{w}×{h}', path, ok, m['overflow'], m['offenders'], list(errs)))
                    if SHOTS and not ok:
                        os.makedirs(SHOTS, exist_ok=True)
                        fname = f"{bname.split()[0]}_{w}x{h}_{path.split('?')[0].replace('/', '_')}.png"
                        page.screenshot(path=os.path.join(SHOTS, fname), full_page=True)
                    errs.clear()
                ctx.close()
        browser.close()

bad = [r for r in results if not r[4]]
print(f'\n{len(results)} ellenőrzés, {len(results) - len(bad)} rendben, {len(bad)} hibás')
summary = {}
for b, v, size, path, ok, *_ in results:
    summary.setdefault((b, v, size), []).append(ok)
for (b, v, size), oks in summary.items():
    print(f'{b:24} {v:18} {size:>10}  {sum(oks)}/{len(oks)} oldal rendben')
for b, v, size, path, ok, overflow, offenders, errs in bad:
    print(f'HIBA {b} {size} {path}: kilógás {overflow}px {offenders} {errs[:1]}')
sys.exit(1 if bad else 0)
