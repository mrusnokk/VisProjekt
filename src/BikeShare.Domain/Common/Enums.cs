namespace BikeShare.Domain.Common;

public enum StavKola
{
    Dostupne,
    Vypujcene,
    MimoProvoz
}

public enum StavVypujcky
{
    Probiha,
    Dokonceno,
    Neuhrazeno
}

public enum VysledekPlatby
{
    Schvaleno,
    Zamitnuto
}

public enum StavUkolu
{
    Novy,
    Probiha,
    Dokoncen
}

public enum PrioritaUkolu
{
    Nizka,
    Stredni,
    Vysoka
}

public enum RoleUzivatele
{
    Zakaznik,
    Dispecer,
    Technik,
    Management
}
