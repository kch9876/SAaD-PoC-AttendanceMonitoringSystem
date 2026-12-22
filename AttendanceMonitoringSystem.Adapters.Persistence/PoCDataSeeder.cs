using AttendanceMonitoringSystem.Domain.Entities;
using AttendanceMonitoringSystem.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AttendanceMonitoringSystem.Adapters.Persistence;

public static class PoCDataSeeder
{
    public const string DemoPassword = "Password123!";

    public static async Task SeedAsync(AttendanceDbContext db, DateTime? referenceUtc = null)
    {
        await db.Database.EnsureCreatedAsync();
        var now = referenceUtc ?? DateTime.UtcNow;
        if (await db.Users.AnyAsync())
        {
            await RefreshDemoTodaySessionsAsync(db, now);
            await SeedScaleDemoDataIfNeededAsync(db, now);
            await SeedFullMockTablesIfNeededAsync(db, now);
            await SeedRichEdgeCaseDataIfNeededAsync(db, now);
            await SeedMoreLedModulesIfNeededAsync(db, now);
            return;
        }

        var today = now.Date;

        // Seeded Users (Student, Tutor-only, Multi-role Tutor+ModuleLeader)
        var alex = new User
        {
            Name = "Alex Taylor",
            Email = "a.taylor@shu.ac.uk",
            StudentOrStaffNumber = "b8091001",
            PasswordHash = DemoPassword,
            Roles = { new UserRole { RoleName = AppRoles.Student } }
        };
        var samira = new User
        {
            Name = "Samira Khan",
            Email = "s.khan@shu.ac.uk",
            StudentOrStaffNumber = "b8091002",
            PasswordHash = DemoPassword,
            Roles = { new UserRole { RoleName = AppRoles.Student } }
        };
        var jordan = new User
        {
            Name = "Jordan Lee",
            Email = "j.lee@shu.ac.uk",
            StudentOrStaffNumber = "b8091003",
            PasswordHash = DemoPassword,
            Roles = { new UserRole { RoleName = AppRoles.Student } }
        };
        var liam = new User
        {
            Name = "Liam O'Connor",
            Email = "l.oconnor@shu.ac.uk",
            StudentOrStaffNumber = "b8091234",
            PasswordHash = DemoPassword,
            Roles = { new UserRole { RoleName = AppRoles.Student } }
        };

        var msReed = new User
        {
            Name = "Ms. Reed",
            Email = "m.reed@shu.ac.uk",
            StudentOrStaffNumber = "s401001",
            PasswordHash = DemoPassword,
            Roles = { new UserRole { RoleName = AppRoles.Tutor } }
        };
        var drPatel = new User
        {
            Name = "Dr. Patel",
            Email = "r.patel@shu.ac.uk",
            StudentOrStaffNumber = "s401002",
            PasswordHash = DemoPassword,
            Roles =
            {
                new UserRole { RoleName = AppRoles.Tutor },
                new UserRole { RoleName = AppRoles.ModuleLeader }
            }
        };

        db.Users.AddRange(alex, samira, jordan, liam, msReed, drPatel);
        await db.SaveChangesAsync();

        // Seeded ModuleOccurrences
        var saad = new ModuleOccurrence
        {
            ModuleCode = "55-608809",
            ModuleTitle = "Software Architecture & Design",
            AcademicYear = "2026/27",
            ModuleLeaderId = drPatel.Id
        };
        var distSys = new ModuleOccurrence
        {
            ModuleCode = "55-601234",
            ModuleTitle = "Distributed Systems",
            AcademicYear = "2026/27",
            ModuleLeaderId = drPatel.Id
        };
        var cloud = new ModuleOccurrence
        {
            ModuleCode = "55-602110",
            ModuleTitle = "Cloud Architecture",
            AcademicYear = "2026/27",
            ModuleLeaderId = drPatel.Id
        };
        var databases = new ModuleOccurrence
        {
            ModuleCode = "55-604321",
            ModuleTitle = "Databases",
            AcademicYear = "2026/27",
            ModuleLeaderId = drPatel.Id
        };

        db.ModuleOccurrences.AddRange(saad, distSys, cloud, databases);
        await db.SaveChangesAsync();

        // Enrolments
        foreach (var student in new[] { alex, samira, jordan, liam })
        {
            db.Enrolments.Add(new Enrolment { ModuleOccurrenceId = saad.Id, StudentId = student.Id });
        }
        db.Enrolments.AddRange(
            new Enrolment { ModuleOccurrenceId = distSys.Id, StudentId = alex.Id },
            new Enrolment { ModuleOccurrenceId = distSys.Id, StudentId = samira.Id },
            new Enrolment { ModuleOccurrenceId = cloud.Id, StudentId = jordan.Id },
            new Enrolment { ModuleOccurrenceId = databases.Id, StudentId = alex.Id },
            new Enrolment { ModuleOccurrenceId = databases.Id, StudentId = samira.Id }
        );
        await db.SaveChangesAsync();

        // Teaching Sessions for SAAD (past 3 weeks + live today + closed earlier today)
        var saadW1 = new TeachingSession
        {
            ModuleOccurrenceId = saad.Id, TutorId = drPatel.Id, SessionType = "Lec", Room = "Pennine 2010",
            StartUtc = today.AddDays(-21).AddHours(11), EndUtc = today.AddDays(-21).AddHours(12), CheckInPin = "100101"
        };
        var saadW2 = new TeachingSession
        {
            ModuleOccurrenceId = saad.Id, TutorId = msReed.Id, SessionType = "Lab", Room = "Cantor 9102",
            StartUtc = today.AddDays(-14).AddHours(9), EndUtc = today.AddDays(-14).AddHours(10), CheckInPin = "100202"
        };
        var saadW3 = new TeachingSession
        {
            ModuleOccurrenceId = saad.Id, TutorId = msReed.Id, SessionType = "Lab", Room = "Cantor 9102",
            StartUtc = today.AddDays(-7).AddHours(9), EndUtc = today.AddDays(-7).AddHours(10), CheckInPin = "100303"
        };
        var saadClosedToday = new TeachingSession
        {
            ModuleOccurrenceId = saad.Id, TutorId = msReed.Id, SessionType = "Lec", Room = "Cantor 9104",
            StartUtc = now.AddHours(-4), EndUtc = now.AddHours(-2), CheckInPin = "112233"
        };
        var saadLiveNow = new TeachingSession
        {
            ModuleOccurrenceId = saad.Id, TutorId = msReed.Id, SessionType = "Lab", Room = "Cantor 9102",
            StartUtc = now.AddMinutes(-30), EndUtc = now.AddMinutes(60), CheckInPin = "482915"
        };

        var dbUpcoming = new TeachingSession
        {
            ModuleOccurrenceId = databases.Id, TutorId = msReed.Id, SessionType = "Lec", Room = "Pennine 2010",
            StartUtc = now.AddHours(2), EndUtc = now.AddHours(3), CheckInPin = "654321"
        };

        var distW1 = new TeachingSession
        {
            ModuleOccurrenceId = distSys.Id, TutorId = drPatel.Id, SessionType = "Lec", Room = "Owen 1020",
            StartUtc = today.AddDays(-10).AddHours(11), EndUtc = today.AddDays(-10).AddHours(12), CheckInPin = "200101"
        };
        var distW2 = new TeachingSession
        {
            ModuleOccurrenceId = distSys.Id, TutorId = drPatel.Id, SessionType = "Lab", Room = "Cantor 9105",
            StartUtc = today.AddDays(-3).AddHours(14), EndUtc = today.AddDays(-3).AddHours(15), CheckInPin = "200202"
        };

        db.TeachingSessions.AddRange(saadW1, saadW2, saadW3, saadClosedToday, saadLiveNow, dbUpcoming, distW1, distW2);
        await db.SaveChangesAsync();

        // Attendance Records + Audit History
        var recLiamW2 = new AttendanceRecord
        {
            SessionId = saadW2.Id,
            StudentId = liam.Id,
            Status = AttendanceStatus.AuthorisedAbsence,
            RecordedAtUtc = saadW2.EndUtc.AddHours(1),
            SourceNote = "Override by Ms. Reed — Medical"
        };
        recLiamW2.AuditLogs.Add(new AttendanceAuditLog
        {
            ActorUserId = msReed.Id,
            PreviousStatus = AttendanceStatus.Absent,
            NewStatus = AttendanceStatus.AuthorisedAbsence,
            Reason = "Authorised Absence - Medical",
            Notes = "Medical evidence submitted via student support",
            ChangedAtUtc = saadW2.EndUtc.AddHours(1)
        });

        db.AttendanceRecords.AddRange(
            // Alex: 100% on SAAD past sessions (ready to test 482915 check-in live), 50% on Distributed Systems
            new AttendanceRecord { SessionId = saadW1.Id, StudentId = alex.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadW1.StartUtc.AddMinutes(3), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = saadW2.Id, StudentId = alex.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadW2.StartUtc.AddMinutes(2), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = saadW3.Id, StudentId = alex.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadW3.StartUtc.AddMinutes(4), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = saadClosedToday.Id, StudentId = alex.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadClosedToday.StartUtc.AddMinutes(3), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = distW1.Id, StudentId = alex.Id, Status = AttendanceStatus.Present, RecordedAtUtc = distW1.StartUtc.AddMinutes(2), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = distW2.Id, StudentId = alex.Id, Status = AttendanceStatus.Absent, RecordedAtUtc = distW2.EndUtc, SourceNote = "Tutor Override: No check-in" },

            // Samira: below 75% on SAAD, Absent on live session ready for override demo
            new AttendanceRecord { SessionId = saadW1.Id, StudentId = samira.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadW1.StartUtc.AddMinutes(5), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = saadW2.Id, StudentId = samira.Id, Status = AttendanceStatus.Absent, RecordedAtUtc = saadW2.EndUtc, SourceNote = "No check-in recorded" },
            new AttendanceRecord { SessionId = saadW3.Id, StudentId = samira.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadW3.StartUtc.AddMinutes(4), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = saadClosedToday.Id, StudentId = samira.Id, Status = AttendanceStatus.Absent, RecordedAtUtc = saadClosedToday.EndUtc, SourceNote = "No check-in recorded" },
            new AttendanceRecord { SessionId = saadLiveNow.Id, StudentId = samira.Id, Status = AttendanceStatus.Absent, RecordedAtUtc = now, SourceNote = "Marked absent" },

            // Jordan: Compliant
            new AttendanceRecord { SessionId = saadW1.Id, StudentId = jordan.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadW1.StartUtc.AddMinutes(2), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = saadW2.Id, StudentId = jordan.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadW2.StartUtc.AddMinutes(2), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = saadW3.Id, StudentId = jordan.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadW3.StartUtc.AddMinutes(3), SourceNote = "Checked in via PIN" },
            new AttendanceRecord { SessionId = saadClosedToday.Id, StudentId = jordan.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadClosedToday.StartUtc.AddMinutes(3), SourceNote = "Checked in via PIN" },

            // Liam: W1 Present, W2 Authorised Absence, W3 Absent + Today Closed Absent -> 2 consecutive weeks absent (Escalated!)
            new AttendanceRecord { SessionId = saadW1.Id, StudentId = liam.Id, Status = AttendanceStatus.Present, RecordedAtUtc = saadW1.StartUtc.AddMinutes(2), SourceNote = "Checked in via PIN at 11:02" },
            recLiamW2,
            new AttendanceRecord { SessionId = saadW3.Id, StudentId = liam.Id, Status = AttendanceStatus.Absent, RecordedAtUtc = saadW3.EndUtc, SourceNote = "No check-in recorded" },
            new AttendanceRecord { SessionId = saadClosedToday.Id, StudentId = liam.Id, Status = AttendanceStatus.Absent, RecordedAtUtc = saadClosedToday.EndUtc, SourceNote = "No check-in recorded" }
        );

        await db.SaveChangesAsync();
        await SeedScaleDemoDataIfNeededAsync(db, now);
        await SeedFullMockTablesIfNeededAsync(db, now);
        await SeedRichEdgeCaseDataIfNeededAsync(db, now);
        await SeedMoreLedModulesIfNeededAsync(db, now);
    }

