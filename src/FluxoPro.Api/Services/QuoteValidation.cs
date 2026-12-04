using System.Text.RegularExpressions;
using FluxoPro.Api.Models;

namespace FluxoPro.Api.Services;

public static class QuoteValidation
{
    public static Dictionary<string, string[]> Validate(CreateQuote quote, IReadOnlyDictionary<string, decimal> prices)
    {
        var errors = new Dictionary<string, string[]>();
        if (quote.Nome is null || quote.Nome.Trim().Length is < 2 or > 100)
            errors["nome"] = ["Nome deve ter de 2 a 100 caracteres."];
        if (quote.Email is null || quote.Email.Length > 254 ||
            !Regex.IsMatch(quote.Email.Trim(), @"^[^\s@]+@[^\s@]+\.[^\s@]+$"))
            errors["email"] = ["E-mail inválido."];
        if (quote.Telefone?.Length > 30)
            errors["telefone"] = ["Telefone muito longo."];
        if (quote.Servico is null || !prices.ContainsKey(quote.Servico.Trim()))
            errors["servico"] = ["Selecione um serviço."];
        if (quote.Descricao is null || quote.Descricao.Trim().Length is < 10 or > 2000)
            errors["descricao"] = ["Descrição deve ter de 10 a 2000 caracteres."];
        if (quote.Quantidade is < 1 or > 20)
            errors["quantidade"] = ["Quantidade deve ser de 1 a 20."];
        if (!quote.Consentimento)
            errors["consentimento"] = ["Aceite o aviso de privacidade."];
        return errors;
    }
}
