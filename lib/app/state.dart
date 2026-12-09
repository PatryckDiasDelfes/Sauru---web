import 'package:material_ui/material_ui.dart';

import 'navigation.dart';

class AppState extends ChangeNotifier {
  PageId _page = PageId.overview;
  String _territoryCode = '420930';

  PageId get page => _page;
  String get territoryCode => _territoryCode;

  void selectTerritory(String code, {PageId? target}) {
    _territoryCode = code;
    if (target != null) _page = target;
    notifyListeners();
  }

  void go(PageId page) {
    _page = page;
    notifyListeners();
  }
}

class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child})
    : super(notifier: state);
  static AppState of(BuildContext ctx) =>
      ctx.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;
}
