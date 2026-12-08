import { Icon } from "../components/Icon";
export function DataPage() {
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
}
