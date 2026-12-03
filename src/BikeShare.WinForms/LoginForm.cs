using BikeShare.Data;
using BikeShare.Domain.Common;
using BikeShare.Domain.Security;

namespace BikeShare.WinForms;

public sealed class LoginForm : Form
{
    private readonly BikeShareAppContext _ctx;
    private readonly TextBox _txtEmail;
    private readonly TextBox _txtPassword;
    private readonly Label _lblError;

    public UserContext? LoggedUser { get; private set; }

    public LoginForm(BikeShareAppContext ctx)
    {
        _ctx = ctx;

        Text = "BikeControl – Přihlášení dispečera";
        Width = 420;
        Height = 270;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var lblTitle = new Label
        {
            Text = "Přihlášení do dispečinku",
            Font = new Font("Segoe UI", 12, FontStyle.Bold),
            Left = 24,
            Top = 18,
            Width = 350
        };

        var lblEmail = new Label { Text = "E-mail:", Left = 24, Top = 60, Width = 100 };
        _txtEmail = new TextBox { Left = 120, Top = 57, Width = 250, Text = "dispecer@bikeshare.cz" };

        var lblPass = new Label { Text = "Heslo:", Left = 24, Top = 96, Width = 100 };
        _txtPassword = new TextBox { Left = 120, Top = 93, Width = 250, UseSystemPasswordChar = true, Text = "heslo123" };

        _lblError = new Label
        {
            Left = 24,
            Top = 132,
            Width = 350,
            Height = 36,
            ForeColor = Color.DarkRed
        };

        var btnLogin = new Button
        {
            Text = "Přihlásit se",
            Left = 120,
            Top = 176,
            Width = 120,
            Height = 32,
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnLogin.Click += OnLoginClick;

        var btnCancel = new Button
        {
            Text = "Zavřít",
            Left = 250,
            Top = 176,
            Width = 120,
            Height = 32,
            DialogResult = DialogResult.Cancel
        };

        AcceptButton = btnLogin;
        Controls.AddRange(new Control[] { lblTitle, lblEmail, _txtEmail, lblPass, _txtPassword, _lblError, btnLogin, btnCancel });
    }

    private void OnLoginClick(object? sender, EventArgs e)
    {
        _lblError.Text = string.Empty;
        try
        {
            var user = _ctx.AuthService.Prihlasit(_txtEmail.Text, _txtPassword.Text);
            if (user is null)
            {
                _lblError.Text = "Neplatné uživatelské jméno nebo heslo.";
                return;
            }

            if (user.Role != RoleUzivatele.Dispecer)
            {
                _lblError.Text = "Desktopová aplikace je určena pouze pro roli Dispečer.";
                return;
            }

            LoggedUser = user;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            _ctx.Logger.LogError("WinForms.Login", ex);
            _lblError.Text = "Nepodařilo se ověřit přihlášení.";
        }
    }
}
