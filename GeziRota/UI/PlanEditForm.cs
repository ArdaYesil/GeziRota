using DevExpress.XtraEditors;
using DevExpress.XtraLayout;
using GeziRota.Models;
using GeziRota.Services;

namespace GeziRota.UI;

/// <summary>Kayıtlı bir gezi planının başlığını, tarihlerini ve metnini düzenler.</summary>
public class PlanEditForm : XtraForm
{
    private readonly TravelPlan _plan;
    private readonly TextEdit _title = new();
    private readonly DateEdit _start = new();
    private readonly DateEdit _end = new();
    private readonly MemoEdit _text = new();

    public PlanEditForm(TravelPlan plan)
    {
        _plan = plan;
        Text = $"Planı Düzenle – {plan.CityName}";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ClientSize = new Size(Theme.Px(496), Theme.Px(448));
        MinimumSize = new Size(Theme.Px(384), Theme.Px(336));

        _title.Text = plan.Title;
        _title.Properties.MaxLength = 120;
        _start.DateTime = plan.StartDate;
        _end.DateTime = plan.EndDate;
        _text.Text = plan.PlanText.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        _text.Font = Theme.Font(10f);
        _text.Properties.ScrollBars = ScrollBars.Vertical;

        var lc = new LayoutControl { Dock = DockStyle.Fill };
        lc.Root.GroupBordersVisible = false;
        lc.Root.AddItem("Başlık", _title).TextLocation = DevExpress.Utils.Locations.Top;
        var startItem = lc.Root.AddItem("Gidiş", _start);
        startItem.TextLocation = DevExpress.Utils.Locations.Top;
        lc.Root.AddItem("Dönüş", _end, startItem, DevExpress.XtraLayout.Utils.InsertType.Right).TextLocation = DevExpress.Utils.Locations.Top;
        var memoItem = lc.Root.AddItem("Plan", _text);
        memoItem.TextLocation = DevExpress.Utils.Locations.Top;

        var save = Ui.Button("Kaydet", (_, _) => Save(), true);
        var cancel = Ui.Button("Vazgeç", (_, _) => Close());
        var saveItem = lc.Root.AddItem("", save);
        saveItem.TextVisible = false;
        var cancelItem = lc.Root.AddItem("", cancel, saveItem, DevExpress.XtraLayout.Utils.InsertType.Right);
        cancelItem.TextVisible = false;
        foreach (var it in new[] { saveItem, cancelItem })
        {
            it.SizeConstraintsType = SizeConstraintsType.Custom;
            it.MinSize = Theme.Scaled(100, 40);
            it.MaxSize = Theme.Scaled(0, 40);
        }
        Controls.Add(lc);
        AcceptButton = null; // çok satırlı metinde Enter yeni satır olsun
        CancelButton = null;
    }

    private void Save()
    {
        var user = AppServices.Auth.CurrentUser;
        if (user == null) { Ui.Warn(this, "Oturum kapanmış, tekrar giriş yap."); return; }

        // Önce kopya üzerinde denetle; hata varsa ekrandaki plan nesnesi bozulmasın
        var edited = new TravelPlan
        {
            Id = _plan.Id, CityName = _plan.CityName, CreatedAt = _plan.CreatedAt,
            Title = _title.Text,
            StartDate = _start.DateTime.Date,
            EndDate = _end.DateTime.Date,
            PlanText = _text.Text.Replace("\r\n", "\n")
        };
        try
        {
            AppServices.Plans.Update(user.Id, edited);
        }
        catch (ArgumentException ex) { Ui.Warn(this, ex.Message); return; }
        catch (Exception ex) { Ui.Warn(this, "Plan kaydedilemedi: " + ex.Message); return; }

        DialogResult = DialogResult.OK;
        Close();
    }
}
