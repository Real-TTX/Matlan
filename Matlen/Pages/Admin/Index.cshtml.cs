using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Matlen.Pages.Admin;

[Authorize(Policy = "AdminOnly")]
public sealed class IndexModel : PageModel
{
    public void OnGet()
    {
    }
}
