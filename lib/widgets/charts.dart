import 'dart:math' as math;
import 'package:flutter/material.dart';
import '../data.dart';
import '../theme.dart';

/// Converte um path SVG simples (M, L, C, S, Z, coordenadas absolutas) em Path.
Path svgPath(String d) {
  final path = Path();
  final tokens = RegExp(r'[MLCSZmlcsz]|-?\d*\.?\d+').allMatches(d).map((m) => m.group(0)!).toList();
  var i = 0;
  String cmd = 'M';
  Offset last = Offset.zero, lastCtrl = Offset.zero;
  double n() => double.parse(tokens[i++]);
  while (i < tokens.length) {
    if (RegExp(r'[A-Za-z]').hasMatch(tokens[i])) cmd = tokens[i++].toUpperCase();
    switch (cmd) {
      case 'M':
        last = Offset(n(), n());
        path.moveTo(last.dx, last.dy);
        lastCtrl = last;
        cmd = 'L';
      case 'L':
        last = Offset(n(), n());
        path.lineTo(last.dx, last.dy);
        lastCtrl = last;
      case 'C':
        final c1 = Offset(n(), n()), c2 = Offset(n(), n());
        last = Offset(n(), n());
        path.cubicTo(c1.dx, c1.dy, c2.dx, c2.dy, last.dx, last.dy);
        lastCtrl = c2;
      case 'S':
        final c1 = last * 2 - lastCtrl;
        final c2 = Offset(n(), n());
        last = Offset(n(), n());
        path.cubicTo(c1.dx, c1.dy, c2.dx, c2.dy, last.dx, last.dy);
        lastCtrl = c2;
      case 'Z':
        path.close();
    }
  }
  return path;
}

/// Pinta dentro de um viewBox fixo, esticado ao tamanho disponível.
abstract class ViewBoxPainter extends CustomPainter {
  final Size viewBox;
  ViewBoxPainter(this.viewBox);
  void paintBox(Canvas canvas);
  @override
  void paint(Canvas canvas, Size size) {
    canvas.save();
    canvas.scale(size.width / viewBox.width, size.height / viewBox.height);
    paintBox(canvas);
    canvas.restore();
  }

  Paint stroke(Color c, double w) => Paint()
    ..color = c
    ..strokeWidth = w
    ..style = PaintingStyle.stroke
    ..strokeCap = StrokeCap.round;

  void dashedH(Canvas c, double y, double x0, double x1, Paint p, [double dash = 6, double gap = 5]) {
    for (var x = x0; x < x1; x += dash + gap) {
      c.drawLine(Offset(x, y), Offset(math.min(x + dash, x1), y), p);
    }
  }

  void dashedPath(Canvas c, Path path, Paint p, [double dash = 8, double gap = 5]) {
    for (final m in path.computeMetrics()) {
      for (var d = 0.0; d < m.length; d += dash + gap) {
        c.drawPath(m.extractPath(d, math.min(d + dash, m.length)), p);
      }
    }
  }
}

class Sparkline extends StatelessWidget {
  final Color color;
  const Sparkline({super.key, this.color = C.green2});
  @override
  Widget build(BuildContext context) =>
      SizedBox(height: 36, width: double.infinity, child: CustomPaint(painter: _SparkPainter(color)));
}

class _SparkPainter extends ViewBoxPainter {
  final Color color;
  _SparkPainter(this.color) : super(const Size(120, 42));
  @override
  void paintBox(Canvas c) => c.drawPath(
        svgPath('M1 35 C15 31,19 32,29 24 S45 31,57 19 S72 21,82 13 S97 19,119 4'),
        stroke(color, 2.2),
      );
  @override
  bool shouldRepaint(_SparkPainter oldDelegate) => oldDelegate.color != color;
}

/// Série histórica de ocupação regional estimada com linha de corte crítica de 85%.
class CapacityChart extends StatelessWidget {
  final List<CapacitySeriesPoint> series;
  const CapacityChart({super.key, required this.series});

