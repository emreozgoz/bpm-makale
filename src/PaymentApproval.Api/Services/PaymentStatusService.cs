using PaymentApproval.Api.Models;

namespace PaymentApproval.Api.Services;

/// <summary>
/// Bir ödemenin durumunu iki Camunda API'sini birleştirerek çıkarır:
///
/// - <b>Tasklist</b>: manuel onay görevi var mı, bekliyor mu, hangi kararla tamamlandı?
/// - <b>Operate</b>: sürecin kendisi çalışıyor mu, bitti mi, incident var mı?
///
/// Tek başına Tasklist yetmez: otomatik onay yolunda hiç user task oluşmaz, bu yüzden
/// "görev yok" bilgisi tek başına "otomatik onaylandı" anlamına gelmez — süreç henüz
/// başlamış da olabilir. Ayrımı Operate'teki süreç durumu verir.
/// </summary>
public class PaymentStatusService
{
    private readonly TasklistClient _tasklist;
    private readonly OperateClient _operate;

    public PaymentStatusService(TasklistClient tasklist, OperateClient operate)
    {
        _tasklist = tasklist;
        _operate = operate;
    }

    public async Task<PaymentStatus> GetStatusAsync(long processInstanceKey, CancellationToken cancellationToken)
    {
        var tasks = await _tasklist.SearchApprovalTasksAsync(
            state: null,
            processInstanceKey: processInstanceKey.ToString(),
            cancellationToken: cancellationToken);

        // 1) Bekleyen manuel onay görevi varsa: kayıt onayda bekliyor.
        var pending = tasks.FirstOrDefault(t => t.TaskState == "CREATED");
        if (pending is not null)
        {
            return new PaymentStatus(
                processInstanceKey,
                PaymentStatusCode.PendingApproval,
                "Onayda bekliyor.",
                Amount: pending.Variables.GetValue<decimal?>("amount"),
                CustomerId: pending.Variables.GetValue<string>("customerId"),
                TaskId: pending.Id);
        }

        // 2) Tamamlanmış manuel onay görevi varsa: kararı değişkenlerden oku.
        var completed = tasks.FirstOrDefault(t => t.TaskState == "COMPLETED");
        if (completed is not null)
        {
            var approved = completed.Variables.GetValue<bool?>("approved") ?? false;
            var reason = completed.Variables.GetValue<string>("decisionReason");

            return new PaymentStatus(
                processInstanceKey,
                approved ? PaymentStatusCode.Approved : PaymentStatusCode.Rejected,
                approved ? "Manuel onaylandı." : "Manuel onayda reddedildi.",
                Amount: completed.Variables.GetValue<decimal?>("amount"),
                CustomerId: completed.Variables.GetValue<string>("customerId"),
                Approved: approved,
                DecisionReason: reason);
        }

        // 3) Manuel onay görevi hiç oluşmamış: sürecin kendi durumuna bakılır.
        var instance = await _operate.GetProcessInstanceAsync(processInstanceKey, cancellationToken);

        if (instance is null)
        {
            // Operate/Tasklist verisi Elasticsearch üzerinden aktarılır; yeni başlamış bir
            // süreç birkaç yüz ms boyunca burada görünmeyebilir.
            return new PaymentStatus(
                processInstanceKey,
                PaymentStatusCode.Processing,
                "Süreç başlatıldı, Camunda'ya aktarılması bekleniyor.");
        }

        if (instance.Incident)
        {
            return new PaymentStatus(
                processInstanceKey,
                PaymentStatusCode.Incident,
                "Süreçte incident var. Operate'ten inceleyin: http://localhost:8081");
        }

        return instance.State switch
        {
            "COMPLETED" => new PaymentStatus(
                processInstanceKey,
                PaymentStatusCode.AutoApproved,
                "Limit altında olduğu için otomatik onaylandı."),

            "CANCELED" => new PaymentStatus(
                processInstanceKey,
                PaymentStatusCode.Canceled,
                "Süreç iptal edildi."),

            _ => new PaymentStatus(
                processInstanceKey,
                PaymentStatusCode.Processing,
                "Süreç işleniyor.")
        };
    }
}
