namespace DemoMVC.Controllers
{

    using Microsoft.AspNetCore.Mvc;
    using Microsoft.AspNetCore.Authorization;

    [AllowAnonymous]
    public class LessonController : Controller
    {
        public IActionResult Lesson4()
        {
            return View();
        }
           public IActionResult Lesson5()
        {
            return View();
        }
    }
}