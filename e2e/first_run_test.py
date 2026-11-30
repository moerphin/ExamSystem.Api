"""Teljes végigkattintás ÜRES indításból (nincs demo adat), ahogy egy új felhasználó kezdi.
Használat: e2e_clean.py <base_url> <server.log> <shots_dir>
Minden lépés valódi kattintással dolgozik a látható szövegeken; bármilyen el nem kapott JS-hiba elbuktatja a lépést."""
import datetime as dt
import os
import re
import sys
import traceback

from playwright.sync_api import expect, sync_playwright

BASE, LOG, SHOTS = sys.argv[1], sys.argv[2], sys.argv[3]
os.makedirs(SHOTS, exist_ok=True)
SA_PW = re.search(r'Jelszó: (\S+)', open(LOG, encoding='utf-8').read()).group(1)

results, page_errors, console_errors = [], [], []
n = [0]
expect.set_options(timeout=8000)


def shot(page, name):
    n[0] += 1
    page.screenshot(path=os.path.join(SHOTS, f'{n[0]:02d}-{name}.png'), full_page=True)


def step(name, fn):
    before = len(page_errors)
    try:
        fn()
        new = page_errors[before:]
        if new:
            raise AssertionError('JS-hiba: ' + ' | '.join(new))
        results.append(('OK', name))
    except Exception as e:  # noqa
        results.append(('HIBA', f'{name}: {e.__class__.__name__}: {str(e).splitlines()[0][:250]}'))
        traceback.print_exc()


def new_page(browser, prompt_answer=None):
    ctx = browser.new_context(viewport={'width': 1280, 'height': 900}, accept_downloads=True, locale='hu-HU')
    page = ctx.new_page()
    page.on('pageerror', lambda e: page_errors.append(f'{page.url}: {e}'))
    page.on('console', lambda m: m.type == 'error' and console_errors.append(f'{page.url}: {m.text}'))
    page.on('dialog', lambda d: d.accept(prompt_answer or '') if d.type == 'prompt' else d.accept())
    return page


def login(page, email, password):
    page.goto(f'{BASE}/')
    page.get_by_label('Email').first.fill(email)
    page.get_by_label('Jelszó').first.fill(password)
    page.get_by_role('button', name='Bejelentkezés').click()
    try:
        page.wait_for_url('**/dashboard.html', timeout=10000)
    except Exception:
        alert = page.locator('#alertContainer').inner_text() if page.locator('#alertContainer').count() else ''
        page.screenshot(path=os.path.join(SHOTS, f'belepes-hiba-{email}.png'), full_page=True)
        raise AssertionError(f'Belépés sikertelen ({email}) – URL: {page.url}, üzenet: {alert.strip()}')


def logout(page):
    page.get_by_role('button', name='Kijelentkezés').click()
    page.wait_for_url('**/index.html')


def modal_submit(page, modal_id, button_name):
    page.locator(f'#{modal_id}').get_by_role('button', name=button_name).click()


def visible_section(page):
    return page.locator('.admin-section:visible').get_attribute('id')


now = dt.datetime.now()
fmt = lambda d: d.strftime('%Y-%m-%dT%H:%M')

