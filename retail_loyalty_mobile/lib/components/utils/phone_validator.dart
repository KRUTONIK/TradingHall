class PhoneValidator {
  const PhoneValidator._();

  static String normalize(String value) => value.trim().replaceAll(RegExp(r'\s+'), '');

  static String? validate(String value) {
    final phone = normalize(value);
    if (phone.isEmpty) return 'Введите номер телефона';
    if (phone.length < 6) return 'Номер слишком короткий';
    if (!RegExp(r'^\+?[0-9\-()]+$').hasMatch(phone)) {
      return 'Номер может содержать только цифры и знак +';
    }
    return null;
  }
}
