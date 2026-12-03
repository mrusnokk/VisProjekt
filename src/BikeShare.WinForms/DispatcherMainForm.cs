using BikeShare.Data;
using BikeShare.Domain.Common;
using BikeShare.Domain.Entities;
using BikeShare.Domain.Security;
using BikeShare.Domain.Services;

namespace BikeShare.WinForms;

public sealed class DispatcherMainForm : Form
{
    private readonly BikeShareAppContext _ctx;
    private readonly UserContext _user;

    private readonly DataGridView _gridBrokenBikes;
    private readonly DataGridView _gridTasks;
    private readonly DataGridView _gridAudit;
    private readonly ComboBox _cmbTechnik;
    private readonly ComboBox _cmbTypZavady;
    private readonly ComboBox _cmbPriorita;
    private readonly TextBox _txtPopis;
    private readonly Label _lblStatus;

    private IReadOnlyList<Kolo> _brokenBikes = Array.Empty<Kolo>();
    private IReadOnlyList<TechnikVytizeniDto> _technici = Array.Empty<TechnikVytizeniDto>();

    public DispatcherMainForm(BikeShareAppContext ctx, UserContext user)
    {
        _ctx = ctx;
        _user = user;

        Text = $"BikeControl – Dispečink ({user.Jmeno})";
        Width = 1120;
        Height = 680;
        StartPosition = FormStartPosition.CenterScreen;

        var topPanel = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.FromArgb(30, 58, 95) };
        var lblHeader = new Label
        {
            Text = $"BikeControl – Dispečink | Přihlášen: {user.Jmeno} ({user.Role})",
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11, FontStyle.Bold),
            Left = 16,
            Top = 14,
            AutoSize = true
        };
        var btnRefresh = new Button
        {
            Text = "Obnovit data",
            Width = 120,
            Height = 30,
            Top = 11,
            Left = 960,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            BackColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnRefresh.Click += (_, _) => LoadData();
        topPanel.Controls.AddRange(new Control[] { lblHeader, btnRefresh });

        _lblStatus = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 30,
            Padding = new Padding(12, 6, 12, 0),
            BackColor = Color.FromArgb(241, 245, 249),
            Text = $"Sdílená databáze: {ctx.DataDirectory}"
        };

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 460,
            Padding = new Padding(8)
        };

        var lblBroken = new Label
        {
            Text = "Porouchaná kola (Stav: Mimo provoz)",
            Font = new Font("Segoe UI", 10, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 28
        };

        _gridBrokenBikes = new DataGridView
        {
            Dock = DockStyle.Top,
            Height = 220,
            ReadOnly = true,
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };

        var grpAssign = new GroupBox
        {
            Text = "UC 15 – Vytvoření a přiřazení servisního úkolu",
            Dock = DockStyle.Fill,
            Padding = new Padding(12)
        };

        var lblTech = new Label { Text = "Servisní technik:", Left = 14, Top = 30, Width = 120 };
        _cmbTechnik = new ComboBox { Left = 140, Top = 26, Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };

        var lblTyp = new Label { Text = "Typ úkonu / závady:", Left = 14, Top = 68, Width = 120 };
        _cmbTypZavady = new ComboBox { Left = 140, Top = 64, Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbTypZavady.Items.AddRange(new object[]
        {
            "Oprava pneumatiky",
            "Seřízení brzd",
            "Oprava řetězu",
            "Výměna zámku / elektroniky",
            "Svoz na centrální servis"
        });
        _cmbTypZavady.SelectedIndex = 0;

        var lblPrio = new Label { Text = "Priorita:", Left = 14, Top = 106, Width = 120 };
        _cmbPriorita = new ComboBox { Left = 140, Top = 102, Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbPriorita.Items.AddRange(new object[] { PrioritaUkolu.Vysoka, PrioritaUkolu.Stredni, PrioritaUkolu.Nizka });
        _cmbPriorita.SelectedIndex = 0;

        var lblPopis = new Label { Text = "Poznámka:", Left = 14, Top = 144, Width = 120 };
        _txtPopis = new TextBox { Left = 140, Top = 140, Width = 280, Height = 56, Multiline = true };

        var btnAssign = new Button
        {
            Text = "Vytvořit a přiřadit úkol",
            Left = 140,
            Top = 212,
            Width = 200,
            Height = 36,
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnAssign.Click += OnAssignTaskClick;

        grpAssign.Controls.AddRange(new Control[]
        {
            lblTech, _cmbTechnik, lblTyp, _cmbTypZavady, lblPrio, _cmbPriorita, lblPopis, _txtPopis, btnAssign
        });

        split.Panel1.Controls.Add(grpAssign);
        split.Panel1.Controls.Add(_gridBrokenBikes);
        split.Panel1.Controls.Add(lblBroken);

        var tabs = new TabControl { Dock = DockStyle.Fill };

        var tabTasks = new TabPage("Servisní úkoly");
        _gridTasks = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        tabTasks.Controls.Add(_gridTasks);

        var tabAudit = new TabPage("Auditní log (Web + Desktop)");
        _gridAudit = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        tabAudit.Controls.Add(_gridAudit);

        tabs.TabPages.Add(tabTasks);
        tabs.TabPages.Add(tabAudit);
        split.Panel2.Controls.Add(tabs);

        Controls.Add(split);
        Controls.Add(topPanel);
        Controls.Add(_lblStatus);

        LoadData();
    }

    private void LoadData()
    {
        try
        {
            _brokenBikes = _ctx.ServisService.ZiskejPorouchanaKola(_user);
            _gridBrokenBikes.DataSource = _brokenBikes.Select(k => new
            {
                k.Id,
                Kolo = k.KodKola,
                Zamek = k.MacAdresaZamku,
                Stav = k.Stav.ToString(),
                StanovisteId = k.StanovisteId?.ToString() ?? "–"
            }).ToList();

            _technici = _ctx.ServisService.ZiskejTechnikySVytizenim(_user);
            _cmbTechnik.DisplayMember = "Display";
            _cmbTechnik.ValueMember = "Id";
            _cmbTechnik.DataSource = _technici.Select(t => new
            {
                t.Id,
                Display = $"{t.Jmeno} ({t.AktivniUkoly}/{ServisService.MaxAktivnichUkoluNaTechnika} úkolů){(t.JePretizen ? " – PŘETÍŽEN" : "")}"
            }).ToList();

            var ukoly = _ctx.ServisService.ZiskejPrehledUkolu(_user);
            _gridTasks.DataSource = ukoly.Select(u => new
            {
                u.Id,
                Kolo = u.KodKola,
                Zavada = u.TypZavady,
                Priorita = u.Priorita.ToString(),
                Stav = u.Stav.ToString(),
                Technik = u.TechnikJmeno,
                Vytvoreno = u.Vytvoreno.ToLocalTime().ToString("dd.MM. HH:mm")
            }).ToList();

            var logy = _ctx.ServisService.ZiskejAuditLogy(_user, 40);
            _gridAudit.DataSource = logy.Select(l => new
            {
                Cas = l.Cas.ToLocalTime().ToString("dd.MM. HH:mm:ss"),
                Uzivatel = l.UzivatelEmail,
                l.Role,
                l.Akce,
                l.Detail
            }).ToList();

            _lblStatus.Text = $"Data načtena ({DateTime.Now:HH:mm:ss}) | Porouchaných kol: {_brokenBikes.Count} | Úkolů: {ukoly.Count}";
        }
        catch (Exception ex)
        {
            _ctx.Logger.LogError("WinForms.LoadData", ex);
            MessageBox.Show("Nepodařilo se načíst data ze serveru.", "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnAssignTaskClick(object? sender, EventArgs e)
    {
        if (_gridBrokenBikes.SelectedRows.Count == 0 || _brokenBikes.Count == 0)
        {
            MessageBox.Show("Vyberte prosím porouchané kolo v horní tabulce.", "Upozornění", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_cmbTechnik.SelectedValue is not int technikId)
        {
            MessageBox.Show("Vyberte prosím servisního technika.", "Upozornění", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var selectedIdx = _gridBrokenBikes.SelectedRows[0].Index;
        if (selectedIdx < 0 || selectedIdx >= _brokenBikes.Count)
        {
            MessageBox.Show("Vyberte prosím platné porouchané kolo.", "Upozornění", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var kolo = _brokenBikes[selectedIdx];
        var typZavady = _cmbTypZavady.SelectedItem?.ToString() ?? "Oprava kola";
        var priorita = (PrioritaUkolu)(_cmbPriorita.SelectedItem ?? PrioritaUkolu.Stredni);
        var popis = _txtPopis.Text;

        try
        {
            var ukol = _ctx.ServisService.VytvoritAPriraditUkol(_user, kolo.Id, technikId, typZavady, popis, priorita);
            MessageBox.Show(
                $"Servisní úkol #{ukol.Id} pro kolo {kolo.KodKola} byl vytvořen a přiřazen technikovi.",
                "Úkol vytvořen",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            _txtPopis.Clear();
            LoadData();
        }
        catch (Exception ex) when (ex is DomainValidationException or UnauthorizedDomainException or EntityNotFoundException)
        {
            MessageBox.Show(ex.Message, "Nelze přiřadit úkol", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            _ctx.Logger.LogError("WinForms.AssignTask", ex);
            MessageBox.Show("Nepodařilo se uložit servisní úkol.", "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
