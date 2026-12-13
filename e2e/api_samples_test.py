"""API-minták és hibás-adat tesztek a futó programon (csak a Python standard könyvtárát használja).

1. Valódi kérés/válasz mintákat rögzít a fő végpontokhoz (a dokumentáció JSON-példái ebből készülnek).
2. Hibás adatokkal hívja az API-t (üres mezők, rossz e-mail, túl rövid jelszó, negatív pont, lejárt állapot,
   token nélküli és hamisított tokenes kérés, SQL-injekció és XSS kísérlet), és ellenőrzi a várt HTTP-kódot.

A szerver friss, demo adatos példány legyen (a szkript adatokat hoz létre):
    ExamSystem.exe --urls=http://localhost:5601 --OpenBrowser=false --Seed:DemoData=true --Seed:SuperAdminPassword=passw0rd
    python e2e/api_samples_test.py http://localhost:5601 [eredmeny.json]
"""
import json
import sys
import urllib.error
import urllib.request
from datetime import datetime, timedelta, timezone

BASE = sys.argv[1].rstrip('/') + '/api'
OUT = sys.argv[2] if len(sys.argv) > 2 else None
samples, negatives = [], []


def call(method, path, body=None, token=None):
    data = json.dumps(body).encode() if body is not None else None
    req = urllib.request.Request(BASE + path, data=data, method=method)
    if body is not None:
        req.add_header('Content-Type', 'application/json')
    if token:
        req.add_header('Authorization', 'Bearer ' + token)
    try:
        with urllib.request.urlopen(req) as r:
            status, raw, ct = r.status, r.read().decode('utf-8-sig'), r.headers.get('content-type', '')
    except urllib.error.HTTPError as e:
        status, raw, ct = e.code, e.read().decode('utf-8-sig'), e.headers.get('content-type', '')
    try:
        parsed = json.loads(raw) if 'json' in ct else raw
    except json.JSONDecodeError:
        parsed = raw
    return status, parsed


def sample(title, method, path, body=None, token=None, who=None):
    status, resp = call(method, path, body, token)
    samples.append({'title': title, 'method': method, 'path': '/api' + path, 'who': who,
                    'request': body, 'status': status, 'response': resp})
    return resp


def negative(title, method, path, body=None, token=None, expect=None):
    status, resp = call(method, path, body, token)
    if isinstance(resp, dict) and 'errors' in resp:
        msg = ' '.join(m for v in resp['errors'].values() for m in v)
    else:
        msg = resp if isinstance(resp, str) else json.dumps(resp, ensure_ascii=False)
    negatives.append({'title': title, 'method': method, 'path': '/api' + path, 'request': body,
                      'status': status, 'message': msg, 'expected': expect, 'ok': status == expect})


def login(email, pw='passw0rd'):
    return call('POST', '/auth/login', {'email': email, 'password': pw})[1]['token']


# ---------------------------------------------------------------- minták
admin_login = sample('Belépés', 'POST', '/auth/login',
                     {'email': 'superadmin@system.local', 'password': 'passw0rd'}, who='névtelen')
ADM = admin_login['token']
admin_login['token'] = admin_login['token'][:24] + '…'   # a dokumentációba rövidítve
TEA, STU = login('teacher@system.local'), login('student@system.local')

sample('Saját adatok', 'GET', '/user/me', token=TEA, who='tanár')
sample('Szervezeti egységek listája', 'GET', '/organizationunit/list', token=ADM, who='bárki')
sample('Tantárgy létrehozása', 'POST', '/subject/create', {'name': 'Történelem'}, token=ADM, who='admin')
sample('Diák regisztráció', 'POST', '/auth/register-student',
       {'name': 'Minta Márta', 'email': 'minta.marta@example.com', 'password': 'jelszo123'}, who='névtelen')
sample('Felhasználók listája (szűrve, lapozva)', 'GET', '/user/list?role=student&page=1&pageSize=2', token=ADM, who='admin')
sample('Diák létrehozása', 'POST', '/user/create-student',
       {'name': 'Kovács Anna', 'email': 'kovacs.anna@example.com', 'password': 'jelszo123',
        'organizationUnitId': 1, 'subjectIds': [1]}, token=TEA, who='tanár')
now = datetime.now(timezone.utc).replace(microsecond=0)
exam = sample('Vizsga létrehozása', 'POST', '/exam/create',
              {'name': 'Matematika témazáró', 'subjectId': 1, 'organizationUnitId': 1,
               'startTime': (now - timedelta(minutes=5)).isoformat().replace('+00:00', 'Z'),
               'endTime': (now + timedelta(days=1)).isoformat().replace('+00:00', 'Z'),
               'isActive': True, 'durationMinutes': 45}, token=TEA, who='tanár')