    private static async Task SeedScaleDemoDataIfNeededAsync(AttendanceDbContext db, DateTime now)
    {
        if (await db.Users.CountAsync() >= 45)
        {
            return;
        }

        var saad = await db.ModuleOccurrences.FirstOrDefaultAsync(m => m.ModuleCode == "55-608809");
        var distSys = await db.ModuleOccurrences.FirstOrDefaultAsync(m => m.ModuleCode == "55-601234");
        var msReed = await db.Users.FirstOrDefaultAsync(u => u.Email == "m.reed@shu.ac.uk");
        var drPatel = await db.Users.FirstOrDefaultAsync(u => u.Email == "r.patel@shu.ac.uk");
        if (saad is null || msReed is null || drPatel is null)
        {
            return;
        }

        var firstNames = new[] { "Olivia", "Noah", "Chloe", "Ethan", "Maya", "Lucas", "Amelia", "Zain", "Freya", "Theo", "Hannah", "Owen", "Nadia", "Caleb", "Sienna" };
        var lastNames = new[] { "Bennett", "Ahmed", "Zhang", "Murphy", "Singh", "Davies", "Brooks", "Hussain", "Evans", "Carter", "Wilson", "Ali", "Morgan", "Grant", "Turner" };

        var extraStudents = new List<User>(45);
        for (int i = 0; i < 45; i++)
        {
            var first = firstNames[i % firstNames.Length];
            var last = lastNames[(i * 7 + i / 3) % lastNames.Length];
            extraStudents.Add(new User
            {
                Name = $"{first} {last}",
                Email = $"{first.ToLowerInvariant()}.{last.ToLowerInvariant()}.{2001 + i}@shu.ac.uk",
                StudentOrStaffNumber = $"b809{2001 + i}",
                PasswordHash = DemoPassword,
                Roles = { new UserRole { RoleName = AppRoles.Student } }
            });
        }
        db.Users.AddRange(extraStudents);
        await db.SaveChangesAsync();

        var enrolments = new List<Enrolment>();
        for (int i = 0; i < extraStudents.Count; i++)
        {
            enrolments.Add(new Enrolment { ModuleOccurrenceId = saad.Id, StudentId = extraStudents[i].Id });
            if (distSys is not null && i < 20)
            {
                enrolments.Add(new Enrolment { ModuleOccurrenceId = distSys.Id, StudentId = extraStudents[i].Id });
            }
        }
        db.Enrolments.AddRange(enrolments);

        var today = now.Date;
        var extraSessions = new List<TeachingSession>();
        for (int w = 0; w < 6; w++)
        {
            var daysAgo = 42 - (w * 3);
            var isLab = w % 2 == 1;
            extraSessions.Add(new TeachingSession
            {
                ModuleOccurrenceId = saad.Id,
                TutorId = isLab ? msReed.Id : drPatel.Id,
                SessionType = isLab ? "Lab" : "Lec",
                Room = isLab ? "Cantor 9102" : "Pennine 2010",
                StartUtc = today.AddDays(-daysAgo).AddHours(isLab ? 14 : 10),
                EndUtc = today.AddDays(-daysAgo).AddHours(isLab ? 15 : 11),
                CheckInPin = $"{300101 + w}"
            });
        }

        db.TeachingSessions.AddRange(extraSessions);
        await db.SaveChangesAsync();

        var allPastSaadSessions = await db.TeachingSessions
            .Where(s => s.ModuleOccurrenceId == saad.Id && s.EndUtc <= now)
            .OrderBy(s => s.StartUtc)
            .ToListAsync();
        var liveSaad = await db.TeachingSessions
            .FirstOrDefaultAsync(s => s.ModuleOccurrenceId == saad.Id && s.CheckInPin == "482915");

        var records = new List<AttendanceRecord>();
        for (int sIdx = 0; sIdx < extraStudents.Count; sIdx++)
        {
            var student = extraStudents[sIdx];
            var pattern = sIdx % 5; // 0,1,2 = compliant; 3 = below 75%; 4 = escalated (missed last 2+ sessions)

            for (int sessIdx = 0; sessIdx < allPastSaadSessions.Count; sessIdx++)
            {
                var session = allPastSaadSessions[sessIdx];
                var isRecentTwo = sessIdx >= allPastSaadSessions.Count - 2;

                AttendanceStatus status;
                string note;
                if (pattern == 4 && isRecentTwo)
                {
                    status = AttendanceStatus.Absent;
                    note = "No check-in recorded";
                }
                else if (pattern == 3 && sessIdx % 2 == 1)
                {
                    status = AttendanceStatus.Absent;
                    note = "No check-in recorded";
                }
                else if ((sIdx + sessIdx) % 9 == 0)
                {
                    status = AttendanceStatus.LateArrival;
                    note = $"Checked in via PIN at {session.StartUtc.AddMinutes(12):HH:mm}";
                }
                else if (pattern == 2 && sessIdx == 1)
                {
                    status = AttendanceStatus.AuthorisedAbsence;
                    note = "Override by Ms. Reed — Medical";
                }
                else
                {
                    status = AttendanceStatus.Present;
                    note = $"Checked in via PIN at {session.StartUtc.AddMinutes(2):HH:mm}";
                }

                records.Add(new AttendanceRecord
                {
                    SessionId = session.Id,
                    StudentId = student.Id,
                    Status = status,
                    RecordedAtUtc = status == AttendanceStatus.Absent ? session.EndUtc : session.StartUtc.AddMinutes(2),
                    SourceNote = note
                });
            }

            if (liveSaad is not null && sIdx < 28)
            {
                records.Add(new AttendanceRecord
                {
                    SessionId = liveSaad.Id,
                    StudentId = student.Id,
                    Status = sIdx % 4 == 0 ? AttendanceStatus.LateArrival : AttendanceStatus.Present,
                    RecordedAtUtc = now.AddMinutes(-10),
                    SourceNote = $"Checked in via PIN at {now.AddMinutes(-10):HH:mm}"
                });
            }
        }

        db.AttendanceRecords.AddRange(records);
        await db.SaveChangesAsync();
    }

