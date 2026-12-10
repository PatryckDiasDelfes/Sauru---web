using System.Globalization;
using System.Text.RegularExpressions;
using Sauru.Api.Contracts;

namespace Sauru.Api.Services.DeterministicAgent;

/// <summary>
/// Extracts structured domain entities from normalized PT-BR human utterances:
/// municipalities (with IBGE, exact, and protected Damerau-Levenshtein fuzzy matching),
/// directional roles (origin vs destination), CIR / macro-hubs, bed type, bed count/deltas,
/// reference month, follow-up signals, and conceptual explanation topics.
/// </summary>
public static partial class EntityExtractor
{
    private static readonly Dictionary<string, (string Hub, string PrimaryRegionId)> MacroHubAliases =
        new(StringComparer.Ordinal)
        {
            ["grande oeste"] = ("Chapecó", "42002"),
            ["meio oeste e serra"] = ("Lages", "42008"),
            ["serra catarinense"] = ("Lages", "42014"),
            ["serra"] = ("Lages", "42014"),
            ["planalto norte e nordeste"] = ("Joinville", "42011"),
            ["vale e foz do itajai"] = ("Blumenau", "42006"),
            ["vale do itajai"] = ("Blumenau", "42006"),
            ["grande florianopolis"] = ("Florianópolis", "42007"),
            ["sul catarinense"] = ("Criciúma", "42015"),
            ["regiao sul"] = ("Criciúma", "42015")
        };

    private static readonly Dictionary<string, int> PtBrMonths = new(StringComparer.Ordinal)
    {
        ["janeiro"] = 1, ["jan"] = 1,
        ["fevereiro"] = 2, ["fev"] = 2,
        ["marco"] = 3, ["mar"] = 3,
        ["abril"] = 4, ["abr"] = 4,
        ["maio"] = 5, ["mai"] = 5,
        ["junho"] = 6, ["jun"] = 6,
        ["julho"] = 7, ["jul"] = 7,
        ["agosto"] = 8, ["ago"] = 8,
        ["setembro"] = 9, ["set"] = 9,
        ["outubro"] = 10, ["out"] = 10,
        ["novembro"] = 11, ["nov"] = 11,
        ["dezembro"] = 12, ["dez"] = 12
    };

    /// <summary>
    /// Common PT-BR and healthcare domain tokens that must NEVER fuzzy-match a city name
    /// (prevents false positives like "vagas" -> "Lages" or "tempo" -> a city).
    /// </summary>
    private static readonly HashSet<string> ProtectedVocabulary = new(StringComparer.Ordinal)
    {
        "vagas", "vaga", "leito", "leitos", "alerta", "alertas", "normal", "critico", "critica", "criticos",
        "atencao", "clinico", "clinica", "clinicos", "estado", "regiao", "regioes", "cidade", "cidades",
        "municipio", "municipios", "saude", "geral", "atual", "media", "tempo", "dados", "saldo", "folga",
        "fluxo", "plano", "carga", "risco", "nivel", "faixa", "faixas", "metas", "ponto", "perto", "longe",
        "menos", "maior", "menor", "melhor", "pior", "outro", "outra", "outros", "ajuda", "favor", "teste",
        "testa", "testar", "manda", "mandar", "envia", "enviar", "saber", "fazer", "entra", "agora", "sobre",
        "entre", "ainda", "muito", "pouco", "antes", "depois", "limite", "teto", "regra", "regras", "fonte",
        "fontes", "senha", "conta", "perfil", "acesso", "gestor", "meses", "semana", "semanas", "dias",
        "adulto", "simula", "simular", "sugere", "sugestao", "calculo", "calcula", "modelo", "modelos",
        "lotado", "lotada", "cheio", "cheia", "livre", "livres", "ocupado", "ocupados", "ocupacao",
        "destino", "origem", "vizinho", "vizinhos", "receptor", "receptores", "transferir", "transfere",
        "remanejar", "remanejamento", "previsao", "tendencia", "hospital", "hospitais", "internacao",
        "internacoes", "paciente", "pacientes", "ranking", "compara", "comparar", "resumo", "painel",
        "mapa", "polos", "polo", "macro", "seguro", "segura", "bloqueio", "bloqueada", "aprova", "aprovar",
        "recusa", "recusar", "decisao", "decisoes", "guardrail", "sistema", "sauru", "assistente", "obrigado",
        "tarde", "noite", "manha", "fogo", "aperto", "sobrando", "faltando", "aguenta", "suporta", "receber"
    };

    /// <summary>
    /// Real SC municipality names that are also common Portuguese nouns/adjectives.
    /// Only matched when preceded by explicit geographic/transfer cues (e.g. "em Modelo", "cidade de Ouro").
    /// </summary>
    private static readonly HashSet<string> AmbiguousCityNames = new(StringComparer.Ordinal)
    {
        "modelo", "ouro", "armazem", "descanso", "paraiso", "riqueza", "saudades", "princesa",
        "palmitos", "luz", "bom retiro", "bom jesus", "bom jardim da serra", "campo alegre",
        "agua doce", "ponte alta", "serra alta", "sul brasil", "formosa do sul", "uniao do oeste"
    };

