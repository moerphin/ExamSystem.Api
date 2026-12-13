"""Terheléses (stressz) teszt az ExamSystem API-hoz – csak a Python standard könyvtárát használja.

Forgatókönyv: N diák EGYSZERRE ír meg egy vizsgát, ahogy egy osztályteremben:
belépés → elérhető vizsgák → vizsga megkezdése → kérdések lekérése → minden kérdésre válasz mentése
(esszénél többszöri automatikus mentés, mint gépelés közben) → beadás.

Előkészítés (adminként, a mérés előtt): N diák, egy vizsga Q kérdéssel.
Az adatbázist teleírja tesztadatokkal, ezért KÜLÖN, eldobható példányon futtasd:

    ExamSystem.exe --urls=http://localhost:5700 --OpenBrowser=false --DataDirectory=C:\\temp\\loadtest ^
                   --Seed:DemoData=true --Seed:SuperAdminPassword=passw0rd
    python loadtest/load_test.py --base http://localhost:5700 --students 100 --concurrency 100

Kimenet: végpontonkénti válaszidők (átlag, medián, p95, max), hibák, áteresztőképesség; --json fájlba is.
"""
import argparse
import json
import statistics
import threading
import time
import urllib.error
import urllib.request
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone

PASSWORD = 'passw0rd'


class Client:
    def __init__(self, base, stats):
        self.base, self.stats, self.token = base.rstrip('/') + '/api', stats, None

    def call(self, label, method, path, body=None):
        data = json.dumps(body).encode() if body is not None else None
        req = urllib.request.Request(self.base + path, data=data, method=method)
        if body is not None:
            req.add_header('Content-Type', 'application/json')
        if self.token:
            req.add_header('Authorization', 'Bearer ' + self.token)
        t0 = time.perf_counter()
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                status, raw = r.status, r.read()
        except urllib.error.HTTPError as e:
            status, raw = e.code, e.read()
        except Exception as e:  # kapcsolat-, időtúllépési hiba
            status, raw = 0, str(e).encode()
        self.stats.record(label, time.perf_counter() - t0, status)
        if status != 200:
            raise RuntimeError(f'{label}: HTTP {status} {raw[:200]!r}')
        return json.loads(raw) if raw[:1] in (b'{', b'[') else raw.decode()

    def login(self, email, password=PASSWORD):
        self.token = self.call('login', 'POST', '/auth/login', {'email': email, 'password': password})['token']


class Stats:
    def __init__(self):
        self.lock = threading.Lock()
        self.times = defaultdict(list)
        self.errors = defaultdict(int)
        self.status = defaultdict(int)

    def record(self, label, seconds, status):
        with self.lock:
            self.times[label].append(seconds * 1000)
            self.status[status] += 1
            if status != 200:
                self.errors[label] += 1


def iso(dt):
    return dt.replace(microsecond=0).isoformat().replace('+00:00', 'Z')


def prepare(base, students, questions, prefix):
    """Adminként: diákok és egy vizsga létrehozása. Visszaadja a vizsga azonosítóját."""
    admin = Client(base, Stats())
    admin.login('superadmin@system.local')
    ou = admin.call('ou', 'GET', '/organizationunit/list')[0]['id']
    subject = admin.call('subject', 'GET', '/subject/list')[0]['id']
    now = datetime.now(timezone.utc)
    exam = admin.call('exam', 'POST', '/exam/create', {
        'name': f'Terheléses teszt {prefix}', 'subjectId': subject, 'organizationUnitId': ou,
        'startTime': iso(now - timedelta(minutes=1)), 'endTime': iso(now + timedelta(hours=2)),
        'isActive': True, 'durationMinutes': 60})
    for i in range(questions):
        kind = ['multiple_choice', 'short_answer', 'essay'][i % 3]
        admin.call('question', 'POST', '/question/create', {
            'examId': exam['id'], 'text': f'{i + 1}. kérdés', 'questionType': kind,
            'options': 'a, b, c, d' if kind == 'multiple_choice' else None,
            'correctAnswer': {'multiple_choice': 'b', 'short_answer': '42'}.get(kind),
            'maxPoints': 2, 'order': i + 1})

    def create(i):
        admin.call('create', 'POST', '/user/create-student', {
            'name': f'Terhelés Diák {i:04d}', 'email': f'{prefix}.{i:04d}@load.test', 'password': PASSWORD,
            'organizationUnitId': ou, 'subjectIds': [subject]})
    with ThreadPoolExecutor(8) as pool:
        list(pool.map(create, range(students)))
    return exam['id']