    private static async Task SeedFullMockTablesIfNeededAsync(AttendanceDbContext db, DateTime now)
    {
        if (await db.TeachingSessions.AnyAsync(s => s.CheckInPin == "512001"))
        {
            return;
        }

        var modules = await db.ModuleOccurrences
            .Include(m => m.Enrolments)
            .ToListAsync();
        var saad = modules.FirstOrDefault(m => m.ModuleCode == "55-608809");
        var distSys = modules.FirstOrDefault(m => m.ModuleCode == "55-601234");
        var cloud = modules.FirstOrDefault(m => m.ModuleCode == "55-602110");
        var databases = modules.FirstOrDefault(m => m.ModuleCode == "55-604321");

        var msReed = await db.Users.FirstOrDefaultAsync(u => u.Email == "m.reed@shu.ac.uk");
        var drPatel = await db.Users.FirstOrDefaultAsync(u => u.Email == "r.patel@shu.ac.uk");
        if (saad is null || msReed is null || drPatel is null)
        {
            return;
        }

        var students = await db.Users
            .Where(u => u.Roles.Any(r => r.RoleName == AppRoles.Student))
            .OrderBy(u => u.Id)
            .ToListAsync();

        // Ensure all modules have 32+ enrolled students for multi-page summaries
        var newEnrolments = new List<Enrolment>();
        foreach (var mod in new[] { distSys, cloud, databases }.Where(m => m is not null))
        {
            var existingStudentIds = mod!.Enrolments.Select(e => e.StudentId).ToHashSet();
            foreach (var st in students.Take(34))
            {
                if (existingStudentIds.Add(st.Id))
                {
                    newEnrolments.Add(new Enrolment { ModuleOccurrenceId = mod.Id, StudentId = st.Id });
                }
            }
        }
        if (newEnrolments.Count > 0)
        {
            db.Enrolments.AddRange(newEnrolments);
            await db.SaveChangesAsync();
        }

        // Add 28 more historical sessions across all 4 modules (weeks -12 to -5)
        var today = now.Date;
        var extraSessions = new List<TeachingSession>();
        var targetModules = new[] { saad, distSys, cloud, databases }.Where(m => m is not null).Cast<ModuleOccurrence>().ToList();
        var rooms = new[] { "Pennine 2010", "Cantor 9102", "Cantor 9104", "Owen 1020" };

        int pinCounter = 400101;
        if (!await db.TeachingSessions.AnyAsync(s => s.CheckInPin == "400101"))
        {
            for (int mIdx = 0; mIdx < targetModules.Count; mIdx++)
            {
                var mod = targetModules[mIdx];
                int countForMod = mod.Id == saad.Id ? 10 : 6;
                for (int i = 0; i < countForMod; i++)
                {
                    var daysAgo = 84 - (i * 4) - mIdx;
                    var isLab = i % 2 == 1;
                    extraSessions.Add(new TeachingSession
                    {
                        ModuleOccurrenceId = mod.Id,
                        TutorId = (i + mIdx) % 2 == 0 ? drPatel.Id : msReed.Id,
                        SessionType = isLab ? "Lab" : "Lec",
                        Room = rooms[(i + mIdx) % rooms.Length],
                        StartUtc = today.AddDays(-daysAgo).AddHours(9 + (i % 4) * 2),
                        EndUtc = today.AddDays(-daysAgo).AddHours(10 + (i % 4) * 2),
                        CheckInPin = $"{pinCounter++}"
                    });
                }
            }
        }

        // Add today's clean-hour sessions for Dr. Patel too (55-601234 live, 55-602110 upcoming)
        var currentHour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc);
        if (distSys is not null && !await db.TeachingSessions.AnyAsync(s => s.CheckInPin == "512001"))
        {
            extraSessions.Add(new TeachingSession
            {
                ModuleOccurrenceId = distSys.Id,
                TutorId = drPatel.Id,
                SessionType = "Lab",
                Room = "Cantor 9105",
                StartUtc = currentHour,
                EndUtc = currentHour.AddHours(2),
                CheckInPin = "512001"
            });
        }
        if (cloud is not null && !await db.TeachingSessions.AnyAsync(s => s.CheckInPin == "512002"))
        {
            extraSessions.Add(new TeachingSession
            {
                ModuleOccurrenceId = cloud.Id,
                TutorId = drPatel.Id,
                SessionType = "Lec",
                Room = "Owen 1020",
                StartUtc = currentHour.AddHours(2),
                EndUtc = currentHour.AddHours(3),
                CheckInPin = "512002"
            });
        }

