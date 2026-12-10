using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluxoPro.Api.Infrastructure;
using FluxoPro.Api.Models;
using FluxoPro.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.Sqlite;

namespace FluxoPro.Tests;

public class FluxoProTests
{
    [Fact]
    public void PdfHandlesAccentsAndLongDescription()
    {
        var now = DateTimeOffset.UtcNow;
        var quote = new Quote
        {
            Id = Guid.NewGuid(), Nome = "João Demonstração", Email = "joao@example.com",
            Servico = "Site institucional", Descricao = string.Concat(Enumerable.Repeat("Descrição fictícia com ç, ã e ê. ", 180)),
            Quantidade = 3, ValorEstimado = 2400m, Status = QuoteStatus.Processing,
            CriadoEm = now, AtualizadoEm = now
        };
        var pdf = new PdfService().GeneratePdf(quote);
        Assert.True(pdf.Length > 10000);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(pdf, 0, 4));
    }

    [Fact]
    public void EmailHasHtmlAndTextVariantsWithEscapedUserContent()
    {
        var now = DateTimeOffset.UtcNow;
        var quote = new Quote
        {
            Id = Guid.NewGuid(), Nome = "<script>alert(1)</script>", Email = "demo@example.com",
            Servico = "Landing page", Descricao = "Projeto fictício", Quantidade = 2,
            ValorEstimado = 1000m, Status = QuoteStatus.Processing, CriadoEm = now,
            AtualizadoEm = now, PdfGerado = true
        };
        var html = EmailComposer.ComposeHtml(new() { Quote = quote, Message = "Olá, <script>alert(1)</script>." });
        var text = EmailComposer.ComposeText(new() { Quote = quote, Message = "Olá, pessoa de teste." });
        Assert.Contains("&lt;script&gt;", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("R$ 1.000,00", html);
        Assert.Contains("sem validade comercial", html);
        Assert.Contains(quote.Id.ToString(), text);
        Assert.Contains("R$ 1.000,00", text);
    }
    private static WebApplicationFactory<Program> Factory(string path) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["FLUXOPRO_DB_PATH"] = path,
            ["FLUXOPRO_INTERNAL_KEY"] = "internal-test-secret",
            ["FLUXOPRO_ADMIN_PASSWORD"] = "admin-test-password-123456",
            ["FLUXOPRO_N8N_WEBHOOK_URL"] = "",
            ["FLUXOPRO_N8N_WEBHOOK_KEY"] = ""
        })));

    private static CreateQuote Sample(string name = "Ana Teste") => new()
    {
        Nome = name, Email = "ana@example.com", Servico = "Landing page",
        Descricao = "Página fictícia para validar o fluxo", Quantidade = 2, Consentimento = true
    };

    [Fact]
    public void CreateQuoteJsonKeepsOptionalPhoneAndPropertyNames()
    {
        const string json = """
            {"nome":"Ana Teste","email":"ana@example.com","servico":"Landing page","descricao":"Página fictícia para validar o fluxo","quantidade":2,"consentimento":true}
            """;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var quote = JsonSerializer.Deserialize<CreateQuote>(json, options);

        Assert.NotNull(quote);
        Assert.Null(quote.Telefone);
        Assert.Equal("Ana Teste", quote.Nome);
        Assert.Equal(2, quote.Quantidade);
        Assert.True(quote.Consentimento);
        Assert.Contains("\"nome\"", JsonSerializer.Serialize(quote, options));
    }
    private static string TempDb() => Path.Combine(Path.GetTempPath(), "fluxopro-tests", Guid.NewGuid().ToString("N") + ".db");

    private static void MakeDispatchDue(string path, Guid id)
    {
        using var db = new SqliteConnection($"Data Source={path}"); db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "UPDATE quotes SET next_dispatch=$due WHERE id=$id";
        cmd.Parameters.AddWithValue("$due", DateTimeOffset.UtcNow.AddMinutes(-1).ToString("O"));
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    private sealed record QuoteRequest(string Key, CreateQuote Quote);

    private static Task<Guid> Create(HttpClient client, string key) => Create(client, new QuoteRequest(key, Sample()));

    private static async Task<Guid> Create(HttpClient client, QuoteRequest input)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/solicitacoes");
        request.Headers.Add("Idempotency-Key", input.Key);
        request.Content = JsonContent.Create(input.Quote);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("id").GetGuid();
    }

    private static HttpRequestMessage Internal(HttpMethod method, string path) =>
        Internal(new HttpRequestMessage(method, path));

    private static HttpRequestMessage Internal(HttpRequestMessage request, object? body = null)
    {
        request.Headers.Add("X-Internal-Key", "internal-test-secret");
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }

    [Fact]
    public async Task PublicValidationAndIdempotencyProtectTheSubmission()
    {
        using var factory = Factory(TempDb()); using var client = factory.CreateClient();
        using var noKey = await client.PostAsJsonAsync("/api/solicitacoes", Sample());
        Assert.Equal(HttpStatusCode.BadRequest, noKey.StatusCode);
        using var invalid = new HttpRequestMessage(HttpMethod.Post, "/api/solicitacoes");
        invalid.Headers.Add("Idempotency-Key", "invalid-001");
        invalid.Content = JsonContent.Create(Sample() with { Email = "invalid", Quantidade = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(invalid)).StatusCode);
        using var missing = new HttpRequestMessage(HttpMethod.Post, "/api/solicitacoes");
        missing.Headers.Add("Idempotency-Key", "missing-001");
        missing.Content = JsonContent.Create(Sample() with { Nome = null!, Descricao = null! });
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(missing)).StatusCode);
        var id = await Create(client, "same-payload-001");
        using var replay = new HttpRequestMessage(HttpMethod.Post, "/api/solicitacoes");
        replay.Headers.Add("Idempotency-Key", "same-payload-001"); replay.Content = JsonContent.Create(Sample());
        using var repeat = await client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        using var parsed = JsonDocument.Parse(await repeat.Content.ReadAsStringAsync());
        Assert.Equal(id, parsed.RootElement.GetProperty("id").GetGuid());
        using var changed = new HttpRequestMessage(HttpMethod.Post, "/api/solicitacoes");
        changed.Headers.Add("Idempotency-Key", "same-payload-001"); changed.Content = JsonContent.Create(Sample("Outra Pessoa"));
        Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(changed)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/solicitacoes/{id}")).StatusCode);
    }

    [Fact]
    public async Task StatusTransitionsRequirePdfAndLeaveAnAuditTrail()
    {
        using var factory = Factory(TempDb()); using var client = factory.CreateClient();
        var id = await Create(client, "status-001");
        using (var claim = Internal(HttpMethod.Post, $"/api/solicitacoes/{id}/iniciar")) Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(claim)).StatusCode);
        using (var duplicate = Internal(HttpMethod.Post, $"/api/solicitacoes/{id}/iniciar")) Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(duplicate)).StatusCode);
        using (var premature = Internal(new HttpRequestMessage(HttpMethod.Patch, $"/api/solicitacoes/{id}/status"), new StatusInput(QuoteStatus.Completed, null))) Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(premature)).StatusCode);
        {
            using var pdf = Internal(HttpMethod.Post, $"/api/solicitacoes/{id}/gerar-pdf");
            using var response = await client.SendAsync(pdf);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        }
        using (var complete = Internal(new HttpRequestMessage(HttpMethod.Patch, $"/api/solicitacoes/{id}/status"), new StatusInput(QuoteStatus.Completed, null))) Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(complete)).StatusCode);
        using (var reverse = Internal(new HttpRequestMessage(HttpMethod.Patch, $"/api/solicitacoes/{id}/status"), new StatusInput(QuoteStatus.Failed, null))) Assert.Equal(HttpStatusCode.Conflict, (await client.SendAsync(reverse)).StatusCode);
        using var login = await client.PostAsJsonAsync("/api/admin/login", new AdminLogin("admin-test-password-123456"));
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/admin/quotes/{id}");
        Assert.Equal(4, detail.GetProperty("history").GetArrayLength());
        Assert.Equal(QuoteStatus.Completed, detail.GetProperty("quote").GetProperty("status").GetString());
    }

    [Fact]
    public async Task AdminDownloadsReceivedQuotePdfWithoutAdvancingWorkflow()
    {
        using var factory = Factory(TempDb()); using var client = factory.CreateClient();
        var id = await Create(client, "admin-pdf-001");
        var path = $"/api/admin/quotes/{id}/pdf";
        using (var unauthenticated = await client.GetAsync(path))
            Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        using (var login = await client.PostAsJsonAsync("/api/admin/login", new AdminLogin("admin-test-password-123456")))
            Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        using (var missing = await client.GetAsync($"/api/admin/quotes/{Guid.NewGuid()}/pdf"))
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var download = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"orcamento-{id:N}.pdf", download.Content.Headers.ContentDisposition?.FileName);
        var bytes = await download.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/admin/quotes/{id}");
        Assert.Equal(QuoteStatus.Received, detail.GetProperty("quote").GetProperty("status").GetString());
        Assert.False(detail.GetProperty("quote").GetProperty("pdfGerado").GetBoolean());
        Assert.Single(detail.GetProperty("history").EnumerateArray());
    }

    [Fact]
    public async Task AdminCanFilterAndEditFuturePricesAndTemplates()
    {
        using var factory = Factory(TempDb()); using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/quotes")).StatusCode);
        using var login = await client.PostAsJsonAsync("/api/admin/login", new AdminLogin("admin-test-password-123456"));
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        using var noCsrfHeader = await client.PutAsJsonAsync("/api/admin/services/Landing%20page", new PriceUpdate(600m, true));
        Assert.Equal(HttpStatusCode.BadRequest, noCsrfHeader.StatusCode);
        using var updatePrice = new HttpRequestMessage(HttpMethod.Put, "/api/admin/services/Landing%20page");
        updatePrice.Headers.Add("X-FluxoPro-Admin", "1"); updatePrice.Content = JsonContent.Create(new PriceUpdate(650m, true));
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(updatePrice)).StatusCode);
        var id = await Create(client, "priced-001");
        {
            using var get = Internal(HttpMethod.Get, $"/api/solicitacoes/{id}");
            using var response = await client.SendAsync(get);
            var quote = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1300m, quote.GetProperty("valorEstimado").GetDecimal());
        }
        using var laterPrice = new HttpRequestMessage(HttpMethod.Put, "/api/admin/services/Landing%20page");
        laterPrice.Headers.Add("X-FluxoPro-Admin", "1"); laterPrice.Content = JsonContent.Create(new PriceUpdate(900m, true));
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(laterPrice)).StatusCode);
        {
            using var get = Internal(HttpMethod.Get, $"/api/solicitacoes/{id}");
            using var response = await client.SendAsync(get);
            var quote = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1300m, quote.GetProperty("valorEstimado").GetDecimal());
        }
        var secondId = await Create(client, "priced-002");
        using var updateTemplate = new HttpRequestMessage(HttpMethod.Put, "/api/admin/templates/cliente");
        updateTemplate.Headers.Add("X-FluxoPro-Admin", "1"); updateTemplate.Content = JsonContent.Create(new TemplateUpdate("Olá {{nome}} - {{id}}", "Seu serviço {{servico}} foi recebido."));
        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(updateTemplate)).StatusCode);
        {
            using var messages = Internal(HttpMethod.Get, $"/api/solicitacoes/{id}/mensagens");
            using var response = await client.SendAsync(messages);
            var data = await response.Content.ReadFromJsonAsync<JsonElement>();
            var customer = data.GetProperty("cliente");
            Assert.Contains("Ana Teste", customer.GetProperty("assunto").GetString());
            Assert.Contains("Landing page", customer.GetProperty("texto").GetString());
            Assert.Contains("FLUXOPRO", customer.GetProperty("texto").GetString());
            Assert.Contains("GESTÃO DE ORÇAMENTOS", customer.GetProperty("html").GetString());
        }
        var page = await client.GetFromJsonAsync<JsonElement>("/api/admin/quotes?search=Ana&status=Recebida");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        var sorted = await client.GetFromJsonAsync<JsonElement>("/api/admin/quotes?sort=value_desc");
        Assert.Equal(secondId.ToString(), sorted.GetProperty("items")[0].GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/admin/quotes?sort=random")).StatusCode);
        using var csv = await client.GetAsync("/api/admin/export.csv"); Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
    }

    [Fact]
    public async Task DefaultEmailMigrationKeepsEditedTemplates()
    {
        var path = TempDb();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["FLUXOPRO_DB_PATH"] = path }).Build();
        var database = new SqliteDatabase(config);
        var initializer = new DatabaseInitializer(database, config);
        var templatesRepository = new EmailTemplateRepository(database);
        await initializer.Initialize();
        Assert.True(await templatesRepository.UpdateTemplate("cliente", new TemplateUpdate("Assunto personalizado", "Mensagem personalizada para o cliente.")));
        using (var db = new SqliteConnection($"Data Source={path}"))
        {
            db.Open(); using var cmd = db.CreateCommand();
            cmd.CommandText = "UPDATE email_templates SET body=$old WHERE key='equipe'";
            cmd.Parameters.AddWithValue("$old", "Nova solicitação demonstrativa de {{nome}}. Consulte a API para detalhes.");
            cmd.ExecuteNonQuery();
        }
        await initializer.Initialize();
        var templates = await templatesRepository.Templates();
        Assert.Equal("Mensagem personalizada para o cliente.", templates.Single(t => t.Chave == "cliente").Corpo);
        Assert.Equal(EmailTemplateRepository.DefaultTemplates[1].Corpo, templates.Single(t => t.Chave == "equipe").Corpo);
    }

    [Fact]
    public async Task CsvEscapesSpecialFieldsAndSpreadsheetFormulas()
    {
        var path = TempDb(); using var factory = Factory(path); using var client = factory.CreateClient();
        await Create(client, new QuoteRequest("csv-formula-001", Sample("=SUM(1,2)")));
        var spacedId = await Create(client, new QuoteRequest("csv-formula-002", Sample("Outro Nome")));
        using (var db = new SqliteConnection($"Data Source={path}"))
        {
            db.Open(); using var cmd = db.CreateCommand();
            cmd.CommandText = "UPDATE quotes SET name=$name WHERE id=$id";
            cmd.Parameters.AddWithValue("$name", "  =SUM(1,2)");
            cmd.Parameters.AddWithValue("$id", spacedId.ToString());
            cmd.ExecuteNonQuery();
        }
        using var login = await client.PostAsJsonAsync("/api/admin/login", new AdminLogin("admin-test-password-123456"));
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var csv = await client.GetStringAsync("/api/admin/export.csv");
        Assert.Contains("\"'=SUM(1,2)\"", csv);
        Assert.Contains("\"'  =SUM(1,2)\"", csv);
        Assert.Contains(";\"Landing page\";", csv);
    }

    [Fact]
    public async Task WebhookTimeoutCanRetryAndAcceptedWebhookMustStartProcessing()
    {
        var path = TempDb(); var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["FLUXOPRO_DB_PATH"] = path }).Build();
        var database = new SqliteDatabase(config);
        var repository = new QuoteRepository(database);
        var processing = new QuoteProcessingRepository(database);
        await new DatabaseInitializer(database, config).Initialize();
        var quote = (await repository.Create(new() { Quote = Sample(), IdempotencyKey = "webhook-retry-001", PayloadHash = "hash", UnitPrice = 500m })).quote!;
        Assert.Single(await processing.LeaseDue("worker-a", 1));
        await processing.DispatchResult(new() { Id = quote.Id, Owner = "worker-a", Error = "TaskCanceledException" });
        Assert.Equal("TaskCanceledException", (await repository.Get(quote.Id))!.UltimoErro);
        MakeDispatchDue(path, quote.Id);
        Assert.Single(await processing.LeaseDue("worker-b", 1));
        await processing.DispatchResult(new() { Id = quote.Id, Owner = "worker-b", Success = true });
        Assert.Equal(QuoteStatus.Received, (await repository.Get(quote.Id))!.Status);
        Assert.Equal(ChangeResult.Updated, await processing.Claim(quote.Id));
        MakeDispatchDue(path, quote.Id);
        Assert.Empty(await processing.LeaseDue("worker-c", 1));

        var unclaimed = (await repository.Create(new() { Quote = Sample(), IdempotencyKey = "webhook-unclaimed-001", PayloadHash = "hash2", UnitPrice = 500m })).quote!;
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            MakeDispatchDue(path, unclaimed.Id);
            Assert.Single(await processing.LeaseDue($"worker-{attempt}", 1));
            await processing.DispatchResult(new() { Id = unclaimed.Id, Owner = $"worker-{attempt}", Success = true });
        }
        Assert.Equal(QuoteStatus.Failed, (await repository.Get(unclaimed.Id))!.Status);
        Assert.Equal("Webhook aceito sem início do processamento", (await repository.Get(unclaimed.Id))!.UltimoErro);
        Assert.Contains((await repository.History(unclaimed.Id)), entry => entry.Para == QuoteStatus.Failed);
        Assert.Empty(await processing.LeaseDue("worker-last", 1));
    }

    [Fact]
    public async Task StaleProcessingExpiresOnlyThroughAllowedStateTransition()
    {
        var path = TempDb();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["FLUXOPRO_DB_PATH"] = path }).Build();
        var database = new SqliteDatabase(config);
        var quotes = new QuoteRepository(database);
        var processing = new QuoteProcessingRepository(database);
        await new DatabaseInitializer(database, config).Initialize();

        var stale = (await quotes.Create(new() { Quote = Sample(), IdempotencyKey = "stale-quote-001", PayloadHash = "stale", UnitPrice = 500m })).quote!;
        var fresh = (await quotes.Create(new() { Quote = Sample(), IdempotencyKey = "fresh-quote-001", PayloadHash = "fresh", UnitPrice = 500m })).quote!;
        Assert.Equal(ChangeResult.Updated, await processing.Claim(stale.Id));
        Assert.Equal(ChangeResult.Updated, await processing.Claim(fresh.Id));
        Assert.True(QuoteStates.ForStatus(QuoteStatus.Processing).CanTransition(QuoteStatus.Failed, false));

        using (var connection = new SqliteConnection($"Data Source={path}"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE quotes SET updated=$old WHERE id=$id";
            command.Parameters.AddWithValue("$old", DateTimeOffset.UtcNow.AddMinutes(-31).ToString("O"));
            command.Parameters.AddWithValue("$id", stale.Id.ToString());
            command.ExecuteNonQuery();
        }

        await processing.ExpireStale();
        Assert.Equal(QuoteStatus.Failed, (await quotes.Get(stale.Id))!.Status);
        Assert.Equal(QuoteStatus.Processing, (await quotes.Get(fresh.Id))!.Status);
        var history = await quotes.History(stale.Id);
        Assert.Equal(3, history.Count);
        Assert.Equal(QuoteStatus.Processing, history[^1].De);
        Assert.Equal(QuoteStatus.Failed, history[^1].Para);
        await processing.ExpireStale();
        Assert.Equal(3, (await quotes.History(stale.Id)).Count);
    }

    [Fact]
    public async Task DispatchResultCannotChangeQuoteAfterProcessingStarts()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["FLUXOPRO_DB_PATH"] = TempDb() }).Build();
        var database = new SqliteDatabase(config);
        var quotes = new QuoteRepository(database);
        var processing = new QuoteProcessingRepository(database);
        await new DatabaseInitializer(database, config).Initialize();
        var quote = (await quotes.Create(new() { Quote = Sample(), IdempotencyKey = "dispatch-state-001", PayloadHash = "dispatch-state", UnitPrice = 500m })).quote!;
        Assert.Single(await processing.LeaseDue("worker-a", 1));
        Assert.Equal(ChangeResult.Updated, await processing.Claim(quote.Id));

        await processing.DispatchResult(new() { Id = quote.Id, Owner = "worker-a", Error = "late response" });

        Assert.Equal(QuoteStatus.Processing, (await quotes.Get(quote.Id))!.Status);
        Assert.Equal(2, (await quotes.History(quote.Id)).Count);
    }

    [Fact]
    public async Task OnlyOneInstanceCanLeaseTheSamePendingQuote()
    {
        var path = TempDb(); var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["FLUXOPRO_DB_PATH"] = path }).Build();
        var database = new SqliteDatabase(config);
        var first = new QuoteRepository(database);
        var firstProcessor = new QuoteProcessingRepository(database);
        var secondProcessor = new QuoteProcessingRepository(database);
        await new DatabaseInitializer(database, config).Initialize();
        var created = await first.Create(new() { Quote = Sample(), IdempotencyKey = "concurrent-001", PayloadHash = "hash", UnitPrice = 500m });
        Assert.NotNull(created.quote);
        var results = await Task.WhenAll(firstProcessor.LeaseDue("worker-a", 10), secondProcessor.LeaseDue("worker-b", 10));
        Assert.Single(results.SelectMany(ids => ids));
        Assert.Equal(created.quote.Id, results.SelectMany(ids => ids).Single());
    }

    [Fact]
    public async Task ExistingDatabaseIsMigratedWithoutLosingQuotes()
    {
        var path = TempDb(); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var db = new SqliteConnection($"Data Source={path}"))
        {
            db.Open(); using var cmd = db.CreateCommand();
            cmd.CommandText = "CREATE TABLE quotes (id TEXT PRIMARY KEY, name TEXT NOT NULL, email TEXT NOT NULL, phone TEXT, service TEXT NOT NULL, description TEXT NOT NULL, quantity INTEGER NOT NULL, value TEXT NOT NULL, status TEXT NOT NULL, created TEXT NOT NULL, updated TEXT NOT NULL, idem_key TEXT NOT NULL UNIQUE, payload_hash TEXT NOT NULL, pdf_generated INTEGER NOT NULL DEFAULT 0, attempts INTEGER NOT NULL DEFAULT 0, next_dispatch TEXT, last_error TEXT)";
            cmd.ExecuteNonQuery();
        }
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["FLUXOPRO_DB_PATH"] = path }).Build();
        var database = new SqliteDatabase(config);
        var repository = new QuoteRepository(database);
        await new DatabaseInitializer(database, config).Initialize();
        var created = await repository.Create(new() { Quote = Sample(), IdempotencyKey = "migrated-001", PayloadHash = "hash", UnitPrice = 500m });
        Assert.NotNull(created.quote);
        Assert.Single(await repository.History(created.quote.Id));
    }
}
