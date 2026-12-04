using System.ComponentModel.DataAnnotations;

namespace AllInOne.Models;

public class VisitorLog
{
    [Key]
    public int Id { get; set; }
    public string? IpAddress { get; set; }
    public string? SessionId { get; set; }
    public DateTime VisitedAt { get; set; } = DateTime.UtcNow;
    public bool IsUniqueVisitor { get; set; }
    public string? UserAgent { get; set; }
    public bool IsAuthenticated { get; set; }
    public string? UserEmail { get; set; }
    public string? Path { get; set; }
}