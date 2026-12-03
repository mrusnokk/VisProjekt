1. Architektura a Business vrstva (BL)

3-vrstvá architektura + Dependency Inversion

Obecně: Rozděluje aplikaci na prezentační (UI), byznys (BL) a datovou vrstvu (DAL). Díky Dependency Inversion definuje BL jen rozhraní a DAL je implementuje, takže BL vůbec nezná databázi ani UI.
V projektu: BikeShare.Web + BikeShare.WinForms (UI) → BikeShare.Domain (BL, rozhraní v Repositories.cs) ← BikeShare.Data (DAL).

Domain Model (Bohatý doménový model) (Cv. 3)

Obecně: Třídy nejsou jen „hloupé přepravky na data“, ale kombinují atributy s metodami, validacemi a řízením vlastního stavu.
V projektu: Např. Kolo.cs hlídá přechody stavů (Vypujcit(), OznacitJakoPorouchane()), Vypujcka.cs počítá délku jízdy a přechází do Dokonceno/Neuhrazeno, Stanoviste.cs počítá vzdálenost k jiné stanici.

Service Layer + DTO (Data Transfer Object) (Cv. 3, 4)

Obecně: Aplikační služby tvoří vstupní rozhraní pro UI, koordinují případy užití a transakce. DTO jsou lehké přenosové objekty mezi UI a BL, aby UI nepracovalo přímo s entitami (a nevyvolalo např. Lazy Load po uzavření DB spojení).
V projektu: VypujckaService.cs (UC 05–07, vrací StanovistePrehledDto, VypujckaPrehledDto), ServisService.cs (UC 15), SlevaService.cs (UC 21), AuthService.cs.

Layer Supertype (Cv. 8)

Obecně: Společný abstraktní předek pro třídy v jedné vrstvě, který odstraňuje duplicitu společných vlastností a metod.
V projektu: BaseEntity.cs drží Id, CreatedAt, UpdatedAt a metodu MarkUpdated() pro všechny doménové entity.

Value Object (Cv. 8)

Obecně: Neměnný (immutable) objekt reprezentující hodnotu bez vlastní identity; dva objekty jsou stejné, pokud mají stejné hodnoty, a sám si hlídá platnost.
V projektu: Money.cs používá přesný typ decimal + měnu (CZK), zakazuje záporné částky a míchání různých měn, a umí Add(), Multiply() a ApplyPercentageDiscount().

Special Case (Cv. 8)

Obecně: Zvláštní, ale očekávanou situaci reprezentuje samostatným objektem se společným rozhraním místo opakovaných kontrol if (x != null).
V projektu: PricingPatterns.cs – pokud na stanici neplatí žádná sleva, použije se NoDiscountPolicy.Instance, který vrátí původní cenu beze změny; výpočet ceny v StandardPricingStrategy tak vůbec neřeší null. 2. Datová vrstva (DAL) a mapování na databázi

Data Mapper + Repository (Cv. 4)

Obecně: Data Mapper převádí doménové objekty na databázové záznamy a zpět, takže entity nic nevědí o SQL. Repository nad tím poskytuje rozhraní podobné kolekci (GetById, Add, Update).
V projektu: SqliteRepositories.cs (ADO.NET / SQLite) a XmlCatalogRepository.cs (katalog.xml pro ceníky a slevy).

Unit of Work (Cv. 5)

Obecně: Seskupí více změn do jedné pracovní jednotky a zapíše je najednou v rámci databázové transakce (Commit), nebo při chybě vše vrátí zpět (Rollback).
V projektu: SqliteUnitOfWork.cs – např. při UC 05 v jedné transakci změní stav kola, vloží výpůjčku a zapíše AuditLog; při selhání zámku se vše vrátí přes Rollback().

Identity Map (Cv. 5)

Obecně: Slovník načtených objektů v rámci jedné UnitOfWork podle (Typ, Id). Při opakovaném načtení stejného ID vrátí stejnou instanci z paměti bez dalšího dotazu do DB.
V projektu: IdentityMap.cs – sdílená uvnitř SqliteUnitOfWork, používají ji všechny SQLite repozitáře v GetById().

