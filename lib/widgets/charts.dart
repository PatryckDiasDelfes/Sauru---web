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
        last = Offset(n(), n()); path.moveTo(last.dx, last.dy); lastCtrl = last; cmd = 'L';
      case 'L':
        last = Offset(n(), n()); path.lineTo(last.dx, last.dy); lastCtrl = last;
      case 'C':
        final c1 = Offset(n(), n()), c2 = Offset(n(), n()); last = Offset(n(), n());
        path.cubicTo(c1.dx, c1.dy, c2.dx, c2.dy, last.dx, last.dy); lastCtrl = c2;
      case 'S':
        final c1 = last * 2 - lastCtrl; final c2 = Offset(n(), n()); last = Offset(n(), n());
        path.cubicTo(c1.dx, c1.dy, c2.dx, c2.dy, last.dx, last.dy); lastCtrl = c2;
      case 'Z':
        path.close();
    }
  }
  return path;
}

/// Pinta dentro de um viewBox fixo, esticado ao tamanho disponível (preserveAspectRatio=none).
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
  Paint stroke(Color c, double w) => Paint()..color = c..strokeWidth = w..style = PaintingStyle.stroke..strokeCap = StrokeCap.round;
  void dashedH(Canvas c, double y, double x0, double x1, Paint p, [double dash = 6, double gap = 5]) {
    for (var x = x0; x < x1; x += dash + gap) { c.drawLine(Offset(x, y), Offset(math.min(x + dash, x1), y), p); }
  }
  void dashedPath(Canvas c, Path path, Paint p, [double dash = 8, double gap = 5]) {
    for (final m in path.computeMetrics()) {
      for (var d = 0.0; d < m.length; d += dash + gap) { c.drawPath(m.extractPath(d, d + dash), p); }
    }
  }
}

class Sparkline extends StatelessWidget {
  final bool orange;
  const Sparkline({super.key, this.orange = false});
  @override
  Widget build(BuildContext context) => SizedBox(height: 42, width: double.infinity, child: CustomPaint(painter: _SparkPainter(orange ? C.orange : C.green2)));
}

class _SparkPainter extends ViewBoxPainter {
  final Color color;
  _SparkPainter(this.color) : super(const Size(120, 42));
  @override
  void paintBox(Canvas c) => c.drawPath(svgPath('M1 35 C15 31,19 32,29 24 S45 31,57 19 S72 21,82 13 S97 19,119 4'), stroke(color, 2.2));
  @override
  bool shouldRepaint(_) => false;
}

class CapacityChart extends StatelessWidget {
  final String disease;
  const CapacityChart({super.key, required this.disease});
  @override
  Widget build(BuildContext context) {
    final shift = disease == 'Dengue' ? 12.0 : disease == 'Trauma' ? -10.0 : 0.0;
    const label = TextStyle(fontSize: 11, color: C.muted);
    return Column(children: [
      SizedBox(
        height: 230,
        child: Row(children: [
          const Column(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [Text('400', style: label), Text('300', style: label), Text('200', style: label), Text('100', style: label)]),
          const SizedBox(width: 8),
          Expanded(child: TweenAnimationBuilder<double>(
            tween: Tween(end: shift), duration: const Duration(milliseconds: 400), curve: Curves.easeOut,
            builder: (_, s, __) => CustomPaint(size: Size.infinite, painter: _CapacityPainter(s)),
          )),
        ]),
      ),
      const SizedBox(height: 6),
      Padding(
        padding: const EdgeInsets.only(left: 30),
        child: Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
          for (final m in ['Mai', 'Jun', 'Jul', 'Ago', 'Set', 'Out', 'Nov']) Text(m, style: label),
        ]),
      ),
    ]);
  }
}

