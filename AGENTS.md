# Orientações para agentes — SAURU Flutter

## Regra principal
Esta branch é a implementação Flutter. O React da branch `reference/react-prototype` é apenas referência de interface, conteúdo, hierarquia visual e fluxos. Não copie a aplicação React para esta branch nem introduza Node, Vite ou dependências web como runtime principal.

## Antes de alterar
1. Leia `README.md`, `docs/ARCHITECTURE.md`, `docs/MVP_SCOPE.md` e `docs/DATA_CONTRACT.md`.
2. Compare a tela Flutter com a referência React quando trabalhar em interface.
3. Preserve a separação entre domínio, aplicação, dados e apresentação.
4. Não invente dados reais, disponibilidade assistencial ou precisão preditiva.

## Arquitetura
- `lib/domain`: entidades e regras independentes de UI.
- `lib/application`: casos de uso e serviços.
- `lib/data`: fontes e repositórios.
- `lib/pages`, `lib/widgets`, `lib/presentation`: interface e navegação.
- `test`: testes automatizados.

## Qualidade obrigatória
Após mudanças, executar:
```bash
flutter pub get
flutter analyze
flutter test
flutter build web --release
```
Corrigir erros e avisos introduzidos. Não afirmar que uma validação foi executada se ela não foi.

## Dados e segurança
- Dados demonstrativos devem permanecer identificados como demonstrativos.
- Ausência de informação deve ser representada como desconhecida, nunca como zero ou disponibilidade confirmada.
- Quantidade instalada, operacional e disponível são conceitos distintos.
- Cenários de redistribuição são simulações exploratórias; não são ordens de transferência nem recomendações clínicas.
