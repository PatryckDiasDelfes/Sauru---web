import 'package:material_ui/material_ui.dart';

import '../../app/navigation.dart';
import '../../app/state.dart';
import '../../data/territory_repository.dart';
import '../../domain/territory.dart';
import '../metric_format.dart';
import '../theme.dart';
import '../widgets/common.dart';
import '../widgets/territory_widgets.dart';

class MapPage extends StatelessWidget {
  const MapPage({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    return LocalTerritory(
      builder: (data) {
        final city = data.city(state.territoryCode);
        return Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            PageHeading(
              eyebrow: 'SANTA CATARINA',
              title: 'Mapa de saúde',
              subtitle:
                  '${data.cities.length} municípios · Leitos SUS · ${data.month}',
            ),
            SplitRow(
              leftFlex: 3,
              rightFlex: 2,
              left: Panel(
                child: Column(
                  children: [
                    _TerritoryMap(
                      data: data,
                      selected: city.code,
                      onSelect: state.selectTerritory,
                    ),
                    const Wrap(
                      spacing: 16,
                      runSpacing: 8,
                      children: [
                        _Legend(Color(0xFFE0DDD5), 'Sem registro'),
                        _Legend(Color(0xFFC9DDCA), '0–49'),
                        _Legend(Color(0xFF82AC91), '50–199'),
                        _Legend(Color(0xFF3F785B), '200–499'),
                        _Legend(Color(0xFF1D4936), '500 ou mais'),
                      ],
                    ),
                  ],
                ),
              ),
              right: Panel(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    MunicipalityPicker(
                      data: data,
                      selected: city.code,
                      onChanged: state.selectTerritory,
                    ),
                    PanelHead(city.name, subtitle: city.region),
                    _metric('Internações SUS', city.admissions[data.month]),
                    _metric('Leitos SUS', city.beds),
                    _metric('Equipamentos SUS', city.equipment),
                    LinkButton(
                      'Abrir perfil municipal →',
                      () => state.go(PageId.cities),
                    ),
                  ],
                ),
              ),
            ),
          ],
        );
      },
    );
  }

  Widget _metric(String label, int? value) => ListTile(
    dense: true,
    contentPadding: EdgeInsets.zero,
    title: Text(label),
    trailing: Text(metricValue(value)),
  );
}

class _Legend extends StatelessWidget {
  const _Legend(this.color, this.label);
  final Color color;
  final String label;

  @override
  Widget build(BuildContext context) => Row(
    mainAxisSize: MainAxisSize.min,
    children: [
      Container(width: 12, height: 12, color: color),
      const SizedBox(width: 5),
      Text(label),
    ],
  );
}

class _TerritoryMap extends StatelessWidget {
  const _TerritoryMap({
    required this.data,
    required this.selected,
    required this.onSelect,
  });

  static final _paths = localMapGeometry.then((geometries) {
    return geometries.map((code, value) {
      final geometry = value as Map<String, dynamic>;
      final coordinates = geometry['coordinates'] as List;
      final polygons = geometry['type'] == 'Polygon'
          ? [coordinates]
          : coordinates;
      final path = Path()..fillType = PathFillType.evenOdd;
      for (final polygon in polygons) {
        for (final ring in polygon as List) {
          path.addPolygon([
            for (final point in ring as List)
              Offset(
                (point[0] as num).toDouble(),
                -(point[1] as num).toDouble() * 1.13,
              ),
          ], true);
        }
      }
      return MapEntry(code, path);
    });
  });

  final TerritoryData data;
  final String selected;
  final ValueChanged<String> onSelect;

  @override
  Widget build(BuildContext context) => AspectRatio(
    aspectRatio: 1.65,
    child: FutureBuilder(
      future: _paths,
      builder: (context, snapshot) {
        if (snapshot.hasError) {
          return const Center(child: Text('Malha indisponível.'));
        }
        final paths = snapshot.data;
        if (paths == null) {
          return const Center(child: CircularProgressIndicator());
        }
        final painter = _MapPainter(paths, data, selected);
        return LayoutBuilder(
          builder: (context, bounds) {
            final size = Size(bounds.maxWidth, bounds.maxHeight);
            return GestureDetector(
              behavior: HitTestBehavior.opaque,
              onTapUp: (event) {
                final local = painter.toMap(event.localPosition, size);
                for (final entry in paths.entries) {
                  if (entry.value.contains(local)) {
                    onSelect(entry.key);
                    break;
                  }
                }
              },
              child: CustomPaint(painter: painter, size: size),
            );
          },
        );
      },
    ),
  );
}

class _MapPainter extends CustomPainter {
  _MapPainter(this.paths, this.data, this.selected)
    : bounds = paths.values
          .map((path) => path.getBounds())
          .reduce((a, b) => a.expandToInclude(b));

  final Map<String, Path> paths;
  final TerritoryData data;
  final String selected;
  final Rect bounds;

  double _scale(Size size) {
    final x = size.width / bounds.width;
    final y = size.height / bounds.height;
    return (x < y ? x : y) * .97;
  }

  Offset toMap(Offset point, Size size) =>
      (point - size.center(Offset.zero)) / _scale(size) + bounds.center;

  @override
  void paint(Canvas canvas, Size size) {
    final scale = _scale(size);
    canvas.save();
    canvas.translate(size.width / 2, size.height / 2);
    canvas.scale(scale);
    canvas.translate(-bounds.center.dx, -bounds.center.dy);
    final edge = Paint()
      ..color = Colors.white
      ..style = PaintingStyle.stroke
      ..strokeWidth = .6 / scale;
    for (final city in data.cities) {
      final path = paths[city.code]!;
      final color = switch (city.beds) {
        null => const Color(0xFFE0DDD5),
        < 50 => const Color(0xFFC9DDCA),
        < 200 => const Color(0xFF82AC91),
        < 500 => const Color(0xFF3F785B),
        _ => const Color(0xFF1D4936),
      };
      canvas.drawPath(path, Paint()..color = color);
      canvas.drawPath(path, edge);
    }
    canvas.drawPath(
      paths[selected]!,
      edge
        ..color = C.orange
        ..strokeWidth = 2.5 / scale,
    );
    canvas.restore();
  }

  @override
  bool shouldRepaint(_MapPainter oldDelegate) =>
      paths != oldDelegate.paths ||
      data != oldDelegate.data ||
      selected != oldDelegate.selected;
}
