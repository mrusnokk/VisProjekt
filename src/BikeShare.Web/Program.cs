using System.Collections.Concurrent;
using System.Globalization;
using BikeShare.Data;
using BikeShare.Domain.Common;
using BikeShare.Domain.Security;
using BikeShare.Web;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var appContext = new BikeShareAppContext();
var sessions = new ConcurrentDictionary<string, UserContext>();

UserContext? GetCurrentUser(HttpContext ctx)
{
    if (ctx.Request.Cookies.TryGetValue("bikeshare_sid", out var sid) && sessions.TryGetValue(sid, out var user))
        return user;
    return null;
}

IResult Html(string content) => Results.Content(content, "text/html; charset=utf-8");

app.MapGet("/", (HttpContext ctx) =>
{
    var user = GetCurrentUser(ctx);
    if (user is null) return Results.Redirect("/login");
    return user.Role == RoleUzivatele.Management
        ? Results.Redirect("/management")
        : Results.Redirect("/customer");
});

app.MapGet("/login", (HttpContext ctx) =>
{
    var msg = ctx.Request.Query["msg"].ToString();
    var err = ctx.Request.Query["err"].ToString();
    return Html(HtmlRenderer.RenderLogin(msg, err));
});

app.MapPost("/login", async (HttpContext ctx) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var email = form["email"].ToString();
    var heslo = form["heslo"].ToString();

    var user = appContext.AuthService.Prihlasit(email, heslo);
    if (user is null)
        return Html(HtmlRenderer.RenderLogin(errorMsg: "Neplatné uživatelské jméno nebo heslo."));

    if (user.Role == RoleUzivatele.Dispecer)
        return Html(HtmlRenderer.RenderLogin(errorMsg: "Pro roli Dispečer použijte desktopovou aplikaci BikeShare.WinForms."));

    var sid = Guid.NewGuid().ToString("N");
    sessions[sid] = user;
    ctx.Response.Cookies.Append("bikeshare_sid", sid, new CookieOptions { HttpOnly = true });

    return user.Role == RoleUzivatele.Management
        ? Results.Redirect("/management")
        : Results.Redirect("/customer");
});

app.MapGet("/logout", (HttpContext ctx) =>
{
    if (ctx.Request.Cookies.TryGetValue("bikeshare_sid", out var sid))
        sessions.TryRemove(sid, out _);
    ctx.Response.Cookies.Delete("bikeshare_sid");
    return Results.Redirect("/login?msg=" + Uri.EscapeDataString("Byl jste úspěšně odhlášen."));
});

app.MapGet("/customer", (HttpContext ctx) =>
{
    var user = GetCurrentUser(ctx);
    if (user is null || user.Role != RoleUzivatele.Zakaznik)
        return Results.Redirect("/login?err=" + Uri.EscapeDataString("Přihlaste se prosím jako zákazník."));

    var stanice = appContext.VypujckaService.ZiskejPrehledStanovist();
    var aktivni = appContext.VypujckaService.ZiskejAktivniVypujcku(user);
    var historie = appContext.VypujckaService.ZiskejHistoriiVypujcek(user);
    var cenik = appContext.SlevaService.ZiskejAktivniCenik();
    var jeZablokovan = appContext.VypujckaService.JeZakaznikZablokovan(user);

    var msg = ctx.Request.Query["msg"].ToString();
    var err = ctx.Request.Query["err"].ToString();
    return Html(HtmlRenderer.RenderCustomerDashboard(user, stanice, aktivni, historie, cenik, jeZablokovan, msg, err));
});

app.MapPost("/customer/pay-debt", (HttpContext ctx) =>
{
    var user = GetCurrentUser(ctx);
    if (user is null) return Results.Redirect("/login");

    try
    {
        var uhrazeno = appContext.VypujckaService.UhraditDluhAOdblokovat(user);
        return Results.Redirect("/customer?msg=" + Uri.EscapeDataString($"Dluh {uhrazeno} byl uhrazen a váš účet je opět odblokován."));
    }
    catch (Exception ex) when (ex is DomainValidationException or UnauthorizedDomainException or EntityNotFoundException)
    {
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString(ex.Message));
    }
    catch (Exception ex)
    {
        appContext.Logger.LogError("Web.PayDebt", ex);
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString("Nepodařilo se uhradit dluh."));
    }
});

app.MapPost("/customer/rent", async (HttpContext ctx) =>
{
    var user = GetCurrentUser(ctx);
    if (user is null) return Results.Redirect("/login");

    var form = await ctx.Request.ReadFormAsync();
    if (!int.TryParse(form["stanovisteId"], out var stanovisteId))
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString("Neplatné stanoviště."));

    try
    {
        var result = appContext.VypujckaService.VytvoritVypujcku(user, stanovisteId);
        return result.Uspech
            ? Results.Redirect("/customer?msg=" + Uri.EscapeDataString(result.Zprava))
            : Results.Redirect("/customer?err=" + Uri.EscapeDataString(result.Zprava));
    }
    catch (Exception ex) when (ex is DomainValidationException or UnauthorizedDomainException or EntityNotFoundException)
    {
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString(ex.Message));
    }
    catch (Exception ex)
    {
        appContext.Logger.LogError("Web.Rent", ex);
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString("Nepodařilo se zahájit výpůjčku."));
    }
});

