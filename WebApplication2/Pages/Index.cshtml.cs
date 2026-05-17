using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WebApplication2.Pages;

public class Index : PageModel
{
    public async Task<IActionResult> OnGetAsync()
    {
        // Keep your existing HttpClient token fetching code here...
        return Page();
    }
}