  @override
  Widget build(BuildContext context) {
    if (!series.any((point) => point.hasOccupancyData)) {
      return const SizedBox(
        height: 200,
        child: Center(child: Text('Sem histórico de ocupação para este recorte.', style: TextStyle(color: C.muted))),
      );
    }
    const labelStyle = TextStyle(fontSize: 11, color: C.muted);
    return Column(children: [
      SizedBox(
        height: 220,
        child: Row(children: [
          const Column(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Text('100%', style: labelStyle),
              Text('85%', style: TextStyle(fontSize: 11, color: C.statusCritical, fontWeight: FontWeight.w700)),
              Text('50%', style: labelStyle),
              Text('0%', style: labelStyle),
            ],
          ),
          const SizedBox(width: 8),
          Expanded(
            child: CustomPaint(size: Size.infinite, painter: _CapacityPainter(series)),
          ),
        ]),
      ),
      const SizedBox(height: 8),
      LayoutBuilder(builder: (context, c) {
        final compact = c.maxWidth < 400;
        return Padding(
          padding: const EdgeInsets.only(left: 36),
          child: Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              for (final p in series)
                Flexible(
                  child: Tooltip(
                    message: '${p.label} · ${fmtOccupancy(p.hasOccupancyData ? p.occupancyRate : null)}',
                    child: Text(
                      compact ? p.label.split('/').first : p.label,
                      overflow: TextOverflow.ellipsis,
                      style: labelStyle,
                    ),
                  ),
                ),
            ],
          ),
        );
      }),
    ]);
  }
}

class _CapacityPainter extends CustomPainter {
  final List<CapacitySeriesPoint> series;
  _CapacityPainter(this.series);

  Paint _stroke(Color c, double w) => Paint()
    ..color = c
    ..strokeWidth = w
    ..style = PaintingStyle.stroke
    ..strokeCap = StrokeCap.round;

  void _dashedH(Canvas c, double y, double x0, double x1, Paint p, [double dash = 6, double gap = 5]) {
    for (var x = x0; x < x1; x += dash + gap) {
      c.drawLine(Offset(x, y), Offset(math.min(x + dash, x1), y), p);
    }
  }

  @override
  void paint(Canvas c, Size size) {
    final w = size.width;
    final h = size.height;
    final top = 16.0;
    final bottom = h - 16.0;
    final plotH = math.max(1.0, bottom - top);

    double yForRate(double rate) => bottom - (rate.clamp(0.0, 100.0) / 100.0) * plotH;

    for (var i = 0; i <= 4; i++) {
      final y = top + (plotH * i / 4.0);
      c.drawLine(Offset(0, y), Offset(w, y), _stroke(C.line, 1));
    }

    // Linha de corte crítica RN-04 (85%)
    _dashedH(c, yForRate(85.0), 0, w, _stroke(C.statusCritical.withValues(alpha: .75), 1.6));

    // Linha de atenção RN-04 (75%)
    _dashedH(c, yForRate(75.0), 0, w, _stroke(C.statusAttention.withValues(alpha: .55), 1.2));

    final count = series.length;
    final padX = 12.0;
    final usableW = math.max(1.0, w - padX * 2);
    final segment = <Offset>[];
    final points = <Offset, double>{};

    void drawSegment() {
      if (segment.length < 2) return;
      final area = Path()..moveTo(segment.first.dx, bottom);
      for (final p in segment) {
        area.lineTo(p.dx, p.dy);
      }
      area
        ..lineTo(segment.last.dx, bottom)
        ..close();
      c.drawPath(area, Paint()..color = C.orange.withValues(alpha: .08));

      final line = Path()..moveTo(segment.first.dx, segment.first.dy);
      for (final p in segment.skip(1)) {
        line.lineTo(p.dx, p.dy);
      }
      c.drawPath(line, _stroke(C.orange, 2.6));
    }

    for (var i = 0; i < count; i++) {
      final point = series[i];
      if (!point.hasOccupancyData) {
        drawSegment();
        segment.clear();
        continue;
      }
      final x = count == 1 ? w / 2 : padX + (i / (count - 1)) * usableW;
      final pos = Offset(x, yForRate(point.occupancyRate));
      segment.add(pos);
      points[pos] = point.occupancyRate;
    }
    drawSegment();

    for (final point in points.entries) {
      c.drawCircle(point.key, 5.5, Paint()..color = Colors.white);
      c.drawCircle(point.key, 3.8, Paint()..color = occupancyStatusColor(point.value));
    }
  }

