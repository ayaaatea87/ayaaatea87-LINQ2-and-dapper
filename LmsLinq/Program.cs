
using LmsLinq.Data;
using LmsLinq.Models;


var db = LmsDb.CreateSeeded(seed: 42);

// Q01 - Course Designer
Console.WriteLine("\nQ01");
var q01 = db.CourseList
    .Where(c => c.IsActive && c.Department.Code == "AI" && c.CreditHours >= 3)
    .Select(c => new
    {
        c.Code,
        c.Title,
        c.CreditHours,
        PublishedModules = c.Modules.Count(m => m.IsPublished)
    })
    .Where(c => c.PublishedModules >= 1)
    .OrderByDescending(c => c.CreditHours)
    .ThenBy(c => c.Title);

foreach (var item in q01)
    Console.WriteLine($"{item.Code} | {item.Title} | {item.CreditHours} | {item.PublishedModules}");

// Q02 - Head of CS
Console.WriteLine("\nQ02");
var q02 = db.DepartmentList
    .Where(d => d.Code == "CS")
    .SelectMany(d => d.Courses)
    .SelectMany(
        course => course.Sections,
        (course, section) => new { Course = course, Section = section })
    .Where(x => x.Section.Term.TermCode == "2026-SPRING")
    .SelectMany(
        x => x.Section.Instructors,
        (x, assignment) => new
        {
            Instructor = assignment.Instructor,
            Course = x.Course
        })
    .GroupBy(x => x.Instructor)
    .Select(g => new
    {
        Instructor = g.Key,
        Name = g.Key.User.FirstName + " " + g.Key.User.LastName,
        g.Key.AcademicTitle,
        SectionCount = g.Count(),
        CourseCount = g.Select(x => x.Course.Id).Distinct().Count()
    })
    .OrderBy(x => x.Name);

foreach (var item in q02)
    Console.WriteLine($"{item.Name} | {item.AcademicTitle} | {item.SectionCount} | {item.CourseCount}");

// Q03 - Quality Office
Console.WriteLine("\nQ03");
var q03 = db.EnrollmentList
    .Where(e => e.FinalScore.HasValue)
    .GroupBy(e => new
    {
        Term = e.Section.Term,
        Department = e.Section.Course.Department
    })
    .Where(g => g.Count() >= 50)
    .Select(g => new
    {
        Term = g.Key.Term.TermCode,
        TermDate = g.Key.Term.StartDate,
        Department = g.Key.Department.Code,
        Graded = g.Count(),
        Average = g.Average(e => e.FinalScore!.Value)
    })
    .OrderBy(x => x.TermDate)
    .ThenBy(x => x.Department);

foreach (var item in q03)
    Console.WriteLine($"{item.Term} | {item.Department} | {item.Graded} | {item.Average:F2}");

// Q04 - CFO
Console.WriteLine("\nQ04");
var q04Totals = db.InvoiceList
    .AggregateBy(
        i => i.StudentId,
        _ => (InvoiceCount: 0, Owed: 0m),
        (total, invoice) => (
            InvoiceCount: total.InvoiceCount + 1,
            Owed: total.Owed + Math.Max(0m, invoice.TotalAmount - invoice.PaidAmount)));

var q04 = q04Totals
    .Where(x => x.Value.Owed > 15000)
    .Select(x =>
    {
        var student = db.StudentList.First(s => s.Id == x.Key);
        return new
        {
            student.StudentNumber,
            Name = student.User.FirstName + " " + student.User.LastName,
            x.Value.InvoiceCount,
            x.Value.Owed
        };
    })
    .OrderByDescending(x => x.Owed);

foreach (var item in q04)
    Console.WriteLine($"{item.StudentNumber} | {item.Name} | {item.InvoiceCount} | {item.Owed:N0}");

