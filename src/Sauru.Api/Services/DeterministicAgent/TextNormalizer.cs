using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Sauru.Api.Services.DeterministicAgent;

/// <summary>
/// Normalizes Brazilian Portuguese free-form human utterances for deterministic matching:
/// strips diacritics, expands common abbreviations/slang, normalizes directional arrows,
/// converts written numerals safely, and produces clean tokens.
/// </summary>
public static partial class TextNormalizer
{
    private static readonly Dictionary<string, string> TokenExpansions = new(StringComparer.Ordinal)
    {
        ["qtos"] = "quantos",
        ["qtas"] = "quantas",
        ["qts"] = "quantos",
        ["qtd"] = "quantidade",
        ["qtde"] = "quantidade",
        ["qnt"] = "quanto",
        ["qnts"] = "quantos",
        ["qntos"] = "quantos",
        ["pq"] = "porque",
        ["pk"] = "porque",
        ["porq"] = "porque",
        ["pra"] = "para",
        ["pro"] = "para",
        ["pras"] = "para",
        ["pros"] = "para",
        ["ta"] = "esta",
        ["tah"] = "esta",
        ["tao"] = "estao",
        ["to"] = "estou",
        ["tb"] = "tambem",
        ["tbm"] = "tambem",
        ["tmb"] = "tambem",
        ["vc"] = "voce",
        ["vcs"] = "voces",
        ["hosp"] = "hospital",
        ["hosps"] = "hospitais",
        ["pac"] = "paciente",
        ["pacs"] = "pacientes",
        ["pct"] = "paciente",
        ["pcts"] = "pacientes",
        ["blz"] = "ok",
        ["vlw"] = "obrigado",
        ["obg"] = "obrigado",
        ["obgd"] = "obrigado",
        ["obgda"] = "obrigado",
        ["brigada"] = "obrigado",
        ["brigado"] = "obrigado",
        ["mto"] = "muito",
        ["mt"] = "muito",
        ["hj"] = "hoje",
        ["prox"] = "proximo",
        ["transf"] = "transferir",
        ["simul"] = "simular",
        ["ocup"] = "ocupacao",
        ["disp"] = "disponiveis",
        ["mun"] = "municipio",
        ["munic"] = "municipio",
        ["reg"] = "regiao",
        ["prev"] = "previsao",
        ["cti"] = "uti",
        ["ctis"] = "uti",
        ["utis"] = "uti",
        ["leito"] = "leito",
        ["camas"] = "leitos",
        ["cama"] = "leito",
        ["enf"] = "clinico",
        ["enfermaria"] = "clinico",
        ["enfermarias"] = "clinico"
    };

    private static readonly Dictionary<string, string> SafeNumberWords = new(StringComparer.Ordinal)
    {
        ["dois"] = "2",
        ["duas"] = "2",
        ["tres"] = "3",
        ["quatro"] = "4",
        ["cinco"] = "5",
        ["seis"] = "6",
        ["sete"] = "7",
        ["oito"] = "8",
        ["nove"] = "9",
        ["dez"] = "10",
        ["onze"] = "11",
        ["doze"] = "12",
        ["treze"] = "13",
        ["quatorze"] = "14",
        ["catorze"] = "14",
        ["quinze"] = "15",
        ["dezesseis"] = "16",
        ["dezessete"] = "17",
        ["dezoito"] = "18",
        ["dezenove"] = "19",
        ["vinte"] = "20"
    };

    private static readonly HashSet<string> Stopwords = new(StringComparer.Ordinal)
    {
        "a", "o", "as", "os", "um", "uma", "uns", "umas",
        "de", "da", "do", "das", "dos", "em", "na", "no", "nas", "nos",
        "para", "por", "com", "sem", "sobre", "entre", "ate", "apos",
        "e", "ou", "mas", "que", "se", "como", "qual", "quais",
        "me", "te", "lhe", "nos", "vos", "eu", "voce", "ele", "ela",
        "esta", "estao", "estou", "ser", "eh", "foi", "sao", "tem", "ha",
        "ai", "la", "aqui", "ali", "isso", "isto", "esse", "essa", "este", "esta",
        "favor", "porfavor", "pfv", "pf", "gentileza", "poderia", "pode", "consegue", "diga", "fala", "fale"
    };

    private static readonly string[] LeadingGreetingPrefixes =
    [
        "bom dia",
        "boa tarde",
        "boa noite",
        "ola",
        "oi",
        "opa",
        "e ai",
        "eai",
        "fala",
        "salve",
        "tudo bem",
        "tudo bom"
    ];