  @override
  bool shouldRepaint(_CapacityPainter oldDelegate) => oldDelegate.series != series;
}

/// Gráfico de série observada + projeção para os próximos 7 dias (RN-05).
class ForecastChart extends StatelessWidget {
  final List<ForecastPoint> observed;
  final List<ForecastPoint> projected;

  const ForecastChart({super.key, required this.observed, required this.projected});

  String _compactLabel(String raw) {
    final slash = raw.indexOf('/');
    if (slash > 0) return raw.substring(0, slash);
    return raw;
  }

  @override
  Widget build(BuildContext context) {
    final all = [...observed, ...projected];
    if (all.isEmpty) {
      return const SizedBox(
        height: 220,
        child: Center(child: Text('Sem pontos suficientes para exibir a série preditiva.', style: TextStyle(color: C.muted))),
      );
    }
    return LayoutBuilder(builder: (context, c) {
      final narrow = c.maxWidth < 460;
      final labelStyle = TextStyle(fontSize: narrow ? 10 : 11, color: C.muted);
      final showEvery = narrow && all.length > 7 ? 2 : 1;

      return Column(children: [
        SizedBox(
          height: narrow ? 220 : 260,
          width: double.infinity,
          child: CustomPaint(painter: _ForecastPainter(observed, projected)),
        ),
        const SizedBox(height: 8),
        Row(
          mainAxisAlignment: MainAxisAlignment.spaceBetween,
          children: [
            for (var i = 0; i < all.length; i++)
              if (i == 0 || i == all.length - 1 || i == observed.length || i % showEvery == 0)
                Flexible(
                  child: Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 2),
                    child: Text(
                      narrow ? _compactLabel(all[i].label) : all[i].label,
                      overflow: TextOverflow.ellipsis,
                      style: labelStyle,
                    ),
                  ),
                ),
          ],
        ),
        const SizedBox(height: 12),
        Wrap(spacing: 16, runSpacing: 8, children: [
          _legend(C.green, 'Observado (SIH/SUS)'),
          _legend(C.orange, 'Projeção (Simulado)'),
          _legend(C.orange.withValues(alpha: .22), 'Intervalo de incerteza', box: true),
        ]),
      ]);
    });
  }

  static Widget _legend(Color c, String t, {bool box = false}) => Row(mainAxisSize: MainAxisSize.min, children: [
        Container(width: box ? 14 : 18, height: box ? 10 : 3, decoration: BoxDecoration(color: c, borderRadius: BorderRadius.circular(2))),
        const SizedBox(width: 6),
        Text(t, style: const TextStyle(fontSize: 12, color: C.muted)),
      ]);
}

class _ForecastPainter extends CustomPainter {
  final List<ForecastPoint> observed;
  final List<ForecastPoint> projected;

  _ForecastPainter(this.observed, this.projected);

  Paint _stroke(Color c, double w) => Paint()
    ..color = c
    ..strokeWidth = w
    ..style = PaintingStyle.stroke
    ..strokeCap = StrokeCap.round;

  void _dashedPath(Canvas c, Path path, Paint p, [double dash = 7, double gap = 5]) {
    for (final m in path.computeMetrics()) {
      for (var d = 0.0; d < m.length; d += dash + gap) {
        c.drawPath(m.extractPath(d, math.min(d + dash, m.length)), p);
      }
    }
  }