// Q05 - Finance
Console.WriteLine("\nQ05");
var q05 = db.AcademicTermList
    .LeftJoin(
        db.InvoiceList,
        term => term.Id,
        invoice => invoice.TermId,
        (term, invoice) => new { Term = term, Invoice = invoice })
    .GroupBy(x => x.Term)
    .Select(g => new
    {
        Term = g.Key.TermCode,
        TermDate = g.Key.StartDate,
        InvoiceCount = g.Count(x => x.Invoice != null),
        Billed = g.Sum(x => x.Invoice == null ? 0m : x.Invoice.TotalAmount),
        Collected = g.Sum(x => x.Invoice == null ? 0m : x.Invoice.PaidAmount)
    })
    .OrderBy(x => x.TermDate);

foreach (var item in q05)
    Console.WriteLine($"{item.Term} | {item.InvoiceCount} | {item.Billed:N0} | {item.Collected:N0}");

// Q06 - Academic Advisor
Console.WriteLine("\nQ06");
var q06 = db.EnrollmentList
    .Where(e => e.FinalScore.HasValue)
    .GroupBy(e => new { e.StudentId, e.Section.CourseId })
    .SelectMany(g =>
    {
        var attempts = g.OrderBy(e => e.Section.Term.StartDate).ToList();

        return attempts
            .Where(failed => failed.EnrollmentStatus.Code == "FAILED")
            .SelectMany(
                failed => attempts.Where(passed =>
                    passed.EnrollmentStatus.Code == "COMPLETED" &&
                    passed.FinalScore >= passed.Section.Course.PassingScore &&
                    passed.Section.Term.StartDate > failed.Section.Term.StartDate),
                (failed, passed) => new
                {
                    Student = failed.Student,
                    Course = failed.Section.Course,
                    FailedTerm = failed.Section.Term.TermCode,
                    PassedTerm = passed.Section.Term.TermCode,
                    PassingScore = passed.FinalScore!.Value,
                    FailedDate = failed.Section.Term.StartDate,
                    PassedDate = passed.Section.Term.StartDate
                });
    })
    .OrderBy(x => x.Student.StudentNumber)
    .ThenBy(x => x.Course.Code)
    .ThenBy(x => x.PassedDate);

foreach (var item in q06)
    Console.WriteLine($"{item.Student.StudentNumber} | {item.Course.Code} | {item.FailedTerm} | {item.PassedTerm} | {item.PassingScore:F2}");

// Q07 - Academic Advisor
Console.WriteLine("\nQ07");
var q07Membership = db.ProgramMembershipList
    .First(m => m.Student.StudentNumber == "S202000001" && m.IsActive);

var q07CompletedCourseIds = q07Membership.Student.Enrollments
    .Where(e => e.EnrollmentStatus.Code == "COMPLETED" &&
                e.FinalScore.HasValue &&
                e.FinalScore >= e.Section.Course.PassingScore)
    .Select(e => e.Section.CourseId);

var q07 = q07Membership.Program.ProgramCourses
    .Where(pc => pc.IsRequired)
    .ExceptBy(q07CompletedCourseIds, pc => pc.CourseId)
    .OrderBy(pc => pc.RecommendedTerm)
    .ThenBy(pc => pc.Course.Code);

foreach (var item in q07)
    Console.WriteLine($"{item.Course.Code} | {item.Course.Title}");

// Q08 - Registrar
Console.WriteLine("\nQ08");
var q08Section = db.SectionList
    .Where(s => s.Term.TermCode == "2026-SPRING")
    .OrderByDescending(s => s.Enrollments.Count(e => e.EnrollmentStatus.CountsTowardCapacity))
    .First();

var q08Instructors = q08Section.Instructors.Select(x => new
{
    Role = "Instructor",
    Email = x.Instructor.User.Email
});

var q08Students = q08Section.Enrollments
    .Where(e => e.EnrollmentStatus.CountsTowardCapacity)
    .Select(e => new
    {
        Role = "Student",
        Email = e.Student.User.Email
    });

var q08 = q08Instructors
    .UnionBy(q08Students, x => x.Email, StringComparer.OrdinalIgnoreCase);

Console.WriteLine(q08Section.SectionCode);
foreach (var item in q08)
    Console.WriteLine($"{item.Role} | {item.Email}");

