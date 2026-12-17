using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RezervariTerenuri;


public enum StatusRezervare
{
    InAsteptare,
    Confirmata,
    Anulata
}


public abstract class Utilizator
{
    public int Id { get; protected set; }
    public string Nume { get; protected set; }
    public string Email { get; protected set; }

    protected Utilizator(int id, string nume, string email)
    {
        if (string.IsNullOrWhiteSpace(nume))
            throw new ArgumentException("Numele nu poate fi gol.", nameof(nume));
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new ArgumentException("Email invalid.", nameof(email));

        Id = id;
        Nume = nume;
        Email = email;
    }

    public abstract string AfiseazaRol();

    public override string ToString() => $"{Nume} ({Email}) - {AfiseazaRol()}";
}

public class Client : Utilizator
{
    private readonly List<Rezervare> _rezervari = new();

    public string Telefon { get; set; }
    public IReadOnlyList<Rezervare> Rezervari => _rezervari;

    public Client(int id, string nume, string email, string telefon)
        : base(id, nume, email)
    {
        Telefon = telefon;
    }

    public override string AfiseazaRol() => "Client";

    public Rezervare Rezerva(RezervareService service, Teren teren,
                             DateTime data, int oraStart, int oraSfarsit)
    {
        Rezervare rezervare = service.Rezerva(this, teren, data, oraStart, oraSfarsit);
        _rezervari.Add(rezervare);
        return rezervare;
    }
}

public class Administrator : Utilizator
{
    public Administrator(int id, string nume, string email)
        : base(id, nume, email)
    {
    }

    public override string AfiseazaRol() => "Administrator";

    public void AdaugaTeren(List<Teren> terenuri, Teren teren)
    {
        if (terenuri.Any(t => t.Id == teren.Id))
            throw new InvalidOperationException($"Exista deja un teren cu Id-ul {teren.Id}.");

        terenuri.Add(teren);
    }

    public void Confirma(Rezervare rezervare) => rezervare.Confirma();
}

public abstract class Teren
{
    public int Id { get; protected set; }
    public string Nume { get; protected set; }
    public decimal TarifOra { get; protected set; }

    protected Teren(int id, string nume, decimal tarifOra)
    {
        if (string.IsNullOrWhiteSpace(nume))
            throw new ArgumentException("Numele terenului nu poate fi gol.", nameof(nume));
        if (tarifOra < 0)
            throw new ArgumentException("Tariful nu poate fi negativ.", nameof(tarifOra));

        Id = id;
        Nume = nume;
        TarifOra = tarifOra;
    }

    public abstract decimal CalculeazaPret(int ore);

    public override string ToString() => $"[{Id}] {Nume} - {TarifOra} lei/ora";
}

public class TerenFotbal : Teren
{
    private const decimal SuplimentNocturnaPeOra = 20m;

    public int NrJucatori { get; }
    public bool Nocturna { get; }

    public TerenFotbal(int id, string nume, decimal tarifOra, int nrJucatori, bool nocturna)
        : base(id, nume, tarifOra)
    {
        NrJucatori = nrJucatori;
        Nocturna = nocturna;
    }

    public override decimal CalculeazaPret(int ore)
        => TarifOra * ore + (Nocturna ? SuplimentNocturnaPeOra * ore : 0m);

    public override string ToString()
        => $"{base.ToString()} | Fotbal {NrJucatori}x{NrJucatori}{(Nocturna ? ", nocturna" : "")}";
}


public class TerenTenis : Teren
{
    private const decimal SuplimentAcoperitPeOra = 10m;

    public string Suprafata { get; }
    public bool Acoperit { get; }

    public TerenTenis(int id, string nume, decimal tarifOra, string suprafata, bool acoperit)
        : base(id, nume, tarifOra)
    {
        Suprafata = suprafata;
        Acoperit = acoperit;
    }

    public override decimal CalculeazaPret(int ore)
        => TarifOra * ore + (Acoperit ? SuplimentAcoperitPeOra * ore : 0m);

    public override string ToString()
        => $"{base.ToString()} | Tenis, {Suprafata}{(Acoperit ? ", acoperit" : "")}";
}


public class Rezervare
{
    public int Id { get; }
    public Client Client { get; }
    public Teren Teren { get; }
    public DateTime Data { get; }
    public int OraStart { get; }
    public int OraSfarsit { get; }
    public StatusRezervare Status { get; private set; } = StatusRezervare.InAsteptare;

    public Rezervare(int id, Client client, Teren teren, DateTime data, int oraStart, int oraSfarsit)
    {
        if (oraStart < 0 || oraSfarsit > 24 || oraStart >= oraSfarsit)
            throw new ArgumentException("Interval orar invalid (0-24, ora start < ora sfarsit).");

        Id = id;
        Client = client;
        Teren = teren;
        Data = data.Date;
        OraStart = oraStart;
        OraSfarsit = oraSfarsit;
    }

    public decimal CalculeazaTotal() => Teren.CalculeazaPret(OraSfarsit - OraStart);

    public bool Suprapune(Teren teren, DateTime data, int oraStart, int oraSfarsit)
        => Status != StatusRezervare.Anulata
           && Teren.Id == teren.Id
           && Data == data.Date
           && oraStart < OraSfarsit
           && oraSfarsit > OraStart;

