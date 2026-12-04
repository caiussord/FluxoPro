using System.Globalization;
using System.Text;
using FluxoPro.Api.Models;

namespace FluxoPro.Api.Services;

public static class QuoteCsvExporter
{
    public static byte[] Export(IReadOnlyList<Quote> quotes)
    {
        var csv = new StringBuilder("ID;Criado em;Nome;Email;Serviço;Quantidade;Valor estimado;Status\r\n");
        foreach (var quote in quotes)
            csv.AppendLine(string.Join(';', Escape(quote.Id.ToString()), Escape(quote.CriadoEm.ToString("O")),
                Escape(quote.Nome), Escape(quote.Email), Escape(quote.Servico), quote.Quantidade,
                quote.ValorEstimado.ToString("0.00", CultureInfo.InvariantCulture), Escape(quote.Status)));
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    private static string Escape(string value)
    {
        value = value.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        if (value.TrimStart().Length > 0 && "=+-@".Contains(value.TrimStart()[0]))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
