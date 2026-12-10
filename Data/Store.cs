using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Identity;
using Sloy.Models;
namespace Sloy.Data;
/// <summary>Все запросы выполняются через ADO.NET (Microsoft.Data.Sqlite), без Entity Framework.</summary>
public sealed partial class Store
{
    readonly string connection; readonly IWebHostEnvironment env; readonly IConfiguration config;
    readonly PasswordHasher<string> hasher = new();
    public Store(IWebHostEnvironment environment, IConfiguration configuration) { env = environment; config = configuration; var dir = Environment.GetEnvironmentVariable("SLOY_DATA_DIR") ?? Path.Combine(env.ContentRootPath, "App_Data"); Directory.CreateDirectory(dir); connection = new SqliteConnectionStringBuilder { DataSource = Path.Combine(dir, "sloy.db"), ForeignKeys = true, DefaultTimeout = 10 }.ToString(); }
    SqliteConnection Open() { var c = new SqliteConnection(connection); c.Open(); return c; }
    static SqliteCommand Command(SqliteConnection c, string sql, params (string, object?)[] p) { var cmd = c.CreateCommand(); cmd.CommandText = sql; foreach (var (k, v) in p) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value); return cmd; }
    int Run(string sql, params (string, object?)[] p) { using var c = Open(); using var cmd = Command(c, sql, p); return cmd.ExecuteNonQuery(); }
    T? One<T>(string sql, Func<SqliteDataReader, T> read, params (string, object?)[] p) where T : class { using var c = Open(); using var cmd = Command(c, sql, p); using var r = cmd.ExecuteReader(); return r.Read() ? read(r) : null; }
    List<T> All<T>(string sql, Func<SqliteDataReader, T> read, params (string, object?)[] p) { using var c = Open(); using var cmd = Command(c, sql, p); using var r = cmd.ExecuteReader(); var list = new List<T>(); while (r.Read()) list.Add(read(r)); return list; }
    static Product P(SqliteDataReader r) => new(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5), r.GetString(6), r.GetInt32(7), r.GetInt32(8), r.GetString(9), r.GetBoolean(10));
    static Filling F(SqliteDataReader r) => new(r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetBoolean(3));
    static Customer C(SqliteDataReader r) => new(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5));
    static Order O(SqliteDataReader r) => new(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt32(6), r.GetString(7), r.GetInt32(8), r.GetInt32(9), r.GetString(10), r.GetString(11), r.GetString(12), r.GetString(13), r.GetString(14), r.GetString(15), r.GetString(16), r.GetString(17), r.GetString(18), r.GetString(19));
    const string ProductSelect = "SELECT p.Id,p.Name,p.Description,p.Ingredients,c.Name,p.Price,p.Unit,p.MinWeight,p.LeadDays,COALESCE((SELECT Path FROM ProductImages WHERE ProductId=p.Id ORDER BY IsPrimary DESC,SortOrder,Id LIMIT 1),'/images/raspberry.jpg'),p.Active FROM Products p JOIN Categories c ON c.Id=p.CategoryId";
    const string UserSelect = "SELECT u.Id,u.Name,u.Email,u.Phone,u.PasswordHash,CASE WHEN EXISTS(SELECT 1 FROM UserRoles ur JOIN Roles r ON r.Id=ur.RoleId WHERE ur.UserId=u.Id AND r.Code='Admin') THEN 'Admin' ELSE 'Customer' END FROM Users u";
    const string OrderSelect = "SELECT o.Id,o.UserId,i.ProductId,i.ProductName,i.Image,i.FillingName,i.WeightGrams,i.Unit,i.UnitPrice,o.Total,i.Inscription,o.Comment,o.CustomerName,o.Email,o.Phone,o.PickupDate,t.Label,s.Name,o.AdminNote,o.CreatedAt FROM Orders o JOIN OrderItems i ON i.OrderId=o.Id JOIN PickupSlots t ON t.Id=o.PickupSlotId JOIN OrderStatuses s ON s.Id=o.StatusId";
    static SqliteCommand TransactionCommand(SqliteConnection c, SqliteTransaction tx, string sql, params (string, object?)[] p)
    { var cmd=Command(c,sql,p); cmd.Transaction=tx; return cmd; }
    public void Initialize()
    {
        using (var c=Open()) Schema.Ensure(c);
        Run("PRAGMA journal_mode=WAL;");
        Run("INSERT OR IGNORE INTO Categories(Name,SortOrder) VALUES('Праздничные торты',4)");
        if (Fillings(true).Count == 0) foreach (var name in new[] { "Малина", "Клубника", "Вишня" }) SaveFilling(new() { Name = name });
        if (Products(true).Count == 0)
        {
            using var stream=typeof(Store).Assembly.GetManifestResourceStream("Sloy.Data.catalog.json")!;
            var seeds=System.Text.Json.JsonSerializer.Deserialize<List<ProductForm>>(stream)!;
            foreach(var p in seeds)
            {
                Run("INSERT OR IGNORE INTO Categories(Name) VALUES($n)",("$n",p.Category));
                SaveProduct(p);
            }
        }
        RefreshInitialPhotos();
        using (var c = Open()) { using var cmd = Command(c, "SELECT COUNT(*) FROM UserRoles ur JOIN Roles r ON r.Id=ur.RoleId WHERE r.Code='Admin'"); if (Convert.ToInt32(cmd.ExecuteScalar()) == 0) { var email = Environment.GetEnvironmentVariable("SLOY_ADMIN_EMAIL"); var password = Environment.GetEnvironmentVariable("SLOY_ADMIN_PASSWORD"); if (env.IsDevelopment()) { email ??= "admin@sloy.local"; password ??= "SloyAdmin!2026"; } if (string.IsNullOrWhiteSpace(email) || password?.Length < 12 || password == null) throw new InvalidOperationException("При первом запуске задайте SLOY_ADMIN_EMAIL и SLOY_ADMIN_PASSWORD (не менее 12 символов). Для локальной демонстрации используйте профиль Development."); AddUser("Елена", email, "+7 (900) 000-00-00", password, "Admin"); } }
        if (env.IsDevelopment() && UserByEmail("anna@example.com") == null) { var uid = AddUser("Анна Смирнова", "anna@example.com", "+7 (900) 000-00-00", "SloyClient!2026"); var p = Product(1)!; for (var i = 0; i < 5; i++) { var form = new CheckoutForm { ProductId = 1, FillingId = 1, WeightGrams = 2000, CustomerName = "Анна Смирнова", Email = "anna@example.com", Phone = "+7 (900) 000-00-00", PickupDate = DateOnly.FromDateTime(DateTime.Today).AddDays(3 + i).ToString("yyyy-MM-dd"), PickupTime = "14:00–16:00", Inscription = "С днём рождения!", Comment = "Нежно-розовый декор", RequestKey = Guid.NewGuid().ToString() }; var id = PlaceOrder(uid, form, p, Fillings()[0]); for (var step=1; step<=i; step++) UpdateOrder(id, Ui.Statuses[step-1], Ui.Statuses[step], "", null); } }

    }
    public List<string> Categories() => All("SELECT Name FROM Categories ORDER BY SortOrder,Id", r=>new TextValue(r.GetString(0))).Select(x=>x.Value).ToList();
    public List<string> PickupTimes() => All("SELECT Label FROM PickupSlots WHERE Active=1 ORDER BY SortOrder,Id", r=>new TextValue(r.GetString(0))).Select(x=>x.Value).ToList();
    record TextValue(string Value);
    public List<string> Images(int id) => All("SELECT Path FROM ProductImages WHERE ProductId=$id ORDER BY IsPrimary DESC,SortOrder,Id",r=>new TextValue(r.GetString(0)),("$id",id)).Select(x=>x.Value).ToList();
    public List<int> ProductFillingIds(int id) => All("SELECT FillingId FROM ProductFillings WHERE ProductId=$id",r=>new TextValue(r.GetInt32(0).ToString()),("$id",id)).Select(x=>int.Parse(x.Value)).ToList();
    public List<Product> Products(bool all=false,string q="",string category="") => All(ProductSelect+" WHERE ($all=1 OR p.Active=1) AND ($cat='' OR c.Name=$cat) ORDER BY p.Id",P,("$all",all),("$cat",category)).Where(p=>q==""||(p.Name+" "+p.Description).Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();
    public Product? Product(int id) => One(ProductSelect+" WHERE p.Id=$id",P,("$id",id));
    public List<Filling> Fillings(bool all=false,int? productId=null) => All("SELECT f.Id,f.Name,f.ExtraPrice,f.Active FROM Fillings f WHERE ($all=1 OR f.Active=1) AND ($pid IS NULL OR EXISTS(SELECT 1 FROM ProductFillings pf WHERE pf.ProductId=$pid AND pf.FillingId=f.Id)) ORDER BY f.Id",F,("$all",all),("$pid",productId));
    public int SaveProduct(ProductForm p)
    {
        using var c=Open(); using var tx=c.BeginTransaction();
        var sql=p.Id==0 ? "INSERT INTO Products(Name,Description,Ingredients,CategoryId,Price,Unit,MinWeight,LeadDays,Active) VALUES($n,$d,$i,(SELECT Id FROM Categories WHERE Name=$c),$p,$u,$w,$l,$a) RETURNING Id" : "UPDATE Products SET Name=$n,Description=$d,Ingredients=$i,CategoryId=(SELECT Id FROM Categories WHERE Name=$c),Price=$p,Unit=$u,MinWeight=$w,LeadDays=$l,Active=$a WHERE Id=$id RETURNING Id";
        using var cmd=TransactionCommand(c,tx,sql,("$n",p.Name.Trim()),("$d",p.Description.Trim()),("$i",p.Ingredients.Trim()),("$c",p.Category),("$p",p.Price),("$u",p.Unit),("$w",p.MinWeight),("$l",p.LeadDays),("$a",p.Active),("$id",p.Id));
        var id=Convert.ToInt32(cmd.ExecuteScalar());
        using(var clear=TransactionCommand(c,tx,"UPDATE ProductImages SET IsPrimary=0 WHERE ProductId=$id",("$id",id))) clear.ExecuteNonQuery();
        using(var image=TransactionCommand(c,tx,"INSERT INTO ProductImages(ProductId,Path,AltText,IsPrimary) VALUES($id,$path,$name,1) ON CONFLICT(ProductId,Path) DO UPDATE SET IsPrimary=1,AltText=excluded.AltText",("$id",id),("$path",p.Image),("$name",p.Name))) image.ExecuteNonQuery();
        if(p.FillingsSpecified||p.Id==0)
        {
            using(var clear=TransactionCommand(c,tx,"DELETE FROM ProductFillings WHERE ProductId=$id",("$id",id))) clear.ExecuteNonQuery();
            var ids=p.FillingsSpecified?p.FillingIds.Distinct().ToList():Fillings().Select(x=>x.Id).ToList();
            foreach(var fid in ids) { using var link=TransactionCommand(c,tx,"INSERT INTO ProductFillings VALUES($p,$f)",("$p",id),("$f",fid));link.ExecuteNonQuery(); }
        }
        tx.Commit(); return id;
    }
    public void SaveFilling(FillingForm f)
    { Run(f.Id==0?"INSERT INTO Fillings(Name,ExtraPrice,Active) VALUES($n,$p,$a)":"UPDATE Fillings SET Name=$n,ExtraPrice=$p,Active=$a WHERE Id=$id",("$n",f.Name.Trim()),("$p",f.ExtraPrice),("$a",f.Active),("$id",f.Id)); }
    public Customer? UserByEmail(string email)=>One(UserSelect+" WHERE u.Email=$email",C,("$email",email.Trim().ToLowerInvariant()));
    public Customer? User(int id)=>One(UserSelect+" WHERE u.Id=$id",C,("$id",id));
    public int AddUser(string name,string email,string phone,string password,string role="Customer")
    {
        using var c=Open();using var tx=c.BeginTransaction();email=email.Trim().ToLowerInvariant();
        using var cmd=TransactionCommand(c,tx,"INSERT INTO Users(Name,Email,Phone,PasswordHash) VALUES($n,$e,$p,$h) RETURNING Id",("$n",name.Trim()),("$e",email),("$p",phone.Trim()),("$h",hasher.HashPassword(email,password)));
        var id=Convert.ToInt32(cmd.ExecuteScalar());
        using var link=TransactionCommand(c,tx,"INSERT INTO UserRoles VALUES($uid,(SELECT Id FROM Roles WHERE Code=$role))",("$uid",id),("$role",role));link.ExecuteNonQuery();tx.Commit();return id;
    }
    public bool PasswordMatches(Customer c,string password)=>hasher.VerifyHashedPassword(c.Email,c.PasswordHash,password)!=PasswordVerificationResult.Failed;
    public void UpdateProfile(int id,ProfileForm f)=>Run("UPDATE Users SET Name=$n,Phone=$p WHERE Id=$id",("$n",f.Name.Trim()),("$p",f.Phone.Trim()),("$id",id));
    public int PlaceOrder(int userId,CheckoutForm f,Product p,Filling filling)
    {
        using var c=Open();using var tx=c.BeginTransaction();
        using(var previous=TransactionCommand(c,tx,"SELECT Id FROM Orders WHERE UserId=$u AND RequestKey=$k",("$u",userId),("$k",f.RequestKey)))
        { var found=previous.ExecuteScalar();if(found!=null){tx.Commit();return Convert.ToInt32(found);} }
        // Повторно читаем цену и доступность под блокировкой транзакции.
        using var current=TransactionCommand(c,tx,"SELECT p.Price+f.ExtraPrice,p.Unit,p.Name,COALESCE((SELECT Path FROM ProductImages WHERE ProductId=p.Id AND IsPrimary=1),'/images/raspberry.jpg'),f.Name FROM Products p JOIN ProductFillings pf ON pf.ProductId=p.Id JOIN Fillings f ON f.Id=pf.FillingId WHERE p.Id=$p AND f.Id=$f AND p.Active=1 AND f.Active=1",("$p",p.Id),("$f",filling.Id));
        int price;string unit,name,image,fillName;
        using(var r=current.ExecuteReader()) { if(!r.Read())throw new InvalidOperationException("Изделие или начинка больше недоступны. Обновите форму.");price=r.GetInt32(0);unit=r.GetString(1);name=r.GetString(2);image=r.GetString(3);fillName=r.GetString(4); }
        var total=(int)decimal.Round(price*f.WeightGrams/1000m,MidpointRounding.AwayFromZero);var now=DateTimeOffset.UtcNow.ToString("O");
        using var insert=TransactionCommand(c,tx,"INSERT INTO Orders(UserId,CustomerName,Email,Phone,PickupDate,PickupSlotId,StatusId,Total,Comment,CreatedAt,RequestKey) VALUES($u,$n,$e,$ph,$d,(SELECT Id FROM PickupSlots WHERE Label=$slot AND Active=1),1,$total,$comment,$now,$key) RETURNING Id",("$u",userId),("$n",f.CustomerName.Trim()),("$e",f.Email.Trim()),("$ph",f.Phone.Trim()),("$d",f.PickupDate),("$slot",f.PickupTime),("$total",total),("$comment",f.Comment?.Trim()??""),("$now",now),("$key",f.RequestKey));
        var id=Convert.ToInt32(insert.ExecuteScalar());
        using(var item=TransactionCommand(c,tx,"INSERT INTO OrderItems(OrderId,ProductId,FillingId,ProductName,Image,FillingName,WeightGrams,Unit,UnitPrice,Total,Inscription) VALUES($o,$p,$f,$n,$img,$fn,$w,$unit,$price,$total,$ins)",("$o",id),("$p",p.Id),("$f",filling.Id),("$n",name),("$img",image),("$fn",fillName),("$w",f.WeightGrams),("$unit",unit),("$price",price),("$total",total),("$ins",f.Inscription?.Trim()??"")))item.ExecuteNonQuery();
        AddHistory(c,tx,id,"Новый",userId,now,"");tx.Commit();return id;
    }
    static void AddHistory(SqliteConnection c,SqliteTransaction tx,int id,string status,int? actor,string at,string reason)
    { using var cmd=TransactionCommand(c,tx,"INSERT INTO OrderStatusHistory(OrderId,StatusId,ChangedByUserId,ChangedAt,Reason) VALUES($id,(SELECT Id FROM OrderStatuses WHERE Name=$s),$u,$at,$reason)",("$id",id),("$s",status),("$u",actor),("$at",at),("$reason",reason));cmd.ExecuteNonQuery(); }
    public List<StatusEvent> History(int id)=>All("SELECT s.Name,COALESCE(u.Name,'Система'),h.ChangedAt,h.Reason FROM OrderStatusHistory h JOIN OrderStatuses s ON s.Id=h.StatusId LEFT JOIN Users u ON u.Id=h.ChangedByUserId WHERE h.OrderId=$id ORDER BY h.Id",r=>new StatusEvent(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3)),("$id",id));
    public Order? Order(int id) { var order=One(OrderSelect+" WHERE o.Id=$id",O,("$id",id));if(order!=null)order.History=History(id);return order; }
    public List<Order> Orders(int? uid=null) { var orders=All(OrderSelect+" WHERE $uid IS NULL OR o.UserId=$uid ORDER BY o.Id DESC",O,("$uid",uid));foreach(var o in orders)o.History=History(o.Id);return orders; }
    public bool Cancel(int id,int uid)
    {
        using var c=Open();using var tx=c.BeginTransaction();using var cmd=TransactionCommand(c,tx,"UPDATE Orders SET StatusId=6 WHERE Id=$id AND UserId=$u AND StatusId=1",("$id",id),("$u",uid));
        if(cmd.ExecuteNonQuery()!=1)return false;AddHistory(c,tx,id,"Отменён",uid,DateTimeOffset.UtcNow.ToString("O"),"");tx.Commit();return true;
    }
    public static bool CanTransition(string from,string to)=>from==to||(from,to) switch { ("Новый","Подтверждён")=>true,("Новый","Отменён")=>true,("Подтверждён","В работе")=>true,("Подтверждён","Отменён")=>true,("В работе","Готов")=>true,("Готов","Выдан")=>true,_=>false };
    public bool UpdateOrder(int id,string expected,string status,string note,int? actor=null)
    {
        if(!CanTransition(expected,status))return false;
        using var c=Open();using var tx=c.BeginTransaction();
        using var cmd=TransactionCommand(c,tx,"UPDATE Orders SET StatusId=(SELECT Id FROM OrderStatuses WHERE Name=$s),AdminNote=$n WHERE Id=$id AND StatusId=(SELECT Id FROM OrderStatuses WHERE Name=$old)",("$s",status),("$n",note.Trim()),("$id",id),("$old",expected));
        if(cmd.ExecuteNonQuery()!=1)return false;
        if(expected!=status)AddHistory(c,tx,id,status,actor,DateTimeOffset.UtcNow.ToString("O"),"");tx.Commit();return true;
    }
    void RefreshInitialPhotos()
    {
        // Единовременная замена только исходных иллюстраций; пользовательские фото не затрагиваются.
        var photos=new[]{"raspberry","chocolate","pistachio","for-you","jardin","lace"};
        for(var i=0;i<photos.Length;i++)
        {
            var p=Product(i+1);if(p==null||!p.Image.EndsWith(".png")||!p.Image.StartsWith("/images/"))continue;
            Run("UPDATE ProductImages SET Path=$path WHERE ProductId=$id AND IsPrimary=1",("$path","/images/"+photos[i]+".jpg"),("$id",p.Id));
            if(p.Name=="Бенто «Для тебя»"||p.Name=="Трюфельный вечер"||p.Name=="Фисташковый мини")
            {
                var name=p.Id==4?"Торт «Для тебя»":p.Id==5?"Жардин":"Кружево";
                Run("UPDATE Products SET Name=$n,Description=$d,Ingredients=$ingredients,CategoryId=(SELECT Id FROM Categories WHERE Name=$c),Unit='кг',MinWeight=1000 WHERE Id=$id",("$n",name),("$d","Торт к празднику по индивидуальному заказу"),("$ingredients","Состав и аллергены уточняются при согласовании заказа."),("$c",p.Id==5?"Торты":"Праздничные торты"),("$id",p.Id));
            }
        }
    }
}
