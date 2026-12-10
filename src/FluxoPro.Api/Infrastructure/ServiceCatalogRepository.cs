using System.Globalization;
using FluxoPro.Api.Models;
using static FluxoPro.Api.Infrastructure.SqliteDatabase;

namespace FluxoPro.Api.Infrastructure;

public sealed class ServiceCatalogRepository(SqliteDatabase database)
{
    public async Task<Dictionary<string, decimal>> ActivePrices()
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, new SqlStatement { Text = "SELECT name,price FROM services WHERE active=1 ORDER BY name" });
        using var reader = await command.ExecuteReaderAsync();
        var prices = new Dictionary<string, decimal>();
        while (await reader.ReadAsync())
            prices[reader.GetString(0)] = decimal.Parse(reader.GetString(1), CultureInfo.InvariantCulture);
        return prices;
    }

    public async Task<List<ServiceItem>> Services()
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, new SqlStatement { Text = "SELECT name,price,active FROM services ORDER BY name" });
        using var reader = await command.ExecuteReaderAsync();
        var services = new List<ServiceItem>();
        while (await reader.ReadAsync())
            services.Add(new()
            {
                Nome = reader.GetString(0),
                Preco = decimal.Parse(reader.GetString(1), CultureInfo.InvariantCulture),
                Ativo = reader.GetInt32(2) == 1
            });
        return services;
    }

    public async Task<bool> UpdateService(string name, PriceUpdate update)
    {
        using var connection = database.OpenConnection();
        using var command = Command(connection, new SqlStatement { Text = "UPDATE services SET price=$price,active=$active WHERE name=$name", Parameters = [("$name", name), ("$price", update.Preco.ToString(CultureInfo.InvariantCulture)), ("$active", update.Ativo ? 1 : 0)] });
        return await command.ExecuteNonQueryAsync() > 0;
    }
}
