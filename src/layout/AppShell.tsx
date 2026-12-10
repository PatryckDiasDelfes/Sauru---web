import { useState } from "react";
import type { ReactNode } from "react";
import { Icon } from "../components/Icon";
import { nav, type Page } from "./navigation";

interface AppShellProps {
  page: Page;
  title?: string;
  mobileNav: boolean;
  alertCount: number;
  onNavigate: (page: Page) => void;
  onToggleMobileNav: () => void;
  children: ReactNode;
}

export function AppShell({
  page,
  title,
  mobileNav,
  alertCount,
  onNavigate,
  onToggleMobileNav,
  children,
}: AppShellProps) {
  const [tourStep, setTourStep] = useState<number | null>(null);
  const tourSteps: { page: Page; title: string; description: string }[] = [
    { page: "overview", title: "Visão executiva", description: "Comece pelo panorama geral. Os indicadores históricos e os indicadores hospitalares demonstrativos são apresentados separadamente." },
    { page: "map", title: "Mapa territorial", description: "Explore a malha municipal e abra o diagnóstico de cada município com dados disponíveis." },
    { page: "forecasts", title: "Previsões e metodologia", description: "Confira a cobertura temporal e entenda por que a projeção de sete dias depende de dados diários que ainda não estão disponíveis." },
    { page: "cities", title: "Municípios", description: "Consulte a amostra municipal, as séries observadas e os campos sem informação." },
    { page: "planning", title: "Planejamento", description: "Edite o cenário, compare volumes e revise a distribuição antes/depois sem flexibilizar os critérios." },
    { page: "assistant", title: "Assistente", description: "Descreva um objetivo em linguagem natural. A interpretação local é demonstrativa e precisa ser revisada." },
    { page: "alerts", title: "Central de alertas", description: "Filtre alertas calculados a partir das ocupações fictícias por tipo de leito e gravidade." },
    { page: "data", title: "Dados e indicadores", description: "Inspecione fontes, cobertura e a prévia de importação. A prévia não alimenta os outros painéis." },
  ];
  const startTour = () => {
    setTourStep(0);
    onNavigate(tourSteps[0].page);
  };
  const advanceTour = () => {
    if (tourStep === null) return;
    const next = tourStep + 1;
    if (next >= tourSteps.length) { setTourStep(null); return; }
    setTourStep(next);
    onNavigate(tourSteps[next].page);
  };
  return (
    <div className="app-shell">
      <aside className={`sidebar ${mobileNav ? "open" : ""}`}>
        <div className="brand"><div className="brand-mark"><span>S</span></div><div><strong>SAURU</strong><small>HEALTH INTELLIGENCE</small></div></div>
        <div className="workspace"><small>AMBIENTE</small><div className="workspace-current"><span><i>SC</i><b>Gestão Estadual</b></span></div></div>
        <nav>{nav.map((item) => <button key={item.id} className={page === item.id ? "active" : ""} onClick={() => onNavigate(item.id)}><Icon name={item.icon} /><span>{item.label}</span>{item.id === "overview" && <i className="nav-alert">{alertCount}</i>}</button>)}</nav>
        <div className="sidebar-bottom"><div className="support-card"><Icon name="info" /><b>Dados demonstrativos</b><p>Ambiente exclusivo para avaliação do protótipo.</p></div><div className="user-card"><span>GD</span><div><b>Gestor demonstrativo</b><small>Perfil de avaliação</small></div><Icon name="chevron" /></div></div>
      </aside>
      <main>
        <header><button className="mobile-menu" onClick={onToggleMobileNav}>☰</button><div className="breadcrumb"><span>SAURU</span><Icon name="chevron" size={14} /><b>{title}</b></div><div className="header-tools"><button className="search-button" disabled title="Busca global ainda não implementada"><Icon name="search" /><span>Busca indisponível</span></button><button className="tour-trigger" onClick={startTour}>Tour guiado</button><button className="notification" onClick={() => onNavigate("alerts")} aria-label={"Abrir central de alertas: " + alertCount + " alertas"}><Icon name="bell" />{alertCount > 0 && <span className="notification-count">{alertCount}</span>}</button><span className="header-avatar" title="Perfil demonstrativo">GD</span></div></header>
        <div className="page-content">{children}</div>
      </main>
      {tourStep !== null && <div className="tour-backdrop">
        <section className="tour-dialog" role="dialog" aria-modal="true" aria-labelledby="tour-title">
          <div className="tour-dialog-top"><span>TOUR DO SAURU</span><b>ETAPA {tourStep + 1} DE {tourSteps.length}</b></div>
          <h2 id="tour-title">{tourSteps[tourStep].title}</h2>
          <p>{tourSteps[tourStep].description}</p>
          <div className="tour-progress">{tourSteps.map((step, index) => <i key={step.page} className={index <= tourStep ? "active" : ""} />)}</div>
          <div className="tour-actions"><button className="outline-btn" onClick={() => setTourStep(null)}>Encerrar tour</button><button className="primary-btn" onClick={advanceTour}>{tourStep === tourSteps.length - 1 ? "Concluir" : "Próxima etapa"} <Icon name="arrow" /></button></div>
        </section>
      </div>}
    </div>
  );
}