    private static readonly HashSet<string> OriginCues = new(StringComparer.Ordinal)
    {
        "de", "da", "do", "desde", "origem", "saindo", "partindo", "tirar", "tirando", "retirar", "retirando"
    };

    private static readonly HashSet<string> DestinationCues = new(StringComparer.Ordinal)
    {
        "para", "destino", "receber", "recebe", "mandar", "manda", "enviar", "envia", "levar", "leva",
        "encaminhar", "encaminha", "transferir", "transfere", "remanejar", "remaneja", "ate"
    };

    private static readonly HashSet<string> GeographicCues = new(StringComparer.Ordinal)
    {
        "em", "de", "da", "do", "para", "cidade", "municipio", "hospital", "prefeitura", "ibge"
    };

    public static ExtractedEntities Extract(
        NormalizedInput input,
        IReadOnlyList<MunicipalityLookupDto> catalog,
        IReadOnlyList<RegionSummaryDto> regions,
        string activeRegionId,
        string activeReferenceMonth)
    {
        var expanded = input.Expanded;
        var tokens = input.Tokens;

        // 1. Municipalities with IBGE, exact phrase, and guarded Damerau-Levenshtein fuzzy match
        var municipalityMatches = ExtractMunicipalities(tokens, catalog, activeRegionId);
        var (originMun, destMun) = AssignDirectionalRoles(municipalityMatches, tokens, expanded);
        var mentionedMunicipalities = municipalityMatches
            .Select(m => m.Municipality)
            .DistinctBy(m => m.MunicipalityId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // 2. CIR / Region & Macro Hub
        var (requestedRegionId, requestedRegionName, requestedMacroHub) = ExtractRegionOrMacroHub(
            expanded, tokens, regions, mentionedMunicipalities);

        // 3. Bed type (UTI Adulto vs Clínico vs Both)
        var (requestedBedType, compareBothBedTypes) = ExtractBedType(expanded, tokens);

        // 4. Bed count, delta & qualitative modifiers
        var (requestedBedCount, bedCountDelta, modifier) = ExtractBedCountAndModifier(expanded, tokens);

        // 5. Reference month & forecast horizon (e.g. "próximos 2 dias", "amanhã", "próxima semana")
        var requestedMonth = ExtractReferenceMonth(expanded, activeReferenceMonth);
        var forecastHorizonDays = ExtractForecastHorizonDays(expanded);

        // 6. Ranking / extremum query ("menor capacidade", "maior lotação", "mais leitos livres")
        var (rankingMetric, rankingOrder) = ExtractRankingSpec(expanded);

        // 7. Follow-up & next receiver signals
        var wantsNextReceiver = NextReceiverRegex().IsMatch(expanded);
        var mentionsExplicitTransfer = ExplicitTransferActionRegex().IsMatch(expanded);
        var mentionsTransferVerb = mentionsExplicitTransfer || SimulationWordRegex().IsMatch(expanded);
        var isFollowUp = IsFollowUpMessage(expanded, tokens, bedCountDelta, wantsNextReceiver);

        // 8. Conceptual / Rule explanation subtopic
        var explainTopic = DetectExplainTopic(expanded);

        return new ExtractedEntities(
            OriginMunicipality: originMun,
            DestinationMunicipality: destMun,
            MentionedMunicipalities: mentionedMunicipalities,
            RequestedRegionId: requestedRegionId,
            RequestedRegionName: requestedRegionName,
            RequestedMacroHub: requestedMacroHub,
            RequestedBedType: requestedBedType,
            CompareBothBedTypes: compareBothBedTypes,
            RequestedBedCount: requestedBedCount,
            BedCountDelta: bedCountDelta,
            BedCountModifier: modifier,
            RequestedReferenceMonth: requestedMonth,
            ForecastHorizonDays: forecastHorizonDays,
            RankingMetric: rankingMetric,
            RankingOrder: rankingOrder,
            WantsNextReceiver: wantsNextReceiver,
            IsFollowUpSignal: isFollowUp,
            MentionsTransferVerb: mentionsTransferVerb,
            MentionsExplicitTransferAction: mentionsExplicitTransfer,
            ExplainTopic: explainTopic);
    }

    private static List<MunicipalityMatch> ExtractMunicipalities(
        IReadOnlyList<string> tokens,
        IReadOnlyList<MunicipalityLookupDto> catalog,
        string activeRegionId)
    {
        if (tokens.Count == 0 || catalog.Count == 0)
            return [];

        var prepared = catalog
            .Select(m =>
            {
                var norm = TextNormalizer.NormalizeKey(m.Name);
                var words = norm.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return (Municipality: m, Norm: norm, Words: words);
            })
            .Where(x => x.Words.Length > 0)
            .OrderByDescending(x => x.Words.Length)
            .ThenByDescending(x => x.Norm.Length)
            .ThenByDescending(x => string.Equals(x.Municipality.HealthRegionId, activeRegionId, StringComparison.Ordinal))
            .ToList();

        var matches = new List<MunicipalityMatch>();
        var consumed = new bool[tokens.Count];

        // Tier 1: Direct 6-digit IBGE codes
        var byIbge = catalog.ToDictionary(m => m.MunicipalityId, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Length == 6 && byIbge.TryGetValue(tokens[i], out var byCode))
            {
                consumed[i] = true;
                matches.Add(new MunicipalityMatch(byCode, i, i, 0, DetectRoleHint(tokens, i)));
            }
        }

        // Tier 2: Exact normalized phrase match (longest names first)
        foreach (var entry in prepared)
        {
            var wLen = entry.Words.Length;
            if (wLen > tokens.Count)
                continue;

            for (var start = 0; start <= tokens.Count - wLen; start++)
            {
                if (IsRangeConsumed(consumed, start, wLen))
                    continue;

                var allEqual = true;
                for (var k = 0; k < wLen; k++)
                {
                    if (!string.Equals(tokens[start + k], entry.Words[k], StringComparison.Ordinal))
                    {
                        allEqual = false;
                        break;
                    }
                }

                if (!allEqual)
                    continue;

                if (AmbiguousCityNames.Contains(entry.Norm)
                    && !HasExplicitGeographicCue(tokens, start, entry.Norm))
                {
                    continue;
                }

                MarkConsumed(consumed, start, wLen);
                matches.Add(new MunicipalityMatch(
                    entry.Municipality,
                    start,
                    start + wLen - 1,
                    0,
                    DetectRoleHint(tokens, start)));
            }
        }

        // Tier 3: Guarded Damerau-Levenshtein fuzzy match on remaining unconsumed spans
        var maxWords = Math.Min(3, tokens.Count);
        for (var wLen = maxWords; wLen >= 1; wLen--)
        {
            var candidatesOfLen = prepared.Where(p => p.Words.Length == wLen && !AmbiguousCityNames.Contains(p.Norm)).ToList();
            if (candidatesOfLen.Count == 0)
                continue;

            for (var start = 0; start <= tokens.Count - wLen; start++)
            {
                if (IsRangeConsumed(consumed, start, wLen))
                    continue;

                if (wLen == 1)
                {
                    var single = tokens[start];
                    if (single.Length < 5 || ProtectedVocabulary.Contains(single) || single.Any(char.IsDigit))
                        continue;
                }
                else
                {
                    // Skip n-grams made exclusively of stopwords/protected domain tokens
                    var allProtected = true;
                    for (var k = 0; k < wLen; k++)
                    {
                        if (!ProtectedVocabulary.Contains(tokens[start + k]) && tokens[start + k].Length >= 4)
                        {
                            allProtected = false;
                            break;
                        }
                    }

                    if (allProtected)
                        continue;
                }

                var phrase = string.Join(' ', tokens.Skip(start).Take(wLen));
                if (phrase.Length < 5)
                    continue;

                MunicipalityLookupDto? bestMun = null;
                var bestDist = int.MaxValue;
                var bestIsActiveRegion = false;

                foreach (var entry in candidatesOfLen)
                {
                    if (Math.Abs(entry.Norm.Length - phrase.Length) > 2)
                        continue;

                    var maxAllowedDist = entry.Norm.Length >= 8 ? 2 : 1;
                    var dist = TextNormalizer.DamerauLevenshteinDistance(phrase, entry.Norm);
                    if (dist <= 0 || dist > maxAllowedDist)
                        continue;

                    // Extra safeguard: require same initial letter OR >= 0.80 similarity
                    var maxLen = Math.Max(phrase.Length, entry.Norm.Length);
                    var similarity = 1.0 - (double)dist / maxLen;
                    var sameInitial = phrase[0] == entry.Norm[0];
                    if ((!sameInitial && similarity < 0.82) || similarity < 0.75)
                        continue;

                    var isActive = string.Equals(entry.Municipality.HealthRegionId, activeRegionId, StringComparison.Ordinal);
                    if (dist < bestDist || (dist == bestDist && isActive && !bestIsActiveRegion))
                    {
                        bestDist = dist;
                        bestMun = entry.Municipality;
                        bestIsActiveRegion = isActive;
                    }
                }

                if (bestMun is not null)
                {
                    MarkConsumed(consumed, start, wLen);
                    matches.Add(new MunicipalityMatch(
                        bestMun,
                        start,
                        start + wLen - 1,
                        bestDist,
                        DetectRoleHint(tokens, start)));
                }
            }
        }

        return matches
            .OrderBy(m => m.TokenStart)
            .ToList();
    }

