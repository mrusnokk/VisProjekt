using BikeShare.Domain.Common;
using BikeShare.Domain.Interfaces;
using BikeShare.Domain.Observers;

namespace BikeShare.Data.Gateways;

public sealed class SimulovanaPlatebniBranaStub : IPlatebniBranaGateway
{
    public bool OveritKartu(string tokenBrany) =>
        !string.IsNullOrWhiteSpace(tokenBrany) && tokenBrany.StartsWith("tok_", StringComparison.OrdinalIgnoreCase);

    public PaymentGatewayResult StrhnoutCastku(string tokenBrany, Money castka, bool simulovatSelhani = false)
    {
        if (simulovatSelhani)
        {
            return new PaymentGatewayResult(
                Uspech: false,
                Reference: $"ERR-{Guid.NewGuid():N}"[..12],
                Zprava: "Nedostatek prostředků na kartě (simulace)");
        }

        return new PaymentGatewayResult(
            Uspech: true,
            Reference: $"PAY-{Guid.NewGuid():N}"[..12],
            Zprava: "Transakce schválena");
    }
}

public sealed class SimulovanyZamekGateway : IZamekGateway
{
    public bool OdemknoutKolo(string macAdresaZamku) => !string.IsNullOrWhiteSpace(macAdresaZamku);
    public bool OveritUzamceni(string macAdresaZamku) => !string.IsNullOrWhiteSpace(macAdresaZamku);
}

public sealed class DispatchDefectObserver : IBikeDefectObserver
{
    private readonly IAppLogger _logger;

    public DispatchDefectObserver(IAppLogger logger)
    {
        _logger = logger;
    }

    public void OnDefectReported(BikeDefectEvent defectEvent)
    {
        _logger.LogInfo(
            "DispatchDefectObserver",
            $"[NOTIFIKACE DISPEČINKU] Kolo {defectEvent.KodKola} vyřazeno (úkol #{defectEvent.ServisniUkolId}): {defectEvent.TypZavady} – nahlásil {defectEvent.NahlasilEmail}.");
    }
}

public sealed class AppLogger : IAppLogger
{
    private static readonly Lazy<AppLogger> _instance = new(() => new AppLogger());
    public static AppLogger Instance => _instance.Value;

    private readonly object _lock = new();
    private string _logFilePath = Path.Combine(AppContext.BaseDirectory, "app.log");

    private AppLogger() { }

    public void ConfigureLogFile(string path)
    {
        lock (_lock)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            _logFilePath = path;
        }
    }

    public void LogInfo(string operace, string zprava)
    {
        WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC] [INFO] [{operace}] {zprava}");
    }

    public void LogError(string operace, Exception ex)
    {
        WriteLine($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC] [ERROR] [{operace}] {ex.GetType().Name}: {ex.Message}");
    }

    private void WriteLine(string line)
    {
        lock (_lock)
        {
            try
            {
                File.AppendAllText(_logFilePath, line + Environment.NewLine);
            }
            catch
            {

            }
        }
    }
}
