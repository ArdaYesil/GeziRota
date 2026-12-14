using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.Data;

/// <summary>Gezi planları: ekle, listele, güncelle, sil.</summary>
public sealed class PlanRepository : RepositoryBase, IPlanRepository
{
    protected override string TableName => "Plans";

    public void Add(int userId, Recommendation rec, TripRequest req) =>
        Execute("INSERT INTO Plans(UserId,Title,CityId,StartDate,EndDate,PlanText,CreatedAt) VALUES($u,$t,$c,$s,$e,$p,$n)",
            ("$u", userId), ("$t", rec.Title), ("$c", rec.CityId), ("$s", ToDb(req.Start)), ("$e", ToDb(req.End)),
            ("$p", rec.PlanText()), ("$n", ToDb(DateTime.Now)));

    public List<TravelPlan> GetByUser(int userId)
    {
        using var con = Open();
        using var cmd = Command(con, """
            SELECT p.Id,p.Title,c.Name,p.StartDate,p.EndDate,p.PlanText,p.CreatedAt
            FROM Plans p JOIN Cities c ON c.Id=p.CityId WHERE p.UserId=$u ORDER BY p.StartDate DESC
            """, ("$u", userId));
        using var r = cmd.ExecuteReader();
        var list = new List<TravelPlan>();
        while (r.Read())
            list.Add(new TravelPlan
            {
                Id = r.GetInt32(0), Title = r.GetString(1), CityName = r.GetString(2),
                StartDate = ParseDate(r.GetString(3)), EndDate = ParseDate(r.GetString(4)),
                PlanText = r.GetString(5), CreatedAt = ParseDate(r.GetString(6))
            });
        return list;
    }

    public void Update(int userId, TravelPlan plan)
    {
        plan.Validate();
        var changed = Execute("UPDATE Plans SET Title=$t, StartDate=$s, EndDate=$e, PlanText=$p WHERE Id=$i AND UserId=$u",
            ("$t", plan.Title), ("$s", ToDb(plan.StartDate)), ("$e", ToDb(plan.EndDate)), ("$p", plan.PlanText),
            ("$i", plan.Id), ("$u", userId));
        if (changed == 0) throw new InvalidOperationException("Plan bulunamadı.");
    }

    public void Delete(int userId, int planId) =>
        Execute("DELETE FROM Plans WHERE Id=$i AND UserId=$u", ("$i", planId), ("$u", userId));
}
