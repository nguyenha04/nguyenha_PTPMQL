using DemoMVC.Data;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Services;

public sealed class StudentCodeGenerator
{
    private const string Prefix = "282105";
    private readonly ApplicationDbContext _context;

    public StudentCodeGenerator(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<string>> GenerateAsync(
        int count,
        IEnumerable<string>? reservedCodes = null,
        CancellationToken cancellationToken = default)
    {
        if (count < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }

        var existingCodes = await _context.Students
            .AsNoTracking()
            .Select(student => student.StudentCode)
            .ToListAsync(cancellationToken);

        if (reservedCodes != null)
        {
            existingCodes.AddRange(reservedCodes);
        }

        var maxSequence = existingCodes
            .Where(code => code.StartsWith(Prefix, StringComparison.Ordinal)
                && code.Length == 10)
            .Select(code => int.TryParse(code.Substring(Prefix.Length), out var number)
                ? number
                : 0)
            .DefaultIfEmpty(0)
            .Max();

        if (maxSequence + count > 9999)
        {
            throw new InvalidOperationException(
                "Đã vượt quá số lượng mã sinh viên.");
        }

        return Enumerable.Range(1, count)
            .Select(offset => Prefix + (maxSequence + offset).ToString("D4"))
            .ToArray();
    }
}
