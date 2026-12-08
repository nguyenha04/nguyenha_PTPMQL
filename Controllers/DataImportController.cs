using System.Security.Claims;
using DemoMVC.Models.ViewModels;
using DemoMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DemoMVC.Controllers;

[Authorize]
public sealed class DataImportController : Controller
{
    private readonly DataImportService _dataImportService;

    public DataImportController(DataImportService dataImportService)
    {
        _dataImportService = dataImportService;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View(new DataImportIndexVM
        {
            Tables = _dataImportService.GetTables(),
            ErrorMessage = TempData["ImportError"] as string
        });
    }

    [HttpGet]
    public async Task<IActionResult> Template(
        string tableName,
        CancellationToken cancellationToken)
    {
        try
        {
            var content = await _dataImportService.CreateTemplateAsync(
                tableName,
                cancellationToken);
            var canonicalTable = _dataImportService.GetTables()
                .First(table => string.Equals(
                    table.Name,
                    tableName,
                    StringComparison.OrdinalIgnoreCase));
            return File(
                content,
                "text/csv; charset=utf-8",
                $"{canonicalTable.Name}-template.csv");
        }
        catch (DataImportException exception)
        {
            return BadRequest(exception.Message);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Preview(
        string tableName,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file == null)
        {
            return View("Index", BuildIndex("Vui lòng chọn file .xlsx hoặc .csv."));
        }

        try
        {
            using var stream = file.OpenReadStream();
            var preview = await _dataImportService.CreatePreviewAsync(
                GetUserId(),
                tableName,
                file.FileName,
                stream,
                file.Length,
                cancellationToken);

            return View("Preview", new DataImportPreviewVM
            {
                Token = preview.Token,
                TableName = preview.TableName,
                TableLabel = preview.TableLabel,
                FileName = preview.FileName,
                RowCount = preview.RowCount,
                ExistingRowCount = preview.ExistingRowCount,
                Headers = preview.Headers,
                SampleRows = preview.SampleRows,
                Errors = preview.Errors
            });
        }
        catch (DataImportException exception)
        {
            return View("Index", BuildIndex(exception.Message));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(
        string token,
        string mode,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<DataImportWriteMode>(
                mode,
                ignoreCase: false,
                out var writeMode)
            || !Enum.IsDefined(writeMode))
        {
            TempData["ImportError"] = "Vui lòng chọn cách ghi dữ liệu hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var result = await _dataImportService.CommitAsync(
                GetUserId(),
                token,
                writeMode,
                cancellationToken);
            TempData["ImportSuccess"] =
                $"Đã nhập {result.RowCount:N0} dòng vào bảng {result.TableLabel}.";
        }
        catch (DataImportException exception)
        {
            TempData["ImportError"] = exception.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private DataImportIndexVM BuildIndex(string errorMessage)
    {
        return new DataImportIndexVM
        {
            Tables = _dataImportService.GetTables(),
            ErrorMessage = errorMessage
        };
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException(
                "Không tìm thấy mã người dùng đăng nhập.");
    }
}