  @override
  void paint(Canvas c, Size size) {
    final w = size.width;
    final h = size.height;
    final top = 18.0;
    final bottom = h - 18.0;
    final plotH = math.max(1.0, bottom - top);

    for (var i = 0; i <= 4; i++) {
      final y = top + (plotH * i / 4.0);
      c.drawLine(Offset(0, y), Offset(w, y), _stroke(C.line, 1));
    }

    final all = [...observed, ...projected];
    if (all.isEmpty) return;

    var maxVal = 1.0;
    for (final p in all) {
      maxVal = math.max(maxVal, math.max(p.value, p.max));
    }
    maxVal *= 1.15;

    final padX = 12.0;
    final usableW = math.max(1.0, w - padX * 2);
    double yFor(double v) => bottom - (v.clamp(0.0, maxVal) / maxVal) * plotH;
    double xFor(int idx) => all.length == 1 ? w / 2 : padX + (idx / (all.length - 1)) * usableW;

    final splitIndex = observed.isNotEmpty ? observed.length - 1 : 0;
    final splitX = xFor(splitIndex);

    if (projected.isNotEmpty) {
      c.drawRect(Rect.fromLTWH(splitX, top - 4, math.max(0, w - splitX), plotH + 8), Paint()..color = C.cream);
      c.drawLine(Offset(splitX, top - 4), Offset(splitX, bottom + 4), _stroke(const Color(0xFFC5BFB5), 1.2));
    }

    if (observed.isNotEmpty) {
      final obsPath = Path()..moveTo(xFor(0), yFor(observed.first.value));
      for (var i = 1; i < observed.length; i++) {
        obsPath.lineTo(xFor(i), yFor(observed[i].value));
      }
      c.drawPath(obsPath, _stroke(C.green, 2.6));
      for (var i = 0; i < observed.length; i++) {
        final pt = Offset(xFor(i), yFor(observed[i].value));
        c.drawCircle(pt, 4.8, Paint()..color = Colors.white);
        c.drawCircle(pt, 3.3, Paint()..color = C.green);
      }
    }

    if (projected.isNotEmpty) {
      final startIdx = observed.isNotEmpty ? observed.length - 1 : 0;
      final startVal = observed.isNotEmpty ? observed.last.value : projected.first.value;

      final band = Path()..moveTo(xFor(startIdx), yFor(startVal));
      for (var i = 0; i < projected.length; i++) {
        final idx = observed.length + i;
        band.lineTo(xFor(idx), yFor(projected[i].max));
      }
      for (var i = projected.length - 1; i >= 0; i--) {
        final idx = observed.length + i;
        band.lineTo(xFor(idx), yFor(projected[i].min));
      }
      band.close();
      c.drawPath(band, Paint()..color = C.orange.withValues(alpha: .14));

      final projPath = Path()..moveTo(xFor(startIdx), yFor(startVal));
      for (var i = 0; i < projected.length; i++) {
        final idx = observed.length + i;
        projPath.lineTo(xFor(idx), yFor(projected[i].value));
      }
      _dashedPath(c, projPath, _stroke(C.orange, 2.6));

      for (var i = 0; i < projected.length; i++) {
        final idx = observed.length + i;
        final pt = Offset(xFor(idx), yFor(projected[i].value));
        c.drawCircle(pt, 5.2, Paint()..color = Colors.white);
        c.drawCircle(pt, 3.6, Paint()..color = C.orange);
      }
    }
  }

  @override
  bool shouldRepaint(_ForecastPainter oldDelegate) =>
      oldDelegate.observed != observed || oldDelegate.projected != projected;
}

/// Mapa estilizado de SC reaproveitando os 6 polígonos SVG originais coloridos com o status real da API.
class HealthMap extends StatelessWidget {
  final List<MacroTerritoryStatus> territories;
  final String? selectedHub;
  final ValueChanged<String> onSelectHub;
  final bool large;
  final bool showLabels;

