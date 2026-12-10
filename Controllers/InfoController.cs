using Microsoft.AspNetCore.Mvc;
namespace Sloy.Controllers;

public class InfoController : Controller
{
    public IActionResult How() => View();
    public IActionResult Privacy() => View();
    public IActionResult Denied() { Response.StatusCode = 403; return View("Message", ("Нет доступа", "Этот раздел доступен только кондитеру.")); }
    public IActionResult Error() { Response.StatusCode = 500; return View("Message", ("Не удалось выполнить запрос", "Попробуйте ещё раз. Если ошибка повторится, свяжитесь с кондитером.")); }
    public IActionResult Status(int code) { Response.StatusCode = code; return View("Message", (code == 404 ? "Страница не найдена" : code == 429 ? "Слишком много попыток" : "Не удалось выполнить запрос", code == 404 ? "Возможно, изделие больше не доступно. Вернитесь в каталог." : code == 429 ? "Подождите минуту и попробуйте войти снова." : "Обновите страницу и попробуйте ещё раз.")); }
}
