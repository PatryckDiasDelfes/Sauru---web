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
        if (children.isEmpty) return const SizedBox.shrink();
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
  final Color? borderColor;
  const Panel({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.all(20),
    this.color = C.surface,
    this.borderColor,
  });
  @override
  Widget build(BuildContext context) => Material(
        color: color,
        clipBehavior: Clip.antiAlias,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(16),
          side: BorderSide(color: borderColor ?? C.line),
        ),
        child: Padding(padding: padding, child: child),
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
        child: LayoutBuilder(builder: (context, c) {
          final headerText = Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: Theme.of(context).textTheme.titleMedium),
            if (subtitle != null)
              Padding(padding: const EdgeInsets.only(top: 3), child: Text(subtitle!, style: Theme.of(context).textTheme.bodySmall)),
          ]);
          if (trailing == null) return headerText;
          if (c.maxWidth < 520) {
            return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              headerText,
              const SizedBox(height: 10),
              trailing!,
            ]);
          }
          return Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(child: headerText),
            const SizedBox(width: 12),
            trailing!,
          ]);
        }),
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
  final bool critical;
  const Note({
    super.key,
    required this.strong,
    required this.text,
    this.warning = false,
    this.critical = false,
  });
  @override
  Widget build(BuildContext context) {
    final bg = critical
        ? C.statusCritical.withValues(alpha: .09)
        : warning
            ? const Color(0xFFFFF1E6)
            : C.cream;
    final border = critical
        ? C.statusCritical.withValues(alpha: .4)
        : warning
            ? const Color(0xFFFFC9A6)
            : C.line;
    final iconColor = critical
        ? C.statusCritical
        : warning
            ? C.orange
            : C.green2;
    return Container(
      margin: const EdgeInsets.only(bottom: 20),
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: border),
      ),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Icon(critical || warning ? Icons.warning_amber_rounded : Icons.info_outline, size: 18, color: iconColor),
        const SizedBox(width: 10),
        Expanded(
          child: Text.rich(TextSpan(children: [
            TextSpan(text: '$strong ', style: const TextStyle(fontWeight: FontWeight.w700)),
            TextSpan(text: text),
          ])),
        ),
      ]),
    );
  }
}

class SelectOption {
  final String value;
  final String label;
  const SelectOption(this.value, this.label);
}

class SelectDropdown extends StatelessWidget {
  final String? value;
  final List<SelectOption> options;
  final ValueChanged<String> onChanged;
  final String? label;
  final String hint;
  final bool compact;
  final bool expand;
  final Key? dropdownKey;

  const SelectDropdown({
    super.key,
    required this.value,
    required this.options,
    required this.onChanged,
    this.label,
    this.hint = 'Sem opções',
    this.compact = false,
    this.expand = false,
    this.dropdownKey,
  });

  @override
  Widget build(BuildContext context) {
    final effectiveValue = options.any((o) => o.value == value)
        ? value
        : (options.isNotEmpty ? options.first.value : null);

    return Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
      if (label != null) Padding(padding: const EdgeInsets.only(bottom: 4), child: Text(label!, style: const TextStyle(fontSize: 12, color: C.muted))),
      Container(
        padding: EdgeInsets.symmetric(horizontal: compact ? 10 : 12),
        decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(10), border: Border.all(color: C.line)),
        child: DropdownButtonHideUnderline(
          child: DropdownButton<String>(
            key: dropdownKey,
            value: effectiveValue,
            isDense: true,
            isExpanded: expand,
            padding: EdgeInsets.symmetric(vertical: compact ? 6 : 10),
            borderRadius: BorderRadius.circular(10),
            hint: Text(hint, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 13, color: C.muted)),
            items: [
              for (final o in options)
                DropdownMenuItem(
                  value: o.value,
                  child: Text(o.label, overflow: TextOverflow.ellipsis, style: TextStyle(fontSize: compact ? 13 : 14)),
                ),
            ],
            onChanged: options.isEmpty ? null : (v) => v != null ? onChanged(v) : null,
          ),
        ),
      ),
    ]);
  }
}

