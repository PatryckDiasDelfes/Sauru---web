import { useMemo, useState } from "react";

type Page = "overview" | "map" | "forecasts" | "cities" | "planning" | "data";
type IconName =
  | "grid"
  | "map"
  | "trend"
  | "building"
  | "route"
  | "database"
  | "bell"
  | "search"
  | "arrow"
  | "beds"
  | "users"
  | "activity"
  | "alert"
  | "check"
  | "info"
  | "chevron"
  | "clock"
  | "download"
  | "sliders";

const nav: { id: Page; label: string; icon: IconName }[] = [
  { id: "overview", label: "Visão geral", icon: "grid" },
  { id: "map", label: "Mapa de saúde", icon: "map" },
  { id: "forecasts", label: "Previsões", icon: "trend" },
  { id: "cities", label: "Municípios", icon: "building" },
  { id: "planning", label: "Planejamento", icon: "route" },
  { id: "data", label: "Dados e indicadores", icon: "database" },
];

const cities = [
  { name: "Lages", region: "Serra", pressure: 91, demand: 284, capacity: 210, trend: 18, risk: "Crítico", color: "#FF5F00", beds: 210, occupancy: 94, professionals: 1260, equipment: 87 },
  { name: "Chapecó", region: "Oeste", pressure: 78, demand: 312, capacity: 276, trend: 11, risk: "Alto", color: "#E8982F", beds: 276, occupancy: 86, professionals: 1498, equipment: 112 },
  { name: "Joinville", region: "Norte", pressure: 72, demand: 510, capacity: 468, trend: 8, risk: "Alto", color: "#E8982F", beds: 468, occupancy: 83, professionals: 2841, equipment: 194 },
  { name: "Blumenau", region: "Vale", pressure: 64, demand: 340, capacity: 329, trend: 4, risk: "Atenção", color: "#D7B968", beds: 329, occupancy: 78, professionals: 1832, equipment: 136 },
  { name: "Florianópolis", region: "Grande Florianópolis", pressure: 48, demand: 386, capacity: 438, trend: -3, risk: "Estável", color: "#527562", beds: 438, occupancy: 71, professionals: 3204, equipment: 228 },
  { name: "Criciúma", region: "Sul", pressure: 57, demand: 236, capacity: 248, trend: 2, risk: "Atenção", color: "#8EA396", beds: 248, occupancy: 76, professionals: 1344, equipment: 105 },
];

const Icon = ({ name, size = 18 }: { name: IconName; size?: number }) => {
  const paths: Record<IconName, React.ReactNode> = {
    grid: <><rect x="3" y="3" width="7" height="7" rx="1" /><rect x="14" y="3" width="7" height="7" rx="1" /><rect x="3" y="14" width="7" height="7" rx="1" /><rect x="14" y="14" width="7" height="7" rx="1" /></>,
    map: <><path d="m3 6 5-3 8 3 5-3v15l-5 3-8-3-5 3Z" /><path d="M8 3v15M16 6v15" /></>,
    trend: <><path d="M3 18 9 12l4 4 8-10" /><path d="M16 6h5v5" /></>,
    building: <><path d="M4 21V5l8-3 8 3v16" /><path d="M9 21v-4h6v4M8 7h.01M12 7h.01M16 7h.01M8 11h.01M12 11h.01M16 11h.01" /></>,
    route: <><circle cx="6" cy="19" r="3" /><circle cx="18" cy="5" r="3" /><path d="M6 16c0-5 12-3 12-8" /></>,
    database: <><ellipse cx="12" cy="5" rx="8" ry="3" /><path d="M4 5v6c0 1.7 3.6 3 8 3s8-1.3 8-3V5M4 11v6c0 1.7 3.6 3 8 3s8-1.3 8-3v-6" /></>,
    bell: <><path d="M18 8a6 6 0 0 0-12 0c0 7-3 7-3 9h18c0-2-3-2-3-9M10 21h4" /></>,
    search: <><circle cx="11" cy="11" r="7" /><path d="m20 20-4-4" /></>,
    arrow: <><path d="M5 12h14M14 7l5 5-5 5" /></>,
    beds: <><path d="M3 20v-9M21 20v-7a2 2 0 0 0-2-2H8v7M3 15h18M6 8h2a2 2 0 0 1 2 2v1H4V10a2 2 0 0 1 2-2Z" /></>,
    users: <><path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" /><circle cx="9" cy="7" r="4" /><path d="M22 21v-2a4 4 0 0 0-3-3.87M16 3.13a4 4 0 0 1 0 7.75" /></>,
    activity: <><path d="M3 12h4l2-7 4 14 2-7h6" /></>,
    alert: <><path d="M10.3 3.7 2.6 17a2 2 0 0 0 1.7 3h15.4a2 2 0 0 0 1.7-3L13.7 3.7a2 2 0 0 0-3.4 0Z" /><path d="M12 9v4M12 17h.01" /></>,
    check: <path d="m5 12 4 4L19 6" />,
    info: <><circle cx="12" cy="12" r="9" /><path d="M12 11v5M12 8h.01" /></>,
    chevron: <path d="m9 18 6-6-6-6" />,
    clock: <><circle cx="12" cy="12" r="9" /><path d="M12 7v5l3 2" /></>,
    download: <><path d="M12 3v12M7 10l5 5 5-5M5 21h14" /></>,
    sliders: <><path d="M4 7h10M18 7h2M4 17h2M10 17h10" /><circle cx="16" cy="7" r="2" /><circle cx="8" cy="17" r="2" /></>,
  };
  return <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{paths[name]}</svg>;
};

