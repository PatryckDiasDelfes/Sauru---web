# SAURU — instruções para agentes

Stack canônica: React 19, TypeScript strict, Vite 8, Tailwind CSS 4 e pnpm. Flutter está arquivado em legacy/flutter.

Arquitetura:
- src/domain: modelos puros, sem React ou acesso a dados.
- src/application: regras e casos de uso testáveis.
- src/data: fixtures, repositórios e adaptadores.
- src/components: componentes reutilizáveis.
- src/pages: módulos de produto.
- src/layout: shell e navegação.
- src/App.tsx: composição da aplicação, não concentrar regras de negócio.

Regras:
- Dados atuais são fictícios; identificar como demonstrativos.
- Não afirmar cobertura estadual com seis municípios.
- Não chamar heurísticas de IA ou previsões validadas.
- Não afirmar disponibilidade real de leitos, equipe, transporte ou compatibilidade clínica.
- Toda alternativa de redistribuição exige validação humana e regulatória.
- Usar código IBGE como identificador municipal quando CSVs forem integrados.
- Cada indicador real deve ter fonte, competência, unidade, extração e qualidade.

Qualidade:
- Evitar any e non-null assertions sem justificativa.
- Regras de cálculo em src/application, com testes Vitest.
- Filtros devem alterar efetivamente os dados.
- Executar pnpm build, pnpm exec tsc --noEmit e pnpm test.
