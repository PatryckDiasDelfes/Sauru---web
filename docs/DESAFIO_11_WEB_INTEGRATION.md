# Base local do Desafio 11 — integração web

A aplicação React consome os quatro artefatos versionados em `src/data/desafio11/assets/` por meio de `desafio11Repository.ts`.

## Conteúdo integrado
- `desafio11.json`: agregados municipais SIH/SUS e CNES, com série mensal de internações de julho/2025 a junho/2026.
- `malha_sc.json`: geometria municipal dos 295 municípios de Santa Catarina.
- `planejamento_sc.json`: matriz de distâncias em linha reta e fluxos históricos de pacientes, referência junho/2026.
- `catalogo_desafio11.json`: inventário das 23 fontes originais, contagem de registros, colunas e CRC32.

## Contratos e limitações
- Código municipal de seis dígitos é a chave dos artefatos.
- Valores ausentes permanecem `null`; ausência de registro não significa zero.
- Internações são agregadas pelo município do hospital. Fluxos históricos usam município de residência → município de internação.
- A série SIH cobre julho/2025–junho/2026; os três meses finais da extração original têm alerta de incompletude.
- Leitos e equipamentos são estrutura cadastrada/instalada. Não representam capacidade operacional, leitos livres ou disponibilidade.
- Distâncias são em linha reta. Fluxos são históricos e não representam disponibilidade atual.
- A base integral com registros individuais não é incluída no bundle web. Somente os agregados, geometria e matrizes descritos acima são versionados.
- Os painéis que ainda usam fixtures continuam identificados como demonstrativos; esta integração de dados não os converte automaticamente em indicadores oficiais.

## Verificação
`pnpm test` executa os testes do repositório, incluindo a validação de cobertura e integridade estrutural desta camada.