const Select = ({ value, onChange, children, label }: { value: string; onChange: (v: string) => void; children: React.ReactNode; label?: string }) => (
  <label className="select-wrap">
    {label && <span>{label}</span>}
    <select value={value} onChange={(e) => onChange(e.target.value)}>{children}</select>
  </label>
);

const Sparkline = ({ orange = false }: { orange?: boolean }) => (
  <svg className="sparkline" viewBox="0 0 120 42" preserveAspectRatio="none">
    <path d="M1 35 C15 31,19 32,29 24 S45 31,57 19 S72 21,82 13 S97 19,119 4" fill="none" stroke={orange ? "#FF5F00" : "#315845"} strokeWidth="2.2" />
  </svg>
);

const CapacityChart = ({ disease = "Síndromes respiratórias" }: { disease?: string }) => {
  const shift = disease === "Dengue" ? 12 : disease === "Trauma" ? -10 : 0;
  return (
    <div className="chart-area">
      <div className="y-labels"><span>400</span><span>300</span><span>200</span><span>100</span></div>
      <svg viewBox="0 0 660 220" preserveAspectRatio="none">
        {[20, 70, 120, 170, 220].map((y) => <line key={y} x1="0" x2="660" y1={y} y2={y} stroke="#E6E4DC" strokeWidth="1" />)}
        <line x1="0" x2="660" y1={122} y2={122} stroke="#8C9991" strokeDasharray="6 5" />
        <path d={`M0 ${178-shift} C55 ${170-shift},70 ${154-shift},125 ${160-shift} S210 ${135-shift},265 ${143-shift} S350 ${110-shift},405 ${120-shift} S490 ${86-shift},535 ${98-shift} S610 ${70-shift},660 ${78-shift}`} fill="none" stroke="#FF5F00" strokeWidth="3" />
        <path d="M0 185 C60 180,90 166,135 171 S220 151,275 155 S355 132,410 138 S500 114,550 120 S620 105,660 110 L660 142 C610 137,590 148,545 150 S465 166,410 165 S330 183,275 180 S190 199,130 194 S50 207,0 204Z" fill="#FF5F0012" />
        <circle cx="535" cy={98-shift} r="5" fill="#FF5F00" stroke="white" strokeWidth="3" />
      </svg>
      <div className="x-labels"><span>Mai</span><span>Jun</span><span>Jul</span><span>Ago</span><span>Set</span><span>Out</span><span>Nov</span></div>
    </div>
  );
};