// Q09 - Registrar
Console.WriteLine("\nQ09");
var q09PassedLookup = db.EnrollmentList
    .Where(e => e.FinalScore.HasValue &&
                e.FinalScore >= e.Section.Course.PassingScore)
    .ToLookup(e => (e.StudentId, e.Section.CourseId));

var q09 = db.EnrollmentList
    .Where(e => e.Section.Term.TermCode == "2026-SPRING" &&
                e.Section.Course.Department.Code == "CS")
    .SelectMany(e => e.Section.Course.Prerequisites
        .Where(p => !q09PassedLookup[(e.StudentId, p.PrerequisiteCourseId)]
            .Any(old => old.FinalScore >= p.MinimumGradePercent))
        .Select(p => new
        {
            Student = e.Student,
            Course = e.Section.Course,
            Prerequisite = p.PrerequisiteCourse,
            p.MinimumGradePercent
        }))
   .DistinctBy(x => new
   {
       StudentId = x.Student.Id,
       CourseId = x.Course.Id,
       PrerequisiteId = x.Prerequisite.Id
   })
    .OrderBy(x => x.Student.StudentNumber)
    .ThenBy(x => x.Course.Code);

foreach (var item in q09)
    Console.WriteLine($"{item.Student.StudentNumber} | {item.Course.Code} | {item.Prerequisite.Code} | {item.MinimumGradePercent}");

// Q10 - Registrar
Console.WriteLine("\nQ10");
var q10SectionCounts = db.SectionList
    .Where(s => s.Term.TermCode == "2026-SPRING")
    .ToDictionary(
        s => s.Id,
        s => s.Enrollments.Count(e => e.EnrollmentStatus.CountsTowardCapacity));

var q10 = db.SectionList
    .Where(s => s.Term.TermCode == "2026-SPRING")
    .Select(s => new
    {
        Section = s,
        Enrolled = q10SectionCounts[s.Id],
        OverBy = q10SectionCounts[s.Id] - s.Capacity
    })
    .Where(x => x.OverBy > 0)
    .OrderByDescending(x => x.OverBy)
    .ThenBy(x => x.Section.SectionCode);

foreach (var item in q10)
    Console.WriteLine($"{item.Section.SectionCode} | {item.Section.Course.Code} | {item.Section.Capacity} | {item.Enrolled} | {item.OverBy}");

// Q11 - Dean
Console.WriteLine("\nQ11");
var q11Grades = db.EnrollmentList
    .Where(e => e.Section.Term.TermCode == "2025-SPRING" &&
                e.Section.Course.Department.Code == "CS" &&
                e.FinalGrade != null)
    .Select(e => e.FinalGrade!);

var q11Total = q11Grades.Count();
var q11 = q11Grades
    .CountBy(grade => grade)
    .OrderByDescending(x => x.Value)
    .ThenBy(x => x.Key);

foreach (var item in q11)
    Console.WriteLine($"{item.Key} | {item.Value} | {(100.0 * item.Value / q11Total):F1}%");

// Q12 - Program Coordinator
Console.WriteLine("\nQ12");
var q12 = db.ProgramList
    .Where(p => p.IsActive)
    .Select(p => new
    {
        Program = p,
        Courses = p.ProgramCourses
            .Where(pc => pc.IsRequired)
            .OrderBy(pc => pc.RecommendedTerm)
            .ThenBy(pc => pc.Course.Code)
            .Take(5)
            .Select(pc => pc.Course.Code)
            .ToList()
    })
    .Where(x => x.Courses.Count > 0)
    .Select(x => new
    {
        x.Program.Code,
        Path = x.Courses.Aggregate((line, code) => line + " → " + code)
    })
    .OrderBy(x => x.Code);

foreach (var item in q12)
    Console.WriteLine($"{item.Code} | {item.Path}");

