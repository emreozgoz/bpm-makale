using System.Text.Json.Serialization;

namespace PaymentApproval.Api.Services;

/// <summary>Tasklist API'sinden dönen bir user task (POST /v1/tasks/search yanıtı).</summary>
public class TasklistTask
{
    public string Id { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? TaskDefinitionId { get; set; }
    public string? ProcessInstanceKey { get; set; }
    public string? TaskState { get; set; }
    public string? Assignee { get; set; }
    public string? CreationDate { get; set; }
    public string? CompletionDate { get; set; }

    /// <summary>Arama isteğinde includeVariables ile istenen değişkenler.</summary>
    public List<TasklistVariable> Variables { get; set; } = new();
}

/// <summary>
/// Tasklist değişkeni. Dikkat: <see cref="Value"/> ham JSON metnidir —
/// örn. sayı için "1500", metin için "\"C1\"" (tırnaklar dahil).
/// </summary>
public class TasklistVariable
{
    public string Name { get; set; } = string.Empty;
    public string? Value { get; set; }
}

/// <summary>Görev tamamlarken/atarken Tasklist'e gönderilen değişken.</summary>
public class TasklistVariableInput
{
    public TasklistVariableInput(string name, string value)
    {
        Name = name;
        Value = value;
    }

    public string Name { get; set; }

    /// <summary>JSON değeri (metinler tırnaklı olmalı).</summary>
    public string Value { get; set; }
}

/// <summary>POST /v1/tasks/search istek gövdesi.</summary>
internal class TaskSearchRequest
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? State { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TaskDefinitionId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ProcessInstanceKey { get; set; }

    public int PageSize { get; set; } = 50;

    public List<IncludeVariable> IncludeVariables { get; set; } = new();
}

/// <summary>Arama yanıtında hangi süreç değişkenlerinin döneceğini belirler.</summary>
internal class IncludeVariable
{
    public IncludeVariable(string name)
    {
        Name = name;
    }

    public string Name { get; set; }

    /// <summary>Uzun değerlerde kırpılmış önizleme yerine tam değeri döndürür.</summary>
    public bool AlwaysReturnFullValue { get; set; } = true;
}