exam_id = exam['id'] if isinstance(exam, dict) and 'id' in exam else exam.get('examId')
q1 = sample('Kérdés létrehozása (feleletválasztós)', 'POST', '/question/create',
            {'examId': exam_id, 'text': 'Mennyi 3·4?', 'questionType': 'multiple_choice',
             'options': '7, 12, 34', 'correctAnswer': '12', 'maxPoints': 2, 'order': 1}, token=TEA, who='tanár')
call('POST', '/question/create', {'examId': exam_id, 'text': 'Mit jelent a derivált?', 'questionType': 'essay',
                                  'maxPoints': 5, 'order': 2}, token=TEA)
sample('Diák számára elérhető vizsgák', 'GET', '/exam/available', token=STU, who='diák')
att = sample('Vizsga megkezdése', 'POST', '/examattempt/start', {'examId': exam_id}, token=STU, who='diák')
attempt_id = att['id'] if 'id' in att else att.get('attemptId')
qs = call('GET', f'/question/exam/{exam_id}', token=STU)[1]
sample('Kérdések (diák nézet, helyes válasz nélkül)', 'GET', f'/question/exam/{exam_id}', token=STU, who='diák')
qlist = qs['items'] if isinstance(qs, dict) and 'items' in qs else qs
mc = next(q for q in qlist if q['questionType'] == 'multiple_choice')
es = next(q for q in qlist if q['questionType'] == 'essay')
sample('Válasz mentése', 'POST', '/examattempt/submit-answer',
       {'examAttemptId': attempt_id, 'questionId': mc['id'], 'responseText': '12'}, token=STU, who='diák')
call('POST', '/examattempt/submit-answer',
     {'examAttemptId': attempt_id, 'questionId': es['id'], 'responseText': 'A függvény pillanatnyi változási sebessége.'},
     token=STU)
sample('Beadás', 'POST', '/examattempt/submit', {'examAttemptId': attempt_id}, token=STU, who='diák')
detail = sample('Kitöltés részletei', 'GET', f'/examattempt/{attempt_id}', token=TEA, who='tanár')
essay_answer = next(a for a in detail['answers'] if a['questionType'] == 'essay')
sample('Esszé pontozása', 'POST', '/examattempt/grade-answer',
       {'answerId': essay_answer['id'], 'points': 4, 'notes': 'Jó, de hiányzik a határérték.'}, token=TEA, who='tanár')
sample('Egy vizsga kitöltései', 'GET', f'/examattempt/exam/{exam_id}/attempts', token=TEA, who='tanár')
sample('Pótidő', 'POST', '/examattempt/999999/extend', {'minutes': 10}, token=TEA, who='tanár')
sample('Megnevezések', 'GET', '/settings/terminology', who='névtelen')

# ---------------------------------------------------------------- hibás adatok
future = call('POST', '/exam/create', {'name': 'Jövőbeli vizsga', 'subjectId': 1, 'organizationUnitId': 1,
              'startTime': (now + timedelta(days=3)).isoformat().replace('+00:00', 'Z'),
              'endTime': (now + timedelta(days=4)).isoformat().replace('+00:00', 'Z')}, token=TEA)[1]
future_id = future['id']
negative('Üres e-mail és jelszó belépéskor', 'POST', '/auth/login', {'email': '', 'password': ''}, expect=400)
negative('Rossz jelszó', 'POST', '/auth/login', {'email': 'student@system.local', 'password': 'rossz'}, expect=401)
negative('Nem létező felhasználó', 'POST', '/auth/login', {'email': 'nincs@ilyen.hu', 'password': 'akarmi123'}, expect=401)
negative('Regisztráció érvénytelen e-maillel', 'POST', '/auth/register-student',
         {'name': 'Teszt', 'email': 'nem-email', 'password': 'jelszo123'}, expect=400)
negative('Regisztráció túl rövid jelszóval', 'POST', '/auth/register-student',
         {'name': 'Teszt', 'email': 'rovid@example.com', 'password': '123'}, expect=400)
negative('Regisztráció 1 karakteres névvel', 'POST', '/auth/register-student',
         {'name': 'X', 'email': 'x@example.com', 'password': 'jelszo123'}, expect=400)
negative('Már létező e-mail cím', 'POST', '/auth/register-student',
         {'name': 'Kis Pista', 'email': 'STUDENT@system.local', 'password': 'jelszo123'}, expect=409)
