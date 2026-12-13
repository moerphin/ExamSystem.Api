-- ExamSystem adatbázis export (SQLite 3)
-- Készült: 2026-12-13, a hordozható ExamSystem.exe demo adataiból (--Seed:DemoData=true).
-- Minden demo felhasználó jelszava: passw0rd (az adatbázisban csak BCrypt-hash van).
-- Betöltés:  sqlite3 exam.db < exam_export.sql   (majd az exam.db-t tedd az ExamSystem.exe mellé)
-- Az időpontok UTC-ben vannak tárolva.

BEGIN TRANSACTION;
CREATE TABLE "Answers" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Answers" PRIMARY KEY AUTOINCREMENT,
    "ExamAttemptId" INTEGER NOT NULL,
    "QuestionId" INTEGER NOT NULL,
    "ResponseText" TEXT NOT NULL,
    "PointsAwarded" INTEGER NULL,
    "GraderNotes" TEXT NULL,
    "SubmittedAt" TEXT NOT NULL,
    CONSTRAINT "FK_Answers_ExamAttempts_ExamAttemptId" FOREIGN KEY ("ExamAttemptId") REFERENCES "ExamAttempts" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_Answers_Questions_QuestionId" FOREIGN KEY ("QuestionId") REFERENCES "Questions" ("Id") ON DELETE CASCADE
);
INSERT INTO "Answers" VALUES(1,1,1,'4',1,NULL,'2026-12-13 07:35:29.3484445');
INSERT INTO "Answers" VALUES(2,1,2,'5',1,NULL,'2026-12-13 07:35:29.6774406');
INSERT INTO "Answers" VALUES(3,1,3,'5',2,NULL,'2026-12-13 07:35:29.6848608');
INSERT INTO "Answers" VALUES(4,1,4,'Derékszögű háromszögben a befogók négyzetének összege egyenlő az átfogó négyzetével.',4,'Jó, de a képlet hiányzik.','2026-12-13 07:35:29.8909509');
CREATE TABLE "ExamAttempts" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_ExamAttempts" PRIMARY KEY AUTOINCREMENT,
    "ExamId" INTEGER NOT NULL,
    "StudentId" INTEGER NOT NULL,
    "StartedAt" TEXT NOT NULL,
    "FinishedAt" TEXT NULL,
    "TotalScore" INTEGER NULL,
    "MaxScore" INTEGER NOT NULL,
    "Status" TEXT NOT NULL, "DeadlineOverride" TEXT NULL,
    CONSTRAINT "FK_ExamAttempts_Exams_ExamId" FOREIGN KEY ("ExamId") REFERENCES "Exams" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ExamAttempts_Users_StudentId" FOREIGN KEY ("StudentId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);
