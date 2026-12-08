using System.Text;
using ClosedXML.Excel;
using DemoMVC.Controllers;
using DemoMVC.Data;
using DemoMVC.Models.Entities;
using DemoMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DemoMVC.Tests;

public sealed class DataImportTests
{
    [Fact]
    public async Task CsvAppendGeneratesStudentCodeAndKeepsExistingRows()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        const string csv =
            "StudentCode,FullName,FacultyId\r\n,\"New, Student\",F1\r\n";

        var preview = await environment.PreviewAsync("Students", "students.csv", csv);
        var result = await environment.Service.CommitAsync(
            "test-user",
            preview.Token,
            DataImportWriteMode.Append);

        Assert.Equal(1, result.RowCount);
        var students = await environment.Context.Students
            .OrderBy(student => student.StudentCode)
            .ToListAsync();
        Assert.Equal(2, students.Count);
        Assert.Equal("2821050002", students[1].StudentCode);
        Assert.Equal("New, Student", students[1].FullName);
    }

    [Fact]
    public async Task OverwriteReplacesOnlyTheSelectedStudentTable()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        const string csv =
            "StudentCode,FullName,FacultyId\r\nSTU0002,Replacement,F1\r\n";

        var preview = await environment.PreviewAsync("Students", "students.csv", csv);
        await environment.Service.CommitAsync(
            "test-user",
            preview.Token,
            DataImportWriteMode.Overwrite);

        var students = await environment.Context.Students.ToListAsync();
        Assert.Single(students);
        Assert.Equal("STU0002", students[0].StudentCode);
        Assert.Equal("Replacement", students[0].FullName);
        Assert.Equal(2, await environment.Context.Faculties.CountAsync());
        Assert.Equal(2, await environment.Context.Roles.CountAsync());
    }

    [Fact]
    public async Task OverwriteRejectsRemovingFacultyReferencedByStudent()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        const string csv = "FacultyId,FacultyName\r\nF2,Other faculty\r\n";

        var preview = await environment.PreviewAsync("Faculties", "faculties.csv", csv);
        var exception = await Assert.ThrowsAsync<DataImportException>(() =>
            environment.Service.CommitAsync(
                "test-user",
                preview.Token,
                DataImportWriteMode.Overwrite));

        Assert.Contains("F1", exception.Message, StringComparison.Ordinal);
        Assert.Equal(2, await environment.Context.Faculties.CountAsync());
        Assert.Equal("Faculty one", await environment.Context.Faculties
            .Where(faculty => faculty.FacultyId == "F1")
            .Select(faculty => faculty.FacultyName)
            .SingleAsync());
        Assert.Single(await environment.Context.Students.ToListAsync());
    }

    [Fact]
    public async Task DatabaseWriteFailureRollsBackOverwrite()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        await environment.Context.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER RejectImportedStudent BEFORE INSERT ON Students "
            + "WHEN NEW.StudentCode = 'FAIL001' "
            + "BEGIN SELECT RAISE(ABORT, 'test failure'); END;");
        const string csv =
            "StudentCode,FullName,FacultyId\r\nFAIL001,Rejected,F1\r\n";
        var preview = await environment.PreviewAsync("Students", "students.csv", csv);

        var exception = await Assert.ThrowsAsync<DataImportException>(() =>
            environment.Service.CommitAsync(
                "test-user",
                preview.Token,
                DataImportWriteMode.Overwrite));

        Assert.Contains("Không có thay đổi nào được lưu", exception.Message);
        var students = await environment.Context.Students.ToListAsync();
        Assert.Single(students);
        Assert.Equal("2821050001", students[0].StudentCode);
    }

    [Fact]
    public async Task XlsxAppendImportsFacultyRows()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Faculties");
        sheet.Cell(1, 1).Value = "FacultyId";
        sheet.Cell(1, 2).Value = "FacultyName";
        sheet.Cell(2, 1).Value = "F3";
        sheet.Cell(2, 2).Value = "Faculty three";
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        var bytes = stream.ToArray();

        var preview = await environment.Service.CreatePreviewAsync(
            "test-user",
            "Faculties",
            "faculties.xlsx",
            new MemoryStream(bytes),
            bytes.Length);
        await environment.Service.CommitAsync(
            "test-user",
            preview.Token,
            DataImportWriteMode.Append);

        Assert.Equal(3, await environment.Context.Faculties.CountAsync());
    }

    [Fact]
    public async Task DownloadedUtf8TemplateCanBeFilledAndUploaded()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        var templateBytes = await environment.Service.CreateTemplateAsync("Students");
        var csv = Encoding.UTF8.GetString(templateBytes)
            + "STU0002,Template Student,F1\r\n";
        var preview = await environment.PreviewAsync("Students", "template.csv", csv);

        Assert.Empty(preview.Errors);
        Assert.Equal("STU0002", preview.SampleRows[0][0]);
    }

    [Fact]
    public async Task CorruptExcelFileReturnsValidationError()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        var bytes = Encoding.UTF8.GetBytes("not an xlsx workbook");

        await Assert.ThrowsAsync<DataImportException>(() =>
            environment.Service.CreatePreviewAsync(
                "test-user",
                "Faculties",
                "corrupt.xlsx",
                new MemoryStream(bytes),
                bytes.Length));
    }

    [Fact]
    public async Task RolePermissionOverwriteKeepsRequiredAdminManagementActions()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        const string csv =
            "RoleName,ControllerName,ActionName,HttpMethod\r\n"
            + "Admin,Roles,Index,GET\r\n"
            + "Admin,UserRoles,Index,GET\r\n"
            + "Admin,RolePermissions,Index,GET\r\n"
            + "Admin,DataImport,Index,GET\r\n"
            + "Admin,DataImport,Template,GET\r\n"
            + "Admin,DataImport,Preview,POST\r\n"
            + "Admin,DataImport,Confirm,POST\r\n";
        var preview = await environment.PreviewAsync(
            "RolePermissions",
            "permissions.csv",
            csv);

        await environment.Service.CommitAsync(
            "test-user",
            preview.Token,
            DataImportWriteMode.Overwrite);

        var permissions = await environment.Context.RolePermissions.ToListAsync();
        Assert.Equal(7, permissions.Count);
        Assert.All(permissions, permission =>
            Assert.Equal("admin-role", permission.RoleId));
        Assert.Equal(2, await environment.Context.Roles.CountAsync());
    }

    [Fact]
    public async Task SeedStateAppendRejectsDuplicateAndOverwriteRemainsAtomic()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        const string csv = "Key\r\nLesson14DefaultsV1\r\n";
        var firstPreview = await environment.PreviewAsync(
            "PermissionSeedStates",
            "seed-state.csv",
            csv);
        await environment.Service.CommitAsync(
            "test-user",
            firstPreview.Token,
            DataImportWriteMode.Append);

        var duplicatePreview = await environment.PreviewAsync(
            "PermissionSeedStates",
            "seed-state.csv",
            csv);
        var duplicateError = await Assert.ThrowsAsync<DataImportException>(() =>
            environment.Service.CommitAsync(
                "test-user",
                duplicatePreview.Token,
                DataImportWriteMode.Append));
        Assert.Contains("đã tồn tại", duplicateError.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(await environment.Context.PermissionSeedStates.ToListAsync());

        var overwritePreview = await environment.PreviewAsync(
            "PermissionSeedStates",
            "seed-state.csv",
            csv);
        await environment.Service.CommitAsync(
            "test-user",
            overwritePreview.Token,
            DataImportWriteMode.Overwrite);
        Assert.Single(await environment.Context.PermissionSeedStates.ToListAsync());
    }

    [Fact]
    public async Task IdentityTablesAreNeverSelectableOrWritable()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        var allowedTables = environment.Service.GetTables()
            .Select(table => table.Name)
            .ToArray();
        var usersBefore = await environment.Context.Users.CountAsync();
        var rolesBefore = await environment.Context.Roles.CountAsync();
        var csv = Encoding.UTF8.GetBytes("Id,UserName\r\ninjected,injected\r\n");

        var exception = await Assert.ThrowsAsync<DataImportException>(() =>
            environment.Service.CreatePreviewAsync(
                "test-user",
                "AspNetUsers",
                "users.csv",
                new MemoryStream(csv),
                csv.Length));

        Assert.DoesNotContain("AspNetUsers", allowedTables);
        Assert.DoesNotContain("AspNetRoles", allowedTables);
        Assert.Contains("không nằm trong danh sách", exception.Message);
        Assert.Equal(usersBefore, await environment.Context.Users.CountAsync());
        Assert.Equal(rolesBefore, await environment.Context.Roles.CountAsync());
    }

    [Fact]
    public async Task PreviewTokenIsScopedToUserAndCanOnlyBeConsumedOnce()
    {
        await using var environment = await TestEnvironment.CreateAsync();
        const string csv = "FacultyId,FacultyName\r\nF3,Third faculty\r\n";
        var preview = await environment.PreviewAsync("Faculties", "faculties.csv", csv);

        await Assert.ThrowsAsync<DataImportException>(() =>
            environment.Service.CommitAsync(
                "another-user",
                preview.Token,
                DataImportWriteMode.Append));
        await environment.Service.CommitAsync(
            "test-user",
            preview.Token,
            DataImportWriteMode.Append);
        await Assert.ThrowsAsync<DataImportException>(() =>
            environment.Service.CommitAsync(
                "test-user",
                preview.Token,
                DataImportWriteMode.Append));
    }

    [Fact]
    public void ImportControllerActionsAppearInDynamicPermissionCatalog()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMvcCore()
            .AddApplicationPart(typeof(DataImportController).Assembly);
        using var provider = services.BuildServiceProvider();
        var descriptors = provider
            .GetRequiredService<IActionDescriptorCollectionProvider>();
        var catalog = new ActionPermissionCatalog(descriptors);

        var importActions = catalog.GetProtectedActions()
            .Where(action => action.ControllerName == "DataImport")
            .ToArray();

        Assert.Contains(importActions, action =>
            action.ActionName == "Preview" && action.HttpMethod == "POST");
        Assert.Contains(importActions, action =>
            action.ActionName == "Confirm" && action.HttpMethod == "POST");
        Assert.Contains(importActions, action =>
            action.ActionName == "Template" && action.HttpMethod == "GET");
    }

    [Fact]
    public async Task StartupReconcilesNewImportActionsToAdminWithoutGrantingUser()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlite(connection));
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SeedAdmin:Email"] = "seed-admin@example.com",
                ["SeedAdmin:Password"] = "Safe123!Password",
                ["SeedAdmin:FullName"] = "Test Administrator"
            })
            .Build();
        services.AddSingleton<IConfiguration>(configuration);
        var catalog = new MutablePermissionCatalog();
        catalog.SetActions(RequiredActions());
        services.AddSingleton<IActionPermissionCatalog>(catalog);
        using var provider = services.BuildServiceProvider();
        using (var scope = provider.CreateScope())
        {
            var context = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();
            await context.Database.EnsureCreatedAsync();
        }

        await SeedData.InitializeAsync(provider);
        catalog.SetActions(RequiredActions().Concat(
        [
            new ActionPermissionDescriptor("DataImport", "Index", "GET"),
            new ActionPermissionDescriptor("DataImport", "Template", "GET"),
            new ActionPermissionDescriptor("DataImport", "Preview", "POST"),
            new ActionPermissionDescriptor("DataImport", "Confirm", "POST")
        ]));
        await SeedData.InitializeAsync(provider);

        using var finalScope = provider.CreateScope();
        var finalContext = finalScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();
        var admin = await finalContext.Roles.SingleAsync(role => role.Name == "Admin");
        var user = await finalContext.Roles.SingleAsync(role => role.Name == "User");
        var adminPermissions = await finalContext.RolePermissions
            .Where(permission => permission.RoleId == admin.Id)
            .ToListAsync();
        var userPermissions = await finalContext.RolePermissions
            .Where(permission => permission.RoleId == user.Id)
            .ToListAsync();

        Assert.Contains(adminPermissions, permission =>
            permission.ControllerName == "DataImport"
            && permission.ActionName == "Preview"
            && permission.HttpMethod == "POST");
        Assert.DoesNotContain(userPermissions, permission =>
            permission.ControllerName == "DataImport");
    }

    private static IReadOnlyList<ActionPermissionDescriptor> RequiredActions()
    {
        return
        [
            new("Student", "Index", "GET"),
            new("Student", "GetStudents", "GET"),
            new("Student", "GetFaculties", "GET"),
            new("Faculty", "Index", "GET"),
            new("Faculty", "Details", "GET"),
            new("Account", "Logout", "POST"),
            new("Roles", "Index", "GET"),
            new("UserRoles", "Index", "GET"),
            new("RolePermissions", "Index", "GET")
        ];
    }

    private sealed class MutablePermissionCatalog : IActionPermissionCatalog
    {
        private IReadOnlyList<ActionPermissionDescriptor> _actions = [];

        public IReadOnlyList<ActionPermissionDescriptor> GetProtectedActions() =>
            _actions;

        public void SetActions(IEnumerable<ActionPermissionDescriptor> actions)
        {
            _actions = actions.ToArray();
        }
    }

    private sealed class TestEnvironment : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly MemoryCache _cache;

        private TestEnvironment(
            SqliteConnection connection,
            ApplicationDbContext context,
            MemoryCache cache,
            DataImportService service)
        {
            _connection = connection;
            Context = context;
            _cache = cache;
            Service = service;
        }

        public ApplicationDbContext Context { get; }
        public DataImportService Service { get; }

        public static async Task<TestEnvironment> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(connection)
                .Options;
            var context = new ApplicationDbContext(options);
            await context.Database.EnsureCreatedAsync();
            context.Faculties.AddRange(
                new Faculty { FacultyId = "F1", FacultyName = "Faculty one" },
                new Faculty { FacultyId = "F2", FacultyName = "Faculty two" });
            context.Students.Add(new Student
            {
                StudentCode = "2821050001",
                FullName = "Existing Student",
                FacultyId = "F1"
            });
            context.Roles.AddRange(
                new IdentityRole { Id = "admin-role", Name = "Admin", NormalizedName = "ADMIN" },
                new IdentityRole { Id = "user-role", Name = "User", NormalizedName = "USER" });
            await context.SaveChangesAsync();

            var cache = new MemoryCache(new MemoryCacheOptions());
            var catalog = new MutablePermissionCatalog();
            catalog.SetActions(RequiredActions().Concat(
            [
                new ActionPermissionDescriptor("DataImport", "Index", "GET"),
                new ActionPermissionDescriptor("DataImport", "Template", "GET"),
                new ActionPermissionDescriptor("DataImport", "Preview", "POST"),
                new ActionPermissionDescriptor("DataImport", "Confirm", "POST")
            ]));
            var service = new DataImportService(
                context,
                new StudentCodeGenerator(context),
                catalog,
                cache,
                NullLogger<DataImportService>.Instance);
            return new TestEnvironment(connection, context, cache, service);
        }

        public async Task<DataImportPreview> PreviewAsync(
            string tableName,
            string fileName,
            string csv)
        {
            var bytes = Encoding.UTF8.GetBytes(csv);
            return await Service.CreatePreviewAsync(
                "test-user",
                tableName,
                fileName,
                new MemoryStream(bytes),
                bytes.Length);
        }

        public async ValueTask DisposeAsync()
        {
            await Context.DisposeAsync();
            _cache.Dispose();
            await _connection.DisposeAsync();
        }
    }
}
