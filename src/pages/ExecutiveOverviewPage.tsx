import { lazy, Suspense } from "react";
import { Icon } from "../components/Icon";
const HospitalNetworkMap = lazy(() => import("../components/HospitalNetworkMap").then((module) => ({ default: module.HospitalNetworkMap })));
import { buildDemoAlerts, getDemoHospitalSnapshots, summarizeAdmissionsByRegion } from "../application/healthNetwork/prototypeInsights";
import { getExecutiveMunicipalities, getExecutivePeriod } from "../data/desafio11/executiveRepository";
import type { Page } from "../layout/navigation";

const cities = getExecutiveMunicipalities();
const period = getExecutivePeriod();
const latestMonth = period.lastMonth;
const number = (value: number) => value.toLocaleString("pt-BR");

export function ExecutiveOverviewPage({ onNavigate }: { onNavigate: (page: Page) => void }) {
  const admissions = cities.reduce((sum, city) => sum + Object.values(city.admissions).reduce((subtotal, value) => subtotal + value, 0), 0);
  const covered = cities.filter((city) => Object.keys(city.admissions).length > 0).length;
  const hospitalSnapshots = getDemoHospitalSnapshots("clinical");
  const alerts = buildDemoAlerts();
  const critical = new Set(alerts.filter((alert) => alert.severity === "critical").map((alert) => alert.hospitalName)).size;
  const totalBeds = hospitalSnapshots.reduce((sum, hospital) => sum + hospital.totalBeds, 0) + getDemoHospitalSnapshots("adult_icu").reduce((sum, hospital) => sum + hospital.totalBeds, 0);
  const regions = summarizeAdmissionsByRegion(cities, latestMonth).filter((region) => region.municipalitiesWithRecords > 0).slice(0, 8);
  const maximum = Math.max(1, ...regions.map((region) => region.totalAdmissions));

  return <>
    <section className="page-heading compact overview-heading">
      <div><p className="eyebrow">CENTRO DE COMANDO · SANTA CATARINA</p><h1>Visão executiva</h1><p>Panorama territorial, capacidade hospitalar demonstrativa e prioridades para análise.</p></div>
      <div className="overview-actions"><span className="demo-status-label"><i /> Ambiente demonstrativo</span><button className="primary-btn" onClick={() => window.print()}><Icon name="download" /> Gerar relatório</button></div>
    </section>
    <div className="overview-context-note"><Icon name="info" /><span>Os indicadores epidemiológicos e hospitalares pertencem a conjuntos distintos. Internações SIH/SUS não são equivalentes à ocupação de leitos. A série histórica tem registros para {covered} de {cities.length} municípios; ausência de registro não significa zero atendimento.</span></div>

    <section className="executive-metrics">
      <article className="executive-metric"><span><Icon name="activity" /> Internações registradas</span><b>{number(admissions)}</b><small>Agregado municipal · {period.firstMonth} a {period.lastMonth}</small></article>
      <article className="executive-metric"><span><Icon name="building" /> Municípios com registros</span><b>{covered}/{cities.length}</b><small>Catálogo territorial estadual</small></article>
      <article className="executive-metric"><span><Icon name="alert" /> Hospitais críticos</span><b>{critical}</b><small>Ocupação simulada · clínicos + UTI adulto</small></article>
      <article className="executive-metric"><span><Icon name="beds" /> Leitos no cenário</span><b>{number(totalBeds)}</b><small>Clínico + UTI adulto · fictícios</small></article>
    </section>

    <section className="overview-main-grid">
      <article className="panel overview-alert-panel">
        <div className="panel-head"><div><h2>Prioridades de atenção</h2><p>Alertas derivados das ocupações fictícias do cenário.</p></div><button className="text-btn" onClick={() => onNavigate("alerts")}>Abrir central <Icon name="arrow" size={14} /></button></div>
        {alerts.length ? <div className="overview-alert-list">{alerts.slice(0, 4).map((alert) => <div key={alert.id} className={alert.severity === "critical" ? "critical" : "attention"}><span className="alert-severity-dot" /><div><b>{alert.hospitalName}</b><small>{alert.bedType === "clinical" ? "Leitos clínicos" : "UTI adulto"} · {alert.healthRegionName}</small></div><strong>{alert.occupancyPercent.toFixed(1).replace(".", ",")}%</strong></div>)}</div> : <p className="empty-state">Nenhum alerta no cenário atual.</p>}
        <div className="overview-alert-footer"><b>{alerts.length} alertas ativos</b><span>Fixtures locais · sem atualização ao vivo</span></div>
      </article>
      <article className="panel overview-shortcuts">
        <div className="panel-head"><div><h2>Atalhos de análise</h2><p>Continue a exploração do protótipo.</p></div></div>
        <button onClick={() => onNavigate("assistant")}><span className="shortcut-icon"><Icon name="activity" /></span><span><b>Assistente de planejamento</b><small>Descreva um objetivo em linguagem natural</small></span><Icon name="chevron" /></button>
        <button onClick={() => onNavigate("planning")}><span className="shortcut-icon"><Icon name="route" /></span><span><b>Simular redistribuição</b><small>Compare alocações e capacidade</small></span><Icon name="chevron" /></button>
        <button onClick={() => onNavigate("forecasts")}><span className="shortcut-icon"><Icon name="trend" /></span><span><b>Entender previsões</b><small>Metodologia, cobertura e limitações</small></span><Icon name="chevron" /></button>
        <button onClick={() => onNavigate("data")}><span className="shortcut-icon"><Icon name="database" /></span><span><b>Dados e indicadores</b><small>Fontes e prévia de importação</small></span><Icon name="chevron" /></button>
      </article>
    </section>

    <section className="panel overview-map-panel">
      <div className="panel-head"><div><h2>Mapa da rede hospitalar</h2><p>Marcadores interativos por tipo de leito e faixa de ocupação.</p></div><span className="demo-status-label"><i /> Nomes reais · dados simulados</span></div>
      <Suspense fallback={<div className="page-loading" role="status">Carregando mapa hospitalar…</div>}><HospitalNetworkMap /></Suspense>
    </section>

    <section className="panel regional-panel">
      <div className="panel-head"><div><h2>Comparação territorial</h2><p>Internações acumuladas nas oito regiões com maior volume registrado na base municipal.</p></div><button className="text-btn" onClick={() => onNavigate("cities")}>Explorar municípios <Icon name="arrow" size={14} /></button></div>
      <div className="regional-comparison">{regions.map((region) => <div className="regional-row" key={region.region}><div><b>{region.region}</b><small>{region.municipalitiesWithRecords}/{region.municipalities} municípios com registros</small></div><div className="regional-bar"><i style={{ width: (region.totalAdmissions / maximum * 100) + "%" }} /></div><strong>{number(region.totalAdmissions)}</strong></div>)}</div>
      <p className="regional-disclaimer">Comparação descritiva dos registros SIH/SUS disponíveis por região. Não é ranking de risco, incidência, pressão assistencial ou desempenho regional.</p>
    </section>
  </>;
}