  const HealthMap({
    super.key,
    required this.territories,
    required this.selectedHub,
    required this.onSelectHub,
    this.large = false,
    this.showLabels = true,
  });

  static final shapes = {
    'Chapecó': 'M35 132 L105 70 L190 78 L205 142 L143 183 L69 174Z',
    'Lages': 'M205 142 L290 111 L360 146 L337 213 L255 232 L143 183Z',
    'Joinville': 'M290 40 L393 31 L445 69 L390 120 L290 111Z',
    'Blumenau': 'M290 111 L390 120 L415 175 L337 213 L360 146Z',
    'Florianópolis': 'M337 213 L415 175 L450 236 L400 270 L330 260Z',
    'Criciúma': 'M255 232 L337 213 L330 260 L285 302 L215 278Z',
  };

  static const labels = {
    'Chapecó': Offset(112, 131),
    'Lages': Offset(270, 180),
    'Joinville': Offset(365, 72),
    'Blumenau': Offset(370, 152),
    'Florianópolis': Offset(392, 230),
    'Criciúma': Offset(285, 265),
  };

  static final _paths = {for (final e in shapes.entries) e.key: svgPath(e.value)};

  @override
  Widget build(BuildContext context) {
    final byHub = {for (final t in territories) t.hub: t};
    return AspectRatio(
      aspectRatio: 490 / 330,
      child: LayoutBuilder(builder: (context, c) {
        final scale = c.maxWidth / 490;
        return GestureDetector(
          onTapUp: (d) {
            final p = d.localPosition / scale;
            for (final e in _paths.entries) {
              if (e.value.contains(p)) {
                onSelectHub(e.key);
                return;
              }
            }
          },
          child: MouseRegion(
            cursor: SystemMouseCursors.click,
            child: CustomPaint(
              size: Size.infinite,
              painter: _MapPainter(byHub, selectedHub, large, showLabels),
            ),
          ),
        );
      }),
    );
  }
}

class _MapPainter extends CustomPainter {
  final Map<String, MacroTerritoryStatus> byHub;
  final String? selectedHub;
  final bool large;
  final bool showLabels;

  _MapPainter(this.byHub, this.selectedHub, this.large, this.showLabels);

  @override
  void paint(Canvas canvas, Size size) {
    final k = size.width / 490;
    canvas.scale(k, k);
    final outline = svgPath(
      'M31 127 98 66 183 67 263 29 391 20 458 65 399 124 466 233 410 282 330 279 285 315 207 287 181 213 59 184Z'
          .replaceFirst('M31 127 ', 'M31 127 L'),
    );
    canvas.drawPath(outline, Paint()..color = const Color(0xFFE7E4DB));
    canvas.drawPath(
      outline,
      Paint()
        ..color = const Color(0xFFD3D0C8)
        ..style = PaintingStyle.stroke
        ..strokeWidth = 3,
    );

    for (final e in HealthMap._paths.entries) {
      final active = e.key == selectedHub;
      final territory = byHub[e.key];
      final baseColor = occupancyStatusColor(territory?.estimatedRate);
      canvas.drawPath(
        e.value,
        Paint()..color = active ? baseColor : baseColor.withValues(alpha: .78),
      );
      canvas.drawPath(
        e.value,
        Paint()
          ..color = active ? C.green : C.bg
          ..style = PaintingStyle.stroke
          ..strokeWidth = active ? 4.5 : 3.5
          ..strokeJoin = StrokeJoin.round,
      );
    }

    if (showLabels || large) {
      for (final e in HealthMap.labels.entries) {
        final active = e.key == selectedHub;
        final territory = byHub[e.key];
        final rate = territory?.estimatedRate;
        final rateLabel = large ? (rate == null ? ' —' : ' ${fmtPercent(rate)}') : '';
        final tp = TextPainter(
          text: TextSpan(
            text: '${e.key}$rateLabel',
            style: TextStyle(
              color: Colors.white,
              fontSize: large ? 11 : 11.5,
              fontWeight: FontWeight.w700,
            ),
          ),
          textDirection: TextDirection.ltr,
        )..layout();

        const padH = 6.0;
        const padV = 3.0;
        final pillW = tp.width + padH * 2;
        final pillH = tp.height + padV * 2;
        final dx = (e.value.dx - pillW / 2).clamp(6.0, 484.0 - pillW);
        final dy = (e.value.dy - pillH / 2).clamp(6.0, 324.0 - pillH);

        final rect = RRect.fromRectAndRadius(
          Rect.fromLTWH(dx, dy, pillW, pillH),
          const Radius.circular(8),
        );
        canvas.drawRRect(
          rect,
          Paint()..color = active ? C.green : const Color(0xCC1C2620),
        );
        if (active) {
          canvas.drawRRect(
            rect,
            Paint()
              ..color = Colors.white.withValues(alpha: .85)
              ..style = PaintingStyle.stroke
              ..strokeWidth = 1.2,
          );
        }
        tp.paint(canvas, Offset(dx + padH, dy + padV));
      }
    }
  }

