class AppFormatters {
  const AppFormatters._();

  static String bonus(num value) {
    final fixed = value.toStringAsFixed(2).replaceAll('.', ',');
    if (fixed.endsWith(',00')) return fixed.substring(0, fixed.length - 3);
    return fixed;
  }

  static String money(num value) => '${bonus(value)} ₽';

  static String signedBonus(num value) {
    final sign = value > 0 ? '+' : '';
    return '$sign${bonus(value)}';
  }

  static String date(DateTime value) {
    final local = value.toLocal();
    return '${_two(local.day)}.${_two(local.month)}.${local.year}';
  }

  static String dateTime(DateTime value) {
    final local = value.toLocal();
    return '${date(local)} ${_two(local.hour)}:${_two(local.minute)}';
  }

  static String _two(int value) => value.toString().padLeft(2, '0');
}
