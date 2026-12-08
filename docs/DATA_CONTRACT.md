# Contrato interno de dados

Este é o modelo normalizado esperado pela aplicação. Não representa os nomes das colunas dos CSVs do proponente; o mapeamento só deve ser implementado após inspecionar os arquivos reais.

## Observação assistencial
- municipalityCodeIbge: código IBGE como chave municipal.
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

## Regras
1. Não converter estrutura instalada em capacidade operacional.
2. Não converter capacidade operacional em disponibilidade.
3. Null significa desconhecido, nunca zero.
4. Não comparar indicadores sem compatibilizar unidade, período, especialidade e população de referência.
5. Não usar nome do município como chave.
6. Não misturar observações reais com fixtures simuladas sem o campo status.
7. Registrar os critérios de limpeza, deduplicação e imputação.
