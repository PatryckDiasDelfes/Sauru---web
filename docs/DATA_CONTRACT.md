# Contrato interno de dados

Este é o modelo normalizado esperado pela aplicação. Os nomes de cabeçalhos de arquivos oficiais variam por fonte e ano; o importador genérico não presume compatibilidade automática com todos os layouts SINAN/CNES.

## Observação assistencial
- municipalityCodeIbge: código IBGE de 7 dígitos como chave municipal.
- indicatorCode / indicatorName: identificador estável e rótulo do indicador.
- value / unit: valor e unidade explícita.
- status: observed, estimated ou simulated.
- provenance: sourceId, sourceName, dataset, extractedAt e referencePeriod.
- completenessRatio: opcional, entre 0 e 1.

## Capacidade de recursos
- resourceType: beds, equipment, professionals ou service.
- installedQuantity: estrutura cadastrada.
- operationalQuantity: quantidade operacional confirmada; null quando desconhecida.
- availableQuantity: quantidade livre/dispensável confirmada; null quando desconhecida.
- referenceDate e provenance: data de referência e origem.

## Importador CSV inicial
O importador de observações aceita cabeçalhos equivalentes a `codigo_ibge`, `indicador`, `valor` e `competencia`; `unidade`, `fonte` e `dataset` são opcionais. Ele valida e pré-visualiza dados agregados, mas ainda não persiste nem atualiza o dashboard. O contrato completo está em [DATA_SOURCES_AND_INGESTION.md](DATA_SOURCES_AND_INGESTION.md).

## Regras
1. Não converter estrutura instalada em capacidade operacional.
2. Não converter capacidade operacional em disponibilidade.
3. Null significa desconhecido, nunca zero.
4. Não comparar indicadores sem compatibilizar unidade, período, especialidade e população de referência.
5. Não usar nome do município como chave.
6. Não misturar observações reais com fixtures simuladas sem o campo status.
7. Registrar os critérios de limpeza, deduplicação e imputação.
8. Preservar dados agregados/anonimizados; não tentar reidentificar pessoas.