// Q13 - Scheduler
Console.WriteLine("\nQ13");
var q13 = db.CourseList
    .Where(c => c.Department.Code == "CS")
    .Select(c => new
    {
        Course = c,
        Sections = c.Sections
            .Where(s => s.Term.TermCode == "2026-SPRING")
            .Select(s => new
            {
                Section = s,
                Count = s.Enrollments.Count(e => e.EnrollmentStatus.CountsTowardCapacity)
            })
            .ToList()
    })
    .Where(x => x.Sections.Count > 1)
    .Select(x => new
    {
        x.Course.Code,
        Busiest = x.Sections.MaxBy(s => s.Count)!,
        Quietest = x.Sections.MinBy(s => s.Count)!
    })
    .OrderBy(x => x.Code);

foreach (var item in q13)
    Console.WriteLine($"{item.Code} | {item.Busiest.Section.SectionCode} | {item.Busiest.Count} | {item.Quietest.Section.SectionCode} | {item.Quietest.Count}");

// Q14 - Exam Office
Console.WriteLine("\nQ14");
var q14Students = db.SectionList
    .Where(s => s.SectionCode == "CS101-T6-S1" && s.Term.TermCode == "2026-SPRING")
    .SelectMany(s => s.Enrollments)
    .Where(e => e.EnrollmentStatus.CountsTowardCapacity)
    .Select(e => e.Student)
    .OrderBy(s => s.User.LastName)
    .ThenBy(s => s.User.FirstName)
    .ToList();

var q14Halls = q14Students.Chunk(40);
var q14HallNumber = 1;

foreach (var hall in q14Halls)
{
    Console.WriteLine(
        $"Hall {q14HallNumber} | {hall.Length} | {hall.First().StudentNumber} | {hall.Last().StudentNumber}");
    q14HallNumber++;
}

// Q15 - Student Affairs
Console.WriteLine("\nQ15");
var q15Ranked = db.StudentList
    .OrderByDescending(s => s.CurrentGpa ?? 0m)
    .ThenBy(s => s.StudentNumber)
    .Index()
    .Select(x => new
    {
        Rank = x.Index + 1,
        Student = x.Item,
        Gpa = x.Item.CurrentGpa ?? 0m
    })
    .ToList();

var q15Page3 = q15Ranked.Skip(20).Take(10);
foreach (var item in q15Page3)
    Console.WriteLine($"{item.Rank} | {item.Student.StudentNumber} | {item.Student.User.FirstName} {item.Student.User.LastName} | {item.Gpa:F2}");

var q15Rank100 = q15Ranked.ElementAtOrDefault(99);
if (q15Rank100 != null)
    Console.WriteLine($"Rank 100 | {q15Rank100.Student.StudentNumber} | {q15Rank100.Student.User.FirstName} {q15Rank100.Student.User.LastName} | {q15Rank100.Gpa:F2}");

// Q16 - Vice President
Console.WriteLine("\nQ16");
var q16MostGradedCourse = db.CourseList
    .Select(c => new
    {
        Course = c,
        GradedCount = c.Sections.SelectMany(s => s.Enrollments).Count(e => e.FinalScore.HasValue)
    })
    .MaxBy(x => x.GradedCount)!;

var q16TermAverages = q16MostGradedCourse.Course.Sections
    .SelectMany(s => s.Enrollments)
    .Where(e => e.FinalScore.HasValue)
    .GroupBy(e => e.Section.Term)
    .Select(g => new
    {
        Term = g.Key,
        Average = g.Average(e => e.FinalScore!.Value)
    })
    .OrderBy(x => x.Term.StartDate)
    .ToList();

var q16LastTerms = q16TermAverages.TakeLast(5).ToList();
var q16 = q16LastTerms
    .Zip(q16LastTerms.Skip(1), (previous, current) => new
    {
        Term = current.Term.TermCode,
        Average = current.Average,
        Change = current.Average - previous.Average
    });

foreach (var item in q16)
    Console.WriteLine($"{q16MostGradedCourse.Course.Code} | {item.Term} | {item.Average:F2} | {item.Change:+0.00;-0.00;0.00}");

// Q17 - Collections
Console.WriteLine("\nQ17");
var q17WalletStudentIds = db.PaymentList
    .Where(p => p.PaymentMethod.Code == "WALLET" && p.PaidAtUtc.HasValue)
    .Select(p => p.Invoice.StudentId)
    .ToHashSet();

