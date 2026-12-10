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
    </div>
  );
}
