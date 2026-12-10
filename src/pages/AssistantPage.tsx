import { useState } from "react";
import { Icon } from "../components/Icon";
import { parsePlanningIntent, type PlanningIntent } from "../application/healthNetwork/prototypeInsights";

const examples = [
  "Reduzir a ocupação da UTI adulto para até 75%",
  "Desafogar o hospital crítico de leitos clínicos para abaixo de 85%",
  "Quero avaliar uma redistribuição de pacientes",
];

export function AssistantPage({ onStartPlanning }: { onStartPlanning: (intent: PlanningIntent) => void }) {
  const [request, setRequest] = useState("");
  const [intent, setIntent] = useState<PlanningIntent | null>(null);
  const submit = () => {
    if (!request.trim()) return;
    setIntent(parsePlanningIntent(request));
  };

  return <>
    <section className="page-heading compact"><div><p className="eyebrow">APOIO À DECISÃO · PROTÓTIPO</p><h1>Assistente de planejamento</h1><p>Descreva o resultado que deseja avaliar. O protótipo interpreta o pedido e prepara os parâmetros iniciais da simulação.</p></div><span className="demo-status-label"><i /> Motor determinístico local</span></section>
    <div className="assistant-disclaimer"><Icon name="info" /><span>Esta experiência não utiliza um modelo de IA externo. A interpretação é feita por regras locais e palavras-chave; pedidos ambíguos precisam de confirmação humana. Nenhuma recomendação é executada automaticamente.</span></div>
    <section className="assistant-workspace">
      <div className="assistant-chat">
        <div className="assistant-message assistant-system"><span className="assistant-avatar">S</span><div><small>SAURU · ASSISTENTE</small><p>Olá! Posso ajudar a estruturar uma simulação de redistribuição. Diga qual tipo de leito deseja analisar e qual faixa de ocupação pretende buscar.</p></div></div>
        <div className="assistant-prompt-area">
          <label htmlFor="assistant-request">Descreva seu objetivo</label>
          <textarea id="assistant-request" value={request} onChange={(event) => { setRequest(event.target.value); setIntent(null); }} placeholder="Ex.: Reduzir a ocupação da UTI adulto para até 75%..." rows={4} maxLength={500} />
          <div className="assistant-prompt-footer"><small>{request.length}/500 caracteres · não inclua dados pessoais ou de pacientes</small><button className="primary-btn" onClick={submit} disabled={!request.trim()}>Interpretar pedido <Icon name="arrow" /></button></div>
        </div>
        <div className="assistant-examples"><b>Experimente um exemplo</b>{examples.map((example) => <button key={example} onClick={() => { setRequest(example); setIntent(parsePlanningIntent(example)); }}>{example}<Icon name="arrow" size={13} /></button>)}</div>
      </div>
      <aside className="assistant-side-panel"><div className="assistant-side-heading"><span>✦</span><div><b>Como funciona</b><small>Transparência da interpretação</small></div></div><ol><li>Identifica o tipo de leito mencionado.</li><li>Reconhece a meta de ocupação quando explícita.</li><li>Prepara os parâmetros para revisão no planejador.</li><li>Aplica as regras de capacidade sem flexibilizá-las.</li></ol><div className="assistant-safety-note"><b>Limites preservados</b><p>Mesma região, mesmo tipo de leito, destinos abaixo de 85% após receber e até três destinos. Compatibilidade clínica e regulação não são avaliadas pelo protótipo.</p></div></aside>
    </section>
    {intent && <section className="panel assistant-result">
      <div className="panel-head"><div><h2>Interpretação do pedido</h2><p>Confira os parâmetros antes de abrir a simulação.</p></div><span className={"confidence-label " + intent.confidence}>Confiança {intent.confidence === "high" ? "alta" : intent.confidence === "medium" ? "média" : "baixa"}</span></div>
      <blockquote>“{intent.request}”</blockquote>
      <div className="assistant-interpretation"><Icon name="check" /><p>{intent.interpretation}</p></div>
      {intent.matchedSignals.length ? <div className="assistant-signals"><b>Sinais identificados</b><div>{intent.matchedSignals.map((signal) => <span key={signal}>{signal}</span>)}</div></div> : <div className="assistant-safety-note"><b>Pedido pouco específico</b><p>Não foi identificada uma meta ou tipo de leito. O planejador abrirá com parâmetros padrão; revise-os antes de calcular.</p></div>}
      <button className="primary-btn" onClick={() => onStartPlanning(intent)}>Revisar no planejamento <Icon name="arrow" /></button>
    </section>}
  </>;
}
