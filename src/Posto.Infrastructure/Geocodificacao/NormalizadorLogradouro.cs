using System.Globalization;
using System.Text;

namespace Posto.Infrastructure.Geocodificacao;

/// <summary>
/// Ajusta o endereço da ANP para o Nominatim: a ANP abrevia títulos ("AV PRES GETULIO VARGAS")
/// e às vezes erra a grafia; o OpenStreetMap guarda o nome por extenso.
/// </summary>
internal static class NormalizadorLogradouro
{
    private static readonly Dictionary<string, string> Abreviacoes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AV"] = "AVENIDA",
        ["R"] = "RUA",
        ["EST"] = "ESTRADA",
        ["PCA"] = "PRAÇA",
        ["PC"] = "PRAÇA",
        ["PRES"] = "PRESIDENTE",
        ["GOV"] = "GOVERNADOR",
        ["GOVERNARDOR"] = "GOVERNADOR", // grafia errada presente nos dados da ANP
        ["ENG"] = "ENGENHEIRO",
        ["DR"] = "DOUTOR",
        ["CONS"] = "CONSELHEIRO",
        ["PROF"] = "PROFESSOR",
        ["MAL"] = "MARECHAL",
        ["CEL"] = "CORONEL",
        ["GAL"] = "GENERAL",
        ["STO"] = "SANTO",
        ["STA"] = "SANTA",
    };

    public static string Normalizar(string logradouro)
    {
        ArgumentNullException.ThrowIfNull(logradouro);

        var palavras = logradouro
            .Replace('.', ' ')
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => Abreviacoes.GetValueOrDefault(p, p));

        return string.Join(' ', palavras);
    }

    /// <summary>"S/N", "SN" e vazio significam "sem número".</summary>
    public static string? NumeroOuNulo(string? numero)
    {
        var texto = numero?.Trim();
        return string.IsNullOrEmpty(texto) || texto.Equals("S/N", StringComparison.OrdinalIgnoreCase) || texto.Equals("SN", StringComparison.OrdinalIgnoreCase)
            ? null
            : texto;
    }

    /// <summary>Compara nomes ignorando acento e caixa: "OLINDA" (ANP) == "Olinda" (OSM), "SAO JOSE" == "São José".</summary>
    public static bool MesmoNome(string? a, string? b) =>
        a is not null && b is not null && string.Equals(SemAcento(a), SemAcento(b), StringComparison.OrdinalIgnoreCase);

    private static string SemAcento(string texto)
    {
        var decomposto = texto.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposto.Length);
        foreach (var c in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }
}
