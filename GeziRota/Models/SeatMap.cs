namespace GeziRota.Models;

/// <summary>
/// Bir seferin koltuk düzeni ve dolu koltukları. Koltuk adı sıra numarası + harftir (ör. 12C).
/// Otobüs 2+1, tren 2+2, uçak 3+3 düzenindedir; trende sıralar vagonlara bölünür.
/// </summary>
public sealed class SeatMap
{
    private readonly HashSet<string> _taken;

    public SeatMap(string tripType, int totalSeats, IEnumerable<string> taken)
    {
        TripType = tripType;
        TotalSeats = totalSeats;
        _taken = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        (PerRow, AisleAfter) = tripType switch { "Otobüs" => (3, 1), "Tren" => (4, 2), _ => (6, 3) };
        Rows = (totalSeats + PerRow - 1) / PerRow;
        // Sıralar vagonlara eşit bölünsün: YHT 100 sıra → 10 vagon, diğer trenler 55 sıra → 5 vagon
        RowsPerWagon = tripType != "Tren" ? Rows : Rows % 11 == 0 ? 11 : 10;
        WagonCount = Rows == 0 ? 0 : (Rows + RowsPerWagon - 1) / RowsPerWagon;
    }

    public string TripType { get; }
    public int TotalSeats { get; }
    public int PerRow { get; }
    /// <summary>Koridor bu kadar koltuktan sonra gelir.</summary>
    public int AisleAfter { get; }
    public int Rows { get; }
    public int RowsPerWagon { get; }
    public int WagonCount { get; }

    /// <summary>Sıra (1'den başlar) ve harf sırasından (0 = A) koltuk adı.</summary>
    public static string Name(int row, int column) => $"{row}{(char)('A' + column)}";

    public bool Exists(int row, int column) =>
        row >= 1 && column >= 0 && column < PerRow && (row - 1) * PerRow + column < TotalSeats;

    public bool Exists(string seat) =>
        seat.Length >= 2 && int.TryParse(seat[..^1], out var row) && Exists(row, seat[^1] - 'A') && seat == Name(row, seat[^1] - 'A');

    public bool IsTaken(string seat) => _taken.Contains(seat);

    public int FreeCount => AllSeats().Count(s => !IsTaken(s));

    /// <summary>Koltuğun vagonu (1'den başlar); trende değilse hep 1.</summary>
    public int WagonOf(string seat) => (int.Parse(seat[..^1]) - 1) / RowsPerWagon + 1;

    /// <summary>
    /// Yan yana yer önerir: önce koridorun aynı tarafı, sonra aynı sıra, sonra art arda koltuklar;
    /// hiçbiri yoksa ilk boş koltuklar. Yeterli yer yoksa boş liste döner.
    /// </summary>
    public List<string> Suggest(int count)
    {
        var all = AllSeats().ToList();
        List<string>? Run(Func<int, bool> startsWell)
        {
            for (int i = 0; i + count <= all.Count; i++)
                if (startsWell(i % PerRow) && all.Skip(i).Take(count).All(s => !IsTaken(s)))
                    return all.GetRange(i, count);
            return null;
        }
        bool SameSide(int c) => c < AisleAfter ? c + count <= AisleAfter : c + count <= PerRow;
        var free = all.Where(s => !IsTaken(s)).Take(count).ToList();
        if (free.Count < count) return [];
        return Run(SameSide) ?? Run(c => c + count <= PerRow) ?? Run(c => c == 0) ?? Run(_ => true) ?? free;
    }

    private IEnumerable<string> AllSeats()
    {
        for (int n = 0; n < TotalSeats; n++) yield return Name(n / PerRow + 1, n % PerRow);
    }

    /// <summary>Veritabanındaki "3B, 3C" yazısını koltuk adlarına ayırır.</summary>
    public static IEnumerable<string> Parse(string? seats) =>
        (seats ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
