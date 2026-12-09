# Escopo do MVP

## Demonstrável hoje
- Seis módulos navegáveis: visão geral, mapa, previsão, município, planejamento e dados.
- Diagnóstico e mapas com seis municípios fictícios.
- Projeção heurística identificada como demonstrativa.
- Simulação matemática de redistribuição com capacidade fictícia e distância aproximada.
- Prévia local de CSV agregado com validação estrutural, código IBGE, período, unidade e proveniência.
- Infraestrutura de backtesting temporal e baseline de média móvel, com testes unitários.

## Depende de dados oficiais e homologação
- Integração do cadastro geográfico dos 295 municípios do IBGE na tela Dados e Indicadores (consulta oficial em tempo de execução). A dimensão ainda não alimenta filtros e mapas do dashboard.
- Séries históricas de dengue do SINAN/DATASUS por município e semana epidemiológica.
- Dados CNES de estabelecimentos e capacidade instalada.
- Fonte validada de capacidade operacional e disponibilidade real.
- Persistência dos registros importados e atualização dos painéis a partir do repositório de dados.
- Treinamento, comparação e validação temporal de modelos preditivos.
- Definição e homologação da região-piloto.
- Restrições clínicas, regulatórias, logísticas e operacionais para planejamento regional.

## Não afirmar
- Cobertura estadual de indicadores com base nos seis municípios demonstrativos.
- Previsão clínica validada ou IA treinada antes do backtesting com dados reais.
- Leitos em tempo real ou disponibilidade a partir do cadastro CNES.
- Compatibilidade clínica, transporte confirmado ou recomendação automática de transferência/alocação financeira.
