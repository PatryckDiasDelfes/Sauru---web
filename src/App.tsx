import { lazy, Suspense, useState } from "react";

const ExecutiveOverviewPage = lazy(() => import("./pages/ExecutiveOverviewPage").then((module) => ({ default: module.ExecutiveOverviewPage })));
const AlertsPage = lazy(() => import("./pages/AlertsPage").then((module) => ({ default: module.AlertsPage })));
const AssistantPage = lazy(() => import("./pages/AssistantPage").then((module) => ({ default: module.AssistantPage })));
const DataPage = lazy(() => import("./pages/DataPage").then((module) => ({ default: module.DataPage })));
const Desafio11CityPage = lazy(() => import("./pages/Desafio11Pages").then((module) => ({ default: module.Desafio11CityPage })));
const Desafio11CitiesPage = lazy(() => import("./pages/Desafio11Pages").then((module) => ({ default: module.Desafio11CitiesPage })));
const Desafio11ForecastPage = lazy(() => import("./pages/Desafio11Pages").then((module) => ({ default: module.Desafio11ForecastPage })));
const Desafio11MapPage = lazy(() => import("./pages/Desafio11Pages").then((module) => ({ default: module.Desafio11MapPage })));
const Desafio11PlanningPage = lazy(() => import("./pages/Desafio11Pages").then((module) => ({ default: module.Desafio11PlanningPage })));
import { buildDemoAlerts, type PlanningIntent } from "./application/healthNetwork/prototypeInsights";
import { AppShell } from "./layout/AppShell";
import { nav, type Page } from "./layout/navigation";
const initialCity = "4202404";

function App() {
  const [page, setPage] = useState<Page>("overview");
  const [selectedCode, setSelectedCode] = useState(initialCity);
  const [showCityDetail, setShowCityDetail] = useState(false);
  const [mobileNav, setMobileNav] = useState(false);
  const [planningIntent, setPlanningIntent] = useState<PlanningIntent | null>(null);

  const selectCity = (code: string) => setSelectedCode(code);
  const openCity = (code: string, target: "cities" | "map" = "cities") => {
    selectCity(code);
    setPage(target);
    setShowCityDetail(target === "cities");
  };

  const title = nav.find((item) => item.id === page)?.label;
  const content = (() => {
    switch (page) {
      case "overview":
        return <ExecutiveOverviewPage onNavigate={setPage} />;
      case "map":
        return <Desafio11MapPage selectedCode={selectedCode} selectCity={selectCity} openCity={(code) => openCity(code, "cities")} />;
      case "cities":
        return showCityDetail
          ? <Desafio11CityPage selectedCode={selectedCode} selectCity={selectCity} setPage={setPage} backToList={() => setShowCityDetail(false)} />
          : <Desafio11CitiesPage selectedCode={selectedCode} selectCity={selectCity} openCity={(code) => openCity(code, "cities")} />;
      case "forecasts":
        return <Desafio11ForecastPage selectedCode={selectedCode} selectCity={selectCity} />;
      case "planning":
        return <Desafio11PlanningPage initialIntent={planningIntent} onClearIntent={() => setPlanningIntent(null)} />;
      case "assistant":
        return <AssistantPage onStartPlanning={(intent) => { setPlanningIntent(intent); setPage("planning"); }} />;
      case "alerts":
        return <AlertsPage onNavigate={setPage} />;
      case "data":
        return <DataPage />;
    }
  })();

  return (
    <AppShell
      page={page}
      title={title}
      mobileNav={mobileNav}
      alertCount={buildDemoAlerts().length}
      onNavigate={(nextPage) => { if (nextPage !== "planning") setPlanningIntent(null); setPage(nextPage); setShowCityDetail(false); setMobileNav(false); }}
      onToggleMobileNav={() => setMobileNav((current) => !current)}
    >
      <Suspense fallback={<div className="page-loading" role="status">Carregando módulo…</div>}>{content}</Suspense>
    </AppShell>
  );
}

export default App;
