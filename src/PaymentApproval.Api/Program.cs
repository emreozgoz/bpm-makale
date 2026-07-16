using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using PaymentApproval.Api.Endpoints;
using PaymentApproval.Api.Services;
using Zeebe.Client.Accelerator.Extensions;

var builder = WebApplication.CreateBuilder(args);

// Zeebe istemcisini ve job worker'ları (bu assembly içindeki [JobType] sınıfları)
// DI'a ekler ve HostedService olarak başlatır.
builder.Services.BootstrapZeebe(
    builder.Configuration.GetSection("ZeebeConfiguration"),
    typeof(Program).Assembly);

// Tasklist + Operate REST istemcileri: bekleyen onayları listelemek, görevi
// tamamlamak ve ödeme durumunu sorgulamak için.
builder.Services.AddCamundaClients(builder.Configuration);

// Durum kodları JSON'da sayı yerine okunabilir metin olsun: "PendingApproval" gibi.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Frontend (Vite dev server, http://localhost:5173) tarayıcıdan istek atabilsin diye CORS.
const string FrontendCors = "frontend";
builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCors, policy => policy
        .WithOrigins("http://localhost:5173", "http://127.0.0.1:5173")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors(FrontendCors);

// Uygulama açılışında BPMN modelini Zeebe'ye deploy et.
app.CreateZeebeDeployment()
    .UsingDirectory("Resources")
    .AddResource("payment-approval.bpmn")
    .AddResource("payment-approval-form.form")
    .Deploy();

// Camunda API'lerine ulaşılamadığında (ör. Tasklist ayakta değil) anlamlı bir
// hata dönelim; aksi halde istemci boş 500 görür.
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;

    // İki onaylayan aynı ödemeye karar vermeye çalıştığında ikincisi buraya düşer.
    if (error is TaskNoLongerPendingException conflict)
    {
        await Results.Problem(
                title: "Görev artık beklemiyor",
                detail: conflict.Message,
                statusCode: StatusCodes.Status409Conflict)
            .ExecuteAsync(context);
        return;
    }

    if (error is CamundaApiException camundaError)
    {
        await Results.Problem(
                title: "Camunda API hatası",
                detail: camundaError.Message,
                statusCode: StatusCodes.Status502BadGateway)
            .ExecuteAsync(context);
        return;
    }

    await Results.Problem(
            title: "Beklenmeyen hata",
            detail: error?.Message,
            statusCode: StatusCodes.Status500InternalServerError)
        .ExecuteAsync(context);
}));

app.MapPaymentEndpoints();
app.MapApprovalEndpoints();
app.MapProcessEndpoints();

app.MapGet("/", () => Results.Ok(new
{
    service = "PaymentApproval.Api",
    deger = "Camunda 8 (Zeebe) + .NET ödeme onay demosu",
    endpoints = new[]
    {
        "POST /api/payments", "GET /api/payments/{key}",
        "GET /api/approvals", "POST /api/approvals/{taskId}/complete",
        "GET /api/process/bpmn", "POST /api/process/deploy"
    }
}));

app.Run();

// Minimal API'de entegrasyon testleri için Program sınıfını erişilebilir kıl.
public partial class Program { }
