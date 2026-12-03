using System.Net;
using System.Text;
using BikeShare.Domain.Common;
using BikeShare.Domain.Entities;
using BikeShare.Domain.Security;
using BikeShare.Domain.Services;

namespace BikeShare.Web;

public static class HtmlRenderer
{
    private static string E(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);

    public static string RenderLayout(string title, UserContext? user, string bodyHtml, string? infoMsg = null, string? errorMsg = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"cs\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        sb.AppendLine($"<title>{E(title)} – BikeShare</title>");
        sb.AppendLine(@"<style>
            body { font-family: 'Segoe UI', Arial, sans-serif; margin: 0; background: #f4f6f9; color: #1e293b; }
            header { background: #1e3a5f; color: #fff; padding: 14px 24px; display: flex; justify-content: space-between; align-items: center; }
            header a { color: #93c5fd; text-decoration: none; margin-left: 16px; }
            main { max-width: 1000px; margin: 24px auto; padding: 0 16px; }
            .card { background: #fff; border-radius: 8px; padding: 20px; margin-bottom: 20px; box-shadow: 0 1px 4px rgba(0,0,0,0.08); }
            h1, h2, h3 { margin-top: 0; color: #0f172a; }
            table { width: 100%; border-collapse: collapse; margin-top: 10px; }
            th, td { border-bottom: 1px solid #e2e8f0; padding: 10px 8px; text-align: left; }
            th { background: #f8fafc; font-weight: 600; }
            .btn { display: inline-block; padding: 8px 14px; border: none; border-radius: 5px; cursor: pointer; font-size: 14px; text-decoration: none; }
            .btn-primary { background: #2563eb; color: #fff; }
            .btn-danger { background: #dc2626; color: #fff; }
            .btn-success { background: #16a34a; color: #fff; }
            .btn-secondary { background: #64748b; color: #fff; }
            .alert { padding: 12px 16px; border-radius: 6px; margin-bottom: 16px; }
            .alert-info { background: #dcfce7; border: 1px solid #86efac; color: #166534; }
            .alert-error { background: #fee2e2; border: 1px solid #fca5a5; color: #991b1b; }
            .badge { display: inline-block; padding: 2px 8px; border-radius: 12px; font-size: 12px; font-weight: 600; }
            .badge-green { background: #dcfce7; color: #166534; }
            .badge-red { background: #fee2e2; color: #991b1b; }
            .badge-blue { background: #dbeafe; color: #1e40af; }
            .form-row { margin-bottom: 12px; }
            label { display: block; font-weight: 600; margin-bottom: 4px; }
            input[type=text], input[type=password], input[type=number], input[type=date], select, textarea {
                width: 100%; max-width: 420px; padding: 8px; border: 1px solid #cbd5e1; border-radius: 4px; box-sizing: border-box;
            }
            .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(300px, 1fr)); gap: 16px; }
        </style></head><body>");

        sb.AppendLine("<header>");
        sb.AppendLine("<div><strong>BikeShare</strong> – Informační systém sdílených kol</div>");
        sb.AppendLine("<div>");
        if (user is not null)
        {
            sb.AppendLine($"<span>Přihlášen: <strong>{E(user.Jmeno)}</strong> ({E(user.Role.ToString())})</span>");
            if (user.Role == RoleUzivatele.Zakaznik)
                sb.AppendLine("<a href=\"/customer\">Zákaznická zóna</a>");
            if (user.Role == RoleUzivatele.Management)
                sb.AppendLine("<a href=\"/management\">Portál Managementu</a>");
            sb.AppendLine("<a href=\"/logout\">Odhlásit</a>");
        }
        sb.AppendLine("</div></header><main>");

        if (!string.IsNullOrWhiteSpace(infoMsg))
            sb.AppendLine($"<div class=\"alert alert-info\">{E(infoMsg)}</div>");
        if (!string.IsNullOrWhiteSpace(errorMsg))
            sb.AppendLine($"<div class=\"alert alert-error\">{E(errorMsg)}</div>");

        sb.AppendLine(bodyHtml);
        sb.AppendLine("</main></body></html>");
        return sb.ToString();
    }

    public static string RenderLogin(string? infoMsg = null, string? errorMsg = null)
    {
        var body = @"
<div class=""card"">
  <h2>Přihlášení do webového rozhraní</h2>
  <form method=""post"" action=""/login"">
    <div class=""form-row"">
      <label for=""email"">E-mail</label>
      <input type=""text"" id=""email"" name=""email"" value=""zakaznik@bikeshare.cz"" required />
    </div>
    <div class=""form-row"">
      <label for=""heslo"">Heslo</label>
      <input type=""password"" id=""heslo"" name=""heslo"" value=""heslo123"" required />
    </div>
    <button type=""submit"" class=""btn btn-primary"">Přihlásit se</button>
  </form>
</div>
<div class=""card"">
  <h3>Testovací účty (heslo: <code>heslo123</code>)</h3>
  <ul>
    <li><strong>Zákazník (UC 05, UC 06, UC 07):</strong> <code>zakaznik@bikeshare.cz</code> nebo <code>eva@bikeshare.cz</code></li>
    <li><strong>Management (UC 21):</strong> <code>manager@bikeshare.cz</code></li>
    <li><em>Pro roli Dispečer (UC 15) spusťte desktopovou aplikaci <strong>BikeShare.WinForms</strong> (<code>dispecer@bikeshare.cz</code>).</em></li>
  </ul>
</div>";
        return RenderLayout("Přihlášení", null, body, infoMsg, errorMsg);
    }

    public static string RenderCustomerDashboard(
        UserContext user,
        IReadOnlyList<StanovistePrehledDto> stanice,
        VypujckaPrehledDto? aktivni,
        IReadOnlyList<VypujckaPrehledDto> historie,
        Cenik aktivniCenik,
        bool jeZablokovan,
        string? infoMsg = null,
        string? errorMsg = null)
    {
        var sb = new StringBuilder();

        if (jeZablokovan)
        {
            sb.AppendLine("<div class=\"card\" style=\"border-left: 5px solid #dc2626; background: #fef2f2;\">");
            sb.AppendLine("<h2>Účet je dočasně zablokován (neuhrazená výpůjčka)</h2>");
            sb.AppendLine("<p>Pro další výpůjčky prosím uhraďte neuhrazený dluh z předchozí jízdy.</p>");
            sb.AppendLine("<form method=\"post\" action=\"/customer/pay-debt\" style=\"margin:0;\">");
            sb.AppendLine("<button type=\"submit\" class=\"btn btn-success\">Uhradit dluh a odblokovat účet</button>");
            sb.AppendLine("</form></div>");
        }

        if (aktivni is not null)
        {
            var kodKola = aktivni.KodKola;
            sb.AppendLine("<div class=\"card\">");
            sb.AppendLine($"<h2>Aktivní výpůjčka #{aktivni.Id} – Kolo {E(kodKola)}</h2>");
            sb.AppendLine($"<p>Zahájeno: <strong>{aktivni.CasStart.ToLocalTime():dd.MM.yyyy HH:mm:ss}</strong> | Sazba: <strong>{E(aktivniCenik.CenaZaMinutu.ToString())}/min</strong></p>");
            sb.AppendLine("<div class=\"grid\">");

            sb.AppendLine("<div style=\"border:1px solid #e2e8f0; padding:14px; border-radius:6px;\">");
            sb.AppendLine("<h3>UC 06 – Ukončit výpůjčku a zaplatit</h3>");
            sb.AppendLine("<form method=\"post\" action=\"/customer/finish\">");
            sb.AppendLine($"<input type=\"hidden\" name=\"vypujckaId\" value=\"{aktivni.Id}\" />");
            sb.AppendLine("<div class=\"form-row\"><label>Cílové stanoviště vrácení</label><select name=\"stanovisteId\">");
            foreach (var s in stanice)
                sb.AppendLine($"<option value=\"{s.Id}\">{E(s.Nazev)} (volných míst: {s.VolnaMista})</option>");
            sb.AppendLine("</select></div>");
            sb.AppendLine("<div class=\"form-row\"><label><input type=\"checkbox\" name=\"simulovatSelhani\" value=\"true\" /> Simulovat zamítnutou platbu (alternativní scénář)</label></div>");
            sb.AppendLine("<button type=\"submit\" class=\"btn btn-success\">Ukončit jízdu a zaplatit</button>");
            sb.AppendLine("</form></div>");

            sb.AppendLine("<div style=\"border:1px solid #e2e8f0; padding:14px; border-radius:6px;\">");
            sb.AppendLine("<h3>UC 07 – Nahlásit defekt na kole</h3>");
            sb.AppendLine("<form method=\"post\" action=\"/customer/defect\">");
            sb.AppendLine($"<input type=\"hidden\" name=\"vypujckaId\" value=\"{aktivni.Id}\" />");
            sb.AppendLine(@"<div class=""form-row""><label>Typ závady *</label>
                <select name=""typZavady"">
                    <option value="""">-- Vyberte typ závady --</option>
                    <option value=""Defekt pneumatiky"">Defekt pneumatiky</option>
                    <option value=""Nefunkční brzdy"">Nefunkční brzdy</option>
                    <option value=""Spadlý/poškozený řetěz"">Spadlý/poškozený řetěz</option>
                    <option value=""Nefunkční světlo"">Nefunkční světlo</option>
                    <option value=""Jiná závada"">Jiná závada</option>
                </select></div>");
            sb.AppendLine("<div class=\"form-row\"><label>Popis (nepovinné)</label><textarea name=\"popisZavady\" rows=\"2\" placeholder=\"Upřesněte závadu...\"></textarea></div>");
            sb.AppendLine("<button type=\"submit\" class=\"btn btn-danger\">Nahlásit defekt</button>");
            sb.AppendLine("</form></div>");

            sb.AppendLine("</div></div>");
        }

        sb.AppendLine("<div class=\"card\">");
        sb.AppendLine("<h2>UC 05 – Přehled stanovišť a vypůjčení kola</h2>");
        sb.AppendLine($"<p>Aktivní ceník (z XML): <strong>{E(aktivniCenik.Nazev)}</strong> – {E(aktivniCenik.CenaZaMinutu.ToString())} / min</p>");
        sb.AppendLine("<table><thead><tr><th>Stanoviště</th><th>Adresa</th><th>Volná kola</th><th>Aktivní sleva (XML)</th><th>Akce</th></tr></thead><tbody>");
        foreach (var s in stanice)
        {
            var badge = s.VolnaKola > 0
                ? $"<span class=\"badge badge-green\">{s.VolnaKola} / {s.Kapacita}</span>"
                : $"<span class=\"badge badge-red\">0 / {s.Kapacita}</span>";
            var slevaHtml = s.AktivniSlevaPopis is not null
                ? $"<span class=\"badge badge-blue\">{E(s.AktivniSlevaPopis)}</span>"
                : "–";

            sb.AppendLine("<tr>");
            sb.AppendLine($"<td><strong>{E(s.Nazev)}</strong></td>");
            sb.AppendLine($"<td>{E(s.Adresa)}</td>");
            sb.AppendLine($"<td>{badge}</td>");
            sb.AppendLine($"<td>{slevaHtml}</td>");
            sb.AppendLine("<td>");
            if (aktivni is null)
            {
                sb.AppendLine($"<form method=\"post\" action=\"/customer/rent\" style=\"margin:0;\"><input type=\"hidden\" name=\"stanovisteId\" value=\"{s.Id}\" /><button type=\"submit\" class=\"btn btn-primary\">Vypůjčit kolo</button></form>");
            }
            else
            {
                sb.AppendLine("<em>Probíhá jízda</em>");
            }
            sb.AppendLine("</td></tr>");
        }
        sb.AppendLine("</tbody></table></div>");

        sb.AppendLine("<div class=\"card\">");
        sb.AppendLine("<h2>Historie mých výpůjček</h2>");
        if (historie.Count == 0)
        {
            sb.AppendLine("<p>Zatím nemáte žádné výpůjčky.</p>");
        }
        else
        {
            sb.AppendLine("<table><thead><tr><th>#</th><th>Kolo</th><th>Začátek</th><th>Konec</th><th>Cena</th><th>Stav</th></tr></thead><tbody>");
            foreach (var v in historie)
            {
                var konec = v.CasKonec.HasValue ? v.CasKonec.Value.ToLocalTime().ToString("dd.MM.yyyy HH:mm") : "–";
                sb.AppendLine($"<tr><td>{v.Id}</td><td>{E(v.KodKola)}</td><td>{v.CasStart.ToLocalTime():dd.MM.yyyy HH:mm}</td><td>{konec}</td><td>{E(v.Cena.ToString())}</td><td>{E(v.Stav.ToString())}</td></tr>");
            }
            sb.AppendLine("</tbody></table>");
        }
        sb.AppendLine("</div>");

        return RenderLayout("Zákaznická zóna", user, sb.ToString(), infoMsg, errorMsg);
    }

    public static string RenderManagementDashboard(
        UserContext user,
        IReadOnlyList<StanovistePrehledDto> stanice,
        IReadOnlyList<SlevovaAkce> akce,
        Cenik aktivniCenik,
        string? infoMsg = null,
        string? errorMsg = null)
    {
        var sb = new StringBuilder();
        var today = DateTime.Today.ToString("yyyy-MM-dd");
        var nextWeek = DateTime.Today.AddDays(7).ToString("yyyy-MM-dd");

        sb.AppendLine("<div class=\"card\">");
        sb.AppendLine("<h2>UC 21 – Tvorba slevové a promo akce (úložiště XML)</h2>");
        sb.AppendLine($"<p>Aktivní základní ceník: <strong>{E(aktivniCenik.Nazev)}</strong> ({E(aktivniCenik.CenaZaMinutu.ToString())}/min)</p>");
        sb.AppendLine("<form method=\"post\" action=\"/management/discounts\">");
        sb.AppendLine("<div class=\"form-row\"><label>Název kampaně *</label><input type=\"text\" name=\"nazev\" placeholder=\"např. Víkendová akce Poruba\" required /></div>");
        sb.AppendLine("<div class=\"form-row\"><label>Sleva v % (1–100) *</label><input type=\"number\" name=\"slevaProcent\" min=\"1\" max=\"100\" value=\"25\" required /></div>");
        sb.AppendLine($"<div class=\"form-row\"><label>Platnost od *</label><input type=\"date\" name=\"platnostOd\" value=\"{today}\" required /></div>");
        sb.AppendLine($"<div class=\"form-row\"><label>Platnost do *</label><input type=\"date\" name=\"platnostDo\" value=\"{nextWeek}\" required /></div>");
        sb.AppendLine("<div class=\"form-row\"><label>Vyberte stanoviště *</label>");
        foreach (var s in stanice)
        {
            sb.AppendLine($"<label style=\"font-weight:normal;\"><input type=\"checkbox\" name=\"stanovisteIds\" value=\"{s.Id}\" /> {E(s.Nazev)}</label>");
        }
        sb.AppendLine("</div>");
        sb.AppendLine("<button type=\"submit\" class=\"btn btn-primary\">Uložit kampaň do XML</button>");
        sb.AppendLine("</form></div>");

        sb.AppendLine("<div class=\"card\">");
        sb.AppendLine("<h2>Uložené slevové akce (<code>data/katalog.xml</code>)</h2>");
        sb.AppendLine("<table><thead><tr><th>ID</th><th>Název</th><th>Sleva</th><th>Platnost</th><th>Stanoviště ID</th><th>Aktivní</th></tr></thead><tbody>");
        foreach (var a in akce)
        {
            sb.AppendLine($"<tr><td>{a.Id}</td><td><strong>{E(a.Nazev)}</strong></td><td>{a.SlevaProcent:0.#} %</td><td>{a.PlatnostOd:dd.MM.yyyy} – {a.PlatnostDo:dd.MM.yyyy}</td><td>{E(string.Join(", ", a.StanovisteIds))}</td><td>{(a.JeAktivni ? "Ano" : "Ne")}</td></tr>");
        }
        sb.AppendLine("</tbody></table></div>");

        return RenderLayout("Portál Managementu", user, sb.ToString(), infoMsg, errorMsg);
    }
}
