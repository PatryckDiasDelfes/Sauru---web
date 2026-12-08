import { useMemo, useState } from "react";
import { forecastDemand } from "./application/forecasting/forecastService";
import {
  distanceKm,
  rankAllocationAlternatives,
  simulateAllocation,
} from "./application/planning/allocationService";
import { demoMunicipalities as cities, getMunicipalityByName } from "./data/demo/municipalities";
import type { ForecastResult } from "./application/forecasting/forecastService";
import type { ForecastHorizonWeeks } from "./domain/models/municipality";

import { CapacityChart } from "./components/CapacityChart";
import { ForecastChart } from "./components/ForecastChart";
import { HealthMap } from "./components/HealthMap";
import { Icon, type IconName } from "./components/Icon";
import { Select } from "./components/Select";
import { Sparkline } from "./components/Sparkline";
import { AppShell } from "./layout/AppShell";
import { nav, type Page } from "./layout/navigation";
function App() {
  const [page, setPage] = useState<Page>("overview");
  const [selectedCity, setSelectedCity] = useState("Lages");
  const [horizon, setHorizon] = useState("12 semanas");
  const [mobileNav, setMobileNav] = useState(false);
  const [destination, setDestination] = useState("Florianópolis");
  const [transfer, setTransfer] = useState(42);
  const [maxDistanceKm, setMaxDistanceKm] = useState(250);
  const [respectCapacity, setRespectCapacity] = useState(true);
  const [keepSafetyReserve, setKeepSafetyReserve] = useState(true);

  const city = getMunicipalityByName(selectedCity);
  const destinationCity = getMunicipalityByName(destination);
  const horizonWeeks: ForecastHorizonWeeks = horizon.startsWith("8")
    ? 8
    : horizon.startsWith("24")
      ? 24
      : 12;
  const forecast = forecastDemand(city, horizonWeeks);
  const constraints = { respectCapacity, keepSafetyReserve, maxDistanceKm };
  const scenario = simulateAllocation(city, destinationCity, transfer, constraints);
  const alternatives = rankAllocationAlternatives(city, cities, transfer, constraints);
  const nearestMunicipalities = cities
    .filter((candidate) => candidate.name !== city.name)
    .map((candidate) => ({ municipality: candidate, distance: distanceKm(city, candidate) }))
    .sort((a, b) => a.distance - b.distance)
    .slice(0, 3);

  const selectCity = (name: string) => {
    setSelectedCity(name);
    if (name === destination) {
      const replacement = cities.find((candidate) => candidate.name !== name);
      if (replacement) setDestination(replacement.name);
    }
  };

  const openCity = (name: string, target: Page = "cities") => {
    selectCity(name);
    setPage(target);
  };

  const title = nav.find((item) => item.id === page)?.label;
  const averagePressure = Math.round(cities.reduce((sum, item) => sum + item.pressure, 0) / cities.length);
  const averageOccupancy = (cities.reduce((sum, item) => sum + item.occupancy, 0) / cities.length).toFixed(1);
  const highRiskCount = cities.filter((item) => item.risk === "Crítico" || item.risk === "Alto").length;
  const projectedRiskCount = cities.filter((item) => forecastDemand(item, 8).firstPressureWeek !== null).length;

  const content = useMemo(() => {
    if (page === "overview") return (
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

    if (page === "map") return (
      <>
        <section className="page-heading compact">
          <div><p className="eyebrow">ANÁLISE TERRITORIAL</p><h1>Mapa de saúde</h1><p>Explore os seis municípios ilustrativos e compare seus indicadores.</p></div>
        </section>
        <div className="demo-note"><Icon name="info" /><span><strong>Mapa esquemático demonstrativo.</strong> A representação não corresponde aos limites geográficos oficiais nem cobre todos os municípios catarinenses.</span></div>
        <section className="map-layout">
          <article className="panel map-workspace">
            <div className="map-meta"><span>Santa Catarina</span><small>6 municípios de demonstração • sem cobertura estadual</small></div>
            <HealthMap large selected={selectedCity} onSelect={selectCity} />
            <div className="map-legend"><b>Índice demonstrativo de pressão</b><span>Baixa</span><i className="gradient" /><span>Crítica</span></div>
          </article>
          <aside className="panel city-diagnostic">
            <div className="diag-top"><span className="status critical">{city.risk}</span><small>ÍNDICE DE PRESSÃO</small><strong>{city.pressure}<em>/100</em></strong></div>
            <h2>{city.name}</h2><p>{city.region} • cenário demonstrativo</p>
            <div className="diag-bars">
              <div><span>Demanda semanal <b>{city.demand}</b></span><i><u style={{ width: `${Math.min(100, (city.demand / Math.max(city.capacity, city.demand)) * 100)}%` }} /></i></div>
              <div><span>Capacidade semanal <b>{city.capacity}</b></span><i><u className="green" style={{ width: `${Math.min(100, (city.capacity / Math.max(city.capacity, city.demand)) * 100)}%` }} /></i></div>
            </div>
            <div className="diag-stat">
              <span><small>OCUPAÇÃO FIXTURE</small><b>{city.occupancy}%</b></span>
              <span><small>TENDÊNCIA MENSAL</small><b className="orange">{city.trend > 0 ? "+" : ""}{city.trend}%</b></span>
              <span><small>PRÓXIMOS MUNICÍPIOS</small><b>{nearestMunicipalities.length}</b></span>
            </div>
            <div className="neighbors">
              <h3>Municípios geograficamente próximos</h3>
              {nearestMunicipalities.map(({ municipality, distance }) => (
                <button key={municipality.name} onClick={() => selectCity(municipality.name)}>
                  <span><b>{municipality.name}</b><small>{municipality.region}</small></span>
                  <span>{distance.toFixed(0)} km</span>
                </button>
              ))}
            </div>
            <button className="primary-btn full" onClick={() => setPage("cities")}>Abrir diagnóstico municipal <Icon name="arrow" /></button>
          </aside>
        </section>
      </>
    );

    if (page === "forecasts") return (
      <>
        <section className="page-heading compact">
          <div><p className="eyebrow">INTELIGÊNCIA PREDITIVA</p><h1>Previsões assistenciais</h1><p>Explore um cenário de demanda calculado a partir da tendência fictícia do município.</p></div>
          <span className="model-badge"><Icon name="info" /> Heurística demonstrativa</span>
        </section>
        <div className="demo-note"><Icon name="info" /><span><strong>Não é IA treinada nem previsão validada.</strong> A projeção utiliza a tendência mensal do fixture e uma faixa de sensibilidade ilustrativa.</span></div>
        <div className="filter-bar">
          <Select label="Município" value={selectedCity} onChange={selectCity}>{cities.map((item) => <option key={item.name}>{item.name}</option>)}</Select>
          
        </div>
        <section className="forecast-summary">
          <article><small>DEMANDA ATUAL</small><b>{forecast.currentDemand}</b><span>atendimentos/semana · fixture</span></article>
          <article><small>PICO DO CENÁRIO</small><b className="orange">{Math.ceil(forecast.peakDemand)}</b><span>{forecast.peakWeek === 0 ? "semana atual" : `semana ${forecast.peakWeek}`}</span></article>
          <article><small>CAPACIDADE INFORMADA</small><b>{forecast.capacity}</b><span>atendimentos/semana · fixture</span></article>
          <article><small>EXCEDENTE POTENCIAL</small><b className="orange">{Math.ceil(forecast.potentialExcess)}</b><span>{forecast.potentialExcess > 0 ? "no pico do cenário" : "não supera a capacidade"}</span></article>
        </section>
        <article className="panel forecast-panel">
          <div className="panel-head"><div><h2>Demanda assistencial em {selectedCity}</h2><p>Base atual e projeção heurística • dados fictícios</p></div></div>
          <ForecastChart result={forecast} />
          <p className="forecast-methodology">{forecast.methodology}</p>
        </article>
        <section className="insight-grid">
          <article className="insight-card warning">
            <Icon name="alert" />
            <div><small>LEITURA DO CENÁRIO</small><h3>{forecast.firstPressureWeek === null ? "Sem excedente no horizonte" : "Capacidade pode ser superada"}</h3>
              <p>{forecast.firstPressureWeek === null
                ? "A projeção heurística não ultrapassa a capacidade informada no horizonte selecionado."
                : `O cenário ultrapassa a capacidade informada a partir da semana ${forecast.firstPressureWeek}. A hipótese depende de dados fictícios.`}</p>
            </div>
          </article>
          <article className="insight-card">
            <Icon name="route" />
            <div><small>PRÓXIMA ANÁLISE</small><h3>Avaliar alternativas regionais</h3><p>Compare cenários matemáticos no módulo de planejamento. Compatibilidade, regulação e transporte precisam de validação externa.</p><button onClick={() => setPage("planning")}>Simular redistribuição <Icon name="arrow" /></button></div>
          </article>
        </section>
      </>
    );

    if (page === "cities") return (
      <>
        <section className="page-heading city-head"><div><p className="eyebrow">DIAGNÓSTICO MUNICIPAL</p><div className="city-title"><h1>{selectedCity}</h1><span className={`status ${city.risk === "Crítico" ? "critical" : ""}`}>{city.risk}</span></div><p>{city.region} • Fixture demonstrativo • referência temporal não validada</p></div><Select value={selectedCity} onChange={selectCity}>{cities.map(c => <option key={c.name}>{c.name}</option>)}</Select></section>
        <div className="demo-note small"><Icon name="info" /><span>Perfil construído com <strong>dados fictícios para demonstração</strong>. Não utilizar para decisão clínica ou autorização de transferência.</span></div>
        <section className="municipal-hero"><div className="pressure-ring" style={{ "--score": `${city.pressure * 3.6}deg` } as React.CSSProperties}><span><b>{city.pressure}</b><small>PRESSÃO</small></span></div><div className="municipal-summary"><small>LEITURA EXECUTIVA</small><h2>Pressão crescente sobre a rede municipal</h2><p>{city.demand > city.capacity ? "A demanda do fixture supera a capacidade semanal informada." : "A capacidade semanal informada supera a demanda atual do fixture."} Tendência mensal ilustrativa: {city.trend > 0 ? "+" : ""}{city.trend}%.</p><div><span><i className="critical-mark" /> Capacidade em atenção</span><span><i className="high-mark" /> Tendência de alta</span></div></div><button className="primary-btn" onClick={() => setPage("planning")}>Planejar resposta <Icon name="arrow" /></button></section>
        <section className="resource-grid">
          {[["Leitos (fixture)", city.beds, "cadastro demonstrativo", "beds"], ["Profissionais (fixture)", city.professionals.toLocaleString("pt-BR"), "quantidade demonstrativa", "users"], ["Equipamentos (fixture)", city.equipment, "quantidade demonstrativa", "activity"], ["Capacidade semanal", city.capacity, "atendimentos/semana", "database"]].map((r) => <article className="resource-card" key={r[0] as string}><i><Icon name={r[3] as IconName} /></i><span><small>{r[0]}</small><b>{r[1]}</b><em>{r[2]}</em></span></article>)}
        </section>
        <section className="municipal-grid"><article className="panel"><div className="panel-head"><div><h2>Composição da demanda</h2><p>Distribuição ilustrativa, não derivada de CSV</p></div></div>{[["Respiratória", 76, "126/sem"], ["Clínica geral", 61, "98/sem"], ["Urgência e trauma", 48, "72/sem"], ["Cardiovascular", 35, "51/sem"]].map(x => <div className="horizontal-bar" key={x[0]}><span>{x[0]}</span><i><u style={{ width: `${x[1]}%` }} /></i><b>{x[2]}</b></div>)}</article><article className="panel"><div className="panel-head"><div><h2>Indicadores de capacidade</h2><p>Indicadores fictícios; sem disponibilidade operacional</p></div></div>{[["Leitos clínicos", "94%", "Crítico"], ["UTI adulto", "82%", "Atenção"], ["Escalas profissionais", "88%", "Atenção"], ["Equipamentos", "74%", "Estável"]].map(x => <div className="capacity-row" key={x[0]}><span>{x[0]}</span><b>{x[1]}</b><em className={x[2] === "Crítico" ? "bad" : ""}>{x[2]}</em></div>)}</article></section>
      </>
    );

    if (page === "planning") return (
      <>
        <section className="page-heading compact"><div><p className="eyebrow">PLANEJAMENTO OPERACIONAL</p><h1>Simulação de redistribuição</h1><p>Compare alternativas matemáticas entre municípios demonstrativos.</p></div></section>
        <div className="planning-note"><Icon name="alert" /><span><strong>Apoio à decisão, não autorização.</strong> A simulação não confirma leitos disponíveis, compatibilidade clínica, transporte ou regulação. Toda alternativa exige validação humana.</span></div>
        <section className="planning-layout">
          <aside className="panel simulator">
            <div className="panel-head"><div><h2>Parâmetros do cenário</h2><p>Os resultados são recalculados automaticamente.</p></div></div>
            <Select label="Município de origem" value={selectedCity} onChange={selectCity}>{cities.map((item) => <option key={item.name}>{item.name}</option>)}</Select>
            <Select label="Município de destino" value={destination} onChange={setDestination}>{cities.filter((item) => item.name !== selectedCity).map((item) => <option key={item.name}>{item.name}</option>)}</Select>
            <div className="range-control"><label><span>Atendimentos solicitados</span><b>{transfer}/semana</b></label><input type="range" min="0" max="100" value={transfer} onChange={(event) => setTransfer(Number(event.target.value))} /></div>
            <div className="range-control"><label><span>Distância máxima</span><b>{maxDistanceKm} km</b></label><input type="range" min="50" max="500" step="10" value={maxDistanceKm} onChange={(event) => setMaxDistanceKm(Number(event.target.value))} /></div>
            <div className="constraints">
              <h3>Restrições matemáticas</h3>
              <label><input type="checkbox" checked={respectCapacity} onChange={(event) => setRespectCapacity(event.target.checked)} /> Respeitar excedente de capacidade</label>
              <label><input type="checkbox" checked={keepSafetyReserve} onChange={(event) => setKeepSafetyReserve(event.target.checked)} /> Preservar reserva simulada de 20%</label>
            </div>
            <p className="simulation-footnote">A compatibilidade assistencial e a capacidade de transporte não estão representadas nos dados e devem ser verificadas fora do sistema.</p>
          </aside>
          <div className="scenario-results">
            <article className="recommendation">
              <div className="rec-badge"><Icon name={scenario.feasible ? "check" : "alert"} /> {scenario.feasible ? "CENÁRIO MATEMATICAMENTE VIÁVEL" : "CENÁRIO NÃO VIÁVEL COM AS RESTRIÇÕES"}</div>
              <div className="route-visual">
                <div><i>O</i><span><small>ORIGEM</small><b>{selectedCity}</b><em>{city.pressure}/100 índice fictício</em></span></div>
                <span className="route-line"><b>{scenario.distanceKm.toFixed(0)} km</b><Icon name="arrow" /></span>
                <div><i>D</i><span><small>DESTINO</small><b>{destination}</b><em>{destinationCity.pressure}/100 índice fictício</em></span></div>
              </div>
              <div className="rec-impact">
                <span><small>VOLUME CALCULADO</small><b>{scenario.proposedTransfer}<em>/sem</em></b></span>
                <span><small>PRESSÃO MATEMÁTICA NA ORIGEM</small><b>{scenario.sourcePressureAfter.toFixed(0)}<em>%</em></b></span>
                <span><small>PRESSÃO MATEMÁTICA NO DESTINO</small><b>{scenario.destinationPressureAfter.toFixed(0)}<em>%</em></b></span>
              </div>
              <div className="rationale"><h3>Critérios e limitações</h3>
                {scenario.reasons.map((reason) => <p key={reason}>{reason}</p>)}
                <p>Pontuação comparativa: {scenario.score.toFixed(0)}/100. Não representa probabilidade de sucesso.</p>
              </div>
            </article>
            <div className="comparison-title"><h2>Cenários comparativos</h2><span>Ordenados por viabilidade e pontuação</span></div>
            <div className="scenario-cards">
              {alternatives.filter((item) => item.destination.name !== destination).slice(0, 3).map((item, index) => (
                <button key={item.destination.name} onClick={() => setDestination(item.destination.name)}>
                  <span className="scenario-rank">0{index + 2}</span>
                  <span><b>{item.destination.name}</b><small>{item.destination.region}</small></span>
                  <span><small>DISTÂNCIA</small><b>{item.distanceKm.toFixed(0)} km</b></span>
                  <span><small>VOLUME SIMULADO</small><b>{item.proposedTransfer}</b></span>
                  <Icon name="chevron" />
                </button>
              ))}
            </div>
          </div>
        </section>
      </>
    );

    return (
      <>
        <section className="page-heading compact"><div><p className="eyebrow">GOVERNANÇA E TRANSPARÊNCIA</p><h1>Dados e indicadores</h1><p>Entenda a origem, atualização e confiabilidade de cada informação.</p></div><button className="outline-btn" disabled title="Dicionário será publicado após a validação das fontes">Dicionário em preparação</button></section>
        <div className="data-disclaimer"><div><Icon name="database" /></div><span><h3>Base integralmente demonstrativa</h3><p>Este protótipo não possui integração ativa com DATASUS ou sistemas do SUS. Os registros abaixo descrevem fontes potenciais para uma futura implantação; todos os valores exibidos no produto são simulados.</p></span></div>
        <section className="data-metrics"><article><small>ARQUIVOS CSV IMPORTADOS</small><b>0</b><span>aguardando bases do proponente</span></article><article><small>MUNICÍPIOS NO FIXTURE</small><b>6</b><span>amostra demonstrativa</span></article><article><small>INTEGRAÇÕES ATIVAS</small><b>0</b><span>DATASUS ainda não conectado</span></article><article><small>MODELOS VALIDADOS</small><b>0</b><span>nenhum modelo de ML treinado</span></article></section>
        <article className="panel data-table-panel"><div className="panel-head"><div><h2>Fontes previstas para integração</h2><p>Referências candidatas; nenhuma fonte está conectada neste protótipo.</p></div></div><div className="data-table"><div className="table-head"><span>FONTE</span><span>CONJUNTO</span><span>PERIODICIDADE ESPERADA</span><span>IMPORTAÇÃO</span><span>USO PREVISTO</span><span>STATUS</span></div>{[
          ["CNES", "Estrutura e capacidade", "Mensal", "Não importado", "Capacidade instalada", "Pendente"],
          ["SIH/SUS", "Internações hospitalares", "Mensal", "Não importado", "Demanda hospitalar", "Pendente"],
          ["SIA/SUS", "Produção ambulatorial", "Mensal", "Não importado", "Atendimentos e exames", "Pendente"],
          ["SIM", "Mortalidade", "Anual", "Não importado", "Indicadores de desfecho", "Pendente"],
          ["OpenDataSUS", "Bases epidemiológicas", "Conforme base", "Não importado", "Sazonalidade e agravos", "Pendente"],
        ].map((row) => <div className="table-row" key={row[0]}>{row.map((value, index) => <span key={index} data-label={["Fonte", "Conjunto", "Periodicidade", "Importação", "Uso previsto", "Status"][index]}>{index === 5 ? <em className="partial">{value}</em> : value}</span>)}</div>)}</div></article>
        <section className="method-grid"><article><Icon name="check" /><div><h3>Observado × estimado</h3><p>Cada indicador deve ser rotulado por sua natureza. Neste protótipo, todos são simulados ou estimados.</p></div></article><article><Icon name="trend" /><div><h3>Validação preditiva pendente</h3><p>A faixa atual é uma sensibilidade heurística fixa, não um intervalo estatístico calibrado.</p></div></article><article><Icon name="clock" /><div><h3>Defasagem das fontes</h3><p>Uma implantação real deverá respeitar os diferentes ciclos de consolidação de cada sistema e registrar a data de extração.</p></div></article></section>
      </>
    );
  }, [page, selectedCity, horizon, destination, transfer, maxDistanceKm, respectCapacity, keepSafetyReserve, city, destinationCity, forecast, scenario, alternatives, nearestMunicipalities]);

  return (
    <AppShell page={page} title={title} mobileNav={mobileNav} alertCount={projectedRiskCount} onNavigate={(nextPage) => { setPage(nextPage); setMobileNav(false); }} onToggleMobileNav={() => setMobileNav((current) => !current)}>
      <aside className={`sidebar ${mobileNav ? "open" : ""}`}>
        <div className="brand"><div className="brand-mark"><span>S</span></div><div><strong>SAURU</strong><small>HEALTH INTELLIGENCE</small></div></div>
        <div className="workspace"><small>AMBIENTE</small><div className="workspace-current"><span><i>SC</i><b>Gestão Estadual</b></span></div></div>
        <nav>{nav.map((item) => <button key={item.id} className={page === item.id ? "active" : ""} onClick={() => { setPage(item.id); setMobileNav(false); }}><Icon name={item.icon} /><span>{item.label}</span>{item.id === "overview" && <i className="nav-alert">{projectedRiskCount}</i>}</button>)}</nav>
        <div className="sidebar-bottom"><div className="support-card"><Icon name="info" /><b>Dados demonstrativos</b><p>Ambiente exclusivo para avaliação do protótipo.</p></div><div className="user-card"><span>GD</span><div><b>Gestor demonstrativo</b><small>Perfil de avaliação</small></div><Icon name="chevron" /></div></div>
      </aside>
      <main>
        <header><button className="mobile-menu" onClick={() => setMobileNav(!mobileNav)}>☰</button><div className="breadcrumb"><span>SAURU</span><Icon name="chevron" size={14} /><b>{title}</b></div><div className="header-tools"><button className="search-button" disabled title="Busca global ainda não implementada"><Icon name="search" /><span>Busca indisponível</span></button><button className="notification" disabled aria-label="Notificações indisponíveis"><Icon name="bell" /></button><span className="header-avatar" title="Perfil demonstrativo">GD</span></div></header>
        <div className="page-content">{content}</div>
      </main>
    </AppShell>
  );
}

export default App;