        db.TeachingSessions.AddRange(extraSessions);
        await db.SaveChangesAsync();

        // Seed attendance records for the new historical sessions
        var enrolmentsByMod = await db.Enrolments
            .Where(e => targetModules.Select(m => m.Id).Contains(e.ModuleOccurrenceId))
            .ToListAsync();

        var records = new List<AttendanceRecord>();
        for (int sessIdx = 0; sessIdx < extraSessions.Count; sessIdx++)
        {
            var session = extraSessions[sessIdx];
            var modStudentIds = enrolmentsByMod
                .Where(e => e.ModuleOccurrenceId == session.ModuleOccurrenceId)
                .Select(e => e.StudentId)
                .ToList();

            for (int sIdx = 0; sIdx < modStudentIds.Count; sIdx++)
            {
                var studentId = modStudentIds[sIdx];
                // Keep core seeded students (first 4) Present on older sessions so their recent test patterns stay intact
                var isCore = sIdx < 4;
                AttendanceStatus status;
                string note;
                if (!isCore && (sIdx + sessIdx) % 5 == 0)
                {
                    status = AttendanceStatus.Absent;
                    note = "No check-in recorded";
                }
                else if (!isCore && (sIdx + sessIdx) % 7 == 0)
                {
                    status = AttendanceStatus.LateArrival;
                    note = $"Checked in via PIN at {session.StartUtc.AddMinutes(9):HH:mm}";
                }
                else if (!isCore && (sIdx + sessIdx) % 11 == 0)
                {
                    status = AttendanceStatus.AuthorisedAbsence;
                    note = "Override by Ms. Reed — Medical";
                }
                else
                {
                    status = AttendanceStatus.Present;
                    note = $"Checked in via PIN at {session.StartUtc.AddMinutes(2):HH:mm}";
                }

                records.Add(new AttendanceRecord
                {
                    SessionId = session.Id,
                    StudentId = studentId,
                    Status = status,
                    RecordedAtUtc = status == AttendanceStatus.Absent ? session.EndUtc : session.StartUtc.AddMinutes(2),
                    SourceNote = note
                });
            }
        }

