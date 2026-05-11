class JsonRead {
  const JsonRead._();

  static Object? value(Map<String, dynamic> json, String key) {
    if (json.containsKey(key)) return json[key];
    final pascal = '${key[0].toUpperCase()}${key.substring(1)}';
    if (json.containsKey(pascal)) return json[pascal];
    return null;
  }

  static String string(Map<String, dynamic> json, String key, {String defaultValue = ''}) {
    final raw = value(json, key);
    if (raw == null) return defaultValue;
    return raw.toString();
  }

  static String? nullableString(Map<String, dynamic> json, String key) {
    final raw = value(json, key);
    return raw?.toString();
  }

  static int integer(Map<String, dynamic> json, String key, {int defaultValue = 0}) {
    final raw = value(json, key);
    if (raw is int) return raw;
    if (raw is num) return raw.toInt();
    return int.tryParse(raw?.toString() ?? '') ?? defaultValue;
  }

  static int? nullableInteger(Map<String, dynamic> json, String key) {
    final raw = value(json, key);
    if (raw == null) return null;
    if (raw is int) return raw;
    if (raw is num) return raw.toInt();
    return int.tryParse(raw.toString());
  }

  static double decimal(Map<String, dynamic> json, String key, {double defaultValue = 0}) {
    final raw = value(json, key);
    if (raw is double) return raw;
    if (raw is num) return raw.toDouble();
    return double.tryParse(raw?.toString().replaceAll(',', '.') ?? '') ?? defaultValue;
  }

  static DateTime dateTime(Map<String, dynamic> json, String key) {
    final raw = value(json, key)?.toString();
    return DateTime.tryParse(raw ?? '') ?? DateTime.fromMillisecondsSinceEpoch(0);
  }
}
