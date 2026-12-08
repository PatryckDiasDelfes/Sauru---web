# Arquitetura SAURU — aplicação web

React + TypeScript é a implementação canônica porque o produto é web-first e o repositório contém a fonte original do Figma Make em React/Vite. O port Flutter está preservado em legacy/flutter.

Camadas: Domain (modelos e invariantes), Application (previsões e otimização), Data (fixtures, CSV, repositórios e proveniência), Presentation (páginas, componentes e navegação).

Dependências seguem de Presentation para Application/Data; Application depende de Domain; Domain não depende de frameworks.

Limites: seis municípios fictícios; sem integração CSV/DATASUS; projeção heurística não é ML; capacidade estimada não equivale a disponibilidade operacional; simulação não substitui regulação ou avaliação clínica.

Evolução: normalizar CSVs com código IBGE, competência, unidade e fonte; separar capacidade instalada, operacional e disponibilidade; validar modelos com backtesting temporal; otimizar apenas com restrições operacionais verificadas.
