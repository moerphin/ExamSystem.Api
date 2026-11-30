"""Végigkattintós teszt az ExamSystem felületén (Edge, Playwright). Használat: e2e.py <base_url> <shots_dir>"""
import os
import re
import sys
import traceback

from playwright.sync_api import expect, sync_playwright

BASE, SHOTS = sys.argv[1], sys.argv[2]
PW = 'passw0rd'
errors, results = [], []
step_no = [0]


def shot(page, name):
    step_no[0] += 1
    page.screenshot(path=os.path.join(SHOTS, f'{step_no[0]:02d}-{name}.png'), full_page=True)


def check(name, fn):
    try:
        fn()
        results.append(('OK', name))
    except Exception as e:  # noqa
        results.append(('HIBA', f'{name}: {e.__class__.__name__}: {str(e).splitlines()[0][:200]}'))
        traceback.print_exc()


def new_page(browser, prompt_answer=None):
    ctx = browser.new_context(viewport={'width': 1280, 'height': 900}, accept_downloads=True, locale='hu-HU')
    page = ctx.new_page()
    page.on('console', lambda m: m.type == 'error' and errors.append(f'[console] {page.url}: {m.text}'))
    page.on('pageerror', lambda e: errors.append(f'[pageerror] {page.url}: {e}'))

    def on_dialog(d):
        if d.type == 'prompt':
            d.accept(prompt_answer[0] if prompt_answer else '')
        else:
            d.accept()
    page.on('dialog', on_dialog)
    return page


def login(page, email, password=PW):
    page.goto(f'{BASE}/index.html')
    page.fill('#loginEmail', email)
    page.fill('#loginPassword', password)
    page.click('#loginForm button[type=submit]')


def alert_text(page):
    page.wait_for_selector('#alertContainer .alert', timeout=5000)
    return page.locator('#alertContainer .alert').last.inner_text()


