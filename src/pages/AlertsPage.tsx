import { useMemo, useState } from "react";
import { Icon } from "../components/Icon";
import { buildDemoAlerts } from "../application/healthNetwork/prototypeInsights";
import type { Page } from "../layout/navigation";

export function AlertsPage({ onNavigate }: { onNavigate: (page: Page) => void }) {
  const [severity, setSeverity] = useState<"all" | "critical" | "attention">("all");
  const [bedType, setBedType] = useState<"all" | "clinical" | "adult_icu">("all");
  const all = buildDemoAlerts();
  const alerts = useMemo(() => all.filter((alert) =>
    (severity === "all" || alert.severity === severity) &&
    (bedType === "all" || alert.bedType === bedType),
  ), [severity, bedType]);
  const critical = all.filter((alert) => alert.severity === "critical").length;
  const attention = all.filter((alert) => alert.severity === "attention").length;

  return <>
    <section className="page-heading compact"><div><p className="eyebrow">MONITORAMENTO DEMONSTRATIVO</p><h1>Central de alertas</h1><p>Identifique situações que merecem revisão no cenário de capacidade hospitalar.</p></div><span className="demo-status-label"><i /> Dados fictícios</span></section>
    <div className="overview-context-note"><Icon name="info" /><span>Os alertas são calculados localmente a partir das ocupações configuradas nas fixtures do protótipo. Não representam notificações reais, dados em tempo real ou indicação clínica.</span></div>
    <section className="executive-metrics alert-metrics">
      <article className="executive-metric"><span><Icon name="alert" /> Críticos</span><b>{critical}</b><small>Acima de 85% de ocupação</small></article>
      <article className="executive-metric"><span><Icon name="activity" /> Em atenção</span><b>{attention}</b><small>Entre 75% e 85% de ocupação</small></article>
      <article className="executive-metric"><span><Icon name="bell" /> Total de alertas</span><b>{all.length}</b><small>Clínico e UTI adulto</small></article>
    </section>
    <section className="panel alerts-workspace">
      <div className="panel-head"><div><h2>Alertas identificados</h2><p>{alerts.length} resultado(s) conforme os filtros selecionados.</p></div><div className="alert-filters">
        <label className="select-wrap"><span>Gravidade</span><select value={severity} onChange={(event) => setSeverity(event.target.value as typeof severity)}><option value="all">Todas</option><option value="critical">Crítico</option><option value="attention">Atenção</option></select></label>
        <label className="select-wrap"><span>Tipo de leito</span><select value={bedType} onChange={(event) => setBedType(event.target.value as typeof bedType)}><option value="all">Todos</option><option value="clinical">Clínico</option><option value="adult_icu">UTI adulto</option></select></label>
      </div></div>
      {alerts.length ? <div className="alerts-list">{alerts.map((alert) => <article key={alert.id} className={"alert-card " + alert.severity}>
        <div className="alert-card-icon"><Icon name="alert" /></div>
        <div className="alert-card-body"><div className="alert-card-title"><b>{alert.hospitalName}</b><span>{alert.severity === "critical" ? "Crítico" : "Atenção"}</span></div><small>{alert.bedType === "clinical" ? "Leitos clínicos" : "UTI adulto"} · {alert.healthRegionName}</small><p>{alert.message}</p><button className="text-btn" onClick={() => onNavigate("planning")}>Analisar no planejamento <Icon name="arrow" size={14} /></button></div>
        <div className="alert-card-value"><b>{alert.occupancyPercent.toFixed(1).replace(".", ",")}%</b><small>{alert.occupiedBeds}/{alert.totalBeds} ocupados</small></div>
      </article>)}</div> : <div className="empty-state"><Icon name="check" /><b>Nenhum alerta com esses filtros</b><span>Altere os filtros para ampliar a consulta.</span></div>}
    </section>
  </>;
}
