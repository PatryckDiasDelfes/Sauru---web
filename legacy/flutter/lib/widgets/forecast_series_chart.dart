import 'package:flutter/material.dart';

import '../application/forecasting/forecast_service.dart';
import '../theme.dart';

class ForecastSeriesChart extends StatelessWidget {
  const ForecastSeriesChart({super.key, required this.result});

  final ForecastResult result;

  @override
  Widget build(BuildContext context) {
    return Column(
      children: [
        SizedBox(
          height: 270,
          width: double.infinity,
          child: CustomPaint(painter: _ForecastSeriesPainter(result)),
        ),
        const SizedBox(height: 12),
        const Wrap(
          spacing: 18,
          runSpacing: 8,
          children: [
            _Legend(color: C.green, label: 'Demanda atual'),
            _Legend(color: C.orange, label: 'Projeção'),
            _Legend(color: Color(0xFFFFD8C2), label: 'Faixa ilustrativa'),
            _Legend(color: C.sage2, label: 'Capacidade informada'),
          ],
        ),
      ],
    );
  }
}

class _Legend extends StatelessWidget {
  const _Legend({required this.color, required this.label});
  final Color color;
  final String label;

  @override
  Widget build(BuildContext context) => Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(width: 14, height: 8, decoration: BoxDecoration(color: color, borderRadius: BorderRadius.circular(2))),
          const SizedBox(width: 6),
          Text(label, style: const TextStyle(fontSize: 12, color: C.muted)),
        ],
      );
}

class _ForecastSeriesPainter extends CustomPainter {
  _ForecastSeriesPainter(this.result);
  final ForecastResult result;

  @override
  void paint(Canvas canvas, Size size) {
    if (result.points.isEmpty || size.isEmpty) return;

    const left = 42.0;
    const right = 12.0;
    const top = 16.0;
    const bottom = 30.0;
    final plotWidth = size.width - left - right;
    final plotHeight = size.height - top - bottom;
    final maxValue = [
      result.capacity.toDouble(),
      ...result.points.map((point) => point.upperBound),
      result.currentDemand.toDouble(),
    ].reduce((a, b) => a > b ? a : b) * 1.12;
    final safeMax = maxValue <= 0 ? 1.0 : maxValue;

    Offset point(double index, double value) => Offset(
          left + (index / result.points.length) * plotWidth,
          top + plotHeight - (value / safeMax) * plotHeight,
        );

    final gridPaint = Paint()..color = C.line..strokeWidth = 1;
    final labelStyle = const TextStyle(color: C.muted, fontSize: 10);
    for (var i = 0; i <= 4; i++) {
      final y = top + plotHeight * i / 4;
      canvas.drawLine(Offset(left, y), Offset(size.width - right, y), gridPaint);
      final value = (safeMax * (4 - i) / 4).round().toString();
      _drawText(canvas, value, Offset(2, y - 6), labelStyle);
    }

    final capacityY = point(0, result.capacity.toDouble()).dy;
    final capacityPaint = Paint()..color = C.sage2..strokeWidth = 1.8;
    canvas.drawLine(Offset(left, capacityY), Offset(size.width - right, capacityY), capacityPaint);

    final expected = <Offset>[point(0, result.currentDemand.toDouble())];
    final lower = <Offset>[point(0, result.currentDemand.toDouble())];
    final upper = <Offset>[point(0, result.currentDemand.toDouble())];
    for (var i = 0; i < result.points.length; i++) {
      expected.add(point(i + 1, result.points[i].expected));
      lower.add(point(i + 1, result.points[i].lowerBound));
      upper.add(point(i + 1, result.points[i].upperBound));
    }

    final band = Path()..moveTo(upper.first.dx, upper.first.dy);
    for (final p in upper.skip(1)) {
      band.lineTo(p.dx, p.dy);
    }
    for (final p in lower.reversed) {
      band.lineTo(p.dx, p.dy);
    }
    band.close();
    canvas.drawPath(band, Paint()..color = C.orange.withValues(alpha: .13));

    final line = Path()..moveTo(expected.first.dx, expected.first.dy);
    for (final p in expected.skip(1)) {
      line.lineTo(p.dx, p.dy);
    }
    canvas.drawPath(line, Paint()..color = C.orange..style = PaintingStyle.stroke..strokeWidth = 3..strokeCap = StrokeCap.round..strokeJoin = StrokeJoin.round);

    canvas.drawCircle(expected.first, 5, Paint()..color = C.green);
    canvas.drawCircle(expected.last, 5, Paint()..color = C.orange);

    _drawText(canvas, 'Atual', Offset(left, size.height - 18), labelStyle);
    _drawText(canvas, '+${result.points.length} semanas', Offset(size.width - right - 88, size.height - 18), labelStyle);
  }

  void _drawText(Canvas canvas, String text, Offset offset, TextStyle style) {
    final painter = TextPainter(
      text: TextSpan(text: text, style: style),
      textDirection: TextDirection.ltr,
    )..layout();
    painter.paint(canvas, offset);
  }

  @override
  bool shouldRepaint(_ForecastSeriesPainter oldDelegate) =>
      oldDelegate.result != result;
}
