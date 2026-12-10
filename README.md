# SAURU Health Intelligence

Aplicação web da SAURU para inteligência territorial, previsão de demanda e apoio ao planejamento da rede pública de saúde de Santa Catarina.

**Stack canônica:** React 19, TypeScript strict, Vite 8, Tailwind CSS 4 e pnpm 10. Requer Node.js 24.22.3.

## Executar

```sh
corepack enable
pnpm install --frozen-lockfile
pnpm dev
```

## Validar

```sh
pnpm build
pnpm exec tsc --noEmit
pnpm test
```

## Estrutura

- `src/domain`: modelos e invariantes do negócio.
- `src/application`: importação CSV, backtesting e regras de planejamento.
- `src/data`: fixtures demonstrativas e repositórios.
- `src/components`: componentes reutilizáveis.
- `src/pages`: módulos de produto.
- `src/layout`: shell e navegação.
- `docs`: arquitetura, contrato de dados, fontes oficiais, protocolo de validação e status de entrega.

## Dados e limitações atuais

A interface possui oito módulos navegáveis: visão executiva, mapa, previsões, municípios, planejamento, assistente, alertas e dados/indicadores. O módulo Dados e Indicadores valida e pré-visualiza CSV agregado com código IBGE, indicador, valor e competência. A prévia roda no navegador e **ainda não persiste os registros nem atualiza os outros painéis**.

A dimensão territorial contém 295 municípios; a série histórica local possui registros para 144 deles no período disponível. Isso não equivale a uma cobertura assistencial completa nem a um diagnóstico estadual. A ocupação hospitalar do planejador usa quatro hospitais fictícios, separados dos indicadores SIH/SUS. A previsão de sete dias permanece indisponível porque a série disponível é mensal, não diária. O backtesting é infraestrutura de avaliação, não treinamento de ML. Não há disponibilidade hospitalar em tempo real.

Fontes oficiais e contrato do importador: [docs/DATA_SOURCES_AND_INGESTION.md](docs/DATA_SOURCES_AND_INGESTION.md). Protocolo preditivo: [docs/FORECAST_VALIDATION.md](docs/FORECAST_VALIDATION.md). Estado de cada entrega: [docs/DELIVERY_STATUS.md](docs/DELIVERY_STATUS.md).

O port Flutter está preservado em `legacy/flutter`; React é a aplicação web canônica.


## Experiência demonstrativa

A visão executiva, o mapa hospitalar interativo, a central de alertas, o assistente determinístico em linguagem natural, os perfis de cenários e o tour guiado estão descritos em [docs/PROTOTYPE_EXPERIENCE.md](docs/PROTOTYPE_EXPERIENCE.md). Os hospitais e as ocupações do planejamento continuam fictícios. O assistente não usa um LLM externo e as previsões de sete dias permanecem indisponíveis enquanto a série diária exigida não estiver disponível.
