# Contexto Técnico — Sistema de Alocação e Utilização de Recursos de Saúde

> **Instrução para IAs:** Utilize este documento como referência única de arquitetura, stack e regras do agente. Todo o back-end deve ser escrito exclusivamente em **C# (.NET)** (não utilize Java).

---

## 1. Domínio e Fluxo da Demo (MVP Retrospectivo)
* **Objetivo:** Apoiar o Gestor Regional de Saúde a identificar riscos de sobrecarga de leitos e simular o remanejamento preventivo de pacientes entre municípios vizinhos.
* **Recorte:** 1 Região de Saúde, 2 a 3 municípios com histórico de fluxo, 1 mês fechado e 1 tipo de leito (ex.: UTI Adulto).
* **Jornada da Tela:**
  1. **Alerta no Mapa:** Destaca município com previsão de sobrecarga crítica (> 85% de ocupação) e vizinhos com folga operacional.
  2. **Consulta:** Exibe curva de tendência do município em alerta e ranking de vizinhos receptores viáveis (folga, fluxo histórico e distância).
  3. **Simulação ("E se?"):** Define a transferência de $X$ leitos/pacientes da origem para um destino.
  4. **Comparação Antes vs. Depois:** Mostra a queda da ocupação na origem (saindo da zona crítica) e o novo patamar no destino (dentro do limite seguro).

---

## 2. Arquitetura e Stack
* **Back-end Único:** C# (.NET / ASP.NET Core) — ingestão de dados históricos, cálculo de previsão, motor de simulação ("Antes vs. Depois") e orquestração do agente.
* **Front-end:** Flutter — dashboard interativo, mapa de alertas, controles de simulação, painel do agente e gráficos comparativos.
* **Infraestrutura:** Docker — containerização dos serviços, rede interna e variáveis de ambiente (`API_KEY`s).
* **Contratos JSON:** Padronizar DTOs (`Municipio`, `IndicadorOcupacao`, `AlertaSobrecarga`, `SimulacaoTransferenciaRequest/Response`) sempre incluindo `taxa_ocupacao` (ex.: `87.5`), `leitos_totais`, `leitos_ocupados` e `leitos_disponiveis`.

---

## 3. Agente Inteligente (Chamadas Diretas via API)
* **Implementação:** Chamadas HTTP/REST diretas ao provedor de LLM via `IHttpClientFactory` e `System.Text.Json` nativos do .NET com **Function Calling / Tool Use** (sem frameworks como Semantic Kernel ou LangChain).
* **Loop de Execução:** O serviço C# envia o contexto e as `tools` ao LLM, intercepta `tool_calls`, executa os métodos internos de Previsão/Simulação e devolve o resultado (`role: "tool"`) para gerar a resposta final (preferencialmente em JSON estruturado quando sugerir ações na tela).
* **Tools Expostas:**
  * `consultar_previsao_regional(regiao_id, mes_referencia)`
  * `buscar_municipios_receptores(municipio_origem_id, tipo_leito)`
  * `simular_transferencia(origem_id, destino_id, tipo_leito, qtd_leitos)`
* **Guardrails:**
  * Nunca sugerir transferência que leve o município receptor acima do limite crítico (> 85%).
  * Basear-se estritamente nos dados retornados pelas tools (não inventar números).
  * Respostas curtas, técnicas e orientadas à decisão rápida.

---

## 4. Regras de Código
* **Simplicidade:** Projeto Web API modular único em C#; evite *over-engineering*.
* **Idioma:** Código (classes, métodos, endpoints, variáveis) em **Inglês**; textos de interface e respostas do Agente em **Português (PT-BR)**.
* **Dados:** Usar fixtures/mocks realistas enquanto a base histórica final estiver em tratamento.