using System.ComponentModel.DataAnnotations;
using System.Text;
using ClosedXML.Excel;
using DemoMVC.Data;
using DemoMVC.Models.Entities;
using DemoMVC.Models.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;

namespace DemoMVC.Services;

public enum DataImportWriteMode
{
    Append,
    Overwrite
}

public sealed record DataImportPreview(
    string Token,
    string TableName,
    string TableLabel,
    string FileName,
    int RowCount,
    int ExistingRowCount,
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> SampleRows,
    IReadOnlyList<string> Errors);

public sealed record DataImportCommitResult(string TableLabel, int RowCount);

public sealed class DataImportException : Exception
{
    public DataImportException(string message)
        : base(message)
    {
    }

    public DataImportException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class DataImportService
{
    private const int MaxFileBytes = 10 * 1024 * 1024;
    private const int MaxRows = 5000;
    private const int MaxDisplayedErrors = 100;
    private const string SeedStateKey = "Lesson14DefaultsV1";
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(15);

    private static readonly IReadOnlyDictionary<string, string[]> TableColumns =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Students"] = ["StudentCode", "FullName", "FacultyId"],
            ["Faculties"] = ["FacultyId", "FacultyName"],
            ["RolePermissions"] =
                ["RoleName", "ControllerName", "ActionName", "HttpMethod"],
            ["PermissionSeedStates"] = ["Key"]
        };

