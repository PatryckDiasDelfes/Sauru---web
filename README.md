# SAURU Health Intelligence

Aplicação web da SAURU para inteligência territorial, previsão de demanda e apoio ao planejamento da rede pública de saúde de Santa Catarina.

Stack: React 19, TypeScript, Vite 8, Tailwind CSS 4 e pnpm.

Requer Node.js 24.22.3 e pnpm 10.
Executar: corepack enable; pnpm install --frozen-lockfile; pnpm dev.
Validar: pnpm build; pnpm exec tsc --noEmit; pnpm test.

Estrutura atual:
- src/domain: modelos puros do negócio.
- src/application: regras e casos de uso testáveis.
- src/data: fixtures e contrato de repositório; adaptador CSV aguardando os arquivos e seus cabeçalhos.
- src/components: componentes reutilizáveis.
- src/pages: módulos do produto.
- src/layout: shell e navegação.

Os serviços de previsão e redistribuição possuem testes unitários. O protótipo utiliza dados demonstrativos. Não há integração real com DATASUS, previsão de machine learning validada ou disponibilidade hospitalar em tempo real.

O port Flutter foi preservado em legacy/flutter; React é a aplicação web canônica.
