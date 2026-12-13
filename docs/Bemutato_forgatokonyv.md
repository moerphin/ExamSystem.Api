# Bemutató forgatókönyv – ExamSystem

A diasor: [ExamSystem_bemutato.pptx](ExamSystem_bemutato.pptx). Minden diához előadói jegyzet tartozik (PowerPointban: Nézet → Jegyzetek).

## Időbeosztás (30 perc)

| Idő | Rész | Diák |
|---|---|---|
| 0–2 perc | Bemutatkozás, a szoftver célja | 1–3 |
| 2–9 perc | Műszaki megvalósítás: szerepkörök, architektúra, technológiák, adatbázis | 4–7 |
| 9–18 perc | **Élő bemutató** (lásd lent) | 14 |
| 18–22 perc | Forráskód: érdekesebb megoldások (a fájlok megnyitásával) | 8 |
| 22–25 perc | Tesztelés, stresszteszt, talált hibák | 9–13 |
| 25–26 perc | Munkamegosztás, saját szerep, továbbfejlesztés | 15 |
| 26–30 perc | **Angol összefoglaló** (3–5 perc) és angol kérdések | 16–18 |

## Előkészítés a vizsga előtt

1. Egy üres mappába másold az `ExamSystem.exe`-t (`.\publish.ps1` készíti el), és indítsd így:
   `ExamSystem.exe --Seed:DemoData=true --Seed:SuperAdminPassword=passw0rd`
   Demo fiókok (jelszó mindenhol `passw0rd`): `superadmin@system.local`, `teacher@system.local`, `student@system.local`.
2. Nyiss két böngészőablakot: egy normált (tanár / admin) és egy InPrivate ablakot (diák), hogy egyszerre két felhasználó legyen belépve.
3. VS Code-ban legyenek nyitva a 8. dián szereplő fájlok:
   `ExamSystem.Api/Services/GradingService.cs`, `Services/AttemptTiming.cs`, `Services/AccessService.cs`, `Program.cs` (`OnTokenValidated`), `ExamSystem.WebUI/student/exam.html` (`saveAnswer`, `startTimer`).
4. Tartalék: ha az élő bemutató elakad, a dokumentáció 3. fejezetének képernyőképei mindent megmutatnak.

## Élő bemutató lépései (kb. 9 perc)

1. **Indítás**: a konzolablak kiírja a címet, megnyílik a böngésző. (Első indításkor itt jelenne meg a superadmin jelszava.)
2. **Superadmin**: Admin oldal → Felhasználók (keresés, szűrés), egy tanár hozzárendelései, Beállítások → váltás vállalati módra és vissza (a menük felirata azonnal változik).
3. **Tanár**: + Új vizsga 20 perces időkorláttal; Kérdések → egy feleletválasztós (helyes válasszal), egy rövid válaszos és egy esszékérdés.
4. **Diák (InPrivate)**: Regisztráció → próbálj belépni („A fiók még nincs aktiválva.”) → tanárként Saját diákok → Besorolás + tantárgy + Aktiválás.
5. **Diák**: belépés → Vizsga megkezdése → válaszolj; mutasd a „✓ mentve” jelzést és a visszaszámlálót; zárd be a lapot, lépj vissza → Folytatás; beadás.
6. **Tanár**: Kitöltések → Megtekintés → az esszé Értékelése megjegyzéssel; a „Nem kezdték el” listában Pótlás engedélyezése; Eredmények letöltése → megnyitás Excelben.
7. **Diák**: Javítás megtekintése: kérdésenkénti pont és megjegyzés.
8. **Telefonnézet**: F12 → eszköz mód (pl. iPhone 12 Pro) → a felület átrendeződik, a menü hamburger gomb lesz.

## Angol összefoglaló (3–5 perc)

> Good morning. My exam project is called **ExamSystem**. It is a web-based exam system for schools and for corporate training.
>
> **The problem.** Many schools still write tests on paper, and general online form tools were not made for exams: they don't handle time limits, make-up exams or permissions. So my goal was to build a complete exam workflow in one application.
>
> **How it works for the users.** There are four roles: student, teacher, admin and superadmin. The administrator creates classes, subjects and user accounts. A teacher creates an exam with a time window and an optional time limit, and adds multiple-choice, short-answer and essay questions. Students take the exam in a web browser, on a computer, a tablet or a phone. Their answers are saved automatically, a countdown shows the remaining time, and when the time is up, the exam is submitted automatically. Closed questions are graded immediately; the teacher grades the essays and can export the results to Excel. If a student misses the exam, the teacher can allow a make-up, and if a computer crashes, the teacher can give extra time.
>
> **Technical details.** The server is an ASP.NET Core REST API written in C#, with an SQLite database and Entity Framework Core. The client is a responsive web interface built with HTML, JavaScript and Bootstrap. Users log in with a JSON Web Token, and passwords are stored as BCrypt hashes. The whole application is one portable executable file: you copy it to a computer and start it, and the browser opens. It needs no installation and no internet connection, so a teacher can run it on the classroom network.
>
> **Testing.** I wrote 77 automated unit and integration tests, browser tests that click through the whole application, and I tested the interface in four browser engines and five screen sizes. In a load test, 200 students took an exam at the same time without a single error.
>
> **Future plans.** I would like to add a question bank, statistics and e-mail notifications.
>
> Thank you for your attention. I'm happy to answer your questions.

### Várható kérdések végfelhasználói szerepben

| Kérdés | Válasz |
|---|---|
| What happens if my computer crashes during the exam? | Your answers are saved automatically. Just log in again and click *Continue*. If you lost time, your teacher can give you extra time. |
| Can I take the exam on my phone? | Yes. The interface adapts to small screens, so you can take the exam on a phone or a tablet. |
| I was ill on the day of the exam. What can I do? | Your teacher can allow a make-up exam. Then you can start it later, until the date the teacher sets. |
| When can I see my results? | The points for multiple-choice and short-answer questions right after you submit. Essays are scored when the teacher has graded them. You see the correct answers after the exam has closed. |
| I forgot my password. | Your teacher or the administrator can set a new password for you. After logging in, you can change it with the *Change password* button. |
| Can other students see my answers? | No. Every student sees only their own exams and results; the server checks the permissions for every request. |
| Do I need to install anything? | No. Students only need a web browser. The teacher runs one program file on their computer. |
| What if two students have the same name? | Students log in with their e-mail address, which must be unique, so it is not a problem. |