    private static bool HasExplicitGeographicCue(IReadOnlyList<string> tokens, int start, string normCityName)
    {
        // Reject domain phrases like "modelo de previsao", "modelo estatistico", "perfil modelo"
        if (normCityName == "modelo")
        {
            var next = start + 1 < tokens.Count ? tokens[start + 1] : string.Empty;
            var prev = start > 0 ? tokens[start - 1] : string.Empty;
            if (prev is "o" or "esse" or "este" or "qual" or "perfil" or "usuario"
                || next is "de" or "preditivo" or "estatistico" or "matematico" or "usado" or "do")
            {
                return false;
            }
        }

        if (start > 0 && GeographicCues.Contains(tokens[start - 1]))
        {
            if (start >= 2 && tokens[start - 2] is "municipio" or "cidade" or "hospital")
                return true;
            if (tokens[start - 1] is "em" or "para")
                return true;
        }

        return false;
    }

    private static string? DetectRoleHint(IReadOnlyList<string> tokens, int start)
    {
        if (start <= 0)
            return null;

        var prev1 = tokens[start - 1];
        var prev2 = start >= 2 ? tokens[start - 2] : string.Empty;
        var prev3 = start >= 3 ? tokens[start - 3] : string.Empty;

        // "tirar de X", "sair de X", "a partir de X"
        if (OriginCues.Contains(prev1))
        {
            // "para o municipio de X" -> destination, not origin!
            if (prev2 is "municipio" or "cidade" or "hospital" && prev3 == "para")
                return "destination";
            if (prev2 is "para" or "destino")
                return "destination";
            if (prev2 is "comparacao" or "diferenca" or "situacao" or "ocupacao" or "previsao" or "status" or "taxa" or "leitos" or "alertas")
                return null;
            return "origin";
        }

        if (DestinationCues.Contains(prev1))
            return "destination";

        if (prev1 is "a" or "o" or "ao" && DestinationCues.Contains(prev2))
            return "destination";

        // Check for "receber em X" / "aguenta em X"
        if (prev1 == "em" && prev2 is "receber" or "cabem" or "enviar" or "mandar" or "transferir")
            return "destination";

        return null;
    }

