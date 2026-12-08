namespace DemoMVC.Models.ViewModels;

public sealed class DataImportIndexVM
{
    public IReadOnlyList<DataImportTableOption> Tables { get; set; } = [];
    public string? ErrorMessage { get; set; }
}

public sealed class DataImportTableOption
{
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public sealed class DataImportPreviewVM
{
    public string Token { get; set; } = string.Empty;
    public string TableName { get; set; } = string.Empty;
    public string TableLabel { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public int RowCount { get; set; }
    public int ExistingRowCount { get; set; }
    public IReadOnlyList<string> Headers { get; set; } = [];
    public IReadOnlyList<IReadOnlyList<string>> SampleRows { get; set; } = [];
    public IReadOnlyList<string> Errors { get; set; } = [];
    public bool CanCommit => Errors.Count == 0 && !string.IsNullOrEmpty(Token);
}
