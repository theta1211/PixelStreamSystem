using SharedModels.Models;

namespace WebOrchestrator.Models;

public class ContentListViewModel
{
    public List<Content> Contents    { get; set; } = [];
    public string        UserName    { get; set; } = string.Empty;
    public string        DisplayName { get; set; } = string.Empty;
}

public class ErrorViewModel
{
    public string? RequestId { get; set; }
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