    private static (MunicipalityLookupDto? Origin, MunicipalityLookupDto? Destination) AssignDirectionalRoles(
        IReadOnlyList<MunicipalityMatch> matches,
        IReadOnlyList<string> tokens,
        string expanded)
    {
        if (matches.Count == 0)
            return (null, null);

        if (matches.Count == 1)
        {
            var single = matches[0];
            // Capacity question: "quanto Joaçaba aguenta receber?" -> Joaçaba is destination
            if (single.RoleHint == "destination" || CapacityReceiverQuestionRegex().IsMatch(expanded))
                return (null, single.Municipality);

            if (single.RoleHint == "origin")
                return (single.Municipality, null);

            return (single.Municipality, null);
        }

        // Two or more municipalities mentioned
        var explicitOrigin = matches.FirstOrDefault(m => m.RoleHint == "origin");
        var explicitDest = matches.FirstOrDefault(m =>
            m.RoleHint == "destination"
            && !string.Equals(m.Municipality.MunicipalityId, explicitOrigin?.Municipality.MunicipalityId, StringComparison.OrdinalIgnoreCase));

        if (explicitOrigin is not null && explicitDest is not null)
            return (explicitOrigin.Municipality, explicitDest.Municipality);

        if (explicitOrigin is not null)
        {
            var other = matches.FirstOrDefault(m =>
                !string.Equals(m.Municipality.MunicipalityId, explicitOrigin.Municipality.MunicipalityId, StringComparison.OrdinalIgnoreCase));
            return (explicitOrigin.Municipality, other?.Municipality);
        }

        if (explicitDest is not null)
        {
            var other = matches.FirstOrDefault(m =>
                !string.Equals(m.Municipality.MunicipalityId, explicitDest.Municipality.MunicipalityId, StringComparison.OrdinalIgnoreCase));
            return (other?.Municipality, explicitDest.Municipality);
        }

        // Default order when both appear in a transfer context: first = origin, second = destination
        var first = matches[0].Municipality;
        var second = matches.FirstOrDefault(m =>
            !string.Equals(m.Municipality.MunicipalityId, first.MunicipalityId, StringComparison.OrdinalIgnoreCase))?.Municipality;

        // Look for "entre X e Y" (keep order as mentioned)
        _ = tokens;
        return (first, second);
    }

    private static (string? RegionId, string? RegionName, string? MacroHub) ExtractRegionOrMacroHub(
        string expanded,
        IReadOnlyList<string> tokens,
        IReadOnlyList<RegionSummaryDto> regions,
        IReadOnlyList<MunicipalityLookupDto> mentionedMunicipalities)
    {
        // 1. Explicit 5-digit CIR code (42001..42017)
        var cirMatch = CirCodeRegex().Match(expanded);
        if (cirMatch.Success)
        {
            var code = cirMatch.Value;
            var found = regions.FirstOrDefault(r => string.Equals(r.RegionId, code, StringComparison.Ordinal));
            return (code, found?.Name, null);
        }

        // 2. Match CIR name from regions list (longest first)
        var sortedRegions = regions
            .Select(r => (Region: r, Norm: TextNormalizer.NormalizeKey(r.Name)))
            .Where(x => x.Norm.Length >= 4)
            .OrderByDescending(x => x.Norm.Length)
            .ToList();

        foreach (var entry in sortedRegions)
        {
            if (ContainsWholePhrase(expanded, entry.Norm))
                return (entry.Region.RegionId, entry.Region.Name, null);
        }

        // 3. Macro-hub aliases (e.g. "Grande Oeste", "Vale do Itajaí", "Grande Florianópolis")
        foreach (var alias in MacroHubAliases.OrderByDescending(kv => kv.Key.Length))
        {
            if (ContainsWholePhrase(expanded, alias.Key))
            {
                var region = regions.FirstOrDefault(r => string.Equals(r.RegionId, alias.Value.PrimaryRegionId, StringComparison.Ordinal));
                return (alias.Value.PrimaryRegionId, region?.Name ?? alias.Value.Hub, alias.Value.Hub);
            }
        }

        // 4. If a municipality was explicitly mentioned, infer its CIR (unless no catalog entry)
        if (mentionedMunicipalities.Count > 0)
        {
            var primary = mentionedMunicipalities[0];
            return (primary.HealthRegionId, primary.HealthRegionName, null);
        }

        _ = tokens;
        return (null, null, null);
    }