INSERT INTO "ExamAttempts" VALUES(1,1,3,'2026-12-13 07:35:28.7154435','2026-12-13 07:35:30.3911344',8,9,'graded',NULL);
INSERT INTO "ExamAttempts" VALUES(2,1,5,'2026-12-13 07:35:42.5191515',NULL,NULL,9,'in_progress',NULL);
CREATE TABLE "ExamMakeups" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_ExamMakeups" PRIMARY KEY AUTOINCREMENT,
    "ExamId" INTEGER NOT NULL,
    "StudentId" INTEGER NOT NULL,
    "AvailableUntil" TEXT NOT NULL,
    "CreatedAt" TEXT NOT NULL,
    CONSTRAINT "FK_ExamMakeups_Exams_ExamId" FOREIGN KEY ("ExamId") REFERENCES "Exams" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ExamMakeups_Users_StudentId" FOREIGN KEY ("StudentId") REFERENCES "Users" ("Id") ON DELETE CASCADE
);
CREATE TABLE "Exams" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Exams" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL,
    "SubjectId" INTEGER NOT NULL,
    "OrganizationUnitId" INTEGER NOT NULL,
    "CreatorId" INTEGER NOT NULL,
    "StartTime" TEXT NOT NULL,
    "EndTime" TEXT NOT NULL,
    "IsActive" INTEGER NOT NULL, "DurationMinutes" INTEGER NULL,
    CONSTRAINT "FK_Exams_OrganizationUnits_OrganizationUnitId" FOREIGN KEY ("OrganizationUnitId") REFERENCES "OrganizationUnits" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Exams_Subjects_SubjectId" FOREIGN KEY ("SubjectId") REFERENCES "Subjects" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Exams_Users_CreatorId" FOREIGN KEY ("CreatorId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);
INSERT INTO "Exams" VALUES(1,'Matematika 1. dolgozat',1,1,2,'2026-12-13 07:22:41.0279843','2026-12-20 07:32:41.0279843',1,NULL);
CREATE TABLE "OrganizationUnits" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_OrganizationUnits" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL,
    "IsActive" INTEGER NOT NULL
);
INSERT INTO "OrganizationUnits" VALUES(1,'10.A',1);
INSERT INTO "OrganizationUnits" VALUES(2,'11.B',1);
INSERT INTO "OrganizationUnits" VALUES(3,'Informatika Tanszék',1);
CREATE TABLE "Questions" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Questions" PRIMARY KEY AUTOINCREMENT,
    "ExamId" INTEGER NOT NULL,
    "Text" TEXT NOT NULL,
    "QuestionType" TEXT NOT NULL,
    "Options" TEXT NULL,
    "CorrectAnswer" TEXT NULL,
    "MaxPoints" INTEGER NOT NULL,
    "Order" INTEGER NOT NULL,
    "CreatedAt" TEXT NOT NULL,
    CONSTRAINT "FK_Questions_Exams_ExamId" FOREIGN KEY ("ExamId") REFERENCES "Exams" ("Id") ON DELETE CASCADE
);
INSERT INTO "Questions" VALUES(1,1,'Mi az 2+2 eredménye?','multiple_choice','3,4,5,6','4',1,1,'2026-12-13 07:32:41.0283247');
INSERT INTO "Questions" VALUES(2,1,'Mi az 10/2 eredménye?','multiple_choice','4,5,6,7','5',1,2,'2026-12-13 07:32:41.0284647');
INSERT INTO "Questions" VALUES(3,1,'Oldd meg az x+5=10 egyenletet! (x = ?)','short_answer',NULL,'5',2,3,'2026-12-13 07:32:41.0284649');
INSERT INTO "Questions" VALUES(4,1,'Magyarázd meg a Pitagorasz-tételt!','essay',NULL,NULL,5,4,'2026-12-13 07:32:41.028465');
CREATE TABLE "Subjects" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Subjects" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL,
    "IsActive" INTEGER NOT NULL
);
INSERT INTO "Subjects" VALUES(1,'Matematika',1);
INSERT INTO "Subjects" VALUES(2,'Informatika',1);
INSERT INTO "Subjects" VALUES(3,'Fizika',1);
CREATE TABLE "SystemSettings" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_SystemSettings" PRIMARY KEY AUTOINCREMENT,
    "Key" TEXT NOT NULL,
    "Value" TEXT NOT NULL
);
INSERT INTO "SystemSettings" VALUES(1,'Environment','1');
CREATE TABLE "Terminologies" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Terminologies" PRIMARY KEY AUTOINCREMENT,
    "EnvId" INTEGER NOT NULL,
    "Key" TEXT NOT NULL,
    "Value" TEXT NOT NULL
);
INSERT INTO "Terminologies" VALUES(1,1,'Subject','Tantárgy');
INSERT INTO "Terminologies" VALUES(2,1,'SubjectPlural','Tantárgyak');
INSERT INTO "Terminologies" VALUES(3,1,'OrganizationUnit','Osztály');
INSERT INTO "Terminologies" VALUES(4,1,'OrganizationUnitPlural','Osztályok');
INSERT INTO "Terminologies" VALUES(5,1,'Teacher','Tanár');
INSERT INTO "Terminologies" VALUES(6,1,'TeacherPlural','Tanárok');
INSERT INTO "Terminologies" VALUES(7,1,'Student','Diák');
INSERT INTO "Terminologies" VALUES(8,1,'StudentPlural','Diákok');
INSERT INTO "Terminologies" VALUES(9,2,'Subject','Témakör');
INSERT INTO "Terminologies" VALUES(10,2,'SubjectPlural','Témakörök');
INSERT INTO "Terminologies" VALUES(11,2,'OrganizationUnit','Részleg');
INSERT INTO "Terminologies" VALUES(12,2,'OrganizationUnitPlural','Részlegek');
INSERT INTO "Terminologies" VALUES(13,2,'Teacher','Oktató');
INSERT INTO "Terminologies" VALUES(14,2,'TeacherPlural','Oktatók');
INSERT INTO "Terminologies" VALUES(15,2,'Student','Tanuló');
INSERT INTO "Terminologies" VALUES(16,2,'StudentPlural','Tanulók');
CREATE TABLE "UserOrganizationUnits" (
    "OrganizationUnitsId" INTEGER NOT NULL,
    "UserId" INTEGER NOT NULL,
    CONSTRAINT "PK_UserOrganizationUnits" PRIMARY KEY ("OrganizationUnitsId", "UserId"),
    CONSTRAINT "FK_UserOrganizationUnits_OrganizationUnits_OrganizationUnitsId" FOREIGN KEY ("OrganizationUnitsId") REFERENCES "OrganizationUnits" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_UserOrganizationUnits_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
);
INSERT INTO "UserOrganizationUnits" VALUES(1,2);
INSERT INTO "UserOrganizationUnits" VALUES(2,6);
CREATE TABLE "UserSubjects" (
    "SubjectsId" INTEGER NOT NULL,
    "UsersId" INTEGER NOT NULL,
    CONSTRAINT "PK_UserSubjects" PRIMARY KEY ("SubjectsId", "UsersId"),
    CONSTRAINT "FK_UserSubjects_Subjects_SubjectsId" FOREIGN KEY ("SubjectsId") REFERENCES "Subjects" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_UserSubjects_Users_UsersId" FOREIGN KEY ("UsersId") REFERENCES "Users" ("Id") ON DELETE CASCADE
);
INSERT INTO "UserSubjects" VALUES(1,2);
INSERT INTO "UserSubjects" VALUES(1,3);
INSERT INTO "UserSubjects" VALUES(1,5);
INSERT INTO "UserSubjects" VALUES(2,6);
CREATE TABLE "Users" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Users" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL,
    "Email" TEXT NOT NULL,
    "Role" TEXT NOT NULL,
    "PasswordHash" TEXT NOT NULL,
    "IsActive" INTEGER NOT NULL,
    "PrimaryOrganizationUnitId" INTEGER NULL,
    CONSTRAINT "FK_Users_OrganizationUnits_PrimaryOrganizationUnitId" FOREIGN KEY ("PrimaryOrganizationUnitId") REFERENCES "OrganizationUnits" ("Id") ON DELETE SET NULL
);
INSERT INTO "Users" VALUES(1,'Superadmin','superadmin@system.local','superadmin','$2a$11$8XZPCyc/Z.tiJkk4r7rQpOaKKOKtLv4aHWtqGmPJpqswdogmNA/jG',1,NULL);
INSERT INTO "Users" VALUES(2,'Nagy Tímea','teacher@system.local','teacher','$2a$11$D4V6.WCOS3vznMcYqxBW8O3GxqdsaR08UhW.0zbJ68055Fd1P8wF6',1,NULL);
INSERT INTO "Users" VALUES(3,'Kis Pista','student@system.local','student','$2a$11$JbYkSEt0m5fEUT2jInDAaOMIlHTzwUKg1b0OrwvPn8X4pcukeWGJ6',1,1);
INSERT INTO "Users" VALUES(4,'Varga Lili','varga.lili@example.com','student','$2a$11$ZzJYFeQ/aRKjj6LTCMAsvOvnXlf9R.Cwu/SvBGZ70DGR2u77R1VMK',0,NULL);
INSERT INTO "Users" VALUES(5,'Szabó Bence','szabo.bence@example.com','student','$2a$11$tTpLMcbn4mTQOBM8g42JEO5ik0Xzyy6kNk5xpPQs0CVsNa1pgV6J2',1,1);
INSERT INTO "Users" VALUES(6,'Horváth Gábor','horvath.gabor@example.com','teacher','$2a$11$GwkJQG2He2/2qhQZHlXKmemtAl8Yu.4ChWQxEg2Tonr6MHOsTouGu',1,NULL);
CREATE TABLE "__EFMigrationsHistory" (
    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
    "ProductVersion" TEXT NOT NULL
);
INSERT INTO "__EFMigrationsHistory" VALUES('20261128173937_InitialCreate','10.0.9');
INSERT INTO "__EFMigrationsHistory" VALUES('20261130173808_ExamDurationMakeupDeadline','10.0.9');
CREATE TABLE "__EFMigrationsLock" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK___EFMigrationsLock" PRIMARY KEY,
    "Timestamp" TEXT NOT NULL
);
CREATE UNIQUE INDEX "IX_Answers_ExamAttemptId_QuestionId" ON "Answers" ("ExamAttemptId", "QuestionId");
CREATE INDEX "IX_Answers_QuestionId" ON "Answers" ("QuestionId");
CREATE UNIQUE INDEX "IX_ExamAttempts_ExamId_StudentId" ON "ExamAttempts" ("ExamId", "StudentId");
CREATE INDEX "IX_ExamAttempts_StudentId" ON "ExamAttempts" ("StudentId");
CREATE INDEX "IX_Exams_CreatorId" ON "Exams" ("CreatorId");
CREATE INDEX "IX_Exams_OrganizationUnitId" ON "Exams" ("OrganizationUnitId");
CREATE INDEX "IX_Exams_SubjectId" ON "Exams" ("SubjectId");
CREATE UNIQUE INDEX "IX_OrganizationUnits_Name" ON "OrganizationUnits" ("Name");
CREATE INDEX "IX_Questions_ExamId" ON "Questions" ("ExamId");
CREATE UNIQUE INDEX "IX_Subjects_Name" ON "Subjects" ("Name");
CREATE UNIQUE INDEX "IX_SystemSettings_Key" ON "SystemSettings" ("Key");
CREATE UNIQUE INDEX "IX_Terminologies_EnvId_Key" ON "Terminologies" ("EnvId", "Key");
CREATE INDEX "IX_UserOrganizationUnits_UserId" ON "UserOrganizationUnits" ("UserId");
CREATE UNIQUE INDEX "IX_Users_Email" ON "Users" ("Email");
CREATE INDEX "IX_Users_PrimaryOrganizationUnitId" ON "Users" ("PrimaryOrganizationUnitId");
CREATE INDEX "IX_UserSubjects_UsersId" ON "UserSubjects" ("UsersId");
CREATE UNIQUE INDEX "IX_ExamMakeups_ExamId_StudentId" ON "ExamMakeups" ("ExamId", "StudentId");
CREATE INDEX "IX_ExamMakeups_StudentId" ON "ExamMakeups" ("StudentId");
DELETE FROM "sqlite_sequence";
INSERT INTO "sqlite_sequence" VALUES('SystemSettings',1);
INSERT INTO "sqlite_sequence" VALUES('Terminologies',16);
INSERT INTO "sqlite_sequence" VALUES('Users',6);
INSERT INTO "sqlite_sequence" VALUES('OrganizationUnits',3);
INSERT INTO "sqlite_sequence" VALUES('Subjects',3);
INSERT INTO "sqlite_sequence" VALUES('Exams',1);
INSERT INTO "sqlite_sequence" VALUES('Questions',4);
INSERT INTO "sqlite_sequence" VALUES('ExamAttempts',2);
INSERT INTO "sqlite_sequence" VALUES('Answers',4);
COMMIT;
