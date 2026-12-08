# Escopo funcional do MVP SAURU

## Dentro do protótipo atual
- Navegação entre seis módulos.
- Filtros demonstrativos compartilhados.
- Projeção heurística transparente baseada na tendência do fixture.
- Cálculo de distância geográfica aproximada entre municípios demonstrativos.
- Simulação limitada pelo excedente calculado e por margem de reserva.
- Avisos claros sobre dados fictícios e validação humana obrigatória.

## Fora do escopo até receber os CSVs
- Afirmar cobertura dos 295 municípios.
- Exibir previsão como resultado de IA treinada.
- Declarar ocupação ou disponibilidade hospitalar real.
- Recomendar transferência clínica real.
- Calcular orçamento, custo logístico ou alocação financeira sem dados.
- Integrar DATASUS sem contrato de dados e processo de atualização.

## Critérios mínimos para ingestão
Cada conjunto deve documentar: fonte, URL/arquivo de origem, data de extração, competência, município (código IBGE), indicador, unidade, valor, população/denominador quando aplicável, regras de limpeza e campos ausentes.

A ingestão deve rejeitar ou colocar em quarentena linhas sem município, período, indicador ou unidade interpretável. Não preencher ausência com zero sem justificativa.