    private static (string? BedType, bool CompareBoth) ExtractBedType(string expanded, IReadOnlyList<string> tokens)
    {
        var hasIcu = tokens.Contains("uti")
                     || expanded.Contains("terapia intensiva", StringComparison.Ordinal)
                     || expanded.Contains("intensivo", StringComparison.Ordinal);

        var hasClinical = tokens.Contains("clinico")
                          || tokens.Contains("clinicos")
                          || tokens.Contains("clinica")
                          || expanded.Contains("leito comum", StringComparison.Ordinal)
                          || expanded.Contains("leitos comuns", StringComparison.Ordinal)
                          || expanded.Contains("internacao clinica", StringComparison.Ordinal);

        if (hasIcu && hasClinical)
            return (null, true);

        if (hasIcu)
            return (BedTypes.AdultIcu, false);

        if (hasClinical)
            return (BedTypes.Clinical, false);

        return (null, false);
    }

    private static (int? BedCount, int? Delta, BedCountModifier Modifier) ExtractBedCountAndModifier(
        string expanded,
        IReadOnlyList<string> tokens)
    {
        // Mask out numbers that are clearly NOT bed counts (RN codes, percentages, years, dates, IBGE/CIR codes, days, km, top N)
        var masked = NonBedNumbersRegex().Replace(expanded, " ");

        // Qualitative modifiers
        var modifier = BedCountModifier.None;
        if (MinimumModifierRegex().IsMatch(expanded))
            modifier = BedCountModifier.MinimumToExitCritical;
        else if (MaximumModifierRegex().IsMatch(expanded))
            modifier = BedCountModifier.MaximumSafe;

        // Relative delta ("aumenta 2", "mais 1", "diminui 1", "tira 2")
        var incMatch = IncreaseDeltaRegex().Match(masked);
        if (incMatch.Success && int.TryParse(incMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var inc) && inc is >= 1 and <= 50)
            return (null, inc, BedCountModifier.IncreaseDelta);

        var decMatch = DecreaseDeltaRegex().Match(masked);
        if (decMatch.Success && int.TryParse(decMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dec) && dec is >= 1 and <= 50)
            return (null, -dec, BedCountModifier.DecreaseDelta);

        // Explicit count before bed/patient noun ("3 leitos", "5 pacientes")
        var nounMatch = BedNounCountRegex().Match(masked);
        if (nounMatch.Success && int.TryParse(nounMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var nounCount) && nounCount is >= 1 and <= 200)
            return (nounCount, null, modifier);

        // Transfer/simulation verb followed by integer ("manda 4", "simula 6", "transferir 3")
        var verbMatch = TransferVerbCountRegex().Match(masked);
        if (verbMatch.Success && int.TryParse(verbMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var verbCount) && verbCount is >= 1 and <= 200)
            return (verbCount, null, modifier);

        // Conditional follow-up ("e se forem 4", "e com 3", "com 5")
        var condMatch = ConditionalCountRegex().Match(masked);
        if (condMatch.Success && int.TryParse(condMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var condCount) && condCount is >= 1 and <= 200)
            return (condCount, null, modifier);

        // Very short follow-up utterance with a standalone small number ("4?", "e 5?")
        if (tokens.Count <= 4)
        {
            var standalone = StandaloneSmallIntRegex().Match(masked);
            if (standalone.Success && int.TryParse(standalone.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var small) && small is >= 1 and <= 50)
                return (small, null, modifier);
        }

        return (null, null, modifier);
    }

    private static string? ExtractReferenceMonth(string expanded, string activeReferenceMonth)
    {
        // ISO YYYY-MM
        var isoMatch = IsoMonthRegex().Match(expanded);
        if (isoMatch.Success)
            return isoMatch.Value;

        // BR MM/YYYY
        var brMatch = BrMonthYearRegex().Match(expanded);
        if (brMatch.Success
            && int.TryParse(brMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mBr)
            && mBr is >= 1 and <= 12)
        {
            return $"{brMatch.Groups[2].Value}-{mBr:D2}";
        }

        // Relative month expressions
        if (expanded.Contains("mes passado", StringComparison.Ordinal)
            || expanded.Contains("mes anterior", StringComparison.Ordinal))
        {
            return ForecastService.AddMonths(activeReferenceMonth, -1);
        }

        if (expanded.Contains("proximo mes", StringComparison.Ordinal)
            || expanded.Contains("mes seguinte", StringComparison.Ordinal))
        {
            return ForecastService.AddMonths(activeReferenceMonth, 1);
        }

        // Named PT-BR month ("maio", "abril de 2026", "mai/2026")
        var activeYear = activeReferenceMonth.Length >= 4 && int.TryParse(activeReferenceMonth[..4], out var parsedYear)
            ? parsedYear
            : 2026;

        foreach (var (name, monthNum) in PtBrMonths)
        {
            var match = Regex.Match(expanded, $@"\b{name}\b(?:\s*(?:de\s+|/)?(20\d{{2}}))?", RegexOptions.CultureInvariant);
            if (!match.Success)
                continue;

            // Avoid confusing short 3-letter "mai" with "mais" (already word-bounded) or "mar" with sea
            if (name == "mar" && !match.Groups[1].Success)
                continue;

            var year = match.Groups[1].Success && int.TryParse(match.Groups[1].Value, out var explicitYear)
                ? explicitYear
                : activeYear;

            return $"{year:D4}-{monthNum:D2}";
        }

        return null;
    }