    public void Confirma()
    {
        if (Status == StatusRezervare.Anulata)
            throw new InvalidOperationException("Rezervarea este anulata.");
        Status = StatusRezervare.Confirmata;
    }

    public void Anuleaza() => Status = StatusRezervare.Anulata;

    public override string ToString()
        => $"#{Id} | {Teren.Nume} | {Data:dd.MM.yyyy} {OraStart}:00-{OraSfarsit}:00 | " +
           $"{CalculeazaTotal()} lei | {Status} | {Client.Nume}";
}


public class RezervareService
{
    private readonly List<Rezervare> _rezervari = new();
    private int _urmatorulId = 1;

    public IReadOnlyList<Rezervare> Rezervari => _rezervari;

    public bool EsteDisponibil(Teren teren, DateTime data, int oraStart, int oraSfarsit)
        => !_rezervari.Any(r => r.Suprapune(teren, data, oraStart, oraSfarsit));

    public Rezervare Rezerva(Client client, Teren teren, DateTime data, int oraStart, int oraSfarsit)
    {
        if (!EsteDisponibil(teren, data, oraStart, oraSfarsit))
            throw new InvalidOperationException("Terenul nu este disponibil in intervalul ales.");

        var rezervare = new Rezervare(_urmatorulId, client, teren, data, oraStart, oraSfarsit);
        _urmatorulId++;
        _rezervari.Add(rezervare);
        return rezervare;
    }

    public bool Anuleaza(int id)
    {
        Rezervare? rezervare = _rezervari.FirstOrDefault(r => r.Id == id);
        if (rezervare == null || rezervare.Status == StatusRezervare.Anulata)
            return false;

        rezervare.Anuleaza();
        return true;
    }

    public Rezervare? GasesteDupaId(int id) => _rezervari.FirstOrDefault(r => r.Id == id);
}


internal class Program
{
    private static void Main()
    {
        var service = new RezervareService();
        var terenuri = new List<Teren>();

        var admin = new Administrator(1, "Admin", "admin@sport.ro");
        var client = new Client(2, "Client Demo", "client@mail.ro", "0700000000");

        admin.AdaugaTeren(terenuri, new TerenFotbal(1, "Fotbal A", 100m, 5, false));
        admin.AdaugaTeren(terenuri, new TerenFotbal(2, "Fotbal B (nocturna)", 100m, 7, true));
        admin.AdaugaTeren(terenuri, new TerenTenis(3, "Tenis 1", 60m, "zgura", true));

        Console.WriteLine($"Autentificat: {client}");

        while (true)
        {
            Console.WriteLine();
            Console.WriteLine("1. Afiseaza terenuri");
            Console.WriteLine("2. Rezerva un teren");
            Console.WriteLine("3. Rezervarile mele");
            Console.WriteLine("4. Anuleaza o rezervare");
            Console.WriteLine("5. Confirma o rezervare (administrator)");
            Console.WriteLine("0. Iesire");
            Console.Write("Alege: ");

            switch (Console.ReadLine())
            {
                case "1":
                    foreach (Teren t in terenuri) Console.WriteLine(t);
                    break;
                case "2":
                    Rezerva(client, service, terenuri);
                    break;
                case "3":
                    if (client.Rezervari.Count == 0) Console.WriteLine("Nu ai rezervari.");
                    foreach (Rezervare r in client.Rezervari) Console.WriteLine(r);
                    break;
                case "4":
                    int idAnulare = CitesteInt("Id rezervare: ");
                    Console.WriteLine(service.Anuleaza(idAnulare) ? "Rezervare anulata." : "Rezervare inexistenta sau deja anulata.");
                    break;
                case "5":
                    int idConfirmare = CitesteInt("Id rezervare: ");
                    Rezervare? rez = service.GasesteDupaId(idConfirmare);
                    if (rez == null) { Console.WriteLine("Rezervare inexistenta."); break; }
                    try { admin.Confirma(rez); Console.WriteLine("Rezervare confirmata."); }
                    catch (InvalidOperationException ex) { Console.WriteLine(ex.Message); }
                    break;
                case "0":
                    return;
                default:
                    Console.WriteLine("Optiune invalida.");
                    break;
            }
        }
    }

    private static void Rezerva(Client client, RezervareService service, List<Teren> terenuri)
    {
        int idTeren = CitesteInt("Id teren: ");
        Teren? teren = terenuri.FirstOrDefault(t => t.Id == idTeren);
        if (teren == null) { Console.WriteLine("Teren inexistent."); return; }

        Console.Write("Data (zz.ll.aaaa): ");
        if (!DateTime.TryParseExact(Console.ReadLine(), "dd.MM.yyyy",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime data))
        {
            Console.WriteLine("Data invalida.");
            return;
        }

        int oraStart = CitesteInt("Ora start (0-23): ");
        int oraSfarsit = CitesteInt("Ora sfarsit (1-24): ");

        try
        {
            Rezervare r = client.Rezerva(service, teren, data, oraStart, oraSfarsit);
            Console.WriteLine($"Rezervare creata: {r}");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Console.WriteLine($"Eroare: {ex.Message}");
        }
    }

    private static int CitesteInt(string mesaj)
    {
        while (true)
        {
            Console.Write(mesaj);
            if (int.TryParse(Console.ReadLine(), out int valoare)) return valoare;
            Console.WriteLine("Introdu un numar intreg.");
        }
    }
}