const ForecastChart = ({ horizon }: { horizon: string }) => (
  <div className="forecast-chart">
    <svg viewBox="0 0 900 330" preserveAspectRatio="none">
      {[35, 95, 155, 215, 275].map((y) => <line key={y} x1="0" x2="900" y1={y} y2={y} stroke="#E5E3DB" />)}
      <rect x="570" y="20" width="330" height="275" fill="#F7F1E9" />
      <text x="590" y="46" fill="#8C8278" fontSize="12">PROJEÇÃO • {horizon}</text>
      <path d="M570 145 C630 102,670 75,720 88 S805 58,900 76 L900 207 C820 184,770 198,720 174 S630 188,570 202Z" fill="#FF5F001A" />
      <path d="M0 245 C70 230,110 248,170 214 S270 184,330 202 S440 140,505 164 S545 137,570 145" fill="none" stroke="#203D30" strokeWidth="3" />
      <path d="M570 145 C630 130,665 113,720 127 S805 101,900 118" fill="none" stroke="#FF5F00" strokeWidth="3" strokeDasharray="8 5" />
      <line x1="0" x2="900" y1="175" y2="175" stroke="#769082" strokeWidth="2" strokeDasharray="7 6" />
      <line x1="570" x2="570" y1="20" y2="295" stroke="#C5BFB5" />
      <circle cx="720" cy="127" r="6" fill="#FF5F00" stroke="white" strokeWidth="3" />
      <text x="730" y="112" fill="#9B4113" fontSize="12" fontWeight="700">Pico: 342</text>
    </svg>
    <div className="chart-legend"><span><i className="observed" /> Observado</span><span><i className="projected" /> Projeção</span><span><i className="interval" /> Intervalo de incerteza</span><span><i className="capacity" /> Capacidade</span></div>
  </div>
);

const HealthMap = ({ selected, onSelect, large = false }: { selected: string; onSelect: (name: string) => void; large?: boolean }) => {
  const shapes = [
    ["Chapecó", "M35 132 L105 70 L190 78 L205 142 L143 183 L69 174Z"],
    ["Lages", "M205 142 L290 111 L360 146 L337 213 L255 232 L143 183Z"],
    ["Joinville", "M290 40 L393 31 L445 69 L390 120 L290 111Z"],
    ["Blumenau", "M290 111 L390 120 L415 175 L337 213 L360 146Z"],
    ["Florianópolis", "M337 213 L415 175 L450 236 L400 270 L330 260Z"],
    ["Criciúma", "M255 232 L337 213 L330 260 L285 302 L215 278Z"],
  ];
  return (
    <svg className={large ? "health-map large" : "health-map"} viewBox="0 0 490 330">
      <path d="M31 127 98 66 183 67 263 29 391 20 458 65 399 124 466 233 410 282 330 279 285 315 207 287 181 213 59 184Z" fill="#E7E4DB" stroke="#D3D0C8" strokeWidth="3" />
      {shapes.map(([name, d]) => {
        const city = cities.find((c) => c.name === name)!;
        const active = selected === name;
        return <path key={name} d={d} fill={active ? "#203D30" : city.color} opacity={active ? 1 : .8} stroke="#F4F2EA" strokeWidth="4" className="map-region" onClick={() => onSelect(name)} />;
      })}
      {large && shapes.map(([name]) => {
        const pos: Record<string, [number, number]> = { Chapecó: [112, 131], Lages: [270, 180], Joinville: [365, 72], Blumenau: [370, 152], Florianópolis: [392, 230], Criciúma: [285, 265] };
        return <g key={name} className="map-label" onClick={() => onSelect(name)}><circle cx={pos[name][0]} cy={pos[name][1]} r="4" /><text x={pos[name][0] + 8} y={pos[name][1] + 4}>{name}</text></g>;
      })}
    </svg>
  );
};

