namespace AllInOne.ViewModels;

public class VisitorStatsViewModel
{
    public int TotalVisitors { get; set; }
    public int UniqueVisitors { get; set; }
    public int TodayVisitors { get; set; }
    public int TodayUniqueVisitors { get; set; }
    public int OnlineVisitors { get; set; }
}

public class HomeViewModel
{
    public VisitorStatsViewModel? VisitorStats { get; set; }
}