var q17 = db.StudentList
    .Where(s => q17WalletStudentIds.Contains(s.Id))
    .Select(s => new
    {
        Student = s,
        OpenInvoices = s.Invoices.Where(i => i.TotalAmount > i.PaidAmount).ToList()
    })
    .Where(x => x.OpenInvoices.Count > 0)
    .Select(x => new
    {
        x.Student.StudentNumber,
        Name = x.Student.User.FirstName + " " + x.Student.User.LastName,
        InvoiceCount = x.OpenInvoices.Count,
        Remaining = x.OpenInvoices.Sum(i => i.TotalAmount - i.PaidAmount)
    })
    .OrderByDescending(x => x.Remaining);

foreach (var item in q17)
    Console.WriteLine($"{item.StudentNumber} | {item.Name} | {item.InvoiceCount} | {item.Remaining:N0}");

// Q18 - Student Success
Console.WriteLine("\nQ18");
var q18 = db.EnrollmentList
    .OrderByDescending(e => e.EnrolledAtUtc)
    .DistinctBy(e => e.StudentId)
    .Where(e => e.EnrollmentStatus.Code == "DROPPED" ||
                e.EnrollmentStatus.Code == "WITHDRAWN")
    .OrderBy(e => e.Student.StudentNumber);

foreach (var item in q18)
    Console.WriteLine($"{item.Student.StudentNumber} | {item.Section.Course.Code} | {item.EnrollmentStatus.Name} | {DateOnly.FromDateTime(item.EnrolledAtUtc):yyyy-MM-dd}");

// Q19 - Exam Committee
Console.WriteLine("\nQ19");
var q19 = db.AttemptAnswerList
    .Where(a => a.Question.QuestionType == 1)
    .GroupBy(a => a.Question)
    .Select(g => new
    {
        Question = g.Key,
        AnswerCount = g.Count(),
        CorrectCount = g.Count(a => a.SelectedChoice != null && a.SelectedChoice.IsCorrect),
        CorrectPercent = 100.0 * g.Count(a => a.SelectedChoice != null && a.SelectedChoice.IsCorrect) / g.Count()
    })
    .Where(x => x.AnswerCount >= 50)
    .OrderBy(x => x.CorrectPercent)
    .Take(10);

foreach (var item in q19)
{
    var prompt = item.Question.Prompt.Length > 35
        ? item.Question.Prompt[..35] + "…"
        : item.Question.Prompt;

    Console.WriteLine($"{item.Question.Id} | [{item.Question.Course.Code}] {prompt} | {item.AnswerCount} | {item.CorrectPercent:F1}%");
}

// Q20 - Academic Advisor
Console.WriteLine("\nQ20");
var q20 = db.ProgramList
    .Where(p => p.IsActive)
    .SelectMany(p => p.Memberships.Where(m => m.IsActive),
        (program, membership) => new { Program = program, Student = membership.Student })
    .Select(x => new
    {
        x.Program,
        x.Student,
        FirstTermCourses = x.Program.ProgramCourses
            .Where(pc => pc.IsRequired && pc.RecommendedTerm == 1)
            .ToList()
    })
    .Where(x => x.FirstTermCourses.Count > 0 &&
        x.FirstTermCourses.All(pc =>
            x.Student.Enrollments.Any(e =>
                e.Section.CourseId == pc.CourseId &&
                e.EnrollmentStatus.Code == "COMPLETED" &&
                e.FinalScore.HasValue &&
                e.FinalScore >= e.Section.Course.PassingScore)))
    .Select(x => new
    {
        ProgramCode = x.Program.Code,
        x.Student.StudentNumber,
        Name = x.Student.User.FirstName + " " + x.Student.User.LastName,
        CourseCount = x.FirstTermCourses.Count
    })
    .OrderBy(x => x.ProgramCode)
    .ThenBy(x => x.StudentNumber);

foreach (var item in q20)
    Console.WriteLine($"{item.ProgramCode} | {item.StudentNumber} | {item.Name} | {item.CourseCount}");

Console.ReadKey();