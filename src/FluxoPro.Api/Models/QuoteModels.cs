namespace FluxoPro.Api.Models;

public static class QuoteStatus
{
    public const string Received = "Recebida";
    public const string Processing = "Em processamento";
    public const string Completed = "Concluída";
    public const string Failed = "Falha";

}

public sealed record CreateQuote
{
    public string Nome { get; init; } = null!;
    public string Email { get; init; } = null!;
    public string? Telefone { get; init; }
    public string Servico { get; init; } = null!;
    public string Descricao { get; init; } = null!;
    public int Quantidade { get; init; }
    public bool Consentimento { get; init; }
}
public sealed record StatusInput(string Status, string? Erro);
public sealed record Quote
{
    public Guid Id { get; init; }
    public string Nome { get; init; } = null!;
    public string Email { get; init; } = null!;
    public string? Telefone { get; init; }
    public string Servico { get; init; } = null!;
    public string Descricao { get; init; } = null!;
    public int Quantidade { get; init; }
    public decimal ValorEstimado { get; init; }
    public string Status { get; init; } = null!;
    public DateTimeOffset CriadoEm { get; init; }
    public DateTimeOffset AtualizadoEm { get; init; }
    public bool PdfGerado { get; init; }
    public string? UltimoErro { get; init; }
}
public sealed record ServiceItem
{
    public string Nome { get; init; } = null!;
    public decimal Preco { get; init; }
    public bool Ativo { get; init; }
}
public sealed record HistoryEntry
{
    public DateTimeOffset Em { get; init; }
    public string? De { get; init; }
    public string Para { get; init; } = null!;
    public string Origem { get; init; } = null!;
    public string? Detalhe { get; init; }
}
public sealed record QuotePage
{
    public IReadOnlyList<Quote> Items { get; init; } = null!;
    public int Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
}
public enum ChangeResult { Updated, NotFound, Conflict }
public sealed record AdminLogin(string Password);
public sealed record PriceUpdate(decimal Preco, bool Ativo);
public sealed record TemplateUpdate(string Assunto, string Corpo);
public sealed record EmailTemplate
{
    public string Chave { get; init; } = null!;
    public string Assunto { get; init; } = null!;
    public string Corpo { get; init; } = null!;
}
