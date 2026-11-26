namespace WpcErp.Domain.Comum;

/// <summary>Validação, formatação e máscara de CPF/CNPJ (somente dígitos no armazenamento).</summary>
public static class DocumentoFiscal
{
    public static string SomenteDigitos(string? valor) =>
        new((valor ?? "").Where(char.IsAsciiDigit).ToArray());

    public static bool CpfValido(string digitos)
    {
        if (digitos.Length != 11 || digitos.Distinct().Count() == 1) return false;
        var d = digitos.Select(c => c - '0').ToArray();
        return Digito(d, 9, 10) == d[9] && Digito(d, 10, 11) == d[10];

        static int Digito(int[] d, int qtd, int peso)
        {
            var soma = 0;
            for (var i = 0; i < qtd; i++) soma += d[i] * (peso - i);
            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }
    }

    public static bool CnpjValido(string digitos)
    {
        if (digitos.Length != 14 || digitos.Distinct().Count() == 1) return false;
        var d = digitos.Select(c => c - '0').ToArray();
        int[] p1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2], p2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        return Digito(d, p1) == d[12] && Digito(d, p2) == d[13];

        static int Digito(int[] d, int[] pesos)
        {
            var soma = pesos.Select((p, i) => d[i] * p).Sum();
            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }
    }

    /// <summary>Normaliza e valida; devolve null para vazio. Lança RegraNegocioException se inválido.</summary>
    public static string? Normalizar(string? valor)
    {
        var d = SomenteDigitos(valor);
        if (d.Length == 0) return null;
        if (d.Length == 11 && CpfValido(d)) return d;
        if (d.Length == 14 && CnpjValido(d)) return d;
        throw new RegraNegocioException(d.Length switch
        {
            11 => "CPF inválido.",
            14 => "CNPJ inválido.",
            _ => "Documento deve ser um CPF (11 dígitos) ou CNPJ (14 dígitos).",
        });
    }

    public static string? Formatar(string? d) => d?.Length switch
    {
        11 => $"{d[..3]}.{d[3..6]}.{d[6..9]}-{d[9..]}",
        14 => $"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}",
        _ => d,
    };

    /// <summary>LGPD: CPF aparece mascarado em listagens (CNPJ é dado de empresa e fica visível).</summary>
    public static string? Mascarar(string? d) => d?.Length == 11 ? $"***.{d[3..6]}.{d[6..9]}-**" : Formatar(d);
}