app.MapPost("/customer/finish", async (HttpContext ctx) =>
{
    var user = GetCurrentUser(ctx);
    if (user is null) return Results.Redirect("/login");

    var form = await ctx.Request.ReadFormAsync();
    if (!int.TryParse(form["vypujckaId"], out var vypujckaId) ||
        !int.TryParse(form["stanovisteId"], out var stanovisteId))
    {
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString("Neplatné parametry ukončení výpůjčky."));
    }

    var simulovatSelhani = string.Equals(form["simulovatSelhani"], "true", StringComparison.OrdinalIgnoreCase);

    try
    {
        var result = appContext.VypujckaService.UkoncitVypujcku(user, vypujckaId, stanovisteId, simulovatSelhani);
        return result.PlatbaSchvalena
            ? Results.Redirect("/customer?msg=" + Uri.EscapeDataString(result.Zprava))
            : Results.Redirect("/customer?err=" + Uri.EscapeDataString(result.Zprava));
    }
    catch (Exception ex) when (ex is DomainValidationException or UnauthorizedDomainException or EntityNotFoundException)
    {
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString(ex.Message));
    }
    catch (Exception ex)
    {
        appContext.Logger.LogError("Web.Finish", ex);
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString("Nepodařilo se ukončit výpůjčku."));
    }
});

app.MapPost("/customer/defect", async (HttpContext ctx) =>
{
    var user = GetCurrentUser(ctx);
    if (user is null) return Results.Redirect("/login");

    var form = await ctx.Request.ReadFormAsync();
    if (!int.TryParse(form["vypujckaId"], out var vypujckaId))
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString("Neplatná výpůjčka."));

    var typZavady = form["typZavady"].ToString();
    var popisZavady = form["popisZavady"].ToString();

    try
    {
        var ukol = appContext.VypujckaService.NahlasitDefekt(user, vypujckaId, typZavady, popisZavady);
        return Results.Redirect("/customer?msg=" + Uri.EscapeDataString($"Závada '{ukol.TypZavady}' byla nahlášena (úkol #{ukol.Id}). Jízda byla bezplatně ukončena, kolo vyřazeno z provozu a dispečink upozorněn."));
    }
    catch (Exception ex) when (ex is DomainValidationException or UnauthorizedDomainException or EntityNotFoundException)
    {
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString(ex.Message));
    }
    catch (Exception ex)
    {
        appContext.Logger.LogError("Web.Defect", ex);
        return Results.Redirect("/customer?err=" + Uri.EscapeDataString("Nepodařilo se odeslat hlášení závady."));
    }
});

app.MapGet("/management", (HttpContext ctx) =>
{
    var user = GetCurrentUser(ctx);
    if (user is null || user.Role != RoleUzivatele.Management)
        return Results.Redirect("/login?err=" + Uri.EscapeDataString("Přihlaste se prosím jako Management."));

    var stanice = appContext.VypujckaService.ZiskejPrehledStanovist();
    var akce = appContext.SlevaService.ZiskejVsechnyAkce();
    var cenik = appContext.SlevaService.ZiskejAktivniCenik();

    var msg = ctx.Request.Query["msg"].ToString();
    var err = ctx.Request.Query["err"].ToString();
    return Html(HtmlRenderer.RenderManagementDashboard(user, stanice, akce, cenik, msg, err));
});

app.MapPost("/management/discounts", async (HttpContext ctx) =>
{
    var user = GetCurrentUser(ctx);
    if (user is null) return Results.Redirect("/login");

    var form = await ctx.Request.ReadFormAsync();
    var nazev = form["nazev"].ToString();
    var slevaOk = decimal.TryParse(form["slevaProcent"], NumberStyles.Any, CultureInfo.InvariantCulture, out var slevaProcent);
    var odOk = DateTime.TryParse(form["platnostOd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var platnostOd);
    var doOk = DateTime.TryParse(form["platnostDo"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var platnostDo);
    var stanovisteIds = form["stanovisteIds"].Select(s => int.TryParse(s, out var id) ? id : 0).Where(id => id > 0).ToList();

    if (!slevaOk || !odOk || !doOk)
        return Results.Redirect("/management?err=" + Uri.EscapeDataString("Vyplňte prosím platná čísla a data."));

    try
    {
        var akce = appContext.SlevaService.VytvoritSlevovouAkci(
            user, nazev, slevaProcent, platnostOd, platnostDo.AddHours(23).AddMinutes(59), stanovisteIds);
        return Results.Redirect("/management?msg=" + Uri.EscapeDataString($"Slevová akce '{akce.Nazev}' ({akce.SlevaProcent:0.#} %) byla uložena do XML katalogu."));
    }
    catch (Exception ex) when (ex is DomainValidationException or UnauthorizedDomainException)
    {
        return Results.Redirect("/management?err=" + Uri.EscapeDataString(ex.Message));
    }
    catch (Exception ex)
    {
        appContext.Logger.LogError("Web.CreateDiscount", ex);
        return Results.Redirect("/management?err=" + Uri.EscapeDataString("Nepodařilo se uložit slevovou akci."));
    }
});

app.Run();