    private static readonly IReadOnlyDictionary<string, string> TableLabels =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Students"] = "Sinh viên",
            ["Faculties"] = "Khoa",
            ["RolePermissions"] = "Phân quyền",
            ["PermissionSeedStates"] = "Trạng thái khởi tạo phân quyền"
        };

    private readonly ApplicationDbContext _context;
    private readonly StudentCodeGenerator _studentCodeGenerator;
    private readonly IActionPermissionCatalog _actionCatalog;
    private readonly IMemoryCache _cache;
    private readonly ILogger<DataImportService> _logger;

    public DataImportService(
        ApplicationDbContext context,
        StudentCodeGenerator studentCodeGenerator,
        IActionPermissionCatalog actionCatalog,
        IMemoryCache cache,
        ILogger<DataImportService> logger)
    {
        _context = context;
        _studentCodeGenerator = studentCodeGenerator;
        _actionCatalog = actionCatalog;
        _cache = cache;
        _logger = logger;
    }

    public IReadOnlyList<DataImportTableOption> GetTables()
    {
        return TableColumns.Keys
            .Select(name => new DataImportTableOption
            {
                Name = name,
                Label = TableLabels[name],
                Description = name switch
                {
                    "Students" => "Mã sinh viên có thể để trống để hệ thống tự sinh.",
                    "Faculties" => "Không thể loại bỏ khoa đang được sinh viên tham chiếu.",
                    "RolePermissions" => "Chỉ nhận Role và Action đang tồn tại; không ghi vào bảng Identity.",
                    _ => "Chỉ chấp nhận khóa trạng thái phân quyền hợp lệ."
                }
            })
            .ToArray();
    }

    public async Task<DataImportPreview> CreatePreviewAsync(
        string userId,
        string tableName,
        string fileName,
        Stream fileStream,
        long fileLength,
        CancellationToken cancellationToken = default)
    {
        var canonicalTable = GetCanonicalTableName(tableName);
        if (fileLength <= 0 || fileLength > MaxFileBytes)
        {
            throw new DataImportException("File phải có dung lượng từ 1 byte đến 10 MB.");
        }

        var extension = Path.GetExtension(fileName);
        if (!extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
            && !extension.Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            throw new DataImportException("Chỉ chấp nhận file .xlsx hoặc .csv.");
        }

        using var buffer = new MemoryStream((int)fileLength);
        await fileStream.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length > MaxFileBytes)
        {
            throw new DataImportException("Dung lượng file vượt quá giới hạn 10 MB.");
        }

        var parsed = ParseFile(buffer.ToArray(), extension);
        var expectedHeaders = TableColumns[canonicalTable];
        var parseErrors = new List<string>(parsed.Errors);
        if (parsed.Headers.Count != expectedHeaders.Length
            || !parsed.Headers.ToHashSet(StringComparer.OrdinalIgnoreCase)
                .SetEquals(expectedHeaders))
        {
            throw new DataImportException(
                "Tiêu đề cột không khớp file mẫu. Cột cần có: "
                + string.Join(", ", expectedHeaders));
        }

        if (parsed.Rows.Count == 0)
        {
            throw new DataImportException("File không có dòng dữ liệu để nhập.");
        }

        if (parsed.Rows.Count > MaxRows)
        {
            throw new DataImportException(
                $"Mỗi lần chỉ được nhập tối đa {MaxRows:N0} dòng.");
        }

        if (parseErrors.Count == 0)
        {
            var normalization = await NormalizeRowsAsync(
                canonicalTable,
                parsed.Rows,
                cancellationToken);
            parseErrors.AddRange(normalization.Errors);
            parsed.NormalizedRows = normalization.Rows;
            parsed.DisplayRows = normalization.DisplayRows;
        }

        var errors = parseErrors.Take(MaxDisplayedErrors).ToList();
        if (parseErrors.Count > MaxDisplayedErrors)
        {
            errors.Add(
                $"Còn {parseErrors.Count - MaxDisplayedErrors:N0} lỗi khác chưa hiển thị.");
        }

        var token = string.Empty;
        if (errors.Count == 0)
        {
            token = Convert.ToHexString(
                System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
            _cache.Set(
                CacheKey(token),
                new PendingImport(
                    userId,
                    canonicalTable,
                    Path.GetFileName(fileName),
                    parsed.NormalizedRows!,
                    parsed.DisplayRows!),
                new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = PreviewLifetime,
                    Size = 1
                });
        }

        return new DataImportPreview(
            token,
            canonicalTable,
            TableLabels[canonicalTable],
            Path.GetFileName(fileName),
            parsed.Rows.Count,
            await GetRowCountAsync(canonicalTable, cancellationToken),
            expectedHeaders,
            (parsed.DisplayRows ?? parsed.Rows.Select(row =>
                    (IReadOnlyList<string>)expectedHeaders
                        .Select(header => row.GetValueOrDefault(header, string.Empty))
                        .ToArray())
                .Take(20)
                .ToArray()),
            errors);
    }

    public async Task<DataImportCommitResult> CommitAsync(
        string userId,
        string token,
        DataImportWriteMode mode,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new DataImportException("Cách ghi dữ liệu không hợp lệ.");
        }

        if (string.IsNullOrWhiteSpace(token)
            || !_cache.TryGetValue(CacheKey(token), out PendingImport? pending)
            || pending == null
            || !string.Equals(pending.UserId, userId, StringComparison.Ordinal))
        {
            throw new DataImportException(
                "Bản xem trước đã hết hạn hoặc không thuộc phiên đăng nhập hiện tại. Hãy tải file lại.");
        }

        await pending.Gate.WaitAsync(cancellationToken);
        try
        {
            if (!_cache.TryGetValue(CacheKey(token), out PendingImport? current)
                || !ReferenceEquals(current, pending))
            {
                throw new DataImportException(
                    "Bản xem trước đã được sử dụng hoặc hết hạn. Hãy tải file lại.");
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync(cancellationToken);
            var validationErrors = await ValidateCommitAsync(
                pending,
                mode,
                cancellationToken);
            if (validationErrors.Count > 0)
            {
                throw new DataImportException(string.Join(" ", validationErrors));
            }

            ApplyImport(pending, mode);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Data import failed for table {TableName} in {Mode} mode.",
                    pending.TableName,
                    mode);
                throw new DataImportException(
                    "Không thể ghi dữ liệu do trùng khóa hoặc vi phạm khóa ngoại. "
                    + "Không có thay đổi nào được lưu; hãy kiểm tra dữ liệu và thử lại.",
                    exception);
            }

            _cache.Remove(CacheKey(token));
            return new DataImportCommitResult(
                TableLabels[pending.TableName],
                pending.DisplayRows.Count);
        }
        finally
        {
            pending.Gate.Release();
        }
    }

    public async Task<byte[]> CreateTemplateAsync(
        string tableName,
        CancellationToken cancellationToken = default)
    {
        var canonicalTable = GetCanonicalTableName(tableName);
        var rows = new List<string[]>
        {
            TableColumns[canonicalTable]
        };

        if (canonicalTable == "PermissionSeedStates")
        {
            rows.Add([SeedStateKey]);
        }
        else if (canonicalTable == "RolePermissions")
        {
            var roleNames = await _context.Roles
                .AsNoTracking()
                .ToDictionaryAsync(role => role.Id, role => role.Name ?? string.Empty,
                    cancellationToken);
            var permissions = await _context.RolePermissions
                .AsNoTracking()
                .OrderBy(permission => permission.RoleId)
                .ThenBy(permission => permission.ControllerName)
                .ThenBy(permission => permission.ActionName)
                .ToListAsync(cancellationToken);
            rows.AddRange(permissions
                .Where(permission => roleNames.ContainsKey(permission.RoleId))
                .Select(permission => new[]
                {
                    roleNames[permission.RoleId],
                    permission.ControllerName,
                    permission.ActionName,
                    permission.HttpMethod
                }));
        }

        var builder = new StringBuilder();
        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",", row.Select(EscapeCsv)));
        }

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)
            .GetBytes(builder.ToString());
    }

    private static string GetCanonicalTableName(string tableName)
    {
        var canonicalTable = TableColumns.Keys.FirstOrDefault(name =>
            string.Equals(name, tableName, StringComparison.OrdinalIgnoreCase));
        return canonicalTable
            ?? throw new DataImportException(
                "Bảng được chọn không nằm trong danh sách cho phép.");
    }

    private static ParsedFile ParseFile(byte[] bytes, string extension)
    {
        try
        {
            return extension.Equals(".csv", StringComparison.OrdinalIgnoreCase)
                ? ParseCsv(bytes)
                : ParseXlsx(bytes);
        }
        catch (DecoderFallbackException exception)
        {
            throw new DataImportException("File CSV không có mã hóa UTF-8 hợp lệ.", exception);
        }
        catch (MalformedLineException exception)
        {
            throw new DataImportException(
                $"Cú pháp CSV không hợp lệ tại dòng {exception.LineNumber}.",
                exception);
        }
        catch (IOException exception)
        {
            throw new DataImportException("Không thể đọc nội dung file đã tải lên.", exception);
        }
        catch (InvalidDataException exception)
        {
            throw new DataImportException("File Excel không hợp lệ hoặc bị hỏng.", exception);
        }
        catch (FormatException exception)
        {
            throw new DataImportException("File có định dạng dữ liệu không hợp lệ.", exception);
        }
    }

    private static ParsedFile ParseCsv(byte[] bytes)
    {
        var parsed = new ParsedFile();
        var csv = new UTF8Encoding(false, true).GetString(bytes);
        if (csv.Length > 0 && csv[0] == '\uFEFF')
        {
            csv = csv[1..];
        }

        using var reader = new StringReader(csv);
        using var parser = new TextFieldParser(reader)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false
        };
        parser.SetDelimiters(",");

        if (parser.EndOfData)
        {
            throw new DataImportException("File CSV đang trống.");
        }

        parsed.Headers.AddRange((parser.ReadFields() ?? [])
            .Select(header => header.Trim()));
        if (parsed.Headers.Distinct(StringComparer.OrdinalIgnoreCase).Count()
            != parsed.Headers.Count)
        {
            throw new DataImportException("File có tiêu đề cột bị trùng.");
        }

        var lineNumber = 1;
        while (!parser.EndOfData)
        {
            var fields = parser.ReadFields() ?? [];
            lineNumber++;
            if (fields.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            if (fields.Length != parsed.Headers.Count)
            {
                parsed.Errors.Add(
                    $"Dòng {lineNumber}: số cột không khớp tiêu đề.");
                continue;
            }

            parsed.Rows.Add(parsed.Headers
                .Select((header, index) => (header, value: fields[index].Trim()))
                .ToDictionary(pair => pair.header, pair => pair.value,
                    StringComparer.OrdinalIgnoreCase));

            if (parsed.Rows.Count > MaxRows)
            {
                break;
            }
        }

        return parsed;
    }

    private static ParsedFile ParseXlsx(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, writable: false);
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new DataImportException("Workbook không có worksheet.");
        var firstRow = worksheet.FirstRowUsed();
        var lastRow = worksheet.LastRowUsed();
        if (firstRow == null || lastRow == null)
        {
            throw new DataImportException("Worksheet đang trống.");
        }

        var firstColumn = worksheet.FirstColumnUsed()?.ColumnNumber() ?? 1;
        var lastColumn = worksheet.LastColumnUsed()?.ColumnNumber() ?? firstColumn;
        var parsed = new ParsedFile();
        for (var column = firstColumn; column <= lastColumn; column++)
        {
            var cell = worksheet.Cell(firstRow.RowNumber(), column);
            if (cell.HasFormula)
            {
                throw new DataImportException("Không chấp nhận công thức trong tiêu đề.");
            }

            parsed.Headers.Add(cell.GetFormattedString().Trim());
        }

        if (parsed.Headers.Distinct(StringComparer.OrdinalIgnoreCase).Count()
            != parsed.Headers.Count)
        {
            throw new DataImportException("File có tiêu đề cột bị trùng.");
        }

        for (var rowNumber = firstRow.RowNumber() + 1;
             rowNumber <= lastRow.RowNumber();
             rowNumber++)
        {
            var values = new string[parsed.Headers.Count];
            var hasValue = false;
            for (var column = firstColumn; column <= lastColumn; column++)
            {
                var cell = worksheet.Cell(rowNumber, column);
                if (cell.HasFormula)
                {
                    parsed.Errors.Add($"Dòng {rowNumber}: không chấp nhận ô chứa công thức.");
                    hasValue = true;
                }

                values[column - firstColumn] = cell.GetFormattedString().Trim();
                hasValue |= !string.IsNullOrWhiteSpace(values[column - firstColumn]);
            }

            if (!hasValue)
            {
                continue;
            }

            parsed.Rows.Add(parsed.Headers
                .Select((header, index) => (header, value: values[index]))
                .ToDictionary(pair => pair.header, pair => pair.value,
                    StringComparer.OrdinalIgnoreCase));

            if (parsed.Rows.Count > MaxRows)
            {
                break;
            }
        }

        return parsed;
    }

    private async Task<NormalizationResult> NormalizeRowsAsync(
        string tableName,
        IReadOnlyList<Dictionary<string, string>> rows,
        CancellationToken cancellationToken)
    {
        return tableName switch
        {
            "Students" => await NormalizeStudentsAsync(rows, cancellationToken),
            "Faculties" => NormalizeFaculties(rows),
            "RolePermissions" => await NormalizeRolePermissionsAsync(rows, cancellationToken),
            "PermissionSeedStates" => NormalizeSeedStates(rows),
            _ => throw new DataImportException(
                "Bảng được chọn không nằm trong danh sách cho phép.")
        };
    }

    private async Task<NormalizationResult> NormalizeStudentsAsync(
        IReadOnlyList<Dictionary<string, string>> rows,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var students = rows.Select(row => new Student
        {
            StudentCode = row["StudentCode"],
            FullName = row["FullName"],
            FacultyId = row["FacultyId"]
        }).ToList();

        var reservedCodes = students
            .Where(student => !string.IsNullOrWhiteSpace(student.StudentCode))
            .Select(student => student.StudentCode.Trim())
            .ToHashSet(StringComparer.Ordinal);
        var missingCodeIndexes = students
            .Select((student, index) => (student, index))
            .Where(item => string.IsNullOrWhiteSpace(item.student.StudentCode))
            .Select(item => item.index)
            .ToArray();
        try
        {
            var generatedCodes = await _studentCodeGenerator.GenerateAsync(
                missingCodeIndexes.Length,
                reservedCodes,
                cancellationToken);
            for (var index = 0; index < missingCodeIndexes.Length; index++)
            {
                students[missingCodeIndexes[index]].StudentCode = generatedCodes[index];
            }
        }
        catch (InvalidOperationException exception)
        {
            errors.Add(exception.Message);
        }

        var facultyIds = await _context.Faculties
            .AsNoTracking()
            .Select(faculty => faculty.FacultyId)
            .ToHashSetAsync(cancellationToken);
        AddDuplicateErrors(
            students.Select(student => student.StudentCode),
            "Mã sinh viên bị trùng trong file.",
            errors);

        for (var index = 0; index < students.Count; index++)
        {
            var student = students[index];
            student.StudentCode = student.StudentCode.Trim();
            student.FullName = student.FullName.Trim();
            student.FacultyId = student.FacultyId.Trim();
            AddEntityValidationErrors(student, index + 2, errors);
            if (!facultyIds.Contains(student.FacultyId))
            {
                errors.Add(
                    $"Dòng {index + 2}: mã khoa '{student.FacultyId}' không tồn tại.");
            }
        }

        return new NormalizationResult(
            students,
            students.Select(student => (IReadOnlyList<string>)
                new[] { student.StudentCode, student.FullName, student.FacultyId })
                .Take(20)
                .ToArray(),
            errors);
    }

    private static NormalizationResult NormalizeFaculties(
        IReadOnlyList<Dictionary<string, string>> rows)
    {
        var faculties = rows.Select(row => new Faculty
        {
            FacultyId = row["FacultyId"].Trim(),
            FacultyName = row["FacultyName"].Trim()
        }).ToList();
        var errors = new List<string>();
        AddDuplicateErrors(
            faculties.Select(faculty => faculty.FacultyId),
            "Mã khoa bị trùng trong file.",
            errors);

        for (var index = 0; index < faculties.Count; index++)
        {
            AddEntityValidationErrors(faculties[index], index + 2, errors);
        }

        return new NormalizationResult(
            faculties,
            faculties.Select(faculty => (IReadOnlyList<string>)
                new[] { faculty.FacultyId, faculty.FacultyName })
                .Take(20)
                .ToArray(),
            errors);
    }

    private async Task<NormalizationResult> NormalizeRolePermissionsAsync(
        IReadOnlyList<Dictionary<string, string>> rows,
        CancellationToken cancellationToken)
    {
        var roles = await _context.Roles
            .AsNoTracking()
            .Select(role => new { role.Id, role.Name })
            .ToListAsync(cancellationToken);
        var roleByName = roles
            .Where(role => !string.IsNullOrWhiteSpace(role.Name))
            .ToDictionary(role => role.Name!, role => role.Id,
                StringComparer.OrdinalIgnoreCase);
        var actionByKey = _actionCatalog.GetProtectedActions()
            .ToDictionary(action => action.Key, StringComparer.OrdinalIgnoreCase);
        var permissions = new List<RolePermission>();
        var displayRows = new List<IReadOnlyList<string>>();
        var errors = new List<string>();
        var uniqueKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < rows.Count; index++)
        {
            var rowNumber = index + 2;
            var roleName = rows[index]["RoleName"].Trim();
            var controllerName = rows[index]["ControllerName"].Trim();
            var actionName = rows[index]["ActionName"].Trim();
            var httpMethod = rows[index]["HttpMethod"].Trim().ToUpperInvariant();
            if (!roleByName.TryGetValue(roleName, out var roleId))
            {
                errors.Add($"Dòng {rowNumber}: Role '{roleName}' không tồn tại.");
                continue;
            }

            var actionKey = $"{controllerName}|{actionName}|{httpMethod}";
            if (!actionByKey.TryGetValue(actionKey, out var action))
            {
                errors.Add(
                    $"Dòng {rowNumber}: Action '{actionKey}' không có trong danh sách phân quyền.");
                continue;
            }

            var uniqueKey = $"{roleId}|{action.Key}";
            if (!uniqueKeys.Add(uniqueKey))
            {
                errors.Add($"Dòng {rowNumber}: quyền bị trùng trong file.");
                continue;
            }

            permissions.Add(new RolePermission
            {
                RoleId = roleId,
                ControllerName = action.ControllerName,
                ActionName = action.ActionName,
                HttpMethod = action.HttpMethod
            });
            displayRows.Add(
            [
                roleName,
                action.ControllerName,
                action.ActionName,
                action.HttpMethod
            ]);
        }

        return new NormalizationResult(
            permissions,
            displayRows.Take(20).ToArray(),
            errors);
    }

    private static NormalizationResult NormalizeSeedStates(
        IReadOnlyList<Dictionary<string, string>> rows)
    {
        var states = rows.Select(row => new PermissionSeedState
        {
            Key = row["Key"].Trim()
        }).ToList();
        var errors = new List<string>();
        if (states.Any(state => state.Key != SeedStateKey))
        {
            errors.Add(
                $"Chỉ chấp nhận khóa trạng thái '{SeedStateKey}' để bảo vệ quá trình khởi tạo quyền.");
        }

        if (states.Count != 1)
        {
            errors.Add(
                $"Bảng trạng thái khởi tạo chỉ được có đúng một dòng '{SeedStateKey}'.");
        }

        return new NormalizationResult(
            states,
            states.Select(state => (IReadOnlyList<string>)[state.Key])
                .Take(20)
                .ToArray(),
            errors);
    }

    private async Task<List<string>> ValidateCommitAsync(
        PendingImport pending,
        DataImportWriteMode mode,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        switch (pending.TableName)
        {
            case "Students":
            {
                var students = (List<Student>)pending.Rows;
                var facultyIds = await _context.Faculties
                    .AsNoTracking()
                    .Select(faculty => faculty.FacultyId)
                    .ToHashSetAsync(cancellationToken);
                if (students.Any(student => !facultyIds.Contains(student.FacultyId)))
                {
                    errors.Add(
                        "Một hoặc nhiều khoa đã bị xóa sau bước xem trước. Hãy tải file lại.");
                }

                if (mode == DataImportWriteMode.Append)
                {
                    var incomingCodes = students
                        .Select(student => student.StudentCode)
                        .ToHashSet(StringComparer.Ordinal);
                    var duplicates = await _context.Students
                        .AsNoTracking()
                        .Where(student => incomingCodes.Contains(student.StudentCode))
                        .Select(student => student.StudentCode)
                        .ToListAsync(cancellationToken);
                    if (duplicates.Count > 0)
                    {
                        errors.Add(
                            "Mã sinh viên đã tồn tại: "
                            + string.Join(", ", duplicates.Take(10))
                            + ". Hãy chọn ghi đè hoặc sửa file.");
                    }
                }

                break;
            }
            case "Faculties":
            {
                var faculties = (List<Faculty>)pending.Rows;
                var incomingIds = faculties
                    .Select(faculty => faculty.FacultyId)
                    .ToHashSet(StringComparer.Ordinal);
                if (mode == DataImportWriteMode.Append)
                {
                    var duplicates = await _context.Faculties
                        .AsNoTracking()
                        .Where(faculty => incomingIds.Contains(faculty.FacultyId))
                        .Select(faculty => faculty.FacultyId)
                        .ToListAsync(cancellationToken);
                    if (duplicates.Count > 0)
                    {
                        errors.Add(
                            "Mã khoa đã tồn tại: "
                            + string.Join(", ", duplicates.Take(10))
                            + ". Hãy chọn ghi đè hoặc sửa file.");
                    }
                }
                else
                {
                    var referencedFacultyIds = await _context.Students
                        .AsNoTracking()
                        .Where(student => !incomingIds.Contains(student.FacultyId))
                        .Select(student => student.FacultyId)
                        .Distinct()
                        .ToListAsync(cancellationToken);
                    if (referencedFacultyIds.Count > 0)
                    {
                        errors.Add(
                            "Không thể ghi đè khoa vì file thiếu mã đang được sinh viên sử dụng: "
                            + string.Join(", ", referencedFacultyIds.Take(10))
                            + ". Không có dữ liệu nào bị xóa.");
                    }
                }

                break;
            }
            case "RolePermissions":
            {
                var permissions = (List<RolePermission>)pending.Rows;
                if (mode == DataImportWriteMode.Append)
                {
                    var permissionKeys = permissions
                        .Select(permission =>
                            $"{permission.RoleId}|{permission.ControllerName}|{permission.ActionName}|{permission.HttpMethod}")
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var current = await _context.RolePermissions
                        .AsNoTracking()
                        .ToListAsync(cancellationToken);
                    if (current.Any(permission => permissionKeys.Contains(
                            $"{permission.RoleId}|{permission.ControllerName}|{permission.ActionName}|{permission.HttpMethod}")))
                    {
                        errors.Add(
                            "Một hoặc nhiều quyền đã tồn tại. Không thể ghi bổ sung quyền trùng.");
                    }
                }
                else
                {
                    var adminRole = await _context.Roles
                        .AsNoTracking()
                        .Where(role => role.Name == "Admin")
                        .Select(role => role.Id)
                        .SingleOrDefaultAsync(cancellationToken);
                    var requiredAdminActions = _actionCatalog.GetProtectedActions()
                        .Where(action => action.ControllerName is
                            "Roles" or "UserRoles" or "RolePermissions" or "DataImport")
                        .Select(action =>
                            $"{action.ControllerName}|{action.ActionName}|{action.HttpMethod}")
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    var includedAdminActions = permissions
                        .Where(permission => permission.RoleId == adminRole)
                        .Select(permission =>
                            $"{permission.ControllerName}|{permission.ActionName}|{permission.HttpMethod}")
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);
                    if (string.IsNullOrEmpty(adminRole)
                        || !requiredAdminActions.IsSubsetOf(includedAdminActions))
                    {
                        errors.Add(
                            "Ghi đè phân quyền phải giữ đầy đủ quyền quản trị Role/User/Permission "
                            + "và quyền sử dụng chức năng nhập dữ liệu cho Admin.");
                    }
                }

                break;
            }
            case "PermissionSeedStates":
            {
                if (mode == DataImportWriteMode.Append
                    && await _context.PermissionSeedStates.AnyAsync(
                        cancellationToken))
                {
                    errors.Add(
                        "Trạng thái khởi tạo đã tồn tại; hãy chọn ghi đè dữ liệu.");
                }

                break;
            }
        }

        return errors;
    }

    private void ApplyImport(PendingImport pending, DataImportWriteMode mode)
    {
        switch (pending.TableName)
        {
            case "Students":
            {
                var students = (List<Student>)pending.Rows;
                if (mode == DataImportWriteMode.Overwrite)
                {
                    _context.Students.RemoveRange(_context.Students);
                }

                _context.Students.AddRange(students);
                break;
            }
            case "Faculties":
            {
                var faculties = (List<Faculty>)pending.Rows;
                if (mode == DataImportWriteMode.Append)
                {
                    _context.Faculties.AddRange(faculties);
                    break;
                }

                var incomingIds = faculties
                    .Select(faculty => faculty.FacultyId)
                    .ToHashSet(StringComparer.Ordinal);
                var current = _context.Faculties.ToList();
                _context.Faculties.RemoveRange(current
                    .Where(faculty => !incomingIds.Contains(faculty.FacultyId)));
                var currentById = current.ToDictionary(
                    faculty => faculty.FacultyId,
                    StringComparer.Ordinal);
                foreach (var faculty in faculties)
                {
                    if (currentById.TryGetValue(faculty.FacultyId, out var existing))
                    {
                        existing.FacultyName = faculty.FacultyName;
                    }
                    else
                    {
                        _context.Faculties.Add(faculty);
                    }
                }

                break;
            }
            case "RolePermissions":
            {
                var permissions = (List<RolePermission>)pending.Rows;
                if (mode == DataImportWriteMode.Overwrite)
                {
                    _context.RolePermissions.RemoveRange(_context.RolePermissions);
                }

                _context.RolePermissions.AddRange(permissions);
                break;
            }
            case "PermissionSeedStates":
            {
                var states = (List<PermissionSeedState>)pending.Rows;
                if (mode == DataImportWriteMode.Overwrite)
                {
                    _context.PermissionSeedStates.RemoveRange(
                        _context.PermissionSeedStates);
                }

                _context.PermissionSeedStates.AddRange(states);
                break;
            }
        }
    }

    private async Task<int> GetRowCountAsync(
        string tableName,
        CancellationToken cancellationToken)
    {
        return tableName switch
        {
            "Students" => await _context.Students.CountAsync(cancellationToken),
            "Faculties" => await _context.Faculties.CountAsync(cancellationToken),
            "RolePermissions" => await _context.RolePermissions.CountAsync(cancellationToken),
            "PermissionSeedStates" => await _context.PermissionSeedStates.CountAsync(cancellationToken),
            _ => 0
        };
    }

    private static void AddEntityValidationErrors(
        object entity,
        int rowNumber,
        ICollection<string> errors)
    {
        var validationResults = new List<ValidationResult>();
        Validator.TryValidateObject(
            entity,
            new ValidationContext(entity),
            validationResults,
            validateAllProperties: true);
        foreach (var result in validationResults)
        {
            errors.Add(
                $"Dòng {rowNumber}: {result.ErrorMessage ?? "Dữ liệu không hợp lệ."}");
        }
    }

    private static void AddDuplicateErrors(
        IEnumerable<string> values,
        string message,
        ICollection<string> errors)
    {
        if (values.GroupBy(value => value, StringComparer.Ordinal)
            .Any(group => group.Count() > 1))
        {
            errors.Add(message);
        }
    }

    private static string EscapeCsv(string value)
    {
        return value.Contains(',') || value.Contains('"')
            || value.Contains('\r') || value.Contains('\n')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }

    private static string CacheKey(string token) => $"data-import:{token}";

    private sealed class ParsedFile
    {
        public List<string> Headers { get; } = [];
        public List<Dictionary<string, string>> Rows { get; } = [];
        public List<string> Errors { get; } = [];
        public object? NormalizedRows { get; set; }
        public IReadOnlyList<IReadOnlyList<string>>? DisplayRows { get; set; }
    }

    private sealed record NormalizationResult(
        object Rows,
        IReadOnlyList<IReadOnlyList<string>> DisplayRows,
        List<string> Errors);

    private sealed class PendingImport(
        string userId,
        string tableName,
        string fileName,
        object rows,
        IReadOnlyList<IReadOnlyList<string>> displayRows)
    {
        public string UserId { get; } = userId;
        public string TableName { get; } = tableName;
        public string FileName { get; } = fileName;
        public object Rows { get; } = rows;
        public IReadOnlyList<IReadOnlyList<string>> DisplayRows { get; } = displayRows;
        public SemaphoreSlim Gate { get; } = new(1, 1);
    }
}