  @override
  bool shouldRepaint(_MapPainter oldDelegate) =>
      oldDelegate.selectedHub != selectedHub ||
      oldDelegate.large != large ||
      oldDelegate.showLabels != showLabels ||
      oldDelegate.byHub != byHub;
}

/// Anel de ocupação colorido conforme faixas RN-04.
class PressureRing extends StatelessWidget {
  final double? occupancyRate;
  const PressureRing(this.occupancyRate, {super.key});
  @override
  Widget build(BuildContext context) {
    final rate = occupancyRate;
    final color = occupancyStatusColor(rate);
    return SizedBox(
      width: 144,
      height: 144,
      child: Stack(alignment: Alignment.center, children: [
        SizedBox.expand(
          child: TweenAnimationBuilder<double>(
            tween: Tween(end: ((rate ?? 0) / 100.0).clamp(0.0, 1.0).toDouble()),
            duration: const Duration(milliseconds: 450),
            builder: (_, v, __) => CircularProgressIndicator(
              value: v,
              strokeWidth: 12,
              backgroundColor: C.line,
              color: color,
              strokeCap: StrokeCap.round,
            ),
          ),
        ),
        Column(mainAxisSize: MainAxisSize.min, children: [
          Text(
            fmtOccupancy(rate),
            style: TextStyle(fontSize: rate == null ? 18 : 26, fontWeight: FontWeight.w800, color: color),
          ),
          const Text('OCUPAÇÃO ESTIMADA', style: TextStyle(fontSize: 10, color: C.muted)),
        ]),
      ]),
    );
  }
}

/// Comparativo Antes vs. Depois com linha de corte explícita de 85% (RN-04 & RN-08).
class BeforeAfterComparisonChart extends StatelessWidget {
  final TransferSimulation simulation;
  const BeforeAfterComparisonChart({super.key, required this.simulation});

  @override
  Widget build(BuildContext context) {
    final window = simulation.projectedWindow;
    final scale = [
      simulation.originPressureBefore,
      simulation.originPressureAfter,
      simulation.destinationPressureBefore,
      simulation.destinationPressureAfter,
    ].whereType<double>().fold(100.0, (current, rate) => math.max(current, rate));
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Wrap(
        spacing: 10,
        runSpacing: 6,
        alignment: WrapAlignment.spaceBetween,
        crossAxisAlignment: WrapCrossAlignment.center,
        children: [
          const Text('Comparativo Antes vs. Depois', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
            decoration: BoxDecoration(
              color: C.statusCritical.withValues(alpha: .12),
              borderRadius: BorderRadius.circular(12),
            ),
            child: const Text(
              'Linha de corte: 85%',
              style: TextStyle(fontSize: 11, fontWeight: FontWeight.w700, color: C.statusCritical),
            ),
          ),
        ],
      ),
      const SizedBox(height: 14),
      _MunicipalityComparisonBlock(
        title: 'Origem · ${simulation.originName}',
        before: simulation.originBefore,
        after: simulation.originAfter,
        projectedBefore: window?.originBefore,
        projectedAfter: window?.originAfter,
        scale: scale,
      ),
      const SizedBox(height: 16),
      _MunicipalityComparisonBlock(
        title: 'Destino · ${simulation.destinationName}',
        before: simulation.destinationBefore,
        after: simulation.destinationAfter,
        projectedBefore: window?.destinationBefore,
        projectedAfter: window?.destinationAfter,
        scale: scale,
      ),
    ]);
  }
}