    public static NormalizedInput Normalize(string rawText)
    {
        var raw = (rawText ?? string.Empty).Trim();
        var stripped = RemoveDiacritics(raw).ToLowerInvariant();

        // Normalize directional symbols and compact shorthand before punctuation cleanup
        var preExpanded = stripped
            .Replace("->", " para ", StringComparison.Ordinal)
            .Replace("=>", " para ", StringComparison.Ordinal)
            .Replace("→", " para ", StringComparison.Ordinal)
            .Replace("×", " versus ", StringComparison.Ordinal);

        preExpanded = ShorthandParaRegex().Replace(preExpanded, " para ");
        preExpanded = ShorthandComRegex().Replace(preExpanded, " com ");
        preExpanded = ShorthandSemRegex().Replace(preExpanded, " sem ");
        preExpanded = VersusRegex().Replace(preExpanded, " versus ");
        preExpanded = MeiaDuziaRegex().Replace(preExpanded, " 6 ");
        preExpanded = UmLeitoRegex().Replace(preExpanded, "1 $1");
        preExpanded = DeltaUmRegex().Replace(preExpanded, "$1 1");

        // Preserve meaningful separators inside dates (2026-06, 06/2026), RN codes (rn-08), percentages (85%)
        var normalized = NonTokenCharsRegex().Replace(preExpanded, " ");
        normalized = MultiWhitespaceRegex().Replace(normalized, " ").Trim();

        var rawTokens = normalized.Length == 0
            ? []
            : normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var expandedTokens = new List<string>(rawTokens.Length);
        foreach (var token in rawTokens)
        {
            if (TokenExpansions.TryGetValue(token, out var expandedWord))
            {
                expandedTokens.Add(expandedWord);
            }
            else if (SafeNumberWords.TryGetValue(token, out var numericWord))
            {
                expandedTokens.Add(numericWord);
            }
            else
            {
                expandedTokens.Add(token);
            }
        }

        var expanded = string.Join(' ', expandedTokens);
        var contentTokens = expandedTokens
            .Where(t => !Stopwords.Contains(t))
            .ToList();

        var startsWithGreeting = LeadingGreetingPrefixes.Any(prefix =>
            expanded.Equals(prefix, StringComparison.Ordinal)
            || expanded.StartsWith(prefix + " ", StringComparison.Ordinal));

        return new NormalizedInput(
            Raw: raw,
            Normalized: normalized,
            Expanded: expanded,
            Tokens: expandedTokens,
            ContentTokens: contentTokens,
            StartsWithGreeting: startsWithGreeting);
    }

    public static string RemoveDiacritics(string text)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var formD = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public static string NormalizeKey(string text)
    {
        var stripped = RemoveDiacritics(text).ToLowerInvariant();
        var clean = NonAlphaNumSpaceRegex().Replace(stripped, " ");
        return MultiWhitespaceRegex().Replace(clean, " ").Trim();
    }

    public static int DamerauLevenshteinDistance(string source, string target)
    {
        if (string.Equals(source, target, StringComparison.Ordinal))
            return 0;
        if (source.Length == 0)
            return target.Length;
        if (target.Length == 0)
            return source.Length;

        var rows = source.Length + 1;
        var cols = target.Length + 1;
        var d = new int[rows, cols];

        for (var i = 0; i < rows; i++) d[i, 0] = i;
        for (var j = 0; j < cols; j++) d[0, j] = j;

        for (var i = 1; i < rows; i++)
        {
            for (var j = 1; j < cols; j++)
            {
                var cost = source[i - 1] == target[j - 1] ? 0 : 1;
                var deletion = d[i - 1, j] + 1;
                var insertion = d[i, j - 1] + 1;
                var substitution = d[i - 1, j - 1] + cost;
                var best = Math.Min(Math.Min(deletion, insertion), substitution);

                if (i > 1 && j > 1
                    && source[i - 1] == target[j - 2]
                    && source[i - 2] == target[j - 1])
                {
                    best = Math.Min(best, d[i - 2, j - 2] + 1);
                }

                d[i, j] = best;
            }
        }

        return d[source.Length, target.Length];
    }

    [GeneratedRegex(@"(?<=^|\s)p/\s*", RegexOptions.CultureInvariant)]
    private static partial Regex ShorthandParaRegex();

    [GeneratedRegex(@"(?<=^|\s)c/\s*", RegexOptions.CultureInvariant)]
    private static partial Regex ShorthandComRegex();

    [GeneratedRegex(@"(?<=^|\s)s/\s*", RegexOptions.CultureInvariant)]
    private static partial Regex ShorthandSemRegex();

    [GeneratedRegex(@"\bvs\.?\b", RegexOptions.CultureInvariant)]
    private static partial Regex VersusRegex();

    [GeneratedRegex(@"\bmeia\s+duzia\b", RegexOptions.CultureInvariant)]
    private static partial Regex MeiaDuziaRegex();

    [GeneratedRegex(@"\b(?:um|uma)\s+(leitos?|pacientes?|vagas?|camas?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex UmLeitoRegex();

    [GeneratedRegex(@"\b(aumenta|aumentar|sobe|subir|adiciona|adicionar|mais|diminui|diminuir|reduz|reduzir|baixa|baixar|tira|tirar|menos|transfere|transferir|transfira|manda|mandar|envia|enviar|remaneja|remanejar|move|mover|leva|levar|passa|passar|simula|simular|testa|testar)\s+(?:um|uma)\b", RegexOptions.CultureInvariant)]
    private static partial Regex DeltaUmRegex();

    [GeneratedRegex(@"[^a-z0-9%/_-]", RegexOptions.CultureInvariant)]
    private static partial Regex NonTokenCharsRegex();

    [GeneratedRegex(@"[^a-z0-9\s]", RegexOptions.CultureInvariant)]
    private static partial Regex NonAlphaNumSpaceRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex MultiWhitespaceRegex();
}
