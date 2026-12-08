import 'package:flutter/material.dart';
import '../data.dart';
import '../theme.dart';

/// Grade responsiva: distribui filhos em colunas conforme a largura.
class ResponsiveGrid extends StatelessWidget {
  final List<Widget> children;
  final double minItemWidth, spacing;
  const ResponsiveGrid({super.key, required this.children, this.minItemWidth = 240, this.spacing = 16});
  @override
  Widget build(BuildContext context) => LayoutBuilder(builder: (context, c) {
        final cols = (c.maxWidth / minItemWidth).floor().clamp(1, children.length);
        final w = (c.maxWidth - spacing * (cols - 1)) / cols;
        return Wrap(spacing: spacing, runSpacing: spacing, children: [for (final ch in children) SizedBox(width: w, child: ch)]);
      });
}

/// Duas colunas no desktop, empilhadas no mobile.
class SplitRow extends StatelessWidget {
  final Widget left, right;
  final int leftFlex, rightFlex;
  final double breakpoint;
  const SplitRow({super.key, required this.left, required this.right, this.leftFlex = 1, this.rightFlex = 1, this.breakpoint = 900});
  @override
  Widget build(BuildContext context) => LayoutBuilder(builder: (context, c) {
        if (c.maxWidth < breakpoint) return Column(children: [left, const SizedBox(height: 16), right]);
        // Sem IntrinsicHeight: filhos usam LayoutBuilder, que não suporta medidas intrínsecas.
        return Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(flex: leftFlex, child: left),
          const SizedBox(width: 16),
          Expanded(flex: rightFlex, child: right),
        ]);
      });
}

class Panel extends StatelessWidget {
  final Widget child;
  final EdgeInsets padding;
  final Color color;
  const Panel({super.key, required this.child, this.padding = const EdgeInsets.all(20), this.color = C.surface});
  @override
  Widget build(BuildContext context) => Container(
        padding: padding,
        decoration: BoxDecoration(color: color, borderRadius: BorderRadius.circular(16), border: Border.all(color: C.line)),
        child: child,
      );
}

class PanelHead extends StatelessWidget {
  final String title;
  final String? subtitle;
  final Widget? trailing;
  const PanelHead(this.title, {super.key, this.subtitle, this.trailing});
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 16),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: Theme.of(context).textTheme.titleMedium),
            if (subtitle != null) Padding(padding: const EdgeInsets.only(top: 3), child: Text(subtitle!, style: Theme.of(context).textTheme.bodySmall)),
          ])),
          if (trailing != null) trailing!,
        ]),
      );
}

class PageHeading extends StatelessWidget {
  final String eyebrow, title, subtitle;
  final Widget? trailing;
  const PageHeading({super.key, required this.eyebrow, required this.title, required this.subtitle, this.trailing});
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 20),
        child: Wrap(alignment: WrapAlignment.spaceBetween, crossAxisAlignment: WrapCrossAlignment.end, runSpacing: 12, spacing: 16, children: [
          Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
            Eyebrow(eyebrow),
            const SizedBox(height: 6),
            Text(title, style: Theme.of(context).textTheme.headlineMedium),
            const SizedBox(height: 4),
            Text(subtitle, style: const TextStyle(color: C.muted)),
          ]),
          if (trailing != null) trailing!,
        ]),
      );
}

class Eyebrow extends StatelessWidget {
  final String text;
  final Color color;
  const Eyebrow(this.text, {super.key, this.color = C.orange});
  @override
  Widget build(BuildContext context) =>
      Text(text, style: TextStyle(color: color, fontSize: 11, fontWeight: FontWeight.w700, letterSpacing: 1.3));
}

class Note extends StatelessWidget {
  final String strong, text;
  final bool warning;
  const Note({super.key, required this.strong, required this.text, this.warning = false});
  @override
  Widget build(BuildContext context) => Container(
        margin: const EdgeInsets.only(bottom: 20),
        padding: const EdgeInsets.all(14),
        decoration: BoxDecoration(
          color: warning ? const Color(0xFFFFF1E6) : C.cream,
          borderRadius: BorderRadius.circular(12),
          border: Border.all(color: warning ? const Color(0xFFFFC9A6) : C.line),
        ),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Icon(warning ? Icons.warning_amber_rounded : Icons.info_outline, size: 18, color: warning ? C.orange : C.green2),
          const SizedBox(width: 10),
          Expanded(child: Text.rich(TextSpan(children: [
            TextSpan(text: '$strong ', style: const TextStyle(fontWeight: FontWeight.w700)),
            TextSpan(text: text),
          ]))),
        ]),
      );
}