class _CapacityPainter extends ViewBoxPainter {
  final double s;
  _CapacityPainter(this.s) : super(const Size(660, 220));
  @override
  void paintBox(Canvas c) {
    for (final y in const <double>[20, 70, 120, 170, 220]) { c.drawLine(Offset(0, y), Offset(660, y), stroke(C.line, 1)); }
    dashedH(c, 122, 0, 660, stroke(const Color(0xFF8C9991), 1.5));
    c.drawPath(svgPath('M0 185 C60 180,90 166,135 171 S220 151,275 155 S355 132,410 138 S500 114,550 120 S620 105,660 110 L660 142 C610 137,590 148,545 150 S465 166,410 165 S330 183,275 180 S190 199,130 194 S50 207,0 204Z'),
        Paint()..color = C.orange.withValues(alpha: .07));
    final d = 'M0 ${178 - s} C55 ${170 - s},70 ${154 - s},125 ${160 - s} S210 ${135 - s},265 ${143 - s} S350 ${110 - s},405 ${120 - s} S490 ${86 - s},535 ${98 - s} S610 ${70 - s},660 ${78 - s}';
    c.drawPath(svgPath(d), stroke(C.orange, 3));
    c.drawCircle(Offset(535, 98 - s), 7, Paint()..color = Colors.white);
    c.drawCircle(Offset(535, 98 - s), 5, Paint()..color = C.orange);
  }
  @override
  bool shouldRepaint(_CapacityPainter o) => o.s != s;
}

class ForecastChart extends StatelessWidget {
  final String horizon;
  const ForecastChart({super.key, required this.horizon});
  @override
  Widget build(BuildContext context) => Column(children: [
        SizedBox(height: 320, width: double.infinity, child: CustomPaint(painter: _ForecastPainter(horizon))),
        const SizedBox(height: 12),
        Wrap(spacing: 18, runSpacing: 8, children: [
          _legend(const Color(0xFF203D30), 'Observado'),
          _legend(C.orange, 'Projeção'),
          _legend(C.orange.withValues(alpha: .25), 'Intervalo de incerteza', box: true),
          _legend(const Color(0xFF769082), 'Capacidade'),
        ]),
      ]);

  static Widget _legend(Color c, String t, {bool box = false}) => Row(mainAxisSize: MainAxisSize.min, children: [
        Container(width: box ? 14 : 18, height: box ? 10 : 3, decoration: BoxDecoration(color: c, borderRadius: BorderRadius.circular(2))),
        const SizedBox(width: 6),
        Text(t, style: const TextStyle(fontSize: 12, color: C.muted)),
      ]);
}

class _ForecastPainter extends ViewBoxPainter {
  final String horizon;
  _ForecastPainter(this.horizon) : super(const Size(900, 330));
  @override
  void paintBox(Canvas c) {
    for (final y in const <double>[35, 95, 155, 215, 275]) { c.drawLine(Offset(0, y), Offset(900, y), stroke(C.line, 1)); }
    c.drawRect(const Rect.fromLTWH(570, 20, 330, 275), Paint()..color = C.cream);
    c.drawPath(svgPath('M570 145 C630 102,670 75,720 88 S805 58,900 76 L900 207 C820 184,770 198,720 174 S630 188,570 202Z'), Paint()..color = C.orange.withValues(alpha: .1));
    c.drawPath(svgPath('M0 245 C70 230,110 248,170 214 S270 184,330 202 S440 140,505 164 S545 137,570 145'), stroke(C.green, 3));
    dashedPath(c, svgPath('M570 145 C630 130,665 113,720 127 S805 101,900 118'), stroke(C.orange, 3));
    dashedH(c, 175, 0, 900, stroke(const Color(0xFF769082), 2), 7, 6);
    c.drawLine(const Offset(570, 20), const Offset(570, 295), stroke(const Color(0xFFC5BFB5), 1));
    c.drawCircle(const Offset(720, 127), 8, Paint()..color = Colors.white);
    c.drawCircle(const Offset(720, 127), 6, Paint()..color = C.orange);
    _text(c, 'PROJEÇÃO • ${horizon.toUpperCase()}', const Offset(590, 34), const TextStyle(color: C.muted, fontSize: 12));
    _text(c, 'Pico: 342', const Offset(730, 100), const TextStyle(color: Color(0xFF9B4113), fontSize: 12, fontWeight: FontWeight.w700));
  }
  void _text(Canvas c, String t, Offset o, TextStyle s) => (TextPainter(text: TextSpan(text: t, style: s), textDirection: TextDirection.ltr)..layout()).paint(c, o);
  @override
  bool shouldRepaint(_ForecastPainter o) => o.horizon != horizon;
}

/// Mapa estilizado de SC com regiões clicáveis.
class HealthMap extends StatelessWidget {
  final String selected;
  final ValueChanged<String> onSelect;
  final bool large;
  const HealthMap({super.key, required this.selected, required this.onSelect, this.large = false});