    private static int? ExtractForecastHorizonDays(string expanded)
    {
        if (expanded.Contains("amanha", StringComparison.Ordinal))
            return 1;

        var daysMatch = ForecastDaysRegex().Match(expanded);
        if (daysMatch.Success)
        {
            var rawGroup = daysMatch.Groups[1].Success ? daysMatch.Groups[1].Value : daysMatch.Groups[2].Value;
            if (int.TryParse(rawGroup, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) && days is >= 1 and <= 30)
                return days;
        }

        if (expanded.Contains("7d", StringComparison.Ordinal)
            || expanded.Contains("semana que vem", StringComparison.Ordinal)
            || expanded.Contains("proxima semana", StringComparison.Ordinal))
        {
            return 7;
        }

        return null;
    }

    private static (RankingMetric Metric, RankingOrder Order) ExtractRankingSpec(string expanded)
    {
        var order = RankingOrder.None;
        if (LowestOrderRegex().IsMatch(expanded))
            order = RankingOrder.Lowest;
        else if (HighestOrderRegex().IsMatch(expanded))
            order = RankingOrder.Highest;

        if (order == RankingOrder.None)
            return (RankingMetric.None, RankingOrder.None);

        if (AvailableMetricRegex().IsMatch(expanded))
            return (RankingMetric.AvailableBeds, order);

        if (CapacityMetricRegex().IsMatch(expanded))
            return (RankingMetric.TotalCapacity, order);

        if (OccupancyMetricRegex().IsMatch(expanded))
            return (RankingMetric.OccupancyRate, order);

        if (AdmissionsMetricRegex().IsMatch(expanded))
            return (RankingMetric.Admissions, order);

        if (expanded.Contains("populacao", StringComparison.Ordinal) || expanded.Contains("habitantes", StringComparison.Ordinal))
            return (RankingMetric.Population, order);

        // "mais lotado" / "mais cheio" / "pior municipio" -> OccupancyRate Highest; "mais vazio" / "mais tranquilo" -> OccupancyRate Lowest
        if (ExpandedSuperlativeHighOccupancyRegex().IsMatch(expanded))
            return (RankingMetric.OccupancyRate, RankingOrder.Highest);

        if (ExpandedSuperlativeLowOccupancyRegex().IsMatch(expanded))
            return (RankingMetric.OccupancyRate, RankingOrder.Lowest);

        return (RankingMetric.None, order);
    }

    private static bool IsFollowUpMessage(
        string expanded,
        IReadOnlyList<string> tokens,
        int? bedCountDelta,
        bool wantsNextReceiver)
    {
        if (bedCountDelta.HasValue || wantsNextReceiver)
            return true;

        if (FollowUpStartRegex().IsMatch(expanded))
            return true;

        return tokens.Count <= 5 && (expanded.StartsWith("e ", StringComparison.Ordinal) || expanded.StartsWith("agora ", StringComparison.Ordinal));
    }