class Dropdown extends StatelessWidget {
  final String value;
  final List<String> options;
  final ValueChanged<String> onChanged;
  final String? label;
  const Dropdown({super.key, required this.value, required this.options, required this.onChanged, this.label});
  @override
  Widget build(BuildContext context) => SelectDropdown(
        value: value,
        options: [for (final o in options) SelectOption(o, o)],
        onChanged: onChanged,
        label: label,
      );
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

/// Selo de fonte de dados oficial (RN-10: CNES, SIH/SUS, IBGE).
class SourceBadge extends StatelessWidget {
  final String source;
  final bool dark;
  const SourceBadge(this.source, {super.key, this.dark = false});
  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
        decoration: BoxDecoration(
          color: dark ? Colors.white12 : C.cream,
          borderRadius: BorderRadius.circular(20),
          border: Border.all(color: dark ? Colors.white24 : C.line),
        ),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          Icon(Icons.verified_outlined, size: 12, color: dark ? Colors.white70 : C.green2),
          const SizedBox(width: 4),
          Flexible(
            child: Text(
              'Fonte: $source',
              overflow: TextOverflow.ellipsis,
              style: TextStyle(
                color: dark ? Colors.white70 : C.green2,
                fontSize: 11,
                fontWeight: FontWeight.w600,
              ),
            ),
          ),
        ]),
      );
}

/// Selo obrigatório para dados simulados ou decisões simuladas (RN-10).
class SimulatedBadge extends StatelessWidget {
  final String label;
  const SimulatedBadge({super.key, this.label = 'Simulado'});
  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
        decoration: BoxDecoration(
          color: C.statusAttention.withValues(alpha: .16),
          borderRadius: BorderRadius.circular(20),
          border: Border.all(color: C.statusAttention.withValues(alpha: .45)),
        ),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          const Icon(Icons.science_outlined, size: 12, color: Color(0xFF8C5F00)),
          const SizedBox(width: 4),
          Flexible(
            child: Text(
              label,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(color: Color(0xFF8C5F00), fontSize: 11, fontWeight: FontWeight.w700),
            ),
          ),
        ]),
      );
}

class PrimaryButton extends StatelessWidget {
  final String label;
  final VoidCallback? onPressed;
  final bool full;
  final IconData icon;
  final Color? backgroundColor;

  const PrimaryButton(
    this.label, {
    super.key,
    this.onPressed,
    this.full = false,
    this.icon = Icons.arrow_forward,
    this.backgroundColor,
  });

  @override
  Widget build(BuildContext context) {
    final b = FilledButton(
      onPressed: onPressed,
      style: FilledButton.styleFrom(
        backgroundColor: backgroundColor ?? C.green,
        padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 16),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
      ),
      child: Row(mainAxisSize: MainAxisSize.min, children: [
        Flexible(child: Text(label, overflow: TextOverflow.ellipsis)),
        const SizedBox(width: 8),
        Icon(icon, size: 18),
      ]),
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
        onPressed: onPressed,
        icon: Icon(icon, size: 18),
        label: Text(label),
        style: OutlinedButton.styleFrom(
          foregroundColor: C.green,
          side: const BorderSide(color: C.line),
          backgroundColor: Colors.white,
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
        ),
      );
}

class LinkButton extends StatelessWidget {
  final String label;
  final VoidCallback onPressed;
  const LinkButton(this.label, this.onPressed, {super.key});
  @override
  Widget build(BuildContext context) => TextButton(
        onPressed: onPressed,
        style: TextButton.styleFrom(foregroundColor: C.orange),
        child: Text(label, style: const TextStyle(fontWeight: FontWeight.w700)),
      );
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
  final Widget? badge;
  const StatTile({
    super.key,
    required this.label,
    required this.value,
    required this.foot,
    this.valueColor = C.text,
    this.badge,
  });
  @override
  Widget build(BuildContext context) => Panel(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            Expanded(child: Eyebrow(label, color: C.muted)),
            if (badge != null) badge!,
          ]),
          const SizedBox(height: 8),
          Text(value, style: TextStyle(fontSize: 28, fontWeight: FontWeight.w800, color: valueColor)),
          const SizedBox(height: 2),
          Text(foot, style: const TextStyle(color: C.muted, fontSize: 12)),
        ]),
      );
}

class EmptyPanel extends StatelessWidget {
  final String title;
  final String message;
  const EmptyPanel({super.key, required this.title, required this.message});
  @override
  Widget build(BuildContext context) => Panel(
        child: Center(
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 24, horizontal: 12),
            child: Column(mainAxisSize: MainAxisSize.min, children: [
              const Icon(Icons.info_outline, size: 28, color: C.muted),
              const SizedBox(height: 10),
              Text(title, style: Theme.of(context).textTheme.titleMedium),
              const SizedBox(height: 4),
              Text(message, textAlign: TextAlign.center, style: const TextStyle(color: C.muted)),
            ]),
          ),
        ),
      );
}
