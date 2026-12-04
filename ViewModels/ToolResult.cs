namespace AllInOne.ViewModels;
public class ToolResult
{
    public bool Ok { get; set; }
    public string? FileId { get; set; }
    public string? Extension { get; set; }
    public string? FileName { get; set; }
    public bool Downloadable { get; set; }
    public string? Message { get; set; }
    public long SizeBytes { get; set; }
}