negative('Hiányzó kéréstörzs (Content-Type nélkül)', 'POST', '/subject/create', None, token=ADM, expect=415)
negative('Üres tantárgynév', 'POST', '/subject/create', {'name': ''}, token=ADM, expect=400)
negative('Már létező tantárgy', 'POST', '/subject/create', {'name': 'Matematika'}, token=ADM, expect=409)
negative('Vizsga: vége a kezdés előtt', 'POST', '/exam/create',
         {'name': 'Hibás', 'subjectId': 1, 'organizationUnitId': 1,
          'startTime': (now + timedelta(days=2)).isoformat().replace('+00:00', 'Z'),
          'endTime': (now + timedelta(days=1)).isoformat().replace('+00:00', 'Z')}, token=TEA, expect=400)
negative('Vizsga: 0 perces időkorlát', 'POST', '/exam/create',
         {'name': 'Hibás', 'subjectId': 1, 'organizationUnitId': 1,
          'startTime': now.isoformat().replace('+00:00', 'Z'),
          'endTime': (now + timedelta(days=1)).isoformat().replace('+00:00', 'Z'), 'durationMinutes': 0},
         token=TEA, expect=400)
negative('Kérdés: negatív pontszám', 'POST', '/question/create',
         {'examId': future_id, 'text': 'x', 'questionType': 'essay', 'maxPoints': -5}, token=TEA, expect=400)
negative('Kérdés: ismeretlen típus', 'POST', '/question/create',
         {'examId': future_id, 'text': 'x', 'questionType': 'rajz', 'maxPoints': 1}, token=TEA, expect=400)
negative('Kérdés: helyes válasz nincs a lehetőségek között', 'POST', '/question/create',
         {'examId': future_id, 'text': 'x', 'questionType': 'multiple_choice', 'options': 'a, b', 'correctAnswer': 'c',
          'maxPoints': 1}, token=TEA, expect=400)
negative('Elkezdett vizsga kérdésének módosítása', 'PUT', '/question/update',
         {'id': mc['id'], 'text': 'Módosított', 'questionType': 'multiple_choice', 'options': '7, 12, 34',
          'correctAnswer': '12', 'maxPoints': 2, 'order': 1}, token=TEA, expect=409)
negative('Pontozás: több pont, mint a maximum', 'POST', '/examattempt/grade-answer',
         {'answerId': essay_answer['id'], 'points': 99}, token=TEA, expect=400)
negative('Ugyanaz a vizsga másodszor', 'POST', '/examattempt/start', {'examId': exam_id}, token=STU, expect=409)
negative('Válasz beadott vizsgára', 'POST', '/examattempt/submit-answer',
         {'examAttemptId': attempt_id, 'questionId': mc['id'], 'responseText': '7'}, token=STU, expect=409)
negative('10 001 karakteres válasz', 'POST', '/examattempt/submit-answer',
         {'examAttemptId': attempt_id, 'questionId': es['id'], 'responseText': 'a' * 10001}, token=STU, expect=400)
negative('Nem létező vizsga', 'GET', '/exam/999999', token=ADM, expect=404)
negative('Token nélküli kérés', 'GET', '/user/me', expect=401)
negative('Hamisított token', 'GET', '/user/me', token='eyJhbGciOiJIUzI1NiJ9.eyJVc2VySWQiOiIxIn0.hamis', expect=401)
negative('Diák admin végpontot hív', 'POST', '/subject/create', {'name': 'Hack'}, token=STU, expect=403)
negative('SQL-injekció kísérlet a keresőben', 'GET', "/user/list?q=%27%20OR%201%3D1%20--", token=ADM, expect=200)
negative('HTML/script a névben (XSS kísérlet)', 'POST', '/user/change-name',
         {'userId': 2, 'newName': '<script>alert(1)</script>'}, token=ADM, expect=200)
call('POST', '/user/change-name', {'userId': 2, 'newName': 'Nagy Tímea'}, token=ADM)

if OUT:
    with open(OUT, 'w', encoding='utf-8') as f:
        json.dump({'samples': samples, 'negatives': negatives}, f, ensure_ascii=False, indent=2)
for n in negatives:
    print(f"{'OK  ' if n['ok'] else 'HIBA'} {n['status']} (várt: {n['expected']})  {n['title']}")
bad = [n for n in negatives if not n['ok']]
print(f'\n{len(samples)} minta rögzítve; {len(negatives)} hibás-adat teszt, ebből {len(bad)} nem a várt kódot adta.')
sys.exit(1 if bad else 0)
