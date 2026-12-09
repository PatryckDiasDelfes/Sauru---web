import { Icon, type IconName } from "../components/Icon";
import { Select } from "../components/Select";
import { municipalityRepository } from "../data/repositories/municipalityRepository";
const cities = municipalityRepository.getAll();
import type { Municipality } from "../domain/models/municipality";
interface CityPageProps {
  city: Municipality;
  selectedCity: string;
  selectCity: (name: string) => void;
  setPage: (page: "planning") => void;
}
export function CityPage({ city, selectedCity, selectCity, setPage }: CityPageProps) {
  return (
      <>
        <section className="page-heading city-head"><div><p className="eyebrow">DIAGNÓSTICO MUNICIPAL</p><div className="city-title"><h1>{selectedCity}</h1><span className={`status ${city.risk === "Crítico" ? "critical" : ""}`}>{city.risk}</span></div><p>{city.region} • Fixture demonstrativo • referência temporal não validada</p></div><Select value={selectedCity} onChange={selectCity}>{cities.map(c => <option key={c.name}>{c.name}</option>)}</Select></section>
        <div className="demo-note small"><Icon name="info" /><span>Perfil construído com <strong>dados fictícios para demonstração</strong>. Não utilizar para decisão clínica ou autorização de transferência.</span></div>
        <section className="municipal-hero"><div className="pressure-ring" style={{ "--score": `${city.pressure * 3.6}deg` } as React.CSSProperties}><span><b>{city.pressure}</b><small>PRESSÃO</small></span></div><div className="municipal-summary"><small>LEITURA EXECUTIVA</small><h2>{city.demand > city.capacity ? "Demanda supera capacidade informada" : city.trend > 0 ? "Demanda em tendência de alta" : "Capacidade acima da demanda no fixture"}</h2><p>{city.demand > city.capacity ? "A demanda do fixture supera a capacidade semanal informada." : "A capacidade semanal informada supera a demanda atual do fixture."} Tendência mensal ilustrativa: {city.trend > 0 ? "+" : ""}{city.trend}%.</p><div><span><i className={city.demand > city.capacity ? "critical-mark" : "high-mark"} /> {city.demand > city.capacity ? "Demanda acima da capacidade" : "Capacidade informada suficiente"}</span><span><i className={city.trend > 0 ? "high-mark" : "critical-mark"} /> {city.trend > 0 ? "Tendência de alta" : city.trend < 0 ? "Tendência de queda" : "Tendência estável"}</span></div></div><button className="primary-btn" onClick={() => setPage("planning")}>Planejar resposta <Icon name="arrow" /></button></section>
        <section className="resource-grid">
          {[["Leitos (fixture)", city.beds, "cadastro demonstrativo", "beds"], ["Profissionais (fixture)", city.professionals.toLocaleString("pt-BR"), "quantidade demonstrativa", "users"], ["Equipamentos (fixture)", city.equipment, "quantidade demonstrativa", "activity"], ["Capacidade semanal", city.capacity, "atendimentos/semana", "database"]].map((r) => <article className="resource-card" key={r[0] as string}><i><Icon name={r[3] as IconName} /></i><span><small>{r[0]}</small><b>{r[1]}</b><em>{r[2]}</em></span></article>)}
        </section>
        <section className="municipal-grid"><article className="panel"><div className="panel-head"><div><h2>Composição da demanda</h2><p>Distribuição ilustrativa, não derivada de CSV</p></div></div>{[["Respiratória", 76, "126/sem"], ["Clínica geral", 61, "98/sem"], ["Urgência e trauma", 48, "72/sem"], ["Cardiovascular", 35, "51/sem"]].map(x => <div className="horizontal-bar" key={x[0]}><span>{x[0]}</span><i><u style={{ width: `${x[1]}%` }} /></i><b>{x[2]}</b></div>)}</article><article className="panel"><div className="panel-head"><div><h2>Indicadores de capacidade</h2><p>Indicadores fictícios; sem disponibilidade operacional</p></div></div>{[["Leitos clínicos", "94%", "Crítico"], ["UTI adulto", "82%", "Atenção"], ["Escalas profissionais", "88%", "Atenção"], ["Equipamentos", "74%", "Estável"]].map(x => <div className="capacity-row" key={x[0]}><span>{x[0]}</span><b>{x[1]}</b><em className={x[2] === "Crítico" ? "bad" : ""}>{x[2]}</em></div>)}</article></section>
      </>
    );

    }
