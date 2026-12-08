import { Icon } from "../components/Icon";
import { Select } from "../components/Select";
import { Sparkline } from "../components/Sparkline";
import { CapacityChart } from "../components/CapacityChart";
import { ForecastChart } from "../components/ForecastChart";
import { HealthMap } from "../components/HealthMap";
import { demoMunicipalities as cities } from "../data/demo/municipalities";
import { forecastDemand } from "../application/forecasting/forecastService";
import type { Page } from "../layout/navigation";
import type { Municipality } from "../domain/models/municipality";
interface OverviewPageProps {
  averagePressure: number;
  averageOccupancy: string;
  highRiskCount: number;
  projectedRiskCount: number;
  selectedCity: string;
  openCity: (name: string, target?: Page) => void;
  setPage: (page: Page) => void;
}
export function OverviewPage({ averagePressure, averageOccupancy, highRiskCount, projectedRiskCount, selectedCity, openCity, setPage }: OverviewPageProps) {
  return (
      <>
        <section className="page-heading">
          <div><p className="eyebrow">CENTRO DE INTELIGÊNCIA ESTADUAL</p><h1>Visão geral da rede</h1><p>Leitura integrada da pressão assistencial e da capacidade territorial.</p></div>
          <div className="heading-actions"><span className="live-dot">Dados demonstrativos • sem atualização ao vivo</span><button className="outline-btn" disabled title="Exportação ainda não implementada"><Icon name="download" /> Exportação indisponível</button></div>
        </section>
        <div className="demo-note"><Icon name="info" /><span><strong>Ambiente demonstrativo.</strong> Todos os valores e projeções desta interface são fictícios e não representam dados reais do SUS.</span></div>
        <section className="metric-grid">
          <article className="metric-card"><div className="metric-top"><span>Pressão assistencial</span><i className="metric-icon"><Icon name="activity" /></i></div><div className="metric-value">{averagePressure}<span>/100</span></div><div className="metric-foot">média dos 6 municípios do fixture</div><Sparkline orange /></article>
          <article className="metric-card"><div className="metric-top"><span>Municípios em risco</span><i className="metric-icon orange"><Icon name="alert" /></i></div><div className="metric-value">{highRiskCount}<span> de {cities.length}</span></div><div className="metric-foot">classificados como alto ou crítico</div><Sparkline orange /></article>
          <article className="metric-card"><div className="metric-top"><span>Ocupação estimada</span><i className="metric-icon"><Icon name="beds" /></i></div><div className="metric-value">{averageOccupancy}<span>%</span></div><div className="metric-foot">média do fixture demonstrativo</div><Sparkline /></article>
          <article className="metric-card"><div className="metric-top"><span>Alertas ativos</span><i className="metric-icon"><Icon name="bell" /></i></div><div className="metric-value">{projectedRiskCount}<span> cenários</span></div><div className="metric-foot">projeção heurística em 8 semanas</div><Sparkline orange /></article>
        </section>
        <section className="dashboard-grid">
          <article className="panel chart-panel">
            <div className="panel-head"><div><h2>Série ilustrativa de demanda × capacidade</h2><p>Curva conceitual • dados fictícios, não série temporal</p></div></div>
            <CapacityChart />
            <div className="chart-footer"><span><i className="line orange-line" /> Curva ilustrativa</span><span><i className="line dash-line" /> Linha de referência ilustrativa</span><button onClick={() => setPage("forecasts")}>Analisar previsão <Icon name="arrow" /></button></div>
          </article>
          <article className="panel risk-panel">
            <div className="panel-head"><div><h2>Municípios sob pressão</h2><p>Priorizados pelo índice composto</p></div><button className="text-btn" onClick={() => setPage("map")}>Ver mapa</button></div>
            <div className="risk-list">{cities.slice(0, 4).map((c, i) => <button key={c.name} onClick={() => openCity(c.name)}><span className="rank">{String(i + 1).padStart(2, "0")}</span><span className="risk-name"><b>{c.name}</b><small>{c.region}</small></span><span className={`risk-pill ${c.risk.toLowerCase()}`}>{c.risk}</span><span className="risk-score">{c.pressure}<small>/100</small></span><Icon name="chevron" /></button>)}</div>
          </article>
          <article className="panel map-panel">
            <div className="panel-head"><div><h2>Pressão por território</h2><p>Índice composto demonstrativo</p></div><button className="text-btn" onClick={() => setPage("map")}>Explorar mapa</button></div>
            <HealthMap selected={selectedCity} onSelect={(name) => openCity(name, "map")} />
            <div className="map-scale"><span>Estável</span><i /><i /><i /><i /><span>Crítico</span></div>
          </article>
          <article className="panel alerts-panel">
            <div className="panel-head"><div><h2>Cenários que merecem análise</h2><p>Gerados pelo cálculo heurístico de 8 semanas</p></div><span className="count">{projectedRiskCount} cenários</span></div>
            {cities.map((alertCity) => {
              const projected = forecastDemand(alertCity, 8);
              if (projected.firstPressureWeek === null) return null;
              return <button className="alert-row" key={alertCity.name} onClick={() => openCity(alertCity.name)}>
                <i className={alertCity.risk === "Crítico" ? "critical-mark" : "high-mark"} />
                <span><b>{alertCity.name} · {alertCity.risk}</b><small>A demanda do cenário pode superar a capacidade informada na semana {projected.firstPressureWeek}.</small></span>
                <time>Fixture</time><Icon name="chevron" />
              </button>;
            })}
          </article>
        </section>
      </>
    );

    }