    private static ExplainTopic DetectExplainTopic(string expanded)
    {
        if (expanded.Contains("rn-08", StringComparison.Ordinal) || expanded.Contains("rn 08", StringComparison.Ordinal)
            || expanded.Contains("rn08", StringComparison.Ordinal) || expanded.Contains("guardrail", StringComparison.Ordinal)
            || expanded.Contains("bloquea", StringComparison.Ordinal) || expanded.Contains("bloquei", StringComparison.Ordinal))
            return ExplainTopic.GuardrailRn08;

        if (expanded.Contains("85", StringComparison.Ordinal) && (expanded.Contains("por que", StringComparison.Ordinal)
            || expanded.Contains("porque", StringComparison.Ordinal) || expanded.Contains("limite", StringComparison.Ordinal)
            || expanded.Contains("corte", StringComparison.Ordinal)))
            return ExplainTopic.CriticalThreshold85;

        if (expanded.Contains("rn-04", StringComparison.Ordinal) || expanded.Contains("rn 04", StringComparison.Ordinal)
            || expanded.Contains("rn04", StringComparison.Ordinal) || expanded.Contains("faixa", StringComparison.Ordinal)
            || expanded.Contains("75%", StringComparison.Ordinal) || expanded.Contains("cores", StringComparison.Ordinal)
            || expanded.Contains("classifica", StringComparison.Ordinal))
            return ExplainTopic.StatusBandsRn04;

        if (expanded.Contains("rn-05", StringComparison.Ordinal) || expanded.Contains("rn 05", StringComparison.Ordinal)
            || expanded.Contains("rn05", StringComparison.Ordinal) || expanded.Contains("calcula", StringComparison.Ordinal)
            || expanded.Contains("calculo", StringComparison.Ordinal) || expanded.Contains("metodologia", StringComparison.Ordinal)
            || expanded.Contains("modelo", StringComparison.Ordinal))
            return ExplainTopic.ForecastMethodRn05;

        if (expanded.Contains("rn-07", StringComparison.Ordinal) || expanded.Contains("rn 07", StringComparison.Ordinal)
            || expanded.Contains("rn07", StringComparison.Ordinal) || expanded.Contains("escolhe", StringComparison.Ordinal)
            || expanded.Contains("criterio", StringComparison.Ordinal))
            return ExplainTopic.ReceiversRuleRn07;

        if (expanded.Contains("rn-09", StringComparison.Ordinal) || expanded.Contains("rn 09", StringComparison.Ordinal)
            || expanded.Contains("rn09", StringComparison.Ordinal) || expanded.Contains("aprovacao", StringComparison.Ordinal)
            || expanded.Contains("aprovar", StringComparison.Ordinal) || expanded.Contains("automatic", StringComparison.Ordinal))
            return ExplainTopic.DecisionRn09;

        if (expanded.Contains("rn-10", StringComparison.Ordinal) || expanded.Contains("rn 10", StringComparison.Ordinal)
            || expanded.Contains("rn10", StringComparison.Ordinal) || expanded.Contains("fonte", StringComparison.Ordinal)
            || expanded.Contains("cnes", StringComparison.Ordinal) || expanded.Contains("sih", StringComparison.Ordinal)
            || expanded.Contains("ibge", StringComparison.Ordinal) || expanded.Contains("privacidade", StringComparison.Ordinal)
            || expanded.Contains("lgpd", StringComparison.Ordinal) || expanded.Contains("de onde vem", StringComparison.Ordinal))
            return ExplainTopic.DataSourcesRn10;

        if (expanded.Contains("rn-11", StringComparison.Ordinal) || expanded.Contains("rn-12", StringComparison.Ordinal)
            || expanded.Contains("rn-13", StringComparison.Ordinal) || expanded.Contains("permiss", StringComparison.Ordinal)
            || expanded.Contains("perfil", StringComparison.Ordinal) || expanded.Contains("rbac", StringComparison.Ordinal))
            return ExplainTopic.PermissionsRn11;

        return ExplainTopic.General;
    }

    private static bool ContainsWholePhrase(string haystack, string phrase) =>
        haystack.Equals(phrase, StringComparison.Ordinal)
        || haystack.StartsWith(phrase + " ", StringComparison.Ordinal)
        || haystack.EndsWith(" " + phrase, StringComparison.Ordinal)
        || haystack.Contains(" " + phrase + " ", StringComparison.Ordinal);

    private static bool IsRangeConsumed(bool[] consumed, int start, int length)
    {
        for (var i = start; i < start + length; i++)
        {
            if (consumed[i]) return true;
        }
        return false;
    }

    private static void MarkConsumed(bool[] consumed, int start, int length)
    {
        for (var i = start; i < start + length; i++)
            consumed[i] = true;
    }

    [GeneratedRegex(@"\b420\d{2}\b", RegexOptions.CultureInvariant)]
    private static partial Regex CirCodeRegex();

    [GeneratedRegex(@"\b(?:rn[-\s]?\d{1,2}|\d+(?:[\.,]\d+)?\s*%|20\d{2}(?:-\d{2})?|\d{2}/20\d{2}|42\d{3,4}|\d+\s*(?:dias?|d\b|mes(?:es)?|anos?|km|quilometros?|horas?|h\b)|(?:top|primeiros?|ultimos?)\s*\d+)\b", RegexOptions.CultureInvariant)]
    private static partial Regex NonBedNumbersRegex();

    [GeneratedRegex(@"\b(?:aumenta|aumentar|sobe|subir|adiciona|adicionar|soma|somar|acrescenta|acrescentar|mais)\s+(?:em\s+)?(\d+)\b(?!\s*%)", RegexOptions.CultureInvariant)]
    private static partial Regex IncreaseDeltaRegex();

    [GeneratedRegex(@"\b(?:diminui|diminuir|reduz|reduzir|baixa|baixar|menos)\s+(?:em\s+)?(\d+)\b(?!\s*%)", RegexOptions.CultureInvariant)]
    private static partial Regex DecreaseDeltaRegex();

