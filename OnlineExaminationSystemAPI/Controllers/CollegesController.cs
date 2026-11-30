using Microsoft.AspNetCore.Mvc;

namespace OnlineExaminationSystem.Server.Controllers
{
    public class CollegesController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