        db.AttendanceRecords.AddRange(records);
        await db.SaveChangesAsync();
    }

    private static async Task SeedRichEdgeCaseDataIfNeededAsync(AttendanceDbContext db, DateTime now)
    {
        if (await db.TeachingSessions.AnyAsync(s => s.CheckInPin == "512007"))
        {
            return;
        }

        var msReed = await db.Users.FirstOrDefaultAsync(u => u.Email == "m.reed@shu.ac.uk");
        var drPatel = await db.Users.FirstOrDefaultAsync(u => u.Email == "r.patel@shu.ac.uk");
        var saad = await db.ModuleOccurrences.FirstOrDefaultAsync(m => m.ModuleCode == "55-608809");
        if (msReed is null || drPatel is null || saad is null)
        {
            return;
        }

        // 3rd Tutor so classes across a module can have multiple tutors assigned
        var drChen = await db.Users.FirstOrDefaultAsync(u => u.Email == "k.chen@shu.ac.uk");
        if (drChen is null)
        {
            drChen = new User
            {
                Name = "Dr. Chen",
                Email = "k.chen@shu.ac.uk",
                StudentOrStaffNumber = "s401003",
                PasswordHash = DemoPassword,
                Roles = { new UserRole { RoleName = AppRoles.Tutor } }
            };
            db.Users.Add(drChen);
            await db.SaveChangesAsync();
        }

        // 4 more ModuleOccurrences led by Dr. Patel (including 0-session edge case & un-enrolled edge case)
        var webArch = new ModuleOccurrence
        {
            ModuleCode = "55-605501", ModuleTitle = "Web Systems Architecture", AcademicYear = "2026/27", ModuleLeaderId = drPatel.Id
        };
        var secEng = new ModuleOccurrence
        {
            ModuleCode = "55-607710", ModuleTitle = "Secure Software Engineering", AcademicYear = "2026/27", ModuleLeaderId = drPatel.Id
        };
        var cloudNative = new ModuleOccurrence
        {
            ModuleCode = "55-609100", ModuleTitle = "Enterprise Cloud Native", AcademicYear = "2026/27", ModuleLeaderId = drPatel.Id
        };
        var hcd = new ModuleOccurrence
        {
            ModuleCode = "55-603320", ModuleTitle = "Human-Centred Design", AcademicYear = "2026/27", ModuleLeaderId = drPatel.Id
        };
        db.ModuleOccurrences.AddRange(webArch, secEng, cloudNative, hcd);
        await db.SaveChangesAsync();

        var students = await db.Users
            .Where(u => u.Roles.Any(r => r.RoleName == AppRoles.Student))
            .OrderBy(u => u.Id)
            .ToListAsync();
        var alex = students.FirstOrDefault(s => s.Email == "a.taylor@shu.ac.uk");

        var enrolments = new List<Enrolment>();
        foreach (var st in students.Take(22))
        {
            enrolments.Add(new Enrolment { ModuleOccurrenceId = webArch.Id, StudentId = st.Id });
            enrolments.Add(new Enrolment { ModuleOccurrenceId = cloudNative.Id, StudentId = st.Id });
            enrolments.Add(new Enrolment { ModuleOccurrenceId = hcd.Id, StudentId = st.Id });
            // Exclude Alex Taylor from Secure Software Engineering so PIN 512005 tests the "not enrolled" edge case
            if (alex is null || st.Id != alex.Id)
            {
                enrolments.Add(new Enrolment { ModuleOccurrenceId = secEng.Id, StudentId = st.Id });
            }
        }
        db.Enrolments.AddRange(enrolments);
        await db.SaveChangesAsync();

        var currentHour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc);
        var today = now.Date;

        // Multiple live classes at the same time across Ms. Reed, Dr. Patel, and Dr. Chen + upcoming/closed today
        var newSessions = new List<TeachingSession>
        {
            // Ms. Reed today (extra live + upcoming)
            new() { ModuleOccurrenceId = webArch.Id, TutorId = msReed.Id, SessionType = "Lab", Room = "Cantor 9103", StartUtc = currentHour, EndUtc = currentHour.AddHours(2), CheckInPin = "512003" },
            new() { ModuleOccurrenceId = secEng.Id, TutorId = msReed.Id, SessionType = "Sem", Room = "Owen 1018", StartUtc = currentHour.AddHours(3), EndUtc = currentHour.AddHours(4), CheckInPin = "512004" },

            // Dr. Patel today (extra live + closed earlier)
            new() { ModuleOccurrenceId = secEng.Id, TutorId = drPatel.Id, SessionType = "Lec", Room = "Pennine 2012", StartUtc = currentHour, EndUtc = currentHour.AddHours(2), CheckInPin = "512005" },
            new() { ModuleOccurrenceId = cloudNative.Id, TutorId = drPatel.Id, SessionType = "Lec", Room = "Pennine 2010", StartUtc = currentHour.AddHours(-3), EndUtc = currentHour.AddHours(-1), CheckInPin = "512006" },

            // Dr. Chen today (2nd concurrent live Lab for SAAD 55-608809 — multiple tutors assigned to same module!)
            new() { ModuleOccurrenceId = saad.Id, TutorId = drChen.Id, SessionType = "Lab", Room = "Cantor 9106", StartUtc = currentHour, EndUtc = currentHour.AddHours(2), CheckInPin = "512007" },

            // Past sessions for the new modules (hcd intentionally has 0 sessions as a 0-denominator edge case)
            new() { ModuleOccurrenceId = webArch.Id, TutorId = drPatel.Id, SessionType = "Lec", Room = "Owen 1020", StartUtc = today.AddDays(-14).AddHours(10), EndUtc = today.AddDays(-14).AddHours(11), CheckInPin = "520101" },
            new() { ModuleOccurrenceId = webArch.Id, TutorId = msReed.Id, SessionType = "Lab", Room = "Cantor 9103", StartUtc = today.AddDays(-7).AddHours(14), EndUtc = today.AddDays(-7).AddHours(15), CheckInPin = "520102" },
            new() { ModuleOccurrenceId = secEng.Id, TutorId = drPatel.Id, SessionType = "Lec", Room = "Pennine 2012", StartUtc = today.AddDays(-14).AddHours(11), EndUtc = today.AddDays(-14).AddHours(12), CheckInPin = "520201" },
            new() { ModuleOccurrenceId = secEng.Id, TutorId = msReed.Id, SessionType = "Sem", Room = "Owen 1018", StartUtc = today.AddDays(-7).AddHours(11), EndUtc = today.AddDays(-7).AddHours(12), CheckInPin = "520202" },
            new() { ModuleOccurrenceId = cloudNative.Id, TutorId = drPatel.Id, SessionType = "Lec", Room = "Pennine 2010", StartUtc = today.AddDays(-10).AddHours(9), EndUtc = today.AddDays(-10).AddHours(10), CheckInPin = "520301" }
        };
        db.TeachingSessions.AddRange(newSessions);
        await db.SaveChangesAsync();

        // Seed mixed attendance for the past sessions of the new modules
        var pastNew = newSessions.Where(s => s.EndUtc < now).ToList();
        var records = new List<AttendanceRecord>();
        foreach (var sess in pastNew)
        {
            var enrolledIds = enrolments
                .Where(e => e.ModuleOccurrenceId == sess.ModuleOccurrenceId)
                .Select(e => e.StudentId)
                .ToList();

            for (int i = 0; i < enrolledIds.Count; i++)
            {
                var stId = enrolledIds[i];
                var status = (i % 6 == 0) ? AttendanceStatus.Absent
                    : (i % 8 == 0 ? AttendanceStatus.AuthorisedAbsence : AttendanceStatus.Present);
                var note = status == AttendanceStatus.Absent
                    ? "No check-in recorded"
                    : (status == AttendanceStatus.AuthorisedAbsence ? "Override by Dr. Patel — Medical" : $"Checked in via PIN at {sess.StartUtc.AddMinutes(3):HH:mm}");
                records.Add(new AttendanceRecord
                {
                    SessionId = sess.Id,
                    StudentId = stId,
                    Status = status,
                    RecordedAtUtc = status == AttendanceStatus.Absent ? sess.EndUtc : sess.StartUtc.AddMinutes(3),
                    SourceNote = note
                });
            }
        }
        db.AttendanceRecords.AddRange(records);
        await db.SaveChangesAsync();
    }

    private static async Task SeedMoreLedModulesIfNeededAsync(AttendanceDbContext db, DateTime now)
    {
        if (await db.ModuleOccurrences.CountAsync() >= 14)
        {
            return;
        }

        var drPatel = await db.Users.FirstOrDefaultAsync(u => u.Email == "r.patel@shu.ac.uk");
        var msReed = await db.Users.FirstOrDefaultAsync(u => u.Email == "m.reed@shu.ac.uk");
        if (drPatel is null || msReed is null)
        {
            return;
        }

        var defs = new[]
        {
            ("55-601105", "Algorithms & Data Structures"),
            ("55-602240", "Operating Systems & Concurrency"),
            ("55-603410", "Automated Software Testing"),
            ("55-604890", "Mobile Application Design"),
            ("55-606120", "AI & Machine Learning Systems"),
            ("55-607950", "DevOps & Platform Engineering")
        };

        var newMods = new List<ModuleOccurrence>();
        foreach (var (code, title) in defs)
        {
            if (!await db.ModuleOccurrences.AnyAsync(m => m.ModuleCode == code))
            {
                newMods.Add(new ModuleOccurrence
                {
                    ModuleCode = code,
                    ModuleTitle = title,
                    AcademicYear = "2026/27",
                    ModuleLeaderId = drPatel.Id
                });
            }
        }
        if (newMods.Count == 0)
        {
            return;
        }

        db.ModuleOccurrences.AddRange(newMods);
        await db.SaveChangesAsync();

        var students = await db.Users
            .Where(u => u.Roles.Any(r => r.RoleName == AppRoles.Student))
            .OrderBy(u => u.Id)
            .Take(20)
            .ToListAsync();

        var enrolments = new List<Enrolment>();
        var sessions = new List<TeachingSession>();
        var today = now.Date;
        int pin = 600101;

        for (int mIdx = 0; mIdx < newMods.Count; mIdx++)
        {
            var mod = newMods[mIdx];
            foreach (var st in students)
            {
                enrolments.Add(new Enrolment { ModuleOccurrenceId = mod.Id, StudentId = st.Id });
            }

            sessions.Add(new TeachingSession
            {
                ModuleOccurrenceId = mod.Id,
                TutorId = drPatel.Id,
                SessionType = "Lec",
                Room = "Pennine 2010",
                StartUtc = today.AddDays(-14 - mIdx).AddHours(10),
                EndUtc = today.AddDays(-14 - mIdx).AddHours(11),
                CheckInPin = $"{pin++}"
            });
            sessions.Add(new TeachingSession
            {
                ModuleOccurrenceId = mod.Id,
                TutorId = msReed.Id,
                SessionType = "Lab",
                Room = "Cantor 9102",
                StartUtc = today.AddDays(-7 - mIdx).AddHours(14),
                EndUtc = today.AddDays(-7 - mIdx).AddHours(15),
                CheckInPin = $"{pin++}"
            });
        }

        db.Enrolments.AddRange(enrolments);
        db.TeachingSessions.AddRange(sessions);
        await db.SaveChangesAsync();

        var records = new List<AttendanceRecord>();
        for (int sIdx = 0; sIdx < sessions.Count; sIdx++)
        {
            var sess = sessions[sIdx];
            for (int i = 0; i < students.Count; i++)
            {
                var status = (i + sIdx) % 6 == 0 ? AttendanceStatus.Absent
                    : ((i + sIdx) % 9 == 0 ? AttendanceStatus.AuthorisedAbsence : AttendanceStatus.Present);
                records.Add(new AttendanceRecord
                {
                    SessionId = sess.Id,
                    StudentId = students[i].Id,
                    Status = status,
                    RecordedAtUtc = status == AttendanceStatus.Absent ? sess.EndUtc : sess.StartUtc.AddMinutes(3),
                    SourceNote = status == AttendanceStatus.Absent ? "No check-in recorded" : $"Checked in via PIN at {sess.StartUtc.AddMinutes(3):HH:mm}"
                });
            }
        }
        db.AttendanceRecords.AddRange(records);
        await db.SaveChangesAsync();
    }

    private static async Task RefreshDemoTodaySessionsAsync(AttendanceDbContext db, DateTime now)
    {
        var currentHour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc);

        var live = await db.TeachingSessions.FirstOrDefaultAsync(s => s.CheckInPin == "482915");
        if (live is not null)
        {
            live.StartUtc = currentHour;
            live.EndUtc = currentHour.AddHours(2);
        }

        var closed = await db.TeachingSessions.FirstOrDefaultAsync(s => s.CheckInPin == "112233");
        if (closed is not null)
        {
            closed.StartUtc = currentHour.AddHours(-3);
            closed.EndUtc = currentHour.AddHours(-1);
        }

        var upcoming = await db.TeachingSessions.FirstOrDefaultAsync(s => s.CheckInPin == "654321");
        if (upcoming is not null)
        {
            upcoming.StartUtc = currentHour.AddHours(2);
            upcoming.EndUtc = currentHour.AddHours(3);
        }

        var patelLive = await db.TeachingSessions.FirstOrDefaultAsync(s => s.CheckInPin == "512001");
        if (patelLive is not null)
        {
            patelLive.StartUtc = currentHour;
            patelLive.EndUtc = currentHour.AddHours(2);
        }

        var patelUpcoming = await db.TeachingSessions.FirstOrDefaultAsync(s => s.CheckInPin == "512002");
        if (patelUpcoming is not null)
        {
            patelUpcoming.StartUtc = currentHour.AddHours(2);
            patelUpcoming.EndUtc = currentHour.AddHours(3);
        }

        foreach (var pin in new[] { "512003", "512005", "512007" })
        {
            var s = await db.TeachingSessions.FirstOrDefaultAsync(x => x.CheckInPin == pin);
            if (s is not null) { s.StartUtc = currentHour; s.EndUtc = currentHour.AddHours(2); }
        }
        var reedUpcoming2 = await db.TeachingSessions.FirstOrDefaultAsync(x => x.CheckInPin == "512004");
        if (reedUpcoming2 is not null) { reedUpcoming2.StartUtc = currentHour.AddHours(3); reedUpcoming2.EndUtc = currentHour.AddHours(4); }

        var patelClosed = await db.TeachingSessions.FirstOrDefaultAsync(x => x.CheckInPin == "512006");
        if (patelClosed is not null) { patelClosed.StartUtc = currentHour.AddHours(-3); patelClosed.EndUtc = currentHour.AddHours(-1); }

        await db.SaveChangesAsync();
    }
}