class _MunicipalityComparisonBlock extends StatelessWidget {
  final String title;
  final BedOccupancyIndicator before;
  final BedOccupancyIndicator after;
  final BedDayForecast? projectedBefore;
  final BedDayForecast? projectedAfter;
  final double scale;

  const _MunicipalityComparisonBlock({
    required this.title,
    required this.before,
    required this.after,
    required this.projectedBefore,
    required this.projectedAfter,
    required this.scale,
  });

  @override
  Widget build(BuildContext context) {
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
      const SizedBox(height: 8),
      _ThresholdBarRow(label: 'Antes', indicator: before, projection: projectedBefore, scale: scale),
      const SizedBox(height: 8),
      _ThresholdBarRow(label: 'Depois', indicator: after, projection: projectedAfter, scale: scale),
    ]);
  }
}

class _ThresholdBarRow extends StatelessWidget {
  final String label;
  final BedOccupancyIndicator indicator;
  final BedDayForecast? projection;
  final double scale;

  const _ThresholdBarRow({
    required this.label,
    required this.indicator,
    required this.projection,
    required this.scale,
  });

  @override
  Widget build(BuildContext context) {
    final projected = projection;
    final rate = projected?.pressurePercent ?? indicator.estimatedRate;
    final fillColor = occupancyStatusColor(rate);
    final fraction = ((rate ?? 0) / scale).clamp(0.0, 1.0).toDouble();
    final detail = projected != null
        ? '${fmtProjectedPressure(rate)}\n${fmtInt(projected.demandBedDays)}/${fmtInt(projected.capacityBedDays)} leitos-dia'
        : indicator.hasOccupancyData
            ? '${fmtOccupancy(rate)} (${indicator.occupiedBeds}/${indicator.totalBeds})'
            : OccupancyStatuses.noData;
    return Row(children: [
      SizedBox(
        width: 52,
        child: Text(label, style: const TextStyle(fontSize: 12, color: C.muted, fontWeight: FontWeight.w600)),
      ),
      Expanded(
        child: LayoutBuilder(builder: (context, c) {
          final width = c.maxWidth;
          final cutoffX = width * 85 / scale;
          return SizedBox(
            height: 22,
            child: Stack(clipBehavior: Clip.none, children: [
              Positioned.fill(
                top: 4,
                bottom: 4,
                child: Container(
                  decoration: BoxDecoration(color: C.line, borderRadius: BorderRadius.circular(6)),
                ),
              ),
              Positioned(
                left: 0,
                top: 4,
                bottom: 4,
                width: width * fraction,
                child: Container(
                  decoration: BoxDecoration(color: fillColor, borderRadius: BorderRadius.circular(6)),
                ),
              ),
              Positioned(
                left: (cutoffX - 1).clamp(0.0, math.max(0.0, width - 2)).toDouble(),
                top: 0,
                bottom: 0,
                child: Container(width: 2, color: C.statusCritical),
              ),
            ]),
          );
        }),
      ),
      const SizedBox(width: 10),
      SizedBox(
        width: 112,
        child: Text(
          detail,
          textAlign: TextAlign.right,
          style: TextStyle(fontSize: 12, fontWeight: FontWeight.w700, color: fillColor),
        ),
      ),
    ]);
  }
}
