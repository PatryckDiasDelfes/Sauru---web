import { useState } from "react";
import { ExecutiveOverviewPage } from "./pages/ExecutiveOverviewPage";
import { AlertsPage } from "./pages/AlertsPage";
import { AssistantPage } from "./pages/AssistantPage";
import { buildDemoAlerts, type PlanningIntent } from "./application/healthNetwork/prototypeInsights";
import { AppShell } from "./layout/AppShell";
import { nav, type Page } from "./layout/navigation";
import { DataPage } from "./pages/DataPage";
import {
  Desafio11CityPage,
  Desafio11CitiesPage,
  Desafio11ForecastPage,
  Desafio11MapPage,
  Desafio11PlanningPage,
} from "./pages/Desafio11Pages";
import { getDesafio11Municipalities } from "./data/desafio11/desafio11Repository";

const cities = getDesafio11Municipalities();
const initialCity = cities.find((city) => city.name === "Blumenau")?.code ?? cities[0].code;

function App() {
  const [page, setPage] = useState<Page>("overview");
  const [selectedCode, setSelectedCode] = useState(initialCity);
  const [showCityDetail, setShowCityDetail] = useState(false);
  const [mobileNav, setMobileNav] = useState(false);
  const [planningIntent, setPlanningIntent] = useState<PlanningIntent | null>(null);

  const selectCity = (code: string) => {
    if (cities.some((city) => city.code === code)) setSelectedCode(code);
  };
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
      {content}
    </AppShell>
  );
}

export default App;
