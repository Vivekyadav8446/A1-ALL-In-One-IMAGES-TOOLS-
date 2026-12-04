using AllInOne.Models;
using AllInOne.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace AllInOne.Services;

public class VisitorService
{
    private readonly AppDbContext _db;
    public VisitorService(AppDbContext db) => _db = db;

    public async Task RecordVisitAsync(string ip, string sessionId, string userAgent, bool isAuth, string? email, string? path)
    {
        // Check if this is the very first time this session is visiting
        bool isUnique = !await _db.VisitorLogs.AnyAsync(v => v.SessionId == sessionId);

        _db.VisitorLogs.Add(new VisitorLog
        {
            IpAddress = ip,
            SessionId = sessionId,
            UserAgent = userAgent,
            IsAuthenticated = isAuth,
            UserEmail = email,
            Path = path,
            IsUniqueVisitor = isUnique,
            VisitedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
    }

    public async Task LogLoginEventAsync(string ip, string userAgent, string email)
    {
        var sessionId = Guid.NewGuid().ToString(); // Force a unique login event
        _db.VisitorLogs.Add(new VisitorLog
        {
            IpAddress = ip,
            SessionId = sessionId,
            UserAgent = userAgent,
            IsAuthenticated = true,
            UserEmail = email,
            Path = "/Account/Login-Success",
            IsUniqueVisitor = true,
            VisitedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }

    public async Task<VisitorStatsViewModel> GetStatsAsync()
    {
        var today = DateTime.UtcNow.Date;
        var fiveMinsAgo = DateTime.UtcNow.AddMinutes(-5);

        return new VisitorStatsViewModel
        {
            TotalVisitors = await _db.VisitorLogs.CountAsync(),
            UniqueVisitors = await _db.VisitorLogs.CountAsync(v => v.IsUniqueVisitor),
            TodayVisitors = await _db.VisitorLogs.CountAsync(v => v.VisitedAt >= today),
            TodayUniqueVisitors = await _db.VisitorLogs.CountAsync(v => v.VisitedAt >= today && v.IsUniqueVisitor),
            OnlineVisitors = await _db.VisitorLogs
                .Where(v => v.VisitedAt >= fiveMinsAgo)
                .Select(v => v.SessionId)
                .Distinct()
                .CountAsync()
        };
    }

    // ==========================================
    // THIS WAS MISSING - NOW RESTORED
    // ==========================================
    public async Task<List<VisitorLog>> GetRecentVisitsAsync(int count = 50)
    {
        return await _db.VisitorLogs
            .OrderByDescending(v => v.VisitedAt)
            .Take(count)
            .ToListAsync();
    }
}