with sync_playwright() as p:
    browser = p.chromium.launch(channel='msedge', headless=True)

    # ---------------- 1. Regisztráció, inaktív belépés
    page = new_page(browser)
    def register():
        page.goto(f'{BASE}/')
        shot(page, 'login')
        page.click('#toggleFormBtn')
        page.fill('#registerName', 'Teszt Elek')
        page.fill('#registerEmail', 'teszt.elek@example.com')
        page.fill('#registerPassword', 'tesztjelszo1')
        page.click('#registerForm button[type=submit]')
        assert 'Regisztráció sikeres' in alert_text(page)
        shot(page, 'regisztracio')
    check('Diák regisztráció', register)

    def inactive_login():
        login(page, 'teszt.elek@example.com', 'tesztjelszo1')
        txt = alert_text(page)
        assert 'nincs aktiválva' in txt, txt
        assert page.url.endswith('index.html')
    check('Inaktív fiók nem léphet be (érthető üzenettel)', inactive_login)

    def wrong_password():
        login(page, 'teacher@system.local', 'rossz-jelszo')
        txt = alert_text(page)
        assert 'Hibás email vagy jelszó' in txt, txt
    check('Rossz jelszó üzenet', wrong_password)
    page.context.close()

    # ---------------- 2. Tanár: diák jóváhagyása, névjavítás, kérdés hozzáadása
    rename = ['Teszt Elek Ödön']
    page = new_page(browser, prompt_answer=rename)
    def teacher_dashboard():
        login(page, 'teacher@system.local')
        page.wait_for_url('**/dashboard.html')
        expect(page.locator('#pageTitle')).to_have_text('Tanár vezérlőpult')
        expect(page.locator('#teacherExamsList')).to_contain_text('Matematika 1. dolgozat')
        expect(page.locator('#navbarUser')).to_have_text('Nagy Tímea')
        shot(page, 'tanar-vezerlopult')
    check('Tanár vezérlőpult', teacher_dashboard)

    def approve_student():
        page.goto(f'{BASE}/teacher.html')
        row = page.locator('#studentsList tr', has_text='Teszt Elek')
        expect(row).to_contain_text('nincs besorolva')
        shot(page, 'tanar-panel')
        row.get_by_role('button', name='Besorolás').click()
        page.wait_for_selector('#assignModal.show')
        page.click('#assignOuBtn')
        expect(page.locator('#alertContainer')).to_contain_text('besorolva')
        page.click('#assignSubjectBtn')
        expect(page.locator('#alertContainer')).to_contain_text('hozzárendelve')
        page.locator('#assignModal .modal-header .btn-close').click()
        row = page.locator('#studentsList tr', has_text='Teszt Elek')
        expect(row).to_contain_text('10.A')
        expect(row).to_contain_text('Matematika')
        row.get_by_role('button', name='Aktiválás').click()
        expect(page.locator('#studentsList tr', has_text='Teszt Elek')).to_contain_text('aktív')
        page.locator('#studentsList tr', has_text='Teszt Elek').get_by_role('button', name='Név').click()
        expect(page.locator('#studentsList')).to_contain_text('Teszt Elek Ödön')
        shot(page, 'tanar-diak-aktivalva')
    check('Tanár: diák besorolása, tantárgy, aktiválás, névjavítás', approve_student)

    def student_search():
        page.fill('#studentSearch', 'Ödön')
        expect(page.locator('#studentsList tbody tr')).to_have_count(1)
        page.fill('#studentSearch', '')
        expect(page.locator('#studentsList tbody tr')).to_have_count(2)
    check('Tanár: diákkeresés', student_search)

    def add_question():
        page.goto(f'{BASE}/teacher/questions.html?exam=1')
        expect(page.locator('#examTitle')).to_have_text('Matematika 1. dolgozat')
        page.click('#addQuestionBtn')
        page.wait_for_selector('#questionModal.show')
        page.fill('#questionText', 'Mennyi 3*3?')
        page.select_option('#questionType', 'short_answer')
        expect(page.locator('#optionsGroup')).to_be_hidden()
        page.fill('#questionCorrectAnswer', '9')
        page.fill('#questionPoints', '1')
        page.click('#questionForm button[type=submit]')
        expect(page.locator('#questionsList')).to_contain_text('Mennyi 3*3?')
        expect(page.locator('#questionsList')).to_contain_text('5 kérdés, 10 pont')
        shot(page, 'kerdesek')
    check('Tanár: kérdés hozzáadása', add_question)

    def edit_exam_modal():
        page.goto(f'{BASE}/teacher.html')
        page.locator('#examsList').get_by_role('button', name='Szerkesztés').first.click()
        page.wait_for_selector('#examModal.show')
        assert page.input_value('#examName') == 'Matematika 1. dolgozat'
        assert not page.is_disabled('#examOrganization')  # még senki nem kezdte el
        shot(page, 'vizsga-szerkesztes')
        page.locator('#examModal .btn-close').click()
    check('Tanár: vizsga szerkesztő ablak', edit_exam_modal)
    page.context.close()

    # ---------------- 3. Diák: vizsga kitöltése
    page = new_page(browser)
    def student_take_exam():
        login(page, 'teszt.elek@example.com', 'tesztjelszo1')
        page.wait_for_url('**/dashboard.html')
        expect(page.locator('#studentExamsList')).to_contain_text('1 vizsga vár rád')
        shot(page, 'diak-vezerlopult')
        page.click('text=Vizsgák megnyitása')
        page.wait_for_url('**/student/exams.html')
        shot(page, 'diak-vizsgak')
        page.click('text=Vizsga megkezdése')
        page.wait_for_url('**/student/exam.html?attempt=*')
        expect(page.locator('#examTitle')).to_have_text('Matematika 1. dolgozat')
        expect(page.locator('#timer')).to_have_text(re.compile(r'\d+:\d\d:\d\d'))

        page.locator('label', has_text=re.compile(r'^\s*4\s*$')).first.click()        # 2+2
        page.locator('label', has_text=re.compile(r'^\s*7\s*$')).first.click()        # 10/2 → rossz válasz
        cards = page.locator('.question-card')
        cards.nth(2).locator('textarea').fill('5')
        cards.nth(3).locator('textarea').fill('a² + b² = c², ahol c az átfogó.')
        cards.nth(4).locator('textarea').fill('9')
        page.locator('#examTitle').click()  # blur → mentés
        expect(page.locator('.save-status.text-success')).to_have_count(5, timeout=8000)
        shot(page, 'diak-kitoltes')

        page.click('#submitBtn')
        expect(page.locator('#examContent')).to_contain_text('Beadva, javításra vár')
        shot(page, 'diak-beadva')
    check('Diák: vizsga kitöltése, automatikus mentés, beadás', student_take_exam)

    def student_resume_blocked():
        page.goto(f'{BASE}/dashboard.html')
        expect(page.locator('#studentAttemptsList')).to_contain_text('Beadva, javításra vár')
        page.goto(f'{BASE}/student/exams.html')
        expect(page.locator('#examsList')).not_to_contain_text('Vizsga megkezdése')
    check('Diák: beadott vizsga nem kezdhető újra', student_resume_blocked)

    def own_password_change():
        page.goto(f'{BASE}/dashboard.html')
        page.click('#changePasswordBtn')
        page.wait_for_selector('#passwordModal.show')
        page.fill('#currentPassword', 'tesztjelszo1')
        page.fill('#newPassword', 'ujjelszo123')
        page.fill('#newPassword2', 'ujjelszo123')
        page.click('#passwordForm button[type=submit]')
        expect(page.locator('#alertContainer')).to_contain_text('Jelszó módosítva')
    check('Jelszócsere', own_password_change)
    page.context.close()

    # ---------------- 4. Tanár: javítás, export
    page = new_page(browser)
    def grade_and_export():
        login(page, 'teacher@system.local')
        page.wait_for_url('**/dashboard.html')
        page.goto(f'{BASE}/teacher/attempts.html?exam=1')
        expect(page.locator('#attemptsList')).to_contain_text('Teszt Elek Ödön')
        expect(page.locator('#attemptsList')).to_contain_text('1 válasz vár értékelésre')
        shot(page, 'kitoltesek')
        page.get_by_role('button', name='Megtekintés').click()
        page.get_by_role('button', name='Értékelés').click()
        page.wait_for_selector('#gradeModal.show')
        page.fill('#points', '4')
        page.fill('#notes', 'Jó, de hiányos.')
        page.click('#gradeForm button[type=submit]')
        expect(page.locator('#attemptsList')).to_contain_text('8/10 pont')
        shot(page, 'javitas-kesz')

        with page.expect_download() as dl:
            page.click('#exportBtn')
        download = dl.value
        path = os.path.join(SHOTS, download.suggested_filename)
        download.save_as(path)
        content = open(path, encoding='utf-8-sig').read()
        assert content.startswith('Diák;Email;Állapot'), content[:80]
        assert 'Teszt Elek Ödön;teszt.elek@example.com;Értékelve' in content, content
        results.append(('OK', f'  letöltött fájl: {download.suggested_filename}'))
    check('Tanár: javítás és CSV export', grade_and_export)
    page.context.close()

    # ---------------- 5. Superadmin: felhasználók, szerkesztés, törlés, beállítások
    page = new_page(browser)
    def admin_users():
        login(page, 'superadmin@system.local')
        page.wait_for_url('**/dashboard.html')
        expect(page.locator('#statUsers')).to_have_text('4')
        page.goto(f'{BASE}/admin.html')
        expect(page.locator('#usersList tbody tr')).to_have_count(4)
        shot(page, 'admin-felhasznalok')
        page.fill('#userSearch', 'pista')
        expect(page.locator('#usersList tbody tr')).to_have_count(1)
        page.fill('#userSearch', '')
        page.select_option('#userRoleFilter', 'teacher')
        expect(page.locator('#usersList tbody tr')).to_have_count(1)
        page.select_option('#userRoleFilter', '')
        expect(page.locator('#usersList tbody tr')).to_have_count(4)
    check('Admin: lista, keresés, szűrés', admin_users)

    def admin_create_edit_delete():
        page.click('#addUserBtn')
        page.wait_for_selector('#userModal.show')
        page.fill('#userName', 'Törlendő Tamás')
        page.fill('#userEmail', 'torlendo@example.com')
        page.fill('#userPassword', 'jelszo12345')
        page.select_option('#userRole', 'student')
        page.click('#userForm button[type=submit]')
        expect(page.locator('#usersList')).to_contain_text('Törlendő Tamás')

        row = page.locator('#usersList tr', has_text='Törlendő Tamás')
        row.get_by_role('button', name='Szerkesztés').click()
        page.wait_for_selector('#editModal.show')
        page.fill('#editName', 'Törlendő Tamás Ifj.')
        page.select_option('#editRole', 'teacher')
        shot(page, 'admin-szerkesztes')
        page.click('#editForm button[type=submit]')
        expect(page.locator('#alertContainer')).to_contain_text('név, szerepkör')
        row = page.locator('#usersList tr', has_text='Törlendő Tamás Ifj.')
        expect(row).to_contain_text('Tanár')

        row.get_by_role('button', name='Törlés').click()
        expect(page.locator('#usersList')).not_to_contain_text('Törlendő Tamás')

        # vizsgát létrehozó tanár nem törölhető
        page.locator('#usersList tr', has_text='Nagy Tímea').get_by_role('button', name='Törlés').click()
        expect(page.locator('#alertContainer')).to_contain_text('nem törölhető')
    check('Admin: létrehozás, szerkesztés, törlés (és védelem)', admin_create_edit_delete)

    def settings_switch():
        page.click('a[data-section=settings]')
        page.wait_for_selector('#saveEnvironmentBtn')
        shot(page, 'beallitasok-iskolai')
        page.check('#env-2')
        page.click('#saveEnvironmentBtn')
        page.wait_for_load_state('load')
        expect(page.locator('#alertContainer')).to_contain_text('Környezet mentve')
        expect(page.locator('a[data-section=organizations]')).to_have_text('Részlegek')
        expect(page.locator('a[data-section=subjects]')).to_have_text('Témakörök')
        shot(page, 'beallitasok-vallalati')
        page.click('a[data-section=users]')
        expect(page.locator('#usersList thead')).to_contain_text('Részleg')
        expect(page.locator('#usersList')).to_contain_text('Oktató')
    check('Superadmin: vállalati megnevezésekre váltás', settings_switch)

    def custom_term():
        page.click('a[data-section=settings]')
        page.wait_for_selector('#saveTermsBtn')
        page.fill('input[data-env="2"][data-key="Student"]', 'Résztvevő')
        page.click('#saveTermsBtn')
        page.wait_for_load_state('load')
        expect(page.locator('#alertContainer')).to_contain_text('Megnevezések mentve')
    check('Superadmin: egyedi megnevezés', custom_term)
    page.context.close()

    # ---------------- 6. A megnevezések minden felületre hatnak
    page = new_page(browser)
    def terms_everywhere():
        page.goto(f'{BASE}/index.html')
        expect(page.locator('#loginInfo')).to_contain_text('Résztvevő:')
        expect(page.locator('#loginInfo')).to_contain_text('Oktató:')
        login(page, 'teacher@system.local')
        page.wait_for_url('**/dashboard.html')
        expect(page.locator('#pageTitle')).to_have_text('Oktató vezérlőpult')
        expect(page.locator('#navbarRole')).to_have_text('Oktató')
        page.goto(f'{BASE}/teacher.html')
        expect(page.locator('label[for=examOrganization]')).to_have_text('Részleg')
        expect(page.locator('#studentsList thead')).to_contain_text('Részleg')
        shot(page, 'vallalati-tanar-panel')
        page.goto(f'{BASE}/teacher/attempts.html?exam=1')
        expect(page.locator('.dashboard-header p')).to_contain_text('Tanulók kitöltései')
    check('Vállalati megnevezések a tanári és belépő felületen', terms_everywhere)

    def exam_locked_after_start():
        page.goto(f'{BASE}/teacher.html')
        page.locator('#examsList').get_by_role('button', name='Szerkesztés').first.click()
        page.wait_for_selector('#examModal.show')
        assert page.is_disabled('#examOrganization') and page.is_disabled('#examSubject')
        page.locator('#examModal .btn-close').click()
    check('Elkezdett vizsga: egység és tantárgy zárolva', exam_locked_after_start)
    page.context.close()

    # ---------------- 7. Diák eredménye
    page = new_page(browser)
    def student_result():
        login(page, 'teszt.elek@example.com', 'ujjelszo123')
        page.wait_for_url('**/dashboard.html')
        expect(page.locator('#pageTitle')).to_have_text('Résztvevő vezérlőpult')
        expect(page.locator('#studentAttemptsList')).to_contain_text('8/10 pont')
        shot(page, 'diak-eredmeny')
    check('Diák látja az eredményét (új jelszóval)', student_result)
    page.context.close()

    browser.close()

print('\n===== EREDMÉNY =====')
for status, name in results:
    print(f'{status:5} {name}')
print(f'\nBöngésző-konzol hibák: {len(errors)}')
for e in errors:
    print('  ', e)

failed = [r for r in results if r[0] == 'HIBA']
sys.exit(1 if failed else 0)
