using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Data;

/// <summary>Kullanıcı hesapları. Şifre asla düz metin tutulmaz, yalnızca tuzlu özet saklanır.</summary>
public sealed class UserRepository : RepositoryBase, IUserRepository
{
    protected override string TableName => "Users";

    public bool EmailExists(string email, int? exceptUserId = null) =>
        Convert.ToInt32(Scalar("SELECT COUNT(*) FROM Users WHERE Email = @e AND Id <> @x",
            ("@e", email.Trim()), ("@x", exceptUserId ?? -1))) > 0;

    /// <summary>Bilgisayardaki ilk hesap admin olur; böylece yeni kurulumda ayarlar uygulamadan yapılabilir.</summary>
    public void Add(string fullName, string email, PasswordHash password, EmailState state = EmailState.Unverified) =>
        Execute("INSERT INTO Users(FullName,Email,PasswordHash,Salt,CreatedAt,EmailState,IsAdmin) SELECT @n,@e,@h,@s,@c,@v,CASE WHEN EXISTS(SELECT 1 FROM Users) THEN 0 ELSE 1 END",
            ("@n", fullName), ("@e", email), ("@h", password.Hash), ("@s", password.Salt), ("@c", Clock.Now.ToString("o")), ("@v", (int)state));

    public (User user, PasswordHash password)? FindByEmail(string email) => Find("Email = @v", email.Trim());

    public User? FindById(int userId) => Find("Id = @v", userId)?.user;

    private static (User user, PasswordHash password)? Find(string where, object value)
    {
        using var con = Open();
        using var cmd = Command(con, $"SELECT Id, FullName, Email, PasswordHash, Salt, IsAdmin, EmailState FROM Users WHERE {where}", ("@v", value));
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return (new User { Id = r.GetInt32(0), FullName = r.GetString(1), Email = r.GetString(2), IsAdmin = r.GetInt32(5) == 1, EmailState = (EmailState)r.GetInt32(6) },
                new PasswordHash(r.GetString(3), r.GetString(4)));
    }

    public PasswordHash? GetPassword(int userId)
    {
        using var con = Open();
        using var cmd = Command(con, "SELECT PasswordHash, Salt FROM Users WHERE Id = @i", ("@i", userId));
        using var r = cmd.ExecuteReader();
        return r.Read() ? new PasswordHash(r.GetString(0), r.GetString(1)) : null;
    }

    public void UpdateProfile(int userId, string fullName, string email, EmailState state) =>
        Execute("UPDATE Users SET FullName=@n, Email=@e, EmailState=@v WHERE Id=@i", ("@n", fullName), ("@e", email), ("@v", (int)state), ("@i", userId));

    public void UpdatePassword(int userId, PasswordHash password) =>
        Execute("UPDATE Users SET PasswordHash=@h, Salt=@s WHERE Id=@i", ("@h", password.Hash), ("@s", password.Salt), ("@i", userId));

    /// <summary>Tüm kullanıcılar, aktif rezervasyon sayısı ve harcamalarıyla (admin paneli).</summary>
    public List<User> GetAll()
    {
        using var con = Open();
        using var cmd = Command(con, """
            SELECT u.Id, u.FullName, u.Email, u.IsAdmin, u.CreatedAt,
                   (SELECT COUNT(*) FROM Bookings b WHERE b.UserId = u.Id AND b.Status = 'Aktif'),
                   (SELECT COALESCE(SUM(b.TotalPrice), 0) FROM Bookings b WHERE b.UserId = u.Id AND b.Status = 'Aktif')
            FROM Users u ORDER BY u.IsAdmin DESC, u.FullName
            """);
        using var r = cmd.ExecuteReader();
        var list = new List<User>();
        while (r.Read())
            list.Add(new User
            {
                Id = r.GetInt32(0), FullName = r.GetString(1), Email = r.GetString(2), IsAdmin = r.GetInt32(3) == 1,
                CreatedAt = ParseDate(r.GetString(4)), BookingCount = r.GetInt32(5), TotalSpent = (decimal)r.GetDouble(6)
            });
        return list;
    }

    public void SetAdmin(int userId, bool isAdmin) =>
        Execute("UPDATE Users SET IsAdmin=@a WHERE Id=@i", ("@a", isAdmin ? 1 : 0), ("@i", userId));
}
