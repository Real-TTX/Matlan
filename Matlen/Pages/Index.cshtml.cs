using Matlen.Extensions;
using Matlen.Models;
using Matlen.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Matlen.Pages;

public sealed class IndexModel(ITrainingService trainingService) : PageModel
{
    public DashboardStats Dashboard { get; private set; } = new();

    public async Task OnGetAsync()
    {
        Dashboard = await trainingService.GetDashboardAsync(User.GetRequiredUserId());
    }
}