with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge')

    # ============ 1. Első indítás: belépő oldal
    page = new_page(browser)

    def first_run_login_page():
        page.goto(f'{BASE}/')
        expect(page.locator('#loginInfo')).to_contain_text('Első indítás')
        expect(page.locator('#loginInfo')).to_contain_text('superadmin@system.local')
        expect(page.locator('body')).not_to_contain_text('teacher@system.local')
        expect(page.locator('body')).not_to_contain_text('passw0rd')
        shot(page, 'elso-inditas-belepes')
    step('Első indítás: csak a valódi superadmin-útmutató látszik, demo adat nem', first_run_login_page)

    # ============ 2. Superadmin: vezérlőpult gombok, menük
    def sa_dashboard_buttons():
        login(page, 'superadmin@system.local', SA_PW)
        expect(page.locator('#pageTitle')).to_have_text('Admin vezérlőpult')
        expect(page.locator('#statUsers')).to_have_text('1')
        shot(page, 'sa-vezerlopult')
        for button, section in [('Felhasználó hozzáadása', 'usersSection'),
                                ('Osztályok', 'organizationsSection'),
                                ('Tantárgyak', 'subjectsSection')]:
            page.goto(f'{BASE}/dashboard.html')
            page.locator('#adminDashboard').get_by_role('button', name=button).click()
            page.wait_for_url('**/admin.html#*')
            expect(page.locator(f'#{section}')).to_be_visible()
            assert visible_section(page) == section, (button, visible_section(page))
        page.goto(f'{BASE}/dashboard.html')
        page.get_by_role('link', name='Admin').click()
        page.wait_for_url('**/admin.html*')
        page.goto(f'{BASE}/dashboard.html')
        page.get_by_role('link', name='Vizsgák').click()
        page.wait_for_url('**/teacher.html')
        page.get_by_role('link', name='Vissza a vezérlőpulthoz').click()
        page.wait_for_url('**/dashboard.html')
    step('Superadmin: vezérlőpult gyorsgombjai és menüpontjai', sa_dashboard_buttons)

    def admin_menu_links():
        page.goto(f'{BASE}/admin.html')
        for link, section in [('Osztályok', 'organizationsSection'), ('Tantárgyak', 'subjectsSection'),
                              ('Beállítások', 'settingsSection'), ('Felhasználók', 'usersSection')]:
            page.locator('nav').get_by_role('link', name=link).click()
            expect(page.locator(f'#{section}')).to_be_visible()
            assert visible_section(page) == section, (link, visible_section(page))
    step('Admin: menüpontok (Felhasználók, Osztályok, Tantárgyak, Beállítások)', admin_menu_links)

    # ============ 3. Osztályok, tantárgyak létrehozása
    def create_classes_subjects():
        page.locator('nav').get_by_role('link', name='Osztályok').click()
        for name in ['9.A', '9.B', '10.C']:
            page.get_by_role('button', name='+ Új osztály').click()
            page.locator('#orgModal').get_by_label('Név').fill(name)
            modal_submit(page, 'orgModal', 'Hozzáadás')
            expect(page.locator('#orgsList')).to_contain_text(name)
        # duplikált név
        page.get_by_role('button', name='+ Új osztály').click()
        page.locator('#orgModal').get_by_label('Név').fill('9.A')
        modal_submit(page, 'orgModal', 'Hozzáadás')
        expect(page.locator('#alertContainer')).to_contain_text('Már létezik')
        page.locator('#orgModal .btn-close').click()
        # inaktiválás / aktiválás
        row = page.locator('#orgsList tr', has_text='10.C')
        row.get_by_role('button', name='Inaktiválás').click()
        expect(page.locator('#orgsList tr', has_text='10.C')).to_contain_text('inaktív')
        page.locator('#orgsList tr', has_text='10.C').get_by_role('button', name='Aktiválás').click()
        expect(page.locator('#orgsList tr', has_text='10.C')).to_contain_text('aktív')
        shot(page, 'osztalyok')

        page.locator('nav').get_by_role('link', name='Tantárgyak').click()
        for name in ['Történelem', 'Biológia']:
            page.get_by_role('button', name='+ Új tantárgy').click()
            page.locator('#subjectModal').get_by_label('Név').fill(name)
            modal_submit(page, 'subjectModal', 'Hozzáadás')
            expect(page.locator('#subjectsList')).to_contain_text(name)
        shot(page, 'tantargyak')
    step('Osztályok és tantárgyak létrehozása, duplikáció, inaktiválás', create_classes_subjects)

    # ============ 4. Felhasználók létrehozása és hozzárendelés
    def create_user(name, email, role_label):
        page.get_by_role('button', name='+ Új felhasználó').click()
        modal = page.locator('#userModal')
        modal.get_by_label('Név').fill(name)
        modal.get_by_label('Email').fill(email)
        modal.get_by_label('Jelszó').fill('jelszo12345')
        modal.get_by_label('Szerepkör').select_option(label=role_label)
        modal_submit(page, 'userModal', 'Hozzáadás')
        expect(page.locator('#usersList')).to_contain_text(name)

    def assign(name, ou, subject):
        page.locator('#usersList tr', has_text=name).get_by_role('button', name='Hozzárendelés').click()
        modal = page.locator('#assignModal')
        expect(modal).to_be_visible()
        modal.locator('#assignOu').select_option(label=ou)
        modal.locator('#assignOuBtn').click()
        expect(page.locator('#alertContainer')).to_contain_text('hozzárendelve')
        modal.locator('#assignSubject').select_option(label=subject)
        modal.locator('#assignSubjectBtn').click()
        expect(page.locator('#usersList tr', has_text=name)).to_contain_text(subject)
        modal.locator('.modal-header .btn-close').click()
        expect(modal).to_be_hidden()

    def create_users():
        page.locator('nav').get_by_role('link', name='Felhasználók').click()
        create_user('Kovács Anna', 'anna@iskola.hu', 'Tanár')
        assign('Kovács Anna', '9.A', 'Történelem')
        create_user('Szabó Bence', 'bence@iskola.hu', 'Diák')
        assign('Szabó Bence', '9.A', 'Történelem')
        create_user('Iroda Admin', 'admin@iskola.hu', 'Admin')
        row = page.locator('#usersList tr', has_text='Szabó Bence')
        expect(row).to_contain_text('9.A')
        expect(row).to_contain_text('aktív')
        shot(page, 'felhasznalok')
    step('Tanár, diák, admin létrehozása; osztály és tantárgy hozzárendelése', create_users)

    def edit_user():
        page.locator('#usersList tr', has_text='Iroda Admin').get_by_role('button', name='Szerkesztés').click()
        page.locator('#editModal').get_by_label('Név').fill('Irodai Admin')
        modal_submit(page, 'editModal', 'Mentés')
        expect(page.locator('#usersList')).to_contain_text('Irodai Admin')
    step('Felhasználó szerkesztése', edit_user)

    def admin_unassign():
        # plusz osztály és tantárgy a tanárnak, majd ezek visszavonása a hozzárendelő ablakban
        page.locator('#usersList tr', has_text='Kovács Anna').get_by_role('button', name='Hozzárendelés').click()
        modal = page.locator('#assignModal')
        modal.locator('#assignOu').select_option(label='9.B')
        modal.locator('#assignOuBtn').click()
        expect(modal.locator('#assignedOus')).to_contain_text('9.B')
        modal.locator('#assignSubject').select_option(label='Biológia')
        modal.locator('#assignSubjectBtn').click()
        expect(modal.locator('#assignedSubjects')).to_contain_text('Biológia')
        expect(page.locator('#usersList tr', has_text='Kovács Anna')).to_contain_text('9.B')
        shot(page, 'hozzarendeles-ablak')

        modal.get_by_role('button', name='Eltávolítás: 9.B').click()
        expect(modal.locator('#assignedOus')).not_to_contain_text('9.B')
        expect(modal.locator('#assignedOus')).to_contain_text('9.A')
        modal.get_by_role('button', name='Eltávolítás: Biológia').click()
        expect(modal.locator('#assignedSubjects')).not_to_contain_text('Biológia')
        modal.locator('.modal-header .btn-close').click()
        row = page.locator('#usersList tr', has_text='Kovács Anna')
        expect(row).not_to_contain_text('9.B')
        expect(row).not_to_contain_text('Biológia')
        expect(row).to_contain_text('Történelem')
    step('Admin: osztály és tantárgy visszavonása a tanártól', admin_unassign)

    def sa_password_and_logout():
        page.goto(f'{BASE}/dashboard.html')
        page.get_by_role('button', name='Jelszócsere').click()
        page.get_by_label('Jelenlegi jelszó').fill(SA_PW)
        page.get_by_label('Új jelszó', exact=True).fill('SuperAdmin2026!')
        page.get_by_label('Új jelszó még egyszer').fill('SuperAdmin2026!')
        modal_submit(page, 'passwordModal', 'Mentés')
        expect(page.locator('#alertContainer')).to_contain_text('Jelszó módosítva')
        logout(page)
        expect(page.locator('#loginInfo')).to_be_hidden()  # már nem első indítás
    step('Superadmin jelszócsere és kijelentkezés', sa_password_and_logout)
    page.context.close()

    # ============ 5. Tanár: vizsga létrehozása, kérdések
    page = new_page(browser)

    def teacher_create_exam():
        login(page, 'anna@iskola.hu', 'jelszo12345')
        expect(page.locator('#pageTitle')).to_have_text('Tanár vezérlőpult')
        page.get_by_role('button', name='Új vizsga').click()
        page.wait_for_url('**/teacher.html')
        page.get_by_role('button', name='+ Új vizsga').click()
        modal = page.locator('#examModal')
        modal.get_by_label('Vizsga neve').fill('Történelem témazáró')
        modal.get_by_label('Tantárgy').select_option(label='Történelem')
        modal.get_by_label('Osztály').select_option(label='9.A')
        modal.get_by_label('Kezdés').fill(fmt(now - dt.timedelta(minutes=5)))
        modal.get_by_label('Vége').fill(fmt(now + dt.timedelta(hours=2)))
        modal.get_by_label('Időkorlát (perc)').fill('30')
        modal_submit(page, 'examModal', 'Vizsga létrehozása')
        expect(page.locator('#examsList')).to_contain_text('Történelem témazáró')
        expect(page.locator('#examsList')).to_contain_text('időkorlát: 30 perc')
        expect(page.locator('#studentsList')).to_contain_text('Szabó Bence')
        shot(page, 'tanar-vizsga-letrehozva')
    step('Tanár: vizsga létrehozása a felületen', teacher_create_exam)

    def teacher_questions():
        page.get_by_role('link', name='Kérdések').click()
        page.wait_for_url('**/teacher/questions.html*')

        def add(text, type_label, points, options=None, correct=None):
            page.get_by_role('button', name='+ Új kérdés').click()
            modal = page.locator('#questionModal')
            modal.get_by_label('Kérdés szövege').fill(text)
            modal.get_by_label('Kérdés típusa').select_option(label=type_label)
            if options:
                modal.get_by_label('Lehetőségek (vesszővel elválasztva)').fill(options)
            if correct:
                modal.get_by_label('Helyes válasz').fill(correct)
            modal.get_by_label('Pontok').fill(str(points))
            modal_submit(page, 'questionModal', 'Kérdés hozzáadása')
            expect(page.locator('#questionsList')).to_contain_text(text)

        add('Melyik évben volt a mohácsi csata?', 'Feleletválasztós', 2, '1456, 1526, 1541, 1686', '1526')
        add('Ki volt Mátyás király apja?', 'Rövid válasz', 2, correct='Hunyadi János')
        add('Mutasd be a reformkort!', 'Esszé', 6)
        add('Törlendő kérdés', 'Esszé', 1)

        # szerkesztés
        page.locator('#questionsList .card', has_text='Mutasd be a reformkort!').get_by_role('button', name='Szerkesztés').click()
        page.locator('#questionModal').get_by_label('Pontok').fill('5')
        modal_submit(page, 'questionModal', 'Mentés')
        expect(page.locator('#questionsList')).to_contain_text('(5 pont)')
        # törlés
        page.locator('#questionsList .card', has_text='Törlendő kérdés').get_by_role('button', name='Törlés').click()
        expect(page.locator('#questionsList')).not_to_contain_text('Törlendő kérdés')
        expect(page.locator('#questionsList')).to_contain_text('3 kérdés, 9 pont')
        # hibás feleletválasztós (helyes válasz nincs a lehetőségek között)
        page.get_by_role('button', name='+ Új kérdés').click()
        modal = page.locator('#questionModal')
        modal.get_by_label('Kérdés szövege').fill('Hibás')
        modal.get_by_label('Lehetőségek (vesszővel elválasztva)').fill('a, b')
        modal.get_by_label('Helyes válasz').fill('c')
        modal_submit(page, 'questionModal', 'Kérdés hozzáadása')
        expect(page.locator('#alertContainer')).to_contain_text('lehetőségek egyikének')
        page.locator('#questionModal .btn-close').click()
        shot(page, 'tanar-kerdesek')
        expect(page.get_by_role('button', name='Kijelentkezés')).to_be_visible()
        page.get_by_role('link', name='← Vissza').click()
        page.wait_for_url('**/teacher.html')
    step('Tanár: kérdések hozzáadása, szerkesztése, törlése, validáció', teacher_questions)
    page.context.close()

    # ============ 6. Önregisztráló diák jóváhagyása (tanár)
    reg = new_page(browser)

    def self_register():
        reg.goto(f'{BASE}/')
        reg.get_by_role('link', name='Regisztrálj itt').click()
        reg.get_by_label('Név').fill('Tóth Csilla')
        reg.locator('#registerEmail').fill('csilla@iskola.hu')
        reg.locator('#registerPassword').fill('csilla12345')
        reg.get_by_role('button', name='Regisztráció').click()
        expect(reg.locator('#alertContainer')).to_contain_text('Regisztráció sikeres')
    step('Diák önregisztráció', self_register)
    reg.context.close()

    page = new_page(browser, prompt_answer='Tóth Csilla Anna')

    def teacher_approves():
        login(page, 'anna@iskola.hu', 'jelszo12345')
        page.goto(f'{BASE}/teacher.html')
        row = page.locator('#studentsList tr', has_text='Tóth Csilla')
        expect(row).to_contain_text('nincs besorolva')
        row.get_by_role('button', name='Besorolás').click()
        page.locator('#assignOuBtn').click()
        expect(page.locator('#alertContainer')).to_contain_text('besorolva')
        page.locator('#assignSubjectBtn').click()
        expect(page.locator('#studentsList tr', has_text='Tóth Csilla')).to_contain_text('Történelem')
        # tanár visszavonja, majd újra hozzárendeli a tantárgyat
        page.locator('#assignModal').get_by_role('button', name='Eltávolítás: Történelem').click()
        expect(page.locator('#studentsList tr', has_text='Tóth Csilla')).not_to_contain_text('Történelem')
        page.locator('#assignSubjectBtn').click()
        expect(page.locator('#studentsList tr', has_text='Tóth Csilla')).to_contain_text('Történelem')
        page.locator('#assignModal .modal-header .btn-close').click()
        page.locator('#studentsList tr', has_text='Tóth Csilla').get_by_role('button', name='Aktiválás').click()
        expect(page.locator('#studentsList tr', has_text='Tóth Csilla')).to_contain_text('✓ aktív')
        page.locator('#studentsList tr', has_text='Tóth Csilla').get_by_role('button', name='Név').click()
        expect(page.locator('#studentsList')).to_contain_text('Tóth Csilla Anna')
        page.locator('#studentsList tr', has_text='Tóth Csilla Anna').get_by_role('button', name='Jelszó').click()
        page.locator('#studentPasswordModal').get_by_label('Új jelszó', exact=True).fill('csilla-uj-2026')
        page.locator('#studentPasswordModal').get_by_label('Új jelszó még egyszer').fill('csilla-uj-2026')
        modal_submit(page, 'studentPasswordModal', 'Jelszó beállítása')
        expect(page.locator('#alertContainer')).to_contain_text('Jelszó beállítva')
        logout(page)
    step('Tanár: regisztrált diák besorolása, tantárgy visszavonása/újra, aktiválás, névjavítás, jelszó-visszaállítás', teacher_approves)
    page.context.close()

    # ============ 7. Diák kitölti a vizsgát
    page = new_page(browser)

    def student_exam():
        login(page, 'bence@iskola.hu', 'jelszo12345')
        expect(page.locator('#pageTitle')).to_have_text('Diák vezérlőpult')
        page.get_by_role('link', name='Vizsgák megnyitása').click()
        expect(page.locator('#examsList')).to_contain_text('Időkorlát: 30 perc')
        expect(page.get_by_role('button', name='Kijelentkezés')).to_be_visible()
        expect(page.get_by_role('link', name='Vezérlőpult')).to_be_visible()
        page.get_by_role('button', name='Vizsga megkezdése').click()
        page.wait_for_url('**/student/exam.html*')
        expect(page.locator('#timer')).to_have_text(re.compile(r'^00:(2\d|30):\d\d$'))
        page.get_by_label('1526').check()
        cards = page.locator('.question-card')
        cards.nth(1).locator('textarea').fill('hunyadi jános')
        cards.nth(2).locator('textarea').fill('Széchenyi, Kossuth, nyelvtörvény, jobbágyfelszabadítás kérdése.')
        page.locator('#examTitle').click()
        expect(page.locator('.save-status.text-success')).to_have_count(3)
        shot(page, 'diak-kitoltes')
        page.get_by_role('button', name='Vizsga beadása').click()
        expect(page.locator('#examContent')).to_contain_text('Beadva, javításra vár')
        # kérdésenkénti eredmény már beadás után (automatikusan pontozottak)
        expect(page.locator('#examContent')).to_contain_text('Válaszod:')
        expect(page.locator('#examContent')).to_contain_text('2/2 pont')
        expect(page.locator('#examContent')).to_contain_text('Javításra vár')
        page.get_by_role('link', name='ExamSystem').click()
        page.wait_for_url('**/dashboard.html')
        expect(page.locator('#studentAttemptsList')).to_contain_text('Történelem témazáró')
        logout(page)
    step('Diák: időkorlát, kitöltés, beadás, kérdésenkénti eredmény', student_exam)
    page.context.close()

    # ============ 8. Tanár javít, exportál, inaktivál
    page = new_page(browser)

    def teacher_grades():
        login(page, 'anna@iskola.hu', 'jelszo12345')
        page.locator('#teacherExamsList').get_by_role('link', name='Kitöltések').click()
        page.wait_for_url('**/teacher/attempts.html*')
        page.get_by_role('button', name='Megtekintés').click()
        page.get_by_role('button', name='Értékelés').click()
        page.locator('#gradeModal').get_by_label('Pontszám').fill('5')
        page.locator('#gradeModal').get_by_label('Megjegyzés').fill('Jó összefoglaló, a márciusi ifjak hiányoznak.')
        modal_submit(page, 'gradeModal', 'Értékelés mentése')
        expect(page.locator('#attemptsList')).to_contain_text('9/9 pont')
        with page.expect_download() as dl:
            page.get_by_role('button', name=re.compile('Eredmények letöltése')).click()
        content = open(dl.value.path(), encoding='utf-8-sig').read()
        assert 'Szabó Bence;bence@iskola.hu;Értékelve' in content, content
        page.get_by_role('button', name='← Vissza a listához').click()
        expect(page.locator('#attemptsList')).to_contain_text('Szabó Bence')
        # Nem kezdték el: Tóth Csilla Anna → pótlás engedélyezése, visszavonása, újra
        missing = page.locator('#missingList')
        expect(missing).to_contain_text('Tóth Csilla Anna')
        expect(missing).not_to_contain_text('Szabó Bence')
        missing.locator('tr', has_text='Tóth Csilla Anna').get_by_role('button', name='Pótlás engedélyezése').click()
        page.locator('#makeupModal').get_by_label('Eddig kezdheti el').fill(fmt(now + dt.timedelta(days=3)))
        modal_submit(page, 'makeupModal', 'Pótlás engedélyezése')
        expect(missing.locator('tr', has_text='Tóth Csilla Anna')).to_contain_text('eddig:')
        missing.locator('tr', has_text='Tóth Csilla Anna').get_by_role('button', name='Pótlás visszavonása').click()
        expect(missing.locator('tr', has_text='Tóth Csilla Anna')).not_to_contain_text('eddig:')
        shot(page, 'kitoltesek-hianyzok')
        expect(page.get_by_role('button', name='Kijelentkezés')).to_be_visible()
        page.get_by_role('link', name='← Vissza').click()
        page.wait_for_url('**/teacher.html')
        card = page.locator('#examsList .card', has_text='Történelem témazáró')
        card.get_by_role('button', name='Inaktiválás').click()
        expect(page.locator('#examsList .card', has_text='Történelem témazáró')).to_contain_text('inaktív')
        page.locator('#examsList .card', has_text='Történelem témazáró').get_by_role('button', name='Aktiválás').click()
        page.locator('#examsList .card', has_text='Történelem témazáró').get_by_role('button', name='Szerkesztés').click()
        assert page.is_disabled('#examOrganization')
        page.locator('#examModal').get_by_label('Vizsga neve').fill('Történelem témazáró (1. félév)')
        modal_submit(page, 'examModal', 'Mentés')
        expect(page.locator('#examsList')).to_contain_text('(1. félév)')
        shot(page, 'tanar-vege')
        logout(page)
    step('Tanár: javítás megjegyzéssel, export, hiányzók, pótlás, inaktiválás, szerkesztés', teacher_grades)
    page.context.close()

    # ============ 8b. Diák látja a javítást; a pótolt jelszóval belépő diák
    page = new_page(browser)

    def student_feedback():
        login(page, 'bence@iskola.hu', 'jelszo12345')
        expect(page.locator('#studentAttemptsList')).to_contain_text('9/9 pont')
        page.get_by_role('link', name='Javítás megtekintése').click()
        page.wait_for_url('**/student/exam.html*')
        content = page.locator('#examContent')
        expect(content).to_contain_text('Értékelve')
        expect(content).to_contain_text('a márciusi ifjak hiányoznak')
        expect(content).to_contain_text('5/5 pont')
        expect(content).to_contain_text('A helyes válaszok a vizsga lezárulta után jelennek meg.')
        expect(content).not_to_contain_text('Helyes válasz:')
        shot(page, 'diak-javitas')
        logout(page)
        login(page, 'csilla@iskola.hu', 'csilla-uj-2026')
        expect(page.locator('#studentExamsList')).to_contain_text('1 vizsga vár rád')
        logout(page)
    step('Diák: javítás megtekintése (pont, megjegyzés, helyes válasz rejtve); tanár által beállított jelszó működik', student_feedback)
    page.context.close()

    # ============ 8c. Tanár: újranyitás és pótidő
    page = new_page(browser)

    def teacher_reopen():
        login(page, 'anna@iskola.hu', 'jelszo12345')
        page.locator('#teacherExamsList').get_by_role('link', name='Kitöltések').click()
        page.wait_for_url('**/teacher/attempts.html*')
        card = page.locator('#attemptsList .card', has_text='Szabó Bence')
        card.get_by_role('button', name='Újranyitás').click()
        page.locator('#minutesModal').get_by_label('Percek').fill('20')
        modal_submit(page, 'minutesModal', 'Újranyitás')
        expect(page.locator('#alertContainer')).to_contain_text('újranyitva')
        card = page.locator('#attemptsList .card', has_text='Szabó Bence')
        expect(card).to_contain_text('Folyamatban')
        expect(card).to_contain_text('Egyéni határidő')
        card.get_by_role('button', name='Pótidő').click()
        page.locator('#minutesModal').get_by_label('Percek').fill('10')
        modal_submit(page, 'minutesModal', 'Pótidő megadása')
        expect(page.locator('#alertContainer')).to_contain_text('Pótidő megadva: 10 perc')
        shot(page, 'ujranyitas-potido')
        logout(page)
    step('Tanár: beadott kitöltés újranyitása, pótidő', teacher_reopen)

    def student_continues_reopened():
        login(page, 'bence@iskola.hu', 'jelszo12345')
        page.get_by_role('link', name='Folytatás').click()
        page.wait_for_url('**/student/exam.html*')
        # a korábbi válaszok megmaradtak
        expect(page.locator('.question-card').nth(1).locator('textarea')).to_have_value('hunyadi jános')
        expect(page.locator('#timer')).to_have_text(re.compile(r'^00:(2\d|30):\d\d$'))
        page.get_by_role('button', name='Vizsga beadása').click()
        expect(page.locator('#examContent')).to_contain_text('Beadva, javításra vár')
        logout(page)
    step('Diák: újranyitott kitöltés folytatása a megmaradt válaszokkal, újra beadás', student_continues_reopened)
    page.context.close()

    # ============ 9. Superadmin: megnevezések
    page = new_page(browser)

    def sa_terms():
        login(page, 'superadmin@system.local', 'SuperAdmin2026!')
        page.goto(f'{BASE}/admin.html')
        page.locator('nav').get_by_role('link', name='Beállítások').click()
        page.get_by_label('Vállalati').check()
        page.locator('#environmentChoice').get_by_role('button', name='Mentés').click()
        page.wait_for_load_state('load')
        expect(page.locator('nav')).to_contain_text('Részlegek')
        page.locator('nav').get_by_role('link', name='Részlegek').click()
        expect(page.locator('#organizationsSection')).to_be_visible()
        expect(page.get_by_role('button', name='+ Új részleg')).to_be_visible()
        page.get_by_role('button', name='+ Új részleg').click()
        page.locator('#orgModal').get_by_label('Név').fill('9.A')
        modal_submit(page, 'orgModal', 'Hozzáadás')
        expect(page.locator('#alertContainer')).to_contain_text('Már létezik ilyen nevű részleg.')
        page.locator('#orgModal .btn-close').click()
        assert page.locator('#alertContainer .alert').count() <= 3
        page.locator('nav').get_by_role('link', name='Témakörök').click()
        expect(page.locator('#subjectsSection')).to_be_visible()
        page.goto(f'{BASE}/dashboard.html')
        page.locator('#adminDashboard').get_by_role('button', name='Részlegek').click()
        expect(page.locator('#organizationsSection')).to_be_visible()
        shot(page, 'vallalati')
        # vissza iskolaira
        page.locator('nav').get_by_role('link', name='Beállítások').click()
        page.get_by_label('Iskolai').check()
        page.locator('#environmentChoice').get_by_role('button', name='Mentés').click()
        page.wait_for_load_state('load')
        expect(page.locator('nav')).to_contain_text('Osztályok')
        # önregisztráció kikapcsolása
        page.locator('nav').get_by_role('link', name='Beállítások').click()
        page.get_by_label(re.compile('regisztrálhatnak')).uncheck()
        page.locator('#saveSelfRegistrationBtn').click()
        expect(page.locator('#alertContainer')).to_contain_text('Önregisztráció kikapcsolva')
        anon = new_page(browser)
        anon.goto(f'{BASE}/')
        expect(anon.locator('#loginForm')).to_be_visible()
        anon.wait_for_timeout(500)
        expect(anon.get_by_role('link', name='Regisztrálj itt')).to_be_hidden()
        anon.context.close()
    step('Superadmin: megnevezés-váltás, a menük és gyorsgombok vállalati módban is működnek; önregisztráció kikapcsolása', sa_terms)

    def delete_user():
        page.locator('nav').get_by_role('link', name='Felhasználók').click()
        page.locator('#usersList tr', has_text='Irodai Admin').get_by_role('button', name='Törlés').click()
        expect(page.locator('#usersList')).not_to_contain_text('Irodai Admin')
        page.locator('#usersList tr', has_text='Szabó Bence').get_by_role('button', name='Törlés').click()
        expect(page.locator('#alertContainer')).to_contain_text('nem törölhető')
        logout(page)
    step('Felhasználó törlése és védelem', delete_user)
    page.context.close()

    browser.close()

print('\n===== EREDMÉNY =====')
for status, name in results:
    print(f'{status:5} {name}')
print(f'\nEl nem kapott JS-hibák: {len(page_errors)}')
for e in page_errors:
    print('  ', e)
print(f'Konzol hibaüzenetek (szándékos negatív próbák is): {len(console_errors)}')
for e in console_errors:
    print('  ', e)

failed = [r for r in results if r[0] == 'HIBA']
sys.exit(1 if failed or page_errors else 0)
