using System.ComponentModel.DataAnnotations;
using System.Globalization;
namespace Sloy.Models;

public record Product(int Id, string Name, string Description, string Ingredients, string Category, int Price, string Unit, int MinWeight, int LeadDays, string Image, bool Active);
public record Filling(int Id, string Name, int ExtraPrice, bool Active);
public record Customer(int Id, string Name, string Email, string Phone, string PasswordHash, string Role);
public record StatusEvent(string Status, string Actor, string ChangedAt, string Reason);
public record Order(int Id, int UserId, int ProductId, string ProductName, string Image, string Filling, int WeightGrams, string Unit, int UnitPrice, int Total, string Inscription, string Comment, string CustomerName, string Email, string Phone, string PickupDate, string PickupTime, string Status, string AdminNote, string CreatedAt) { public List<StatusEvent> History { get; set; } = []; }
public static class Ui
{
    public static string Money(int value) => value.ToString("N0", CultureInfo.GetCultureInfo("ru-RU")) + " ₽";
    public static string Weight(int grams, string unit) => unit == "шт." ? (grams / 1000) + " шт." : (grams / 1000m).ToString("0.#", CultureInfo.GetCultureInfo("ru-RU")) + " кг";
    public static string Date(string date) => DateOnly.TryParse(date, out var d) ? d.ToString("d MMMM", CultureInfo.GetCultureInfo("ru-RU")) : date;
    public static readonly string[] Statuses = ["Новый", "Подтверждён", "В работе", "Готов", "Выдан", "Отменён"];
    public static readonly string[] Categories = ["Торты", "Бенто-торты", "Наборы десертов"];
    public static readonly string[] Times = ["10:00–12:00", "12:00–14:00", "14:00–16:00", "16:00–18:00", "18:00–20:00"];
}
public class LoginForm
{
    [Required(ErrorMessage = "Введите почту"), EmailAddress(ErrorMessage = "Проверьте адрес почты"), StringLength(160)] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Введите пароль"), StringLength(128)] public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
}
public class RegisterForm
{
    [Required(ErrorMessage = "Введите имя"), StringLength(80, MinimumLength = 2, ErrorMessage = "Имя — от 2 до 80 символов")] public string Name { get; set; } = "";
    [Required, EmailAddress(ErrorMessage = "Проверьте адрес почты"), StringLength(160)] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Введите телефон"), RegularExpression(@"\+?[\d\s()\-]{10,24}", ErrorMessage = "Проверьте номер телефона")] public string Phone { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 8, ErrorMessage = "Пароль — от 8 до 128 символов")] public string Password { get; set; } = "";
    [Compare(nameof(Password), ErrorMessage = "Пароли не совпадают")] public string ConfirmPassword { get; set; } = "";
    public string? ReturnUrl { get; set; }
}
public class ProfileForm
{
    [Required, StringLength(80, MinimumLength = 2)] public string Name { get; set; } = "";
    [Required, RegularExpression(@"\+?[\d\s()\-]{10,24}", ErrorMessage = "Проверьте номер телефона")] public string Phone { get; set; } = "";
}
public class CheckoutForm
{
    public int ProductId { get; set; }
    public int FillingId { get; set; }
    [Range(500, 10000, ErrorMessage = "Проверьте вес или количество")] public int WeightGrams { get; set; } = 2000;
    [StringLength(80)] public string? Inscription { get; set; } = "";
    [Required(ErrorMessage = "Введите имя"), StringLength(80)] public string CustomerName { get; set; } = "";
    [Required, EmailAddress(ErrorMessage = "Проверьте почту"), StringLength(160)] public string Email { get; set; } = "";
    [Required(ErrorMessage = "Введите телефон"), RegularExpression(@"\+?[\d\s()\-]{10,24}", ErrorMessage = "Проверьте номер телефона")] public string Phone { get; set; } = "";
    [Required(ErrorMessage = "Выберите дату")] public string PickupDate { get; set; } = "";
    [Required] public string PickupTime { get; set; } = "14:00–16:00";
    [StringLength(1000, ErrorMessage = "Комментарий — до 1000 символов")] public string? Comment { get; set; } = "";
    [Required] public string RequestKey { get; set; } = "";
}
public class ProductForm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Введите название"), StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(500)] public string Description { get; set; } = "";
    [Required, StringLength(1000)] public string Ingredients { get; set; } = "";
    public string Category { get; set; } = "Торты";
    [Range(100, 100000, ErrorMessage = "Цена — от 100 до 100 000 ₽")] public int Price { get; set; } = 1800;
    public string Unit { get; set; } = "кг";
    [Range(500, 10000)] public int MinWeight { get; set; } = 1000;
    [Range(1, 30)] public int LeadDays { get; set; } = 3;
    public string Image { get; set; } = "/images/raspberry.jpg";
    public bool Active { get; set; } = true;
    public IFormFile? Photo { get; set; }
    public List<int> FillingIds { get; set; } = [];
    public bool FillingsSpecified { get; set; }
}
public class FillingForm
{
    public int Id { get; set; }
    [Required, StringLength(80)] public string Name { get; set; } = "";
    [Range(0, 10000)] public int ExtraPrice { get; set; }
    public bool Active { get; set; } = true;
}
public record CatalogVm(List<Product> Products, string Query, string Category) { public List<string> Categories { get; set; } = []; }
public record ProductVm(Product Product, List<Filling> Fillings) { public List<string> Images { get; set; } = []; public List<string> Times { get; set; } = []; }
public record CheckoutVm(CheckoutForm Form, Product Product, List<Filling> Fillings) { public List<string> Images { get; set; } = []; public List<string> Times { get; set; } = []; }
public record OrdersVm(List<Order> Orders, Customer Customer, string Status);
public record AdminVm(List<Order> Orders, int Active, int New, int Today, int Revenue, string Query, string Status, string Date);
public record EditVm(ProductForm Form, List<Product> Products) { public List<string> Categories { get; set; } = []; public List<Filling> Fillings { get; set; } = []; }
