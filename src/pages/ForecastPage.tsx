import { Icon } from "../components/Icon";
import { Select } from "../components/Select";
import { Sparkline } from "../components/Sparkline";
import { CapacityChart } from "../components/CapacityChart";
import { ForecastChart } from "../components/ForecastChart";
import { HealthMap } from "../components/HealthMap";
import { demoMunicipalities as cities } from "../data/demo/municipalities";
import type { ForecastResult } from "../application/forecasting/forecastService";
interface ForecastPageProps {
  forecast: ForecastResult;
  selectedCity: string;
  horizon: string;
  selectCity: (name: string) => void;
  setHorizon: (value: string) => void;
  setPage: (page: "planning") => void;
}
export function ForecastPage({ forecast, selectedCity, horizon, selectCity, setHorizon, setPage }: ForecastPageProps) {
  return (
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

    }
