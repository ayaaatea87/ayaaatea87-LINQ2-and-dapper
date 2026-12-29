
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using ClosedXML.Excel;
using System.Diagnostics;
using System.Globalization;
using System.Data;

class Program
{
    static async Task Main()
    {
        var configuration = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json")
            .Build();

        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Console.WriteLine("Connection string not found.");
            return;
        }

        // Initialize RepoDb for SQL Server.
        RepoDb.SqlServerBootstrap.Initialize();

        using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        Console.WriteLine("Connected Successfully!");

       await D01(connection);
        await D02(connection);
       await D03(connection);
        await D04(connection);
        await D05(connection);
        await D06(connection);
        await D07(connection);
        await D08(connection);
        await D09(connection);
        await D10(connection);
        await B01(connection);

       Console.ReadLine();
    }

    // =========================
    // D01 - Catalog Page
    // =========================

    static async Task D01(SqlConnection connection)
    {
        Console.WriteLine("\n========== D01 ==========");

        string departmentCode = "CS";
        string titleText = "data";
        decimal minimumHours = 3;

        await ShowCourses(connection, 1,
            departmentCode, titleText, minimumHours);

        await ShowCourses(connection, 2,
            null, null, null);
    }

    static async Task ShowCourses(
        SqlConnection connection,
        int page,
        string? departmentCode,
        string? titleText,
        decimal? minimumHours)
    {
        var parameters = new DynamicParameters();

        string sql = """
            SELECT
                c.Code,
                c.Title,
                c.CreditHours,
                d.Name AS DepartmentName
            FROM academic.Courses c
            INNER JOIN academic.Departments d
                ON c.DepartmentId = d.Id
            WHERE 1 = 1
            """;

        if (!string.IsNullOrWhiteSpace(departmentCode))
        {
            sql += " AND d.Code = @DepartmentCode";
            parameters.Add("DepartmentCode", departmentCode);
        }

        if (!string.IsNullOrWhiteSpace(titleText))
        {
            sql += " AND c.Title LIKE @TitleText";
            parameters.Add("TitleText", "%" + titleText + "%");
        }

        if (minimumHours.HasValue)
        {
            sql += " AND c.CreditHours >= @MinimumHours ";
            parameters.Add("MinimumHours", minimumHours.Value);
        }

        sql += @"
    ORDER BY c.Title
    OFFSET @Offset ROWS
    FETCH NEXT @PageSize ROWS ONLY;
";

        parameters.Add("Offset", (page - 1) * 10);
        parameters.Add("PageSize", 10);

        var courses = await connection.QueryAsync<CourseRow>(
            sql, parameters);

        Console.WriteLine($"\nPage {page}");
        Console.WriteLine("Code | Title | Hours | Department");

        foreach (var course in courses)
        {
            Console.WriteLine(
                $"{course.Code} | {course.Title} | " +
                $"{course.CreditHours} | {course.DepartmentName}");
        }
    }
       
        // D02 - Login Screen
       

        static async Task D02(SqlConnection connection)
    {
        Console.WriteLine("\n========== D02 ==========");

        string? existingEmail =
            await connection.QueryFirstOrDefaultAsync<string>(
                """
                SELECT TOP 1 Email
                FROM [identity].[Users]
                WHERE IsDeleted = 0
                ORDER BY Id
                """);

        if (existingEmail == null)
        {
            Console.WriteLine("No user found to test.");
            return;
        }

        await Login(connection, existingEmail);

        await Login(connection, "ghost@simulation.academy");
    }

    static async Task Login(SqlConnection connection, string email)
    {
        var user = await connection.QuerySingleOrDefaultAsync<LoginUser>(
            """
            SELECT Id, FirstName, Status
            FROM [identity].[Users]
            WHERE Email = @Email
              AND IsDeleted = 0
            """,
            new { Email = email });

        if (user == null)
            Console.WriteLine("wrong e-mail or password");
        else
            Console.WriteLine($"welcome {user.FirstName}");
    }

    // D03 - Registrar
 

    static async Task D03(SqlConnection connection)
    {
        Console.WriteLine("\n========== D03 ==========");

        var course = await connection.QueryFirstOrDefaultAsync<CourseRow>(
            """
            SELECT
                Code,
                Title,
                CreditHours
            FROM academic.Courses
            WHERE Code = @Code
            """,
            new { Code = "CS999" });

        int courseId;

        if (course == null)
        {
            int departmentId =
                await connection.QuerySingleAsync<int>(
                    """
                    SELECT Id
                    FROM academic.Departments
                    WHERE Code = @Code
                    """,
                    new { Code = "CS" });

            courseId = await connection.ExecuteScalarAsync<int>(
                """
                INSERT INTO academic.Courses
                (
                    DepartmentId,
                    Code,
                    Title,
                    CreditHours,
                    PassingScore,
                    IsActive,
                    CreatedAtUtc,
                    Price
                )
                OUTPUT INSERTED.Id
                VALUES
                (
                    @DepartmentId,
                    @Code,
                    @Title,
                    @CreditHours,
                    @PassingScore,
                    1,
                    SYSUTCDATETIME(),
                    @Price
                )
                """,
                new
                {
                    DepartmentId = departmentId,
                    Code = "CS999",
                    Title = "Cloud Security",
                    CreditHours = 3,
                    PassingScore = 60,
                    Price = 0
                });

            Console.WriteLine($"created CS999, Id {courseId}");
        }
        else
        {
            courseId = await connection.QuerySingleAsync<int>(
                """
                SELECT Id
                FROM academic.Courses
                WHERE Code = @Code
                """,
                new { Code = "CS999" });

            Console.WriteLine($"CS999 already exists (Id {courseId})");
        }

        int updated = await connection.ExecuteAsync(
            """
            UPDATE academic.Courses
            SET Title = @Title,
                CreditHours = @Hours
            WHERE Id = @Id
              AND (Title <> @Title OR CreditHours <> @Hours)
            """,
            new
            {
                Id = courseId,
                Title = "Cloud Security Engineering",
                Hours = 4
            });

        Console.WriteLine(
            updated == 0
                ? "0 rows updated: already up to date"
                : $"{updated} row updated");

        var verified = await connection.QuerySingleAsync<CourseRow>(
            """
            SELECT Code, Title, CreditHours
            FROM academic.Courses
            WHERE Id = @Id
            """,
            new { Id = courseId });

        Console.WriteLine(
            $"{verified.Code} | {verified.Title} | {verified.CreditHours} h");
    }


    // D04 - Dean Dashboard
  

    static async Task D04(SqlConnection connection)
    {
        Console.WriteLine("\n========== D04 ==========");

        var dashboard = await connection.QuerySingleAsync<Dashboard>(
            """
            SELECT
                (
                    SELECT COUNT(*)
                    FROM [identity].[StudentProfiles] sp
                    INNER JOIN [identity].[Users] u ON sp.UserId = u.Id
                    WHERE u.Status = @ActiveStatus
                      AND u.IsDeleted = 0
                ) AS ActiveStudents,

                (
                    SELECT COUNT(*)
                    FROM delivery.Sections s
                    WHERE s.TermId =
                    (
                        SELECT TOP 1 Id
                        FROM delivery.AcademicTerms
                        WHERE Status = @TermStatus
                        ORDER BY AcademicYear DESC, StartDate DESC
                    )
                    AND s.Status = @OpenStatus
                ) AS OpenSections,

                (
                    SELECT COUNT(*)
                    FROM finance.Invoices
                    WHERE TotalAmount > PaidAmount
                ) AS UnpaidInvoices
            """,
            new
            {
                ActiveStatus = 1,
                TermStatus = 1,
                OpenStatus = 1
            });

        Console.WriteLine(
            $"Active Students: {dashboard.ActiveStudents} | " +
            $"Open Sections: {dashboard.OpenSections} | " +
            $"Unpaid Invoices: {dashboard.UnpaidInvoices}");
    }

    // D05 - Scheduler (N+1)
   

    static async Task D05(SqlConnection connection)
    {
        Console.WriteLine("\n========== D05 ==========");

        int currentTermId = await GetCurrentTermId(connection);

        // OLD VERSION: N+1 problem.

        var stopwatch = Stopwatch.StartNew();

        var sections = await connection.QueryAsync<SectionRow>(
            """
            SELECT Id, CourseId, TermId, SectionCode
            FROM delivery.Sections
            WHERE TermId = @TermId
            """,
            new { TermId = currentTermId });

        foreach (var section in sections)
        {
            var course = await connection.QueryFirstAsync<CourseRow>(
                """
                SELECT Code, Title
                FROM academic.Courses
                WHERE Id = @Id
                """,
                new { Id = section.CourseId });

            int students = await connection.ExecuteScalarAsync<int>(
                """
                SELECT COUNT(*)
                FROM delivery.Enrollments
                WHERE SectionId = @Id
                """,
                new { Id = section.Id });

            Console.WriteLine(
                $"{section.SectionCode} | {course.Code} | " +
                $"{course.Title} | {students}");
        }

        stopwatch.Stop();
        Console.WriteLine($"Old version took {stopwatch.ElapsedMilliseconds} ms");

        // NEW VERSION: One JOIN query.

        stopwatch.Restart();

        var newRows = await connection.QueryAsync<SectionListRow>(
            """
            SELECT
                s.SectionCode,
                c.Code,
                c.Title,
                COUNT(e.Id) AS Students
            FROM delivery.Sections s
            INNER JOIN academic.Courses c ON s.CourseId = c.Id
            LEFT JOIN delivery.Enrollments e ON s.Id = e.SectionId
            WHERE s.TermId = @TermId
            GROUP BY s.SectionCode, c.Code, c.Title
            """,
            new { TermId = currentTermId });

        foreach (var row in newRows)
        {
            Console.WriteLine(
                $"{row.SectionCode} | {row.Code} | " +
                $"{row.Title} | {row.Students}");
        }

        stopwatch.Stop();
        Console.WriteLine($"New version took {stopwatch.ElapsedMilliseconds} ms");
    }


    // D06 - Multi Mapping
 

    static async Task D06(SqlConnection connection)
    {
        Console.WriteLine("\n========== D06 ==========");

        int currentTermId = await GetCurrentTermId(connection);

        var sql = """
            SELECT
                s.Id,
                s.CourseId,
                s.TermId,
                s.SectionCode,
                s.Capacity,
                s.Status,

                c.Id,
                c.DepartmentId,
                c.Code,
                c.Title,
                c.CreditHours,
                c.PassingScore,
                c.IsActive
            FROM delivery.Sections s
            INNER JOIN academic.Courses c ON s.CourseId = c.Id
            WHERE s.TermId = @TermId
            """;

        var sections = await connection.QueryAsync<
            SectionWithCourse,
            CourseInfo,
            SectionWithCourse>(
            sql,
            (section, course) =>
            {
                section.Course = course;
                return section;
            },
            new { TermId = currentTermId });

        foreach (var section in sections)
        {
            Console.WriteLine(
                $"{section.SectionCode} -> {section.Course?.Title}");
        }
    }


    // D07 - Collections


    static async Task D07(SqlConnection connection)
    {
        Console.WriteLine("\n========== D07 ==========");

        int currentTermId = await GetCurrentTermId(connection);

        var sql = """
            SELECT TOP 10
                i.Id,
                i.InvoiceNumber,
                i.StudentId,
                i.TermId,
                i.TotalAmount,
                i.PaidAmount,

                sp.StudentNumber,
                sp.UserId,
                sp.CurrentGpa,

                u.FirstName,
                u.LastName,
                u.Email
            FROM finance.Invoices i
            INNER JOIN [identity].[StudentProfiles] sp
                ON i.StudentId = sp.Id
            INNER JOIN [identity].[Users] u
                ON sp.UserId = u.Id
            WHERE i.TermId = @TermId
              AND i.TotalAmount > i.PaidAmount
            ORDER BY (i.TotalAmount - i.PaidAmount) DESC
            """;

        var invoices = await connection.QueryAsync<
            InvoiceInfo,
            StudentInfo,
            UserInfo,
            InvoiceInfo>(
            sql,
            (invoice, student, user) =>
            {
                student.User = user;
                invoice.Student = student;
                return invoice;
            },
            new { TermId = currentTermId },
            splitOn: "StudentNumber,FirstName",
            commandTimeout: 120);

        Console.WriteLine(
            "Invoice | Student Number | Student Name | Email | Remaining");

        foreach (var invoice in invoices)
        {
            Console.WriteLine(
                $"{invoice.InvoiceNumber} | " +
                $"{invoice.Student?.StudentNumber} | " +
                $"{invoice.Student?.User?.FirstName} " +
                $"{invoice.Student?.User?.LastName} | " +
                $"{invoice.Student?.User?.Email} | " +
                $"{invoice.TotalAmount - invoice.PaidAmount}");
        }
    }


    // D08 - Cashier Transaction


    static async Task D08(SqlConnection connection)
    {
        Console.WriteLine("\n========== D08 ==========");

        var invoice = await connection.QueryFirstOrDefaultAsync<InvoiceInfo>(
            """
            SELECT TOP 1
                Id,
                InvoiceNumber,
                TotalAmount,
                PaidAmount
            FROM finance.Invoices
            WHERE TotalAmount > PaidAmount
            ORDER BY CreatedAtUtc
            """);

        if (invoice == null)
        {
            Console.WriteLine("No unpaid invoice found.");
            return;
        }

        long? cashierId = await connection.QuerySingleOrDefaultAsync<long?>(
            """
            SELECT TOP 1 Id
            FROM [identity].[Users]
            WHERE Email LIKE @Email
              AND IsDeleted = 0
            ORDER BY Id
            """,
            new { Email = "staff%" });
        if (cashierId == null)
        {
            Console.WriteLine("No cashier found in database.");
            return;
        }
        byte? cashMethodId = await connection.QuerySingleOrDefaultAsync<byte?>(
            """
               SELECT Id
                FROM ref.PaymentMethods
                  WHERE Code = @Code
            """,
            new { Code = "CASH" });

        if (cashMethodId == null)
        {
            Console.WriteLine("CASH payment method not found.");
            return;
        }

        decimal remaining = invoice.TotalAmount - invoice.PaidAmount;

        // First try: pay 500.
        if (remaining >= 500)
        {
            long paymentId = await TryPayment(
                connection, invoice.Id, 500,
                cashMethodId.Value, cashierId.Value);

            Console.WriteLine(
                $"pay 500 payment {paymentId} recorded, " +
                $"remaining {remaining - 500} EGP");

            remaining -= 500;
        }

        // Second try: more than the remaining amount.
        long rolledBackPayment = await TryPayment(
            connection, invoice.Id, remaining + 1,
            cashMethodId.Value, cashierId.Value);

        if (rolledBackPayment == 0)
        {
            long paymentCount =
                await connection.ExecuteScalarAsync<long>(
                    """
                    SELECT COUNT(*)
                    FROM finance.Payments
                    WHERE InvoiceId = @InvoiceId
                    """,
                    new { InvoiceId = invoice.Id });

            Console.WriteLine(
                "pay too much rolled back: payment is more than " +
                $"the remaining amount (payments still {paymentCount})");
        }

        // Third try: zero amount.
        await TryPayment(
            connection, invoice.Id, 0,
            cashMethodId.Value, cashierId.Value);

        // Fourth try: pay exactly what remains.
        if (remaining > 0)
        {
            long finalPayment = await TryPayment(
                connection, invoice.Id, remaining,
                cashMethodId.Value, cashierId.Value);

            if (finalPayment > 0)
            {
                Console.WriteLine(
                    $"pay the rest payment {finalPayment} recorded, " +
                    $"invoice {invoice.InvoiceNumber} is fully paid");
            }
        }
    }

    static async Task<long> TryPayment(
        SqlConnection connection,
        long invoiceId,
        decimal amount,
        byte paymentMethodId,
      long cashierId)
    {
        if (amount <= 0)
        {
            Console.WriteLine("pay 0 rejected: amount must be more than 0");
            return 0;
        }

        using var transaction = connection.BeginTransaction();

        try
        {
            long paymentId = await connection.ExecuteScalarAsync<long>(
                """
                INSERT INTO finance.Payments
                (
                    InvoiceId,
                    PaymentMethodId,
                    Amount,
                    CurrencyCode,
                    ExternalReference,
                    PaidAtUtc,
                    CreatedByUserId,
                    CreatedAtUtc,
                    Kind,
                    Status
                )
                OUTPUT INSERTED.Id
                VALUES
                (
                    @InvoiceId,
                    @PaymentMethodId,
                    @Amount,
                    @CurrencyCode,
                    @ExternalReference,
                    SYSUTCDATETIME(),
                    @CreatedByUserId,
                    SYSUTCDATETIME(),
                    @Kind,
                    @Status
                )
                """,
                new
                {
                    InvoiceId = invoiceId,
                    PaymentMethodId = paymentMethodId,
                    Amount = amount,
                    CurrencyCode = "EGP",
                    ExternalReference = (string?)null,
                    CreatedByUserId = cashierId,
                    Kind = (byte)1,
                    Status = (byte)2
                },
                transaction);

            int updated = await connection.ExecuteAsync(
                """
                UPDATE finance.Invoices
                SET PaidAmount = PaidAmount + @Amount
                WHERE Id = @Id
                  AND TotalAmount - PaidAmount >= @Amount
                """,
                new { Id = invoiceId, Amount = amount },
                transaction);

            if (updated == 0)
            {
                transaction.Rollback();
                return 0;
            }

            decimal left = await connection.ExecuteScalarAsync<decimal>(
                """
                SELECT TotalAmount - PaidAmount
                FROM finance.Invoices
                WHERE Id = @Id
                """,
                new { Id = invoiceId },
                transaction);

            if (left == 0)
            {
                await connection.ExecuteAsync(
                    """
                    UPDATE finance.Invoices
                    SET Status = @PaidStatus
                    WHERE Id = @Id
                    """,
                    new { Id = invoiceId, PaidStatus = (byte)3 },
                    transaction);
            }

            transaction.Commit();
            return paymentId;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    // D09 - Quality Office


    static async Task D09(SqlConnection connection)
    {
        Console.WriteLine("\n========== D09 ==========");

        var rows = await connection.QueryAsync<TermStats>(
            """
            SELECT
                t.TermCode,

                COUNT(e.Id) AS Enrolled,

                SUM(CASE
                    WHEN es.Code = @Completed THEN 1
                    ELSE 0
                END) AS Completed,

                SUM(CASE
                    WHEN es.Code = @Failed THEN 1
                    ELSE 0
                END) AS Failed,

                AVG(e.FinalScore) AS AverageScore

            FROM delivery.Enrollments e
            INNER JOIN delivery.Sections s
                ON e.SectionId = s.Id
            INNER JOIN delivery.AcademicTerms t
                ON s.TermId = t.Id
            INNER JOIN academic.Courses c
                ON s.CourseId = c.Id
            INNER JOIN ref.EnrollmentStatuses es
                ON e.EnrollmentStatusId = es.Id

            WHERE c.Code = @CourseCode

            GROUP BY t.TermCode

            HAVING COUNT(e.Id) >= @MinimumCount

            ORDER BY t.TermCode
            """,
            new
            {
                CourseCode = "CS101",
                Completed = "COMPLETED",
                Failed = "FAILED",
                MinimumCount = 20
            });

        Console.WriteLine(
            "Term | Enrolled | Completed | Failed | Average Score");

        foreach (var row in rows)
        {
            Console.WriteLine(
                $"{row.TermCode} | {row.Enrolled} | " +
                $"{row.Completed} | {row.Failed} | {row.AverageScore:F2}");
        }
    }


    // D10 - Catalog Bulk Update


    static async Task D10(SqlConnection connection)
    {
        Console.WriteLine("\n========== D10 ==========");

        string[] codes = { "CS999", "OLD101", "OLD102" };

        int firstRun = await RetireCourses(connection, codes);
        Console.WriteLine($"first: {firstRun} course(s) retired");

        int secondRun = await RetireCourses(connection, codes);
        Console.WriteLine($"second: {secondRun} course(s) retired");
    }

    static async Task<int> RetireCourses(
        SqlConnection connection,
        string[] codes)
    {
        return await connection.ExecuteAsync(
            """
            UPDATE academic.Courses
            SET IsActive = 0
            WHERE Code IN @Codes
              AND IsActive = 1
            """,
            new { Codes = codes });
    }


    // B01 - Registrar Bulk Update
 

    static async Task B01(SqlConnection connection)
    {
        Console.WriteLine("\n========== B01 ==========");

        string excelPath = FindExcelFile();

        using var workbook = new XLWorkbook(excelPath);
        var worksheet = workbook.Worksheet("Students");

        // Load all students once.
        var existingStudents =
            (await connection.QueryAsync<ExistingStudent>(
                """
                SELECT StudentNumber, CurrentGpa
                FROM [identity].[StudentProfiles]
                """)).ToList();

        Console.WriteLine("\n--- Database Sample ---");

        foreach (var student in existingStudents.Take(5))
        {
            Console.WriteLine(
                $"DB StudentNumber: [{student.StudentNumber}]");
        }

        Console.WriteLine("\n--- Excel Sample ---");

        foreach (var row in worksheet.RowsUsed().Skip(1).Take(5))
        {
            Console.WriteLine(
                $"Excel StudentNumber: [{row.Cell(1).GetFormattedString()}]");
        }

        var currentGpaByNumber = existingStudents
            .ToDictionary(
                student => student.StudentNumber.Trim(),
                student => student.CurrentGpa,
                StringComparer.OrdinalIgnoreCase);

        var studentNumbers = currentGpaByNumber.Keys
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Last valid row wins
        var updates = new Dictionary<string, StudentUpdate>(
            StringComparer.OrdinalIgnoreCase);

        int rowsInFile = 0;
        int rejected = 0;
        int unknownStudents = 0;
        int invalidGpaCount = 0;
        int duplicatesRemoved = 0;

        foreach (var row in worksheet.RowsUsed().Skip(1))
        {
            rowsInFile++;

            int excelRow = row.RowNumber();

            string studentNumber =
                row.Cell(1).GetString().Trim();

            string gpaText =
                row.Cell(2).GetFormattedString().Trim();

            string phone =
                row.Cell(3).GetString().Trim();

            decimal? newGpa = null;

            // Validate GPA if it is not empty.
            if (!string.IsNullOrWhiteSpace(gpaText))
            {
                bool validGpa = decimal.TryParse(
                    gpaText,
                    NumberStyles.Number,
                    CultureInfo.InvariantCulture,
                    out decimal parsedGpa);

                if (!validGpa || parsedGpa < 0 || parsedGpa > 4)
                {
                    rejected++;
                    invalidGpaCount++;

                    Console.WriteLine(
                        $"Rejected Excel row {excelRow}: invalid GPA");

                    continue;
                }

                newGpa = parsedGpa;
            }

            // Reject unknown students.
            if (!studentNumbers.Contains(studentNumber))
            {
                rejected++;
                unknownStudents++;

                Console.WriteLine(
                    $"Rejected Excel row {excelRow}: unknown student number");

                continue;
            }

            // Empty GPA means keep the current GPA
            if (!newGpa.HasValue)
            {
                newGpa = currentGpaByNumber[studentNumber];
            }

            // Empty phone means NULL
            string? newPhone =
                string.IsNullOrWhiteSpace(phone) ? null : phone;

            if (updates.ContainsKey(studentNumber))
            {
                duplicatesRemoved++;
            }

            updates[studentNumber] = new StudentUpdate
            {
                StudentNumber = studentNumber,
                CurrentGpa = newGpa,
                EmergencyContactPhone = newPhone
            };
        }

        var updateList = updates.Values.ToList();

        Console.WriteLine($"\nRows in file: {rowsInFile}");
        Console.WriteLine(
            $"Rejected: {rejected} ({unknownStudents} unknown student number, {invalidGpaCount} invalid GPA)");
        Console.WriteLine($"Duplicates removed: {duplicatesRemoved}");
        Console.WriteLine($"Sent to database: {updateList.Count}");

        if (updateList.Count == 0)
        {
            Console.WriteLine("No valid updates to send.");
            return;
        }

        // Convert the list to DataTable.
        var dataTable = new DataTable();

        dataTable.Columns.Add("StudentNumber", typeof(string));
        dataTable.Columns.Add("CurrentGpa", typeof(decimal));
        dataTable.Columns.Add("EmergencyContactPhone", typeof(string));

        foreach (var update in updateList)
        {
            dataTable.Rows.Add(
                update.StudentNumber,
                update.CurrentGpa.HasValue
                    ? update.CurrentGpa.Value
                    : DBNull.Value,
                update.EmergencyContactPhone == null
                    ? DBNull.Value
                    : update.EmergencyContactPhone);
        }

        // One bulk update inside one transaction.
        using var transaction = connection.BeginTransaction();

        try
        {
            int updated =
                await RepoDb.SqlConnectionExtension.BulkUpdateAsync(
                    connection,
                    "[identity].[StudentProfiles]",
                    dataTable,
                    qualifiers: RepoDb.Field.From("StudentNumber"),
                    transaction: transaction);

            transaction.Commit();

            Console.WriteLine($"Updated in database: {updated}");
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

 
    // Find Excel File


    static string FindExcelFile()
    {
        string[] possiblePaths =
        {
            Path.Combine(
                Directory.GetCurrentDirectory(),
                "LmsLinq",
                "student-updates.xlsx"),

            Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..", "..",
                "LmsLinq",
                "student-updates.xlsx")),

            Path.Combine(
                Directory.GetCurrentDirectory(),
                "student-updates.xlsx")
        };

        foreach (string path in possiblePaths)
        {
            if (File.Exists(path))
                return path;
        }

        throw new FileNotFoundException(
            "student-updates.xlsx was not found. " +
            "Put it inside the LmsLinq folder.");
    }


    // Shared Helper
 

    static async Task<int> GetCurrentTermId(
        SqlConnection connection)
    {
        return await connection.QuerySingleAsync<int>(
            """
            SELECT TOP 1 Id
            FROM delivery.AcademicTerms
            WHERE Status = @Status
            ORDER BY AcademicYear DESC, StartDate DESC, Id DESC
            """,
            new { Status = 1 });
    }

  
}


// Classes


class CourseRow
{
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public decimal CreditHours { get; set; }
    public string DepartmentName { get; set; } = "";
}

class LoginUser
{
    public long Id { get; set; }
    public string FirstName { get; set; } = "";
    public byte Status { get; set; }
}

class Dashboard
{
    public int ActiveStudents { get; set; }
    public int OpenSections { get; set; }
    public int UnpaidInvoices { get; set; }
}

class SectionRow
{
    public long Id { get; set; }
    public int CourseId { get; set; }
    public int TermId { get; set; }
    public string SectionCode { get; set; } = "";
}

class SectionListRow
{
    public string SectionCode { get; set; } = "";
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public int Students { get; set; }
}

class SectionWithCourse
{
    public long Id { get; set; }
    public int CourseId { get; set; }
    public int TermId { get; set; }
    public string SectionCode { get; set; } = "";
    public short Capacity { get; set; }
    public byte Status { get; set; }
    public CourseInfo? Course { get; set; }
}

class CourseInfo
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public decimal CreditHours { get; set; }
    public decimal PassingScore { get; set; }
    public bool IsActive { get; set; }
}

class InvoiceInfo
{
    public long Id { get; set; }
    public string InvoiceNumber { get; set; } = "";
    public long StudentId { get; set; }
    public int TermId { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public StudentInfo? Student { get; set; }
}

class StudentInfo
{
    public string StudentNumber { get; set; } = "";
    public long UserId { get; set; }
    public decimal? CurrentGpa { get; set; }
    public UserInfo? User { get; set; }
}

class UserInfo
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
}

class TermStats
{
    public string TermCode { get; set; } = "";
    public int Enrolled { get; set; }
    public int Completed { get; set; }
    public int Failed { get; set; }
    public decimal? AverageScore { get; set; }
}

class ExistingStudent
{
    public string StudentNumber { get; set; } = "";
    public decimal? CurrentGpa { get; set; }
}

class StudentUpdate
{
    public string StudentNumber { get; set; } = "";
    public decimal? CurrentGpa { get; set; }
    public string? EmergencyContactPhone { get; set; }
}
