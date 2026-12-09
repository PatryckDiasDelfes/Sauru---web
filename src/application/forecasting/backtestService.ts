export interface TimeSeriesPoint {
  period: string;
  value: number;
}

export interface BacktestMetrics {
  sampleCount: number;
  mae: number;
  rmse: number;
  wapePercent: number | null;
  bias: number;
}

export interface BacktestResult {
  metrics: BacktestMetrics;
  predictions: Array<{ period: string; actual: number; predicted: number }>;
}

/**
 * Expanding-window one-step-ahead backtest.
 * The predictor receives only observations strictly earlier than the target,
 * preventing future leakage. This evaluates a model; it does not train one.
 */
export function rollingOriginBacktest(
  series: readonly TimeSeriesPoint[],
  predict: (history: readonly TimeSeriesPoint[]) => number,
  minimumHistory = 4,
): BacktestResult {
  if (!Number.isInteger(minimumHistory) || minimumHistory < 2) {
    throw new Error("minimumHistory deve ser um inteiro maior ou igual a 2.");
  }
  if (series.length <= minimumHistory) {
    throw new Error("Série insuficiente para backtesting fora da amostra.");
  }

  const ordered = [...series].sort((a, b) => a.period.localeCompare(b.period));
  const periods = new Set<string>();
  ordered.forEach((point) => {
    if (!point.period.trim() || !Number.isFinite(Date.parse(point.period))) {
      throw new Error(`Período inválido: ${point.period}`);
    }
    if (!Number.isFinite(point.value) || point.value < 0) {
      throw new Error(`Valor inválido no período ${point.period}.`);
    }
    if (periods.has(point.period)) {
      throw new Error(`Período duplicado: ${point.period}`);
    }
    periods.add(point.period);
  });

  const predictions: BacktestResult["predictions"] = [];
  for (let targetIndex = minimumHistory; targetIndex < ordered.length; targetIndex += 1) {
    const history = ordered.slice(0, targetIndex);
    const target = ordered[targetIndex];
    if (!target) continue;
    const predicted = predict(history);
    if (!Number.isFinite(predicted) || predicted < 0) {
      throw new Error(`Previsão inválida para ${target.period}.`);
    }
    predictions.push({ period: target.period, actual: target.value, predicted });
  }

  const absoluteErrors = predictions.map((item) => Math.abs(item.actual - item.predicted));
  const squaredErrors = predictions.map((item) => (item.actual - item.predicted) ** 2);
  const totalActual = predictions.reduce((sum, item) => sum + item.actual, 0);
  const signedError = predictions.reduce((sum, item) => sum + item.predicted - item.actual, 0);
  const sampleCount = predictions.length;

  return {
    predictions,
    metrics: {
      sampleCount,
      mae: absoluteErrors.reduce((sum, value) => sum + value, 0) / sampleCount,
      rmse: Math.sqrt(squaredErrors.reduce((sum, value) => sum + value, 0) / sampleCount),
      wapePercent: totalActual > 0
        ? (absoluteErrors.reduce((sum, value) => sum + value, 0) / totalActual) * 100
        : null,
      bias: signedError / sampleCount,
    },
  };
}

/** Baseline simples e reproduzível para comparação com modelos mais complexos. */
export function movingAveragePredictor(windowSize = 4) {
  if (!Number.isInteger(windowSize) || windowSize < 1) {
    throw new Error("windowSize deve ser um inteiro positivo.");
  }
  return (history: readonly TimeSeriesPoint[]): number => {
    const window = history.slice(-windowSize);
    if (window.length === 0) throw new Error("Histórico vazio.");
    return window.reduce((sum, point) => sum + point.value, 0) / window.length;
  };
}
