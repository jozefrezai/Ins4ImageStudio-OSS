using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Ins4ImageStudio.Pages.Account;

[AllowAnonymous]
public sealed class AccessDeniedModel : PageModel { }