function App() {
  const [page, setPage] = useState<Page>("overview");
  const [selectedCity, setSelectedCity] = useState("Lages");
  const [disease, setDisease] = useState("Síndromes respiratórias");
  const [period, setPeriod] = useState("Últimos 90 dias");
  const [horizon, setHorizon] = useState("12 semanas");
  const [mobileNav, setMobileNav] = useState(false);
  const [destination, setDestination] = useState("Florianópolis");
  const [transfer, setTransfer] = useState(42);
  const [distanceWeight, setDistanceWeight] = useState(65);

  const city = cities.find((c) => c.name === selectedCity)!;
  const destinationCity = cities.find((c) => c.name === destination)!;
  const improvement = Math.min(18, Math.round(transfer / 4));

  const openCity = (name: string, target: Page = "cities") => {
    setSelectedCity(name);
    setPage(target);
  };

  const title = nav.find((n) => n.id === page)?.label;

  const content = useMemo(() => {
    if (page === "overview") return (
      <>
        <section className="page-heading">
          <div><p className="eyebrow">CENTRO DE INTELIGÊNCIA ESTADUAL</p><h1>Visão geral da rede</h1><p>Leitura integrada da pressão assistencial e da capacidade territorial.</p></div>
          <div className="heading-actions"><span className="live-dot">Atualizado há 18 min</span><button className="outline-btn"><Icon name="download" /> Exportar síntese</button></div>
        </section>
        <div className="demo-note"><Icon name="info" /><span><strong>Ambiente demonstrativo.</strong> Todos os valores e projeções desta interface são fictícios e não representam dados reais do SUS.</span></div>
        <section className="metric-grid">
          <article className="metric-card"><div className="metric-top"><span>Pressão assistencial</span><i className="metric-icon"><Icon name="activity" /></i></div><div className="metric-value">68<span>/100</span></div><div className="metric-foot"><b className="up">↑ 6,2%</b> vs. período anterior</div><Sparkline orange /></article>
          <article className="metric-card"><div className="metric-top"><span>Municípios em risco</span><i className="metric-icon orange"><Icon name="alert" /></i></div><div className="metric-value">14<span> de 295</span></div><div className="metric-foot"><b className="up">3 novos</b> nas últimas 48h</div><Sparkline orange /></article>
          <article className="metric-card"><div className="metric-top"><span>Ocupação estimada</span><i className="metric-icon"><Icon name="beds" /></i></div><div className="metric-value">82,4<span>%</span></div><div className="metric-foot"><b className="neutral">+1,8 p.p.</b> em 30 dias</div><Sparkline /></article>
          <article className="metric-card"><div className="metric-top"><span>Alertas ativos</span><i className="metric-icon"><Icon name="bell" /></i></div><div className="metric-value">23<span> alertas</span></div><div className="metric-foot"><b className="down">7 críticos</b> requerem análise</div><Sparkline orange /></article>
        </section>
        <section className="dashboard-grid">
          <article className="panel chart-panel">
            <div className="panel-head"><div><h2>Demanda projetada × capacidade</h2><p>{disease} • Rede estadual</p></div><Select value={disease} onChange={setDisease}><option>Síndromes respiratórias</option><option>Dengue</option><option>Trauma</option></Select></div>
            <CapacityChart disease={disease} />
            <div className="chart-footer"><span><i className="line orange-line" /> Demanda estimada</span><span><i className="line dash-line" /> Capacidade operacional</span><button onClick={() => setPage("forecasts")}>Analisar previsão <Icon name="arrow" /></button></div>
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
            <div className="panel-head"><div><h2>Alertas para decisão</h2><p>Ordenados por impacto potencial</p></div><span className="count">07 prioritários</span></div>
            {[
              ["Lages", "Demanda respiratória pode superar a capacidade em 12 dias.", "Crítico", "Há 8 min"],
              ["Chapecó", "Crescimento contínuo de internações por três semanas.", "Alto", "Há 34 min"],
              ["Joinville", "Pressão sobre leitos clínicos acima do limite definido.", "Alto", "Há 1h"],
            ].map((a) => <button className="alert-row" key={a[0]} onClick={() => openCity(a[0])}><i className={a[2] === "Crítico" ? "critical-mark" : "high-mark"} /><span><b>{a[0]} · {a[2]}</b><small>{a[1]}</small></span><time>{a[3]}</time><Icon name="chevron" /></button>)}
          </article>
        </section>
      </>
    );

    if (page === "map") return (
      <>
        <section className="page-heading compact"><div><p className="eyebrow">ANÁLISE TERRITORIAL</p><h1>Mapa de saúde</h1><p>Identifique pressões, vizinhanças e oportunidades de apoio regional.</p></div></section>
        <div className="filter-bar"><Select label="Condição" value={disease} onChange={setDisease}><option>Síndromes respiratórias</option><option>Dengue</option><option>Trauma</option></Select><Select label="Período" value={period} onChange={setPeriod}><option>Últimos 90 dias</option><option>Últimos 30 dias</option><option>Últimos 12 meses</option></Select><Select label="Classificar por" value="Pressão assistencial" onChange={() => {}}><option>Pressão assistencial</option><option>Ocupação estimada</option><option>Variação de demanda</option></Select><button className="icon-filter"><Icon name="sliders" /> Mais filtros</button></div>
        <section className="map-layout">
          <article className="panel map-workspace"><div className="map-meta"><span>Santa Catarina</span><small>6 territórios representativos • dados demonstrativos</small></div><HealthMap large selected={selectedCity} onSelect={setSelectedCity} /><div className="map-legend"><b>Pressão assistencial</b><span>Baixa</span><i className="gradient" /><span>Crítica</span></div></article>
          <aside className="panel city-diagnostic">
            <div className="diag-top"><span className="status critical">{city.risk}</span><small>ÍNDICE DE PRESSÃO</small><strong>{city.pressure}<em>/100</em></strong></div>
            <h2>{city.name}</h2><p>{city.region} • cenário demonstrativo</p>
            <div className="diag-bars"><div><span>Demanda atual <b>{city.demand}</b></span><i><u style={{ width: `${Math.min(100, city.demand / 5)}%` }} /></i></div><div><span>Capacidade <b>{city.capacity}</b></span><i><u className="green" style={{ width: `${Math.min(100, city.capacity / 5)}%` }} /></i></div></div>
            <div className="diag-stat"><span><small>OCUPAÇÃO</small><b>{city.occupancy}%</b></span><span><small>TENDÊNCIA</small><b className="orange">+{city.trend}%</b></span><span><small>VIZINHOS APTOS</small><b>3</b></span></div>
            <div className="neighbors"><h3>Municípios de apoio potencial</h3>{cities.filter(c => c.name !== city.name).slice(-3).map(c => <button key={c.name} onClick={() => setSelectedCity(c.name)}><span><b>{c.name}</b><small>{c.region}</small></span><span>{Math.abs(c.pressure - city.pressure) + 32} km</span></button>)}</div>
            <button className="primary-btn full" onClick={() => setPage("cities")}>Abrir diagnóstico municipal <Icon name="arrow" /></button>
          </aside>
        </section>
      </>
    );

    if (page === "forecasts") return (
      <>
        <section className="page-heading compact"><div><p className="eyebrow">INTELIGÊNCIA PREDITIVA</p><h1>Previsões assistenciais</h1><p>Antecipe mudanças de demanda e avalie limites operacionais.</p></div><span className="model-badge"><Icon name="check" /> Modelo calibrado · 87% confiança</span></section>
        <div className="filter-bar"><Select label="Município" value={selectedCity} onChange={setSelectedCity}>{cities.map(c => <option key={c.name}>{c.name}</option>)}</Select><Select label="Condição" value={disease} onChange={setDisease}><option>Síndromes respiratórias</option><option>Dengue</option><option>Trauma</option></Select><Select label="Indicador" value="Internações estimadas" onChange={() => {}}><option>Internações estimadas</option><option>Ocupação de leitos</option></Select><Select label="Horizonte" value={horizon} onChange={setHorizon}><option>8 semanas</option><option>12 semanas</option><option>24 semanas</option></Select></div>
        <section className="forecast-summary">
          <article><small>DEMANDA ATUAL</small><b>{city.demand}</b><span>atendimentos/semana</span></article>
          <article><small>PICO PROJETADO</small><b className="orange">{city.demand + 58}</b><span>na semana 7</span></article>
          <article><small>CAPACIDADE ESTIMADA</small><b>{city.capacity}</b><span>atendimentos/semana</span></article>
          <article><small>EXCEDENTE POTENCIAL</small><b className="orange">+{Math.max(12, city.demand + 58 - city.capacity)}</b><span>requer planejamento</span></article>
        </section>
        <article className="panel forecast-panel"><div className="panel-head"><div><h2>{disease} em {selectedCity}</h2><p>Histórico observado e projeção probabilística • dados fictícios</p></div><button className="outline-btn"><Icon name="download" /> Exportar</button></div><ForecastChart horizon={horizon} /></article>
        <section className="insight-grid"><article className="insight-card warning"><Icon name="alert" /><div><small>SINAL ANTECIPADO</small><h3>Capacidade pode ser superada</h3><p>O cenário central indica excedente a partir da semana 5, com maior pressão entre as semanas 7 e 9.</p></div></article><article className="insight-card"><Icon name="route" /><div><small>OPORTUNIDADE OPERACIONAL</small><h3>Antecipar coordenação regional</h3><p>Florianópolis e Criciúma apresentam margem simulada compatível com parte da demanda projetada.</p><button onClick={() => setPage("planning")}>Simular redistribuição <Icon name="arrow" /></button></div></article></section>
      </>
    );

    if (page === "cities") return (
      <>
        <section className="page-heading city-head"><div><p className="eyebrow">DIAGNÓSTICO MUNICIPAL</p><div className="city-title"><h1>{selectedCity}</h1><span className={`status ${city.risk === "Crítico" ? "critical" : ""}`}>{city.risk}</span></div><p>{city.region} • Atualização demonstrativa em 14 mai 2025</p></div><Select value={selectedCity} onChange={setSelectedCity}>{cities.map(c => <option key={c.name}>{c.name}</option>)}</Select></section>
        <div className="demo-note small"><Icon name="info" /><span>Perfil construído com <strong>dados fictícios para demonstração</strong>. Não utilizar para decisão clínica ou autorização de transferência.</span></div>
        <section className="municipal-hero"><div className="pressure-ring" style={{ "--score": `${city.pressure * 3.6}deg` } as React.CSSProperties}><span><b>{city.pressure}</b><small>PRESSÃO</small></span></div><div className="municipal-summary"><small>LEITURA EXECUTIVA</small><h2>Pressão crescente sobre a rede municipal</h2><p>A demanda estimada avança acima da capacidade operacional, impulsionada por síndromes respiratórias e ocupação elevada de leitos clínicos.</p><div><span><i className="critical-mark" /> Capacidade em atenção</span><span><i className="high-mark" /> Tendência de alta</span></div></div><button className="primary-btn" onClick={() => setPage("planning")}>Planejar resposta <Icon name="arrow" /></button></section>
        <section className="resource-grid">
          {[["Leitos operacionais", city.beds, `${city.occupancy}% ocupados`, "beds"], ["Profissionais ativos", city.professionals.toLocaleString("pt-BR"), "+2,4% no trimestre", "users"], ["Equipamentos críticos", city.equipment, "7 em manutenção", "activity"], ["Recursos previstos", "R$ 18,4 mi", "82% executados", "database"]].map((r) => <article className="resource-card" key={r[0] as string}><i><Icon name={r[3] as IconName} /></i><span><small>{r[0]}</small><b>{r[1]}</b><em>{r[2]}</em></span></article>)}
        </section>
        <section className="municipal-grid"><article className="panel"><div className="panel-head"><div><h2>Composição da demanda</h2><p>Atendimentos estimados por linha de cuidado</p></div></div>{[["Respiratória", 76, "126/sem"], ["Clínica geral", 61, "98/sem"], ["Urgência e trauma", 48, "72/sem"], ["Cardiovascular", 35, "51/sem"]].map(x => <div className="horizontal-bar" key={x[0]}><span>{x[0]}</span><i><u style={{ width: `${x[1]}%` }} /></i><b>{x[2]}</b></div>)}</article><article className="panel"><div className="panel-head"><div><h2>Indicadores de capacidade</h2><p>Limites operacionais demonstrativos</p></div></div>{[["Leitos clínicos", "94%", "Crítico"], ["UTI adulto", "82%", "Atenção"], ["Escalas profissionais", "88%", "Atenção"], ["Equipamentos", "74%", "Estável"]].map(x => <div className="capacity-row" key={x[0]}><span>{x[0]}</span><b>{x[1]}</b><em className={x[2] === "Crítico" ? "bad" : ""}>{x[2]}</em></div>)}</article></section>
      </>
    );

    if (page === "planning") return (
      <>
        <section className="page-heading compact"><div><p className="eyebrow">PLANEJAMENTO OPERACIONAL</p><h1>Simulação de redistribuição</h1><p>Compare alternativas territoriais antes de coordenar uma resposta.</p></div></section>
        <div className="planning-note"><Icon name="alert" /><span><strong>Apoio à decisão, não autorização.</strong> As recomendações são simulações e não substituem regulação, avaliação clínica ou pactuação entre gestores.</span></div>
        <section className="planning-layout">
          <aside className="panel simulator">
            <div className="panel-head"><div><h2>Parâmetros do cenário</h2><p>Ajuste as premissas da simulação</p></div></div>
            <Select label="Município de origem" value={selectedCity} onChange={setSelectedCity}>{cities.map(c => <option key={c.name}>{c.name}</option>)}</Select>
            <Select label="Município de destino" value={destination} onChange={setDestination}>{cities.filter(c => c.name !== selectedCity).map(c => <option key={c.name}>{c.name}</option>)}</Select>
            <div className="range-control"><label><span>Atendimentos a redistribuir</span><b>{transfer}/semana</b></label><input type="range" min="10" max="90" value={transfer} onChange={e => setTransfer(+e.target.value)} /></div>
            <div className="range-control"><label><span>Prioridade para distância</span><b>{distanceWeight}%</b></label><input type="range" min="20" max="100" value={distanceWeight} onChange={e => setDistanceWeight(+e.target.value)} /></div>
            <div className="constraints"><h3>Limitações consideradas</h3><label><input type="checkbox" defaultChecked /> Compatibilidade de atendimento</label><label><input type="checkbox" defaultChecked /> Capacidade de transporte sanitário</label><label><input type="checkbox" defaultChecked /> Margem mínima no destino</label></div>
            <button className="primary-btn full">Recalcular cenário <Icon name="arrow" /></button>
          </aside>
          <div className="scenario-results">
            <article className="recommendation"><div className="rec-badge"><Icon name="check" /> CENÁRIO RECOMENDADO</div><div className="route-visual"><div><i>O</i><span><small>ORIGEM</small><b>{selectedCity}</b><em>{city.pressure}/100 pressão</em></span></div><span className="route-line"><b>{Math.abs(city.pressure - destinationCity.pressure) + 65} km</b><Icon name="arrow" /></span><div><i>D</i><span><small>DESTINO</small><b>{destination}</b><em>{destinationCity.pressure}/100 pressão</em></span></div></div><div className="rec-impact"><span><small>VOLUME</small><b>{transfer}<em>/sem</em></b></span><span><small>NOVA PRESSÃO NA ORIGEM</small><b>{Math.max(45, city.pressure - improvement)}<em>/100</em></b></span><span><small>MARGEM NO DESTINO</small><b>{Math.max(8, 31 - Math.round(transfer / 5))}<em>%</em></b></span></div><div className="rationale"><h3>Por que este cenário?</h3><p>Combina compatibilidade assistencial, capacidade simulada disponível e distância operacional aceitável. A redistribuição reduz a pressão projetada sem ultrapassar a margem de segurança definida no destino.</p></div></article>
            <div className="comparison-title"><h2>Cenários comparativos</h2><span>Ordenados por viabilidade</span></div>
            <div className="scenario-cards">{cities.filter(c => c.name !== selectedCity && c.name !== destination).slice(0, 3).map((c, i) => <button key={c.name} onClick={() => setDestination(c.name)}><span className="scenario-rank">0{i + 2}</span><span><b>{c.name}</b><small>{c.region}</small></span><span><small>DISTÂNCIA</small><b>{75 + i * 34} km</b></span><span><small>VIABILIDADE</small><b>{82 - i * 9}%</b></span><Icon name="chevron" /></button>)}</div>
          </div>
        </section>
      </>
    );

    return (
      <>
        <section className="page-heading compact"><div><p className="eyebrow">GOVERNANÇA E TRANSPARÊNCIA</p><h1>Dados e indicadores</h1><p>Entenda a origem, atualização e confiabilidade de cada informação.</p></div><button className="outline-btn"><Icon name="download" /> Dicionário de dados</button></section>
        <div className="data-disclaimer"><div><Icon name="database" /></div><span><h3>Base integralmente demonstrativa</h3><p>Este protótipo não possui integração ativa com DATASUS ou sistemas do SUS. Os registros abaixo descrevem fontes potenciais para uma futura implantação; todos os valores exibidos no produto são simulados.</p></span></div>
        <section className="data-metrics"><article><small>INDICADORES CATALOGADOS</small><b>48</b><span>32 completos · 16 parciais</span></article><article><small>ÚLTIMA ATUALIZAÇÃO SIMULADA</small><b>14 mai</b><span>ciclo demonstrativo</span></article><article><small>COBERTURA TEMPORAL</small><b>24 meses</b><span>jan 2023 — dez 2024</span></article><article><small>CONFIANÇA MÉDIA DO MODELO</small><b>87%</b><span>varia por indicador</span></article></section>
        <article className="panel data-table-panel"><div className="panel-head"><div><h2>Catálogo de fontes potenciais</h2><p>Status e qualidade esperada para uma implementação futura</p></div><div className="search-box"><Icon name="search" /><input placeholder="Buscar indicador..." /></div></div><div className="data-table"><div className="table-head"><span>FONTE POTENCIAL</span><span>CONJUNTO</span><span>PERÍODO</span><span>COMPLETUDE</span><span>TIPO NO PROTÓTIPO</span><span>STATUS</span></div>{[
          ["CNES", "Estrutura e capacidade", "Mensal", "94%", "Estimado", "Completo"],
          ["SIH/SUS", "Internações hospitalares", "Mensal", "89%", "Simulado", "Completo"],
          ["SIA/SUS", "Produção ambulatorial", "Mensal", "86%", "Simulado", "Parcial"],
          ["SIM", "Mortalidade", "Anual", "92%", "Simulado", "Completo"],
          ["e-Gestor", "Atenção primária", "Quadrimestral", "78%", "Estimado", "Parcial"],
        ].map(r => <div className="table-row" key={r[0]}>{r.map((x, i) => <span key={i} data-label={["Fonte", "Conjunto", "Período", "Completude", "Tipo", "Status"][i]}>{i === 5 ? <em className={x === "Completo" ? "complete" : "partial"}>{x}</em> : x}</span>)}</div>)}</div></article>
        <section className="method-grid"><article><Icon name="check" /><div><h3>Observado × estimado</h3><p>Cada indicador deve ser rotulado por sua natureza. Neste protótipo, todos são simulados ou estimados.</p></div></article><article><Icon name="trend" /><div><h3>Confiabilidade preditiva</h3><p>Intervalos de incerteza aumentam com o horizonte e variam conforme volume e completude.</p></div></article><article><Icon name="clock" /><div><h3>Defasagem das fontes</h3><p>Uma implantação real deverá respeitar os diferentes ciclos de consolidação de cada sistema.</p></div></article></section>
      </>
    );
  }, [page, selectedCity, disease, period, horizon, destination, transfer, distanceWeight, city, destinationCity, improvement]);

  return (
    <div className="app-shell">
      <aside className={`sidebar ${mobileNav ? "open" : ""}`}>
        <div className="brand"><div className="brand-mark"><span>S</span></div><div><strong>SAURU</strong><small>HEALTH INTELLIGENCE</small></div></div>
        <div className="workspace"><small>AMBIENTE</small><button><span><i>SC</i><b>Gestão Estadual</b></span><Icon name="chevron" /></button></div>
        <nav>{nav.map((item) => <button key={item.id} className={page === item.id ? "active" : ""} onClick={() => { setPage(item.id); setMobileNav(false); }}><Icon name={item.icon} /><span>{item.label}</span>{item.id === "overview" && <i className="nav-alert">7</i>}</button>)}</nav>
        <div className="sidebar-bottom"><div className="support-card"><Icon name="info" /><b>Dados demonstrativos</b><p>Ambiente exclusivo para avaliação do protótipo.</p></div><div className="user-card"><span>AM</span><div><b>Alex Martins</b><small>Gestão estadual</small></div><Icon name="chevron" /></div></div>
      </aside>
      <main>
        <header><button className="mobile-menu" onClick={() => setMobileNav(!mobileNav)}>☰</button><div className="breadcrumb"><span>SAURU</span><Icon name="chevron" size={14} /><b>{title}</b></div><div className="header-tools"><button className="search-button"><Icon name="search" /><span>Buscar município</span><kbd>⌘ K</kbd></button><button className="notification"><Icon name="bell" /><i /></button><span className="header-avatar">AM</span></div></header>
        <div className="page-content">{content}</div>
      </main>
    </div>
  );
}

export default App;