Lazy Load (Cv. 5)

Obecně: Odloží načtení souvisejícího objektu nebo kolekce až do okamžiku, kdy je skutečně potřeba.
V projektu: Repozitáře předávají do entit delegát pro načtení – Zakaznik.PlatebniMetody (Zakaznik.cs), Stanoviste.Kola (Stanoviste.cs) a Vypujcka.Kolo / Vypujcka.Zakaznik (Vypujcka.cs).

Identity Field, Foreign Key Mapping, Embedded Value, Concrete Table Inheritance (Cv. 6, 7)

Obecně:
Identity Field: atribut Id v objektu odpovídá PK v tabulce.
FK Mapping: vazba mezi objekty je v DB uložena jako cizí klíč.
Embedded Value: hodnotový objekt se uloží přímo jako sloupce v tabulce vlastníka (bez vlastní tabulky).
Concrete Table Inheritance: každá konkrétní podtřída má vlastní tabulku včetně zděděných sloupců.
V projektu: DatabaseInitializer.cs – každá entita má Id (PK), cizí klíče (PRAGMA foreign_keys = ON), Money je uložený jako CenaAmount + CenaCurrency v tabulce Vypujcky, a potomci abstraktní BaseEntity mají každý vlastní tabulku se zděděnými Id, CreatedAt, UpdatedAt. 3. Externí služby a GoF návrhové vzory

Gateway + Service Stub (Cv. 8)

Obecně: Gateway zapouzdří komunikaci s externím systémem za vlastní rozhraní. Service Stub je náhradní implementace tohoto rozhraní pro vývoj a testování bez reálného externího API/hardwaru.
V projektu: Rozhraní IPlatebniBranaGateway a IZamekGateway v BL; jejich simulace SimulovanaPlatebniBranaStub (umí simulovat i zamítnutou platbu pro UC 06) a SimulovanyZamekGateway v ExternalGateways.cs.

Strategy (GoF) (Cv. 9)

Obecně: Umožňuje vyměnit algoritmus výpočtu bez úpravy třídy, která jej používá.
V projektu: IPricingStrategy a StandardPricingStrategy v PricingPatterns.cs – VypujckaService volá pouze rozhraní Calculate(minuty, sazba, discountPolicy).

Observer (GoF) (Cv. 9)

Obecně: Při události/změně stavu objekt automaticky upozorní všechny zaregistrované odběratele, aniž by znal jejich konkrétní implementaci.
V projektu: IBikeDefectObserver.cs + DispatchDefectObserver v ExternalGateways.cs – po úspěšném uložení defektu v UC 07 se automaticky vyvolá OnDefectReported() a zapíše upozornění pro dispečink.

Singleton (GoF) (Cv. 9)

Obecně: Zaručí, že v běžící aplikaci existuje právě jedna sdílená instance třídy dostupná přes statickou vlastnost/metodu.
V projektu: AppLogger.Instance v ExternalGateways.cs (soukromý konstruktor + Lazy<AppLogger>). 4. Bezpečnostní mechanismy (Cv. 10)
Hashování hesel se solí: PasswordHasher.cs – ke každému uživateli generuje náhodnou kryptografickou sůl a ukládá PasswordHash + PasswordSalt (výukový SHA-1 + salt, v produkci Argon2id/PBKDF2).
Ochrana proti SQL Injection: všechny SQL dotazy v SqliteRepositories.cs používají výhradně cmd.Parameters.AddWithValue(...).
Autorizace (RBAC) v BL: každá služba kontroluje UserContext.Role (a v UC 06/UC 07 i vlastnictví výpůjčky zákazníkem) – nestačí skrýt tlačítko v UI.
Audit vs. Technický log: AuditLog v DB zaznamenává kdo, kdy a co změnil; AppLogger zapisuje technické chyby do souboru data/bikeshare.log bez hesel a UI uživateli ukazuje jen bezpečnou hlášku.
