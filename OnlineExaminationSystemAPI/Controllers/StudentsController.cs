using Microsoft.AspNetCore.Mvc;

namespace OnlineExaminationSystem.Server.Controllers
{
    public class StudentsController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