  static final shapes = {
    'Chapecó': 'M35 132 L105 70 L190 78 L205 142 L143 183 L69 174Z',
    'Lages': 'M205 142 L290 111 L360 146 L337 213 L255 232 L143 183Z',
    'Joinville': 'M290 40 L393 31 L445 69 L390 120 L290 111Z',
    'Blumenau': 'M290 111 L390 120 L415 175 L337 213 L360 146Z',
    'Florianópolis': 'M337 213 L415 175 L450 236 L400 270 L330 260Z',
    'Criciúma': 'M255 232 L337 213 L330 260 L285 302 L215 278Z',
  };
  static const labels = {
    'Chapecó': Offset(112, 131), 'Lages': Offset(270, 180), 'Joinville': Offset(365, 72),
    'Blumenau': Offset(370, 152), 'Florianópolis': Offset(392, 230), 'Criciúma': Offset(285, 265),
  };
  static final _paths = {for (final e in shapes.entries) e.key: svgPath(e.value)};

  @override
  Widget build(BuildContext context) => AspectRatio(
        aspectRatio: 490 / 330,
        child: LayoutBuilder(builder: (context, c) {
          final scale = c.maxWidth / 490;
          return GestureDetector(
            onTapUp: (d) {
              final p = d.localPosition / scale;
              for (final e in _paths.entries) {
                if (e.value.contains(p)) { onSelect(e.key); return; }
              }
            },
            child: MouseRegion(cursor: SystemMouseCursors.click, child: CustomPaint(size: Size.infinite, painter: _MapPainter(selected, large))),
          );
        }),
      );
}

class _MapPainter extends CustomPainter {
  final String selected;
  final bool large;
  _MapPainter(this.selected, this.large);
  @override
  void paint(Canvas canvas, Size size) {
    final k = size.width / 490;
    canvas.scale(k, k);
    final outline = svgPath('M31 127 98 66 183 67 263 29 391 20 458 65 399 124 466 233 410 282 330 279 285 315 207 287 181 213 59 184Z'
        .replaceFirst('M31 127 ', 'M31 127 L'));
    canvas.drawPath(outline, Paint()..color = const Color(0xFFE7E4DB));
    canvas.drawPath(outline, Paint()..color = const Color(0xFFD3D0C8)..style = PaintingStyle.stroke..strokeWidth = 3);
    for (final e in HealthMap._paths.entries) {
      final active = e.key == selected;
      canvas.drawPath(e.value, Paint()..color = active ? C.green : cityByName(e.key).color.withValues(alpha: .8));
      canvas.drawPath(e.value, Paint()..color = C.bg..style = PaintingStyle.stroke..strokeWidth = 4..strokeJoin = StrokeJoin.round);
    }
    if (large) {
      for (final e in HealthMap.labels.entries) {
        canvas.drawCircle(e.value, 4, Paint()..color = Colors.white);
        final tp = TextPainter(
          text: TextSpan(text: e.key, style: const TextStyle(color: Colors.white, fontSize: 12, fontWeight: FontWeight.w700, shadows: [Shadow(blurRadius: 3, color: Colors.black45)])),
          textDirection: TextDirection.ltr,
        )..layout();
        tp.paint(canvas, e.value + Offset(8, -tp.height / 2));
      }
    }
  }
  @override
  bool shouldRepaint(_MapPainter o) => o.selected != selected || o.large != large;
}

/// Anel de pressão (equivalente ao conic-gradient do CSS).
class PressureRing extends StatelessWidget {
  final int score;
  const PressureRing(this.score, {super.key});
  @override
  Widget build(BuildContext context) => SizedBox(
        width: 140, height: 140,
        child: Stack(alignment: Alignment.center, children: [
          SizedBox.expand(child: TweenAnimationBuilder<double>(
            tween: Tween(end: score / 100), duration: const Duration(milliseconds: 600),
            builder: (_, v, __) => CircularProgressIndicator(value: v, strokeWidth: 12, backgroundColor: C.line, color: C.orange, strokeCap: StrokeCap.round),
          )),
          Column(mainAxisSize: MainAxisSize.min, children: [
            Text('$score', style: const TextStyle(fontSize: 36, fontWeight: FontWeight.w800)),
            const Text('PRESSÃO', style: TextStyle(fontSize: 10, letterSpacing: 1.2, color: C.muted)),
          ]),
        ]),
      );
}
