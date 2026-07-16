namespace PaymentApproval.Api.Services;

/// <summary>
/// Camunda Tasklist/Operate REST API ayarları (appsettings.json → "Camunda").
///
/// Yerel Self-Managed kurulumda Identity/Keycloak bulunmadığı için çerez tabanlı
/// basit kimlik doğrulama kullanılır (varsayılan demo kullanıcısı). Üretimde
/// bunun yerine Identity + OAuth2 client credentials (JWT) kullanılmalı ve
/// kimlik bilgileri ortam değişkeni/secret store'dan okunmalıdır.
/// </summary>
public class CamundaOptions
{
    public const string SectionName = "Camunda";

    /// <summary>Tasklist adresi — bekleyen user task'leri okumak ve tamamlamak için.</summary>
    public string TasklistAddress { get; set; } = "http://localhost:8082";

    /// <summary>Operate adresi — süreç örneğinin (instance) durumunu okumak için.</summary>
    public string OperateAddress { get; set; } = "http://localhost:8081";

    public string Username { get; set; } = "demo";

    public string Password { get; set; } = "demo";

    /// <summary>
    /// Görev tamamlanmadan önce hangi kullanıcıya atanacağı. Tasklist bir görevi
    /// yalnızca giriş yapmış kullanıcıya atanmışsa tamamlattığı için varsayılan
    /// olarak giriş yapan kullanıcının kendisi kullanılır.
    /// </summary>
    public string Assignee { get; set; } = "demo";
}
