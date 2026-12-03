using BikeShare.Data;

namespace BikeShare.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var appContext = new BikeShareAppContext();
        using var login = new LoginForm(appContext);
        if (login.ShowDialog() == DialogResult.OK && login.LoggedUser is not null)
        {
            Application.Run(new DispatcherMainForm(appContext, login.LoggedUser));
        }
    }
}
