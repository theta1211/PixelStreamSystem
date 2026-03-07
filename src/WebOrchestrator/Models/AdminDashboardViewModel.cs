using SharedModels.Models;

namespace WebOrchestrator.Models;

public class AdminDashboardViewModel
{
    public List<Server>  Servers               { get; set; } = [];
    public List<Content> Contents              { get; set; } = [];
    public List<Session> RecentSessions        { get; set; } = [];
    public int           HeartbeatThresholdSec { get; set; } = 30;
}