class Dropdown extends StatelessWidget {
  final String value;
  final List<String> options;
  final ValueChanged<String> onChanged;
  final String? label;
  const Dropdown({super.key, required this.value, required this.options, required this.onChanged, this.label});
  @override
  Widget build(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
        if (label != null) Padding(padding: const EdgeInsets.only(bottom: 4), child: Text(label!, style: const TextStyle(fontSize: 12, color: C.muted))),
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 12),
          decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(10), border: Border.all(color: C.line)),
          child: DropdownButtonHideUnderline(
            child: DropdownButton<String>(
              value: value,
              isDense: true,
              padding: const EdgeInsets.symmetric(vertical: 10),
              borderRadius: BorderRadius.circular(10),
              items: [for (final o in options) DropdownMenuItem(value: o, child: Text(o, style: const TextStyle(fontSize: 14)))],
              onChanged: (v) => v != null ? onChanged(v) : null,
            ),
          ),
        ),
      ]);
}

class FilterBar extends StatelessWidget {
  final List<Widget> children;
  const FilterBar({super.key, required this.children});
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(bottom: 20),
        child: Wrap(spacing: 12, runSpacing: 12, crossAxisAlignment: WrapCrossAlignment.end, children: children),
      );
}

class RiskPill extends StatelessWidget {
  final String risk;
  const RiskPill(this.risk, {super.key});
  @override
  Widget build(BuildContext context) {
    final c = riskColor(risk);
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 3),
      decoration: BoxDecoration(color: c.withValues(alpha: .14), borderRadius: BorderRadius.circular(20)),
      child: Text(risk, style: TextStyle(color: c, fontSize: 12, fontWeight: FontWeight.w700)),
    );
  }
}

class PrimaryButton extends StatelessWidget {
  final String label;
  final VoidCallback? onPressed;
  final bool full;
  const PrimaryButton(this.label, {super.key, this.onPressed, this.full = false});
  @override
  Widget build(BuildContext context) {
    final b = FilledButton(
      onPressed: onPressed ?? () {},
      style: FilledButton.styleFrom(backgroundColor: C.green, padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 16), shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10))),
      child: Row(mainAxisSize: MainAxisSize.min, children: [Text(label), const SizedBox(width: 8), const Icon(Icons.arrow_forward, size: 18)]),
    );
    return full ? SizedBox(width: double.infinity, child: b) : b;
  }
}

class GhostButton extends StatelessWidget {
  final String label;
  final IconData icon;
  final VoidCallback? onPressed;
  const GhostButton(this.label, {super.key, this.icon = Icons.download_outlined, this.onPressed});
  @override
  Widget build(BuildContext context) => OutlinedButton.icon(
        onPressed: onPressed ?? () {},
        icon: Icon(icon, size: 18),
        label: Text(label),
        style: OutlinedButton.styleFrom(foregroundColor: C.green, side: const BorderSide(color: C.line), backgroundColor: Colors.white, padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 14)),
      );
}

class LinkButton extends StatelessWidget {
  final String label;
  final VoidCallback onPressed;
  const LinkButton(this.label, this.onPressed, {super.key});
  @override
  Widget build(BuildContext context) => TextButton(onPressed: onPressed, style: TextButton.styleFrom(foregroundColor: C.orange), child: Text(label, style: const TextStyle(fontWeight: FontWeight.w700)));
}

/// Barra horizontal de progresso.
class Bar extends StatelessWidget {
  final double value; // 0..1
  final Color color;
  const Bar(this.value, {super.key, this.color = C.orange});
  @override
  Widget build(BuildContext context) => ClipRRect(
        borderRadius: BorderRadius.circular(6),
        child: LinearProgressIndicator(value: value.clamp(0, 1), minHeight: 8, backgroundColor: C.line, color: color),
      );
}

class StatTile extends StatelessWidget {
  final String label, value, foot;
  final Color valueColor;
  const StatTile({super.key, required this.label, required this.value, required this.foot, this.valueColor = C.text});
  @override
  Widget build(BuildContext context) => Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Eyebrow(label, color: C.muted),
          const SizedBox(height: 8),
          Text(value, style: TextStyle(fontSize: 28, fontWeight: FontWeight.w800, color: valueColor)),
          const SizedBox(height: 2),
          Text(foot, style: const TextStyle(color: C.muted, fontSize: 12)),
        ]),
      );
}