    [GeneratedRegex(@"\b(\d+)\s*(?:leitos?|pacientes?|vagas?|transferencias?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex BedNounCountRegex();

    [GeneratedRegex(@"\b(?:transferir|transfere|transfira|manda|mandar|enviar|envia|remanejar|remaneja|simular|simula|testar|testa|mover|move|levar|leva|passar|passa|alocar|aloca|tirar|tira|retirar|retira)\s+(?:de\s+)?(\d+)\b", RegexOptions.CultureInvariant)]
    private static partial Regex TransferVerbCountRegex();

    [GeneratedRegex(@"\b(?:e\s+se\s+(?:for(?:em)?|fosse(?:m)?|eu\s+mandar|mandar|colocar)|tenta\s+com|com|para)\s+(\d+)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ConditionalCountRegex();

    [GeneratedRegex(@"\b(\d+)\b", RegexOptions.CultureInvariant)]
    private static partial Regex StandaloneSmallIntRegex();

    [GeneratedRegex(@"\b(?:minimo|minima|menor\s+quantidade|menos\s+leitos|so\s+o\s+necessario|sair\s+do\s+critico|sair\s+da\s+zona\s+critica)\b", RegexOptions.CultureInvariant)]
    private static partial Regex MinimumModifierRegex();

    [GeneratedRegex(@"\b(?:maximo|maxima|teto|ate\s+onde\s+da|quanto\s+(?:aguenta|suporta|cabe)|quantos\s+(?:aguenta|suporta|cabem|pode\s+receber)|folga\s+maxima|limite\s+seguro)\b", RegexOptions.CultureInvariant)]
    private static partial Regex MaximumModifierRegex();

    [GeneratedRegex(@"\b(?:quanto|quantos)\b.*\b(?:aguenta|suporta|receber|recebe|cabem|cabe)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CapacityReceiverQuestionRegex();

    [GeneratedRegex(@"\b20\d{2}-(?:0[1-9]|1[0-2])\b", RegexOptions.CultureInvariant)]
    private static partial Regex IsoMonthRegex();

    [GeneratedRegex(@"\b(0?[1-9]|1[0-2])/(20\d{2})\b", RegexOptions.CultureInvariant)]
    private static partial Regex BrMonthYearRegex();

    [GeneratedRegex(@"\b(?:outro\s+(?:destino|receptor|municipio|hospital)|outra\s+(?:cidade|opcao)|segundo\s+receptor|segunda\s+opcao|proximo\s+receptor|sem\s+ser\s+esse)\b", RegexOptions.CultureInvariant)]
    private static partial Regex NextReceiverRegex();

    [GeneratedRegex(@"\b(?:transferir|transfere|transfira|transferencia|remanejar|remaneja|remanejamento|mandar|manda|enviar|envia|levar|leva|mover|move)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ExplicitTransferActionRegex();

    [GeneratedRegex(@"\b(?:simular|simula|simulacao|testar|testa)\b", RegexOptions.CultureInvariant)]
    private static partial Regex SimulationWordRegex();

    [GeneratedRegex(@"\b(?:(?:proximos?|para\s+(?:os\s+)?(?:proximos?)?|daqui\s+a|nos\s+proximos?|em)\s+(\d+)\s+dias?|(\d+)\s+dias?)\b", RegexOptions.CultureInvariant)]
    private static partial Regex ForecastDaysRegex();

    [GeneratedRegex(@"\b(?:menor|menos|minima|minimo|mais\s+baix\w*|mais\s+vazi\w*|mais\s+tranquil\w*|mais\s+folgad\w*|melhor\s+situacao|menos\s+lotad\w*|menos\s+ocupad\w*)\b", RegexOptions.CultureInvariant)]
    private static partial Regex LowestOrderRegex();

    [GeneratedRegex(@"\b(?:maior|mais|maxima|maximo|mais\s+alt\w*|mais\s+lotad\w*|mais\s+chei\w*|mais\s+ocupad\w*|mais\s+sobrecarregad\w*|mais\s+critic\w*|mais\s+apertad\w*|pior\s+(?:municipio|cidade|situacao|ocupacao|lotacao))\b", RegexOptions.CultureInvariant)]
    private static partial Regex HighestOrderRegex();

    [GeneratedRegex(@"\b(?:disponive(?:l|is)|disponibilidade|livres?|vagas?|folga|sobrando)\b", RegexOptions.CultureInvariant)]
    private static partial Regex AvailableMetricRegex();

    [GeneratedRegex(@"\b(?:capacidade|estrutura|porte|tamanho|total\s+de\s+leitos|leitos\s+totais|(?:mais|menos)\s+leitos)\b", RegexOptions.CultureInvariant)]
    private static partial Regex CapacityMetricRegex();

    [GeneratedRegex(@"\b(?:lotacao|ocupacao|saturacao|pressao|sobrecarga|taxa)\b", RegexOptions.CultureInvariant)]
    private static partial Regex OccupancyMetricRegex();

    [GeneratedRegex(@"\b(?:internacoes|internacao|demanda|movimento|atendimentos)\b", RegexOptions.CultureInvariant)]
    private static partial Regex AdmissionsMetricRegex();

    [GeneratedRegex(@"\b(?:mais\s+lotad\w*|mais\s+chei\w*|mais\s+ocupad\w*|mais\s+sobrecarregad\w*|mais\s+critic\w*|mais\s+apertad\w*|pior\s+(?:municipio|cidade|situacao))\b", RegexOptions.CultureInvariant)]
    private static partial Regex ExpandedSuperlativeHighOccupancyRegex();

    [GeneratedRegex(@"\b(?:menos\s+lotad\w*|menos\s+ocupad\w*|mais\s+vazi\w*|mais\s+tranquil\w*|mais\s+folgad\w*|melhor\s+(?:municipio|cidade|situacao))\b", RegexOptions.CultureInvariant)]
    private static partial Regex ExpandedSuperlativeLowOccupancyRegex();

    [GeneratedRegex(@"^(?:e\s+se\b|e\s+(?:no|na|em|para|com|o|a)\b|tenta\b|testa\b|agora\b|entao\b|mas\s+e\b)", RegexOptions.CultureInvariant)]
    private static partial Regex FollowUpStartRegex();
}
