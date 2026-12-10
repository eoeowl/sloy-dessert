using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sloy.Data;
using Sloy.Models;
namespace Sloy.Controllers;

[Authorize]
public class OrdersController(Store db) : Controller
{
    int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    public IActionResult Index(string status = "") { var c = db.User(Uid); return c == null ? NotFound() : View(new OrdersVm(db.Orders(Uid).Where(o => string.IsNullOrEmpty(status) || o.Status == status).ToList(), c, status)); }
    [HttpGet]
    public IActionResult Checkout(int productId, int fillingId = 0, int weightGrams = 2000, string inscription = "", string comment = "")
    {
        inscription ??= ""; comment ??= ""; var p = db.Product(productId); if (p is not { Active: true }) return NotFound(); var c = db.User(Uid)!; var fs = db.Fillings(productId:p.Id); if (fs.Count == 0) return RedirectToAction("Index", "Catalog"); var f = new CheckoutForm { ProductId = p.Id, FillingId = fs.Any(x => x.Id == fillingId) ? fillingId : fs[0].Id, WeightGrams = weightGrams, Inscription = inscription.Length <= 80 ? inscription : inscription[..80], Comment = comment.Length <= 1000 ? comment : comment[..1000], CustomerName = c.Name, Email = c.Email, Phone = c.Phone, PickupDate = DateOnly.FromDateTime(DateTime.Today).AddDays(p.LeadDays).ToString("yyyy-MM-dd"), RequestKey = Guid.NewGuid().ToString() }; if (weightGrams < p.MinWeight || weightGrams > 10000 || weightGrams % 500 != 0 || (p.Unit == "шт." && weightGrams % 1000 != 0)) f.WeightGrams = p.MinWeight; return View(new CheckoutVm(f, p, fs) { Times=db.PickupTimes() });
    }
    [HttpPost] public IActionResult Checkout([Bind(Prefix = "Form")] CheckoutForm f) { var p = db.Product(f.ProductId); if (p is not { Active: true }) return NotFound(); var fs = db.Fillings(productId:p.Id); var fill = fs.FirstOrDefault(x => x.Id == f.FillingId); if (fill == null) ModelState.AddModelError("Form.FillingId", "Выберите доступную начинку"); if (f.WeightGrams < p.MinWeight || f.WeightGrams % 500 != 0 || (p.Unit == "шт." && f.WeightGrams % 1000 != 0)) ModelState.AddModelError("Form.WeightGrams", "Недопустимый вес или количество"); if (!DateOnly.TryParseExact(f.PickupDate, "yyyy-MM-dd", out var date) || date < DateOnly.FromDateTime(DateTime.Today).AddDays(p.LeadDays) || date > DateOnly.FromDateTime(DateTime.Today).AddDays(180)) ModelState.AddModelError("Form.PickupDate", $"Выберите дату не раньше чем через {p.LeadDays} дн. и не дальше полугода"); if (!db.PickupTimes().Contains(f.PickupTime)) ModelState.AddModelError("Form.PickupTime", "Выберите время из списка"); if (!Guid.TryParse(f.RequestKey, out _)) ModelState.AddModelError("", "Обновите страницу оформления заказа"); if (!ModelState.IsValid) return View(new CheckoutVm(f, p, fs) { Times=db.PickupTimes() }); try { var id = db.PlaceOrder(Uid, f, p, fill!); return RedirectToAction(nameof(Success), new { id }); } catch (InvalidOperationException ex) { ModelState.AddModelError("", ex.Message); return View(new CheckoutVm(f,p,fs) { Times=db.PickupTimes() }); } }
    public IActionResult Success(int id) { var o = db.Order(id); return o == null || o.UserId != Uid ? NotFound() : View(o); }
    [HttpPost] public IActionResult Cancel(int id) { if (!db.Cancel(id, Uid)) { TempData["Error"] = "Заказ уже подтверждён или недоступен. Свяжитесь с кондитером."; } else TempData["Success"] = "Заявка отменена"; return RedirectToAction(nameof(Index)); }
}