def student_session(base, stats, email, exam_id, essay_saves):
    c = Client(base, stats)
    c.login(email)
    c.call('exam/available', 'GET', '/exam/available')
    attempt = c.call('examattempt/start', 'POST', '/examattempt/start', {'examId': exam_id})
    questions = c.call('question/exam', 'GET', f'/question/exam/{exam_id}')['items']
    for q in questions:
        if q['questionType'] == 'essay':
            for k in range(essay_saves):  # gépelés közbeni automatikus mentések
                c.call('examattempt/submit-answer', 'POST', '/examattempt/submit-answer', {
                    'examAttemptId': attempt['id'], 'questionId': q['id'],
                    'responseText': 'Hosszabb kifejtős válasz. ' * (5 * (k + 1))})
        else:
            answer = 'b' if q['questionType'] == 'multiple_choice' else '42'
            c.call('examattempt/submit-answer', 'POST', '/examattempt/submit-answer', {
                'examAttemptId': attempt['id'], 'questionId': q['id'], 'responseText': answer})
    result = c.call('examattempt/submit', 'POST', '/examattempt/submit', {'examAttemptId': attempt['id']})
    c.call('examattempt/my-attempts', 'GET', '/examattempt/my-attempts')
    return result


def pct(values, p):
    s = sorted(values)
    return s[min(len(s) - 1, int(round(p / 100 * (len(s) - 1))))]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--base', default='http://localhost:5700')
    ap.add_argument('--students', type=int, default=100)
    ap.add_argument('--concurrency', type=int, default=100, help='egyszerre futó diák-munkamenetek')
    ap.add_argument('--questions', type=int, default=10)
    ap.add_argument('--essay-saves', type=int, default=3, help='automatikus mentések száma esszénként')
    ap.add_argument('--json', help='eredmények mentése JSON-fájlba')
    args = ap.parse_args()

    prefix = f'lt{int(time.time())}'
    print(f'Előkészítés: {args.students} diák, {args.questions} kérdés …', flush=True)
    exam_id = prepare(args.base, args.students, args.questions, prefix)

    stats = Stats()
    failures = []
    barrier = threading.Barrier(min(args.concurrency, args.students))

    def run(i):
        try:
            if i < barrier.parties:
                barrier.wait(timeout=120)  # mindenki egyszerre indul (pl. „kezdhetitek!”)
            return student_session(args.base, stats, f'{prefix}.{i:04d}@load.test', exam_id, args.essay_saves)
        except Exception as e:
            failures.append(str(e))
            return None

    print(f'Mérés: {args.students} diák, egyszerre {args.concurrency} …', flush=True)
    t0 = time.perf_counter()
    with ThreadPoolExecutor(args.concurrency) as pool:
        results = list(pool.map(run, range(args.students)))
    elapsed = time.perf_counter() - t0

    graded = sum(1 for r in results if r and r.get('status') in ('graded', 'submitted'))
    total_requests = sum(len(v) for v in stats.times.values())
    report = {
        'students': args.students, 'concurrency': args.concurrency, 'questions': args.questions,
        'essay_saves': args.essay_saves, 'elapsed_s': round(elapsed, 2),
        'completed_sessions': graded, 'failed_sessions': len(failures),
        'requests': total_requests, 'throughput_rps': round(total_requests / elapsed, 1),
        'status_codes': dict(stats.status), 'failures_sample': failures[:5], 'endpoints': {}}
    print(f'\n{"Végpont":28} {"db":>6} {"átlag":>8} {"medián":>8} {"p95":>8} {"max":>8} {"hiba":>5}  (ms)')
    for label, values in stats.times.items():
        row = {'count': len(values), 'avg': round(statistics.mean(values), 1),
               'median': round(statistics.median(values), 1), 'p95': round(pct(values, 95), 1),
               'max': round(max(values), 1), 'errors': stats.errors[label]}
        report['endpoints'][label] = row
        print(f'{label:28} {row["count"]:>6} {row["avg"]:>8} {row["median"]:>8} {row["p95"]:>8} {row["max"]:>8} {row["errors"]:>5}')
    print(f'\nIdő: {elapsed:.1f} s, kérés: {total_requests}, {report["throughput_rps"]} kérés/s, '
          f'sikeres munkamenet: {graded}/{args.students}, hibás: {len(failures)}')
    if failures:
        print('Első hibák:', *failures[:5], sep='\n  ')
    if args.json:
        with open(args.json, 'w', encoding='utf-8') as f:
            json.dump(report, f, ensure_ascii=False, indent=2)


if __name__ == '__main__':
    main()
