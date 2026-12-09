# Arquitetura SAURU — aplicação web

React + TypeScript é a implementação canônica porque o produto é web-first e o repositório contém a fonte original do Figma Make em React/Vite. O port Flutter está preservado em legacy/flutter.

Camadas: Domain (modelos e invariantes), Application (importação CSV, previsões, backtesting e planejamento), Data (fixtures, repositórios e proveniência), Presentation (páginas, componentes e navegação).

Dependências seguem de Presentation para Application/Data; Application depende de Domain; Domain não depende de frameworks.

## Implementações nesta etapa
- Importador CSV agregado em `src/application/data/csvImportService.ts`, com detecção de delimitador, parsing de aspas, decimais brasileiros, validação de código IBGE, competência, valor e duplicatas.
- Prévia de validação no módulo Dados e Indicadores.
- Backtesting expanding-window em `src/application/forecasting/backtestService.ts`, com MAE, RMSE, WAPE, viés e baseline de média móvel.
- Catálogo das fontes SINAN/DATASUS, CNES e IBGE em `docs/DATA_SOURCES_AND_INGESTION.md`.
- Consulta da dimensão territorial de Santa Catarina pela API oficial do IBGE, com validação e deduplicação de códigos municipais.

## Limites
- Seis municípios fictícios; sem diagnóstico estadual real.
- A prévia CSV não persiste dados nem alimenta os painéis.
- Os layouts anuais oficiais ainda precisam ser inspecionados para mapear colunas específicas.
- Projeção heurística não é ML; backtesting não treina modelo.
- Capacidade instalada não equivale a capacidade operacional ou disponibilidade.
- Simulação não substitui regulação, validação clínica ou confirmação logística.

## Evolução
Normalizar os CSVs reais por código IBGE, competência, unidade e fonte; persistir importações com trilha de auditoria; alimentar os painéis por repositórios; validar previsões com backtesting temporal; otimizar apenas com restrições operacionais verificadas.
