using Microsoft.AspNetCore.Mvc;
using Sloy.Data;
using Sloy.Models;
namespace Sloy.Controllers;

public class CatalogController(Store db) : Controller
{
    public IActionResult Index(string q = "", string category = "") { q = (q ?? "").Trim(); category ??= ""; if (q.Length > 100) q = q[..100]; var products = db.Products(category: category).Where(p => q == "" || (p.Name + " " + p.Description).Contains(q, StringComparison.OrdinalIgnoreCase)).ToList(); return View(new CatalogVm(products, q, category) { Categories=db.Categories() }); }
    public IActionResult Product(int id) { var p = db.Product(id); return p is not { Active: true } ? NotFound() : View(new ProductVm(p, db.Fillings(productId:p.Id)) { Images=db.Images(p.Id) }); }
}
