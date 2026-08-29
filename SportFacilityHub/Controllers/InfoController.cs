using Microsoft.AspNetCore.Mvc;

namespace SportFacilityHub.Controllers
{
    /// <summary>Public info pages linked from the footer - no login required.</summary>
    public class InfoController : Controller
    {
        public IActionResult About() => View();
        public IActionResult Terms() => View();
    }
}
