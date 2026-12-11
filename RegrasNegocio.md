Sauru — Regras de negócio

&#x20;

Regras essenciais

RN-01 Cadastro. Hospital é identificado pelo código CNES e município pelo código IBGE. Cada município pertence a uma região de saúde.

RN-02 Recursos. No MVP, só leitos, em dois tipos: clínico e UTI adulto. A capacidade vem do CNES.

RN-03 Ocupação. Taxa de ocupação = leitos ocupados ÷ leitos totais × 100. Ocupados nunca passa do total.

RN-04 Status. Ocupação normal abaixo de 75% (verde), Atenção de 75% a 85% (amarelo), Crítico acima de 85% (vermelho).

RN-05 Previsão. Internações por município para os próximos 7 dias, pela média do mesmo período nos anos anteriores do SIH/SUS, ajustada pela tendência recente. Mostra o número e a data em que foi calculada.

RN-06 Alerta. Hospital com ocupação atual ou prevista em Crítico aparece no topo do painel como alerta.

RN-07 Sugestão. O sistema lista até três municípios da mesma CIR, com o mesmo tipo de leito, pressão projetada em faixa Normal e folga para pelo menos um leito equivalente. A ordem usa a média observada do fluxo da origem para o destino nas três competências consultadas. A distância e a pressão projetada desempatarão pares com a mesma média. Pares sem registros de fluxo continuam elegíveis e têm a ausência de histórico indicada.

RN-08 Limite do destino. O município receptor precisa permanecer abaixo de 85% da capacidade em leitos-dia após o remanejamento na janela projetada.

RN-09 Decisão. O gestor aprova ou recusa a simulação. Cada leito equivalente remanejado representa um leito-dia por dia da janela. A aprovação revalida a operação e atualiza a pressão projetada na origem e no destino. A recusa fica registrada para consulta.

RN-10 Dados. Nenhum dado de paciente, só números agregados. Todo número mostra a fonte (CNES, SIH/SUS, IBGE) e dado simulado aparece marcado como "simulado".

---

Perfis de acesso e permissionamento granular

RN-11 Perfis de acesso. O SAURU opera com dois perfis de usuário:
- **Gestor Regional (`RegionalManager`):** acesso integral aos módulos operacionais nas 17 Regiões de Saúde (CIR) de Santa Catarina, a todas as funções operacionais e à gestão de usuários e permissões a partir do próprio perfil.
- **Usuário Comum (`StandardUser`):** nasce com acesso enxuto apenas ao módulo **Visão geral** na sua Região de Saúde padrão (por padrão, CIR `42008` — Meio Oeste) e sem funções operacionais avançadas, podendo ter módulos, CIRs e funções liberados ou retirados a qualquer momento pelo Gestor Regional.

RN-12 Modelo de permissões (Módulos × CIR + Funções operacionais). O controle de acesso é aplicado no back-end (API) e refletido dinamicamente na interface em duas camadas independentes:
1. **Módulos × Regiões de Saúde (CIR):** define quais telas o usuário vê no menu lateral e em quais das 17 CIRs de SC pode consultar dados:
   - `1` (`overview`) — **Visão geral**
   - `2` (`map`) — **Mapa de saúde**
   - `3` (`forecasts`) — **Previsões**
   - `4` (`cities`) — **Municípios**
   - `5` (`planning`) — **Planejamento**
   - `6` (`data`) — **Dados e indicadores**
   - `10` (`users`) — **Usuários e permissões** (acessível exclusivamente pelo diálogo no perfil do Gestor, mantendo o menu lateral com as 6 telas operacionais)
2. **Funções operacionais:** liberam ações específicas mesmo quando o módulo correspondente está visível:
   - `1` (`simulation.run`) — Simular transferência ("E se?")
   - `2` (`transfer.approve`) — Aprovar transferência preventiva (RN-09)
   - `3` (`transfer.reject`) — Recusar sugestão de transferência (RN-09)
   - `4` (`transfer.history`) — Consultar histórico de decisões
   - `5` (`agent.chat`) — Consultar Assistente IA
   - `6` (`demo.reset`) — Resetar cenário da demonstração
   - `7` (`permissions.manage`) — Gerenciar permissões (editar, copiar e aplicar em massa)

RN-13 Gestão de usuários no perfil do Gestor, salvaguardas e auditoria. O gerenciamento de contas e acessos acontece no diálogo aberto pelo cartão/avatar de perfil do Gestor (abas **Minha conta**, **Usuários** e **Permissões**), obedecendo às seguintes regras:
- **Escopo administrativo por CIR:** um gestor só visualiza, cadastra, edita e concede permissões dentro das Regiões de Saúde em que possui o módulo `users`.
- **Proteção contra auto-alteração:** o usuário não pode alterar as próprias permissões, próprio perfil ou próprio e-mail administrativo, nem inativar a própria conta.
- **Ativação/inativação sem exclusão física e revogação imediata:** contas nunca são removidas fisicamente, preservando decisões históricas; inativar uma conta ou alterar e-mail, perfil ou senha rotaciona o carimbo de sessão e invalida tokens ativos imediatamente.
- **Ferramentas de produtividade:** na aba **Permissões**, o gestor pode editar a matriz individualmente (com atalhos para todas as CIRs ou somente Meio Oeste), **copiar permissões** de um usuário modelo (*Igualar* ou *Somar*) e **aplicar em massa** (*Liberar* ou *Retirar*).
- **Trilha de auditoria:** toda criação, edição, ativação/inativação de usuário e modificação de permissões é gravada em `sauru.audit_log` com responsável, timestamp e resumo da mudança.


