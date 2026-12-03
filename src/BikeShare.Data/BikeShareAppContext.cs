using BikeShare.Data.Gateways;
using BikeShare.Data.Sqlite;
using BikeShare.Data.Xml;
using BikeShare.Domain.Interfaces;
using BikeShare.Domain.Observers;
using BikeShare.Domain.Pricing;
using BikeShare.Domain.Services;

namespace BikeShare.Data;

public sealed class BikeShareAppContext
{
    public string DataDirectory { get; }
    public string ConnectionString { get; }
    public string XmlCatalogPath { get; }

    public AuthService AuthService { get; }
    public VypujckaService VypujckaService { get; }
    public ServisService ServisService { get; }
    public SlevaService SlevaService { get; }
    public IXmlCatalogRepository XmlCatalog { get; }
    public IAppLogger Logger { get; }

    public BikeShareAppContext(string? customDataDirectory = null)
    {
        DataDirectory = customDataDirectory ?? ResolveSharedDataDirectory();
        Directory.CreateDirectory(DataDirectory);

        var dbPath = Path.Combine(DataDirectory, "bikeshare.db");
        XmlCatalogPath = Path.Combine(DataDirectory, "katalog.xml");
        var logPath = Path.Combine(DataDirectory, "bikeshare.log");

        ConnectionString = $"Data Source={dbPath}";

        AppLogger.Instance.ConfigureLogFile(logPath);
        Logger = AppLogger.Instance;

        DatabaseInitializer.InitializeAndSeed(ConnectionString);
        XmlCatalog = new XmlCatalogRepository(XmlCatalogPath);

        Func<IUnitOfWork> uowFactory = () => new SqliteUnitOfWork(ConnectionString);
        IPlatebniBranaGateway platebniBrana = new SimulovanaPlatebniBranaStub();
        IZamekGateway zamekGateway = new SimulovanyZamekGateway();
        IPricingStrategy pricingStrategy = new StandardPricingStrategy();
        IBikeDefectObserver dispatchObserver = new DispatchDefectObserver(Logger);

        AuthService = new AuthService(uowFactory, Logger);
        VypujckaService = new VypujckaService(
            uowFactory,
            XmlCatalog,
            platebniBrana,
            zamekGateway,
            pricingStrategy,
            Logger,
            new[] { dispatchObserver });
        ServisService = new ServisService(uowFactory, Logger);
        SlevaService = new SlevaService(XmlCatalog, uowFactory, Logger);
    }

    private static string ResolveSharedDataDirectory()
    {

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BikeShare.slnx")) ||
                File.Exists(Path.Combine(dir.FullName, "BikeShare.sln")))
            {
                return Path.Combine(dir.FullName, "data");
            }
            dir = dir.Parent;
        }
        return Path.Combine(Directory.GetCurrentDirectory(), "data");
    